using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace IslaSpike;

public class Tarea
{
    public string Texto { get; set; } = "";
    public string Prioridad { get; set; } = "alta";

    public bool Baja => Prioridad.Trim().ToLowerInvariant() is "baja" or "low";
    public Brush Marca => Baja ? BajaBrush : AltaBrush;

    static readonly Brush AltaBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xA8, 0x3C));
    static readonly Brush BajaBrush = new SolidColorBrush(Color.FromRgb(0x8A, 0x93, 0xA6));
}

public partial class MainWindow : Window
{
    // ── Win32 ──────────────────────────────────────────────
    const int GWL_STYLE = -16;
    const int GWL_EXSTYLE = -20;
    const long WS_CAPTION = 0x00C00000L;
    const long WS_EX_TRANSPARENT = 0x00000020L;
    const long WS_EX_TOOLWINDOW = 0x00000080L;
    const long WS_EX_NOACTIVATE = 0x08000000L;
    const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020;
    const int WM_HOTKEY = 0x0312;
    const uint MOD_ALT = 0x0001, MOD_CONTROL = 0x0002, MOD_NOREPEAT = 0x4000;
    const uint VK_F9 = 0x78, VK_F10 = 0x79, VK_F11 = 0x7A, VK_F12 = 0x7B;
    const int HK_CLICKTHROUGH = 0x1001, HK_HIDE = 0x1002, HK_QUIT = 0x1003, HK_RELOAD = 0x1004;

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    static extern IntPtr SetWindowLongPtrW(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

    // ── Estado ─────────────────────────────────────────────
    IntPtr _hwnd;
    long _exStyle;
    bool _clickThrough;
    bool _userHidden;
    bool _fullscreenHidden;

    readonly Process _me = Process.GetCurrentProcess();
    TimeSpan _lastCpu;
    DateTime _lastCpuTime;
    DispatcherTimer? _cpuTimer, _screenTimer, _walkTimer;

    bool _dragging;
    Point _grabInWindow;
    double _grabLeft, _grabTop;

    // Tareas
    readonly List<Tarea> _pendientes = new();
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    // Mascota que camina
    readonly bool _still = Environment.GetCommandLineArgs().Contains("--still");
    readonly bool _fps60 = Environment.GetCommandLineArgs().Contains("--fps60");
    const double PetWidth = 64, WalkSpeed = 26, Stride = 22, PauseAtEdge = 0.8;
    readonly Stopwatch _clock = new();
    double _lastTick, _walkX = 4, _stepPhase, _pauseUntil;
    int _dir = 1;

    public MainWindow()
    {
        InitializeComponent();
        var wa = SystemParameters.WorkArea;
        Left = wa.Left + (wa.Width - Width) / 2;
        Top = wa.Top + 8;
        Loaded += OnLoaded;
    }

    void OnLoaded(object sender, RoutedEventArgs e)
    {
        CargarTareas(inicial: true);
        if (!_still) StartWalking();

        _lastCpu = _me.TotalProcessorTime;
        _lastCpuTime = DateTime.UtcNow;

        _cpuTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        _cpuTimer.Tick += (_, _) => UpdateMetrics();
        _cpuTimer.Start();

        _screenTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(1200) };
        _screenTimer.Tick += (_, _) => CheckFullscreen();
        _screenTimer.Start();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;

        // Nunca roba foco ni aparece en Alt+Tab
        _exStyle = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
        _exStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
        ApplyExStyle();

        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);

        if (!RegisterHotKey(_hwnd, HK_CLICKTHROUGH, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_F9))
            BubbleText.Text = "No pude registrar Ctrl+Alt+F9 (¿otra app lo usa?).";
        RegisterHotKey(_hwnd, HK_HIDE, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_F10);
        RegisterHotKey(_hwnd, HK_RELOAD, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_F11);
        RegisterHotKey(_hwnd, HK_QUIT, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_F12);
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_hwnd != IntPtr.Zero)
        {
            UnregisterHotKey(_hwnd, HK_CLICKTHROUGH);
            UnregisterHotKey(_hwnd, HK_HIDE);
            UnregisterHotKey(_hwnd, HK_RELOAD);
            UnregisterHotKey(_hwnd, HK_QUIT);
        }
        base.OnClosed(e);
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            switch (wParam.ToInt32())
            {
                case HK_CLICKTHROUGH: ToggleClickThrough(); handled = true; break;
                case HK_HIDE: ToggleUserHidden(); handled = true; break;
                case HK_RELOAD: CargarTareas(inicial: false); handled = true; break;
                case HK_QUIT: Application.Current.Shutdown(); handled = true; break;
            }
        }
        return IntPtr.Zero;
    }

    // ── Tareas (la "lista") ─────────────────────────────────
    void CargarTareas(bool inicial)
    {
        var ruta = ResolverRutaTareas();
        try
        {
            if (!File.Exists(ruta))
                File.WriteAllText(ruta, TareasPorDefecto, new UTF8Encoding(false));

            var json = File.ReadAllText(ruta, Encoding.UTF8);
            var lista = JsonSerializer.Deserialize<List<Tarea>>(json, JsonOpts) ?? new List<Tarea>();

            _pendientes.Clear();
            _pendientes.AddRange(lista
                .Where(t => !string.IsNullOrWhiteSpace(t.Texto))
                .OrderBy(t => t.Baja ? 1 : 0));   // altas primero, estable

            MostrarTareas();
            BubbleText.Text = inicial
                ? "¡Hola! Pulsa una tarea y desaparece."
                : $"Recargadas: {_pendientes.Count} pendientes.";
        }
        catch (Exception ex)
        {
            BubbleText.Text = "No pude leer tareas.json: " + ex.Message;
        }
    }

    void MostrarTareas()
    {
        TaskList.ItemsSource = null;
        TaskList.ItemsSource = _pendientes.Take(3).ToList();

        int resto = _pendientes.Count - 3;
        OverflowText.Text = _pendientes.Count == 0
            ? "Sin pendientes. Edita tareas.json y pulsa Ctrl+Alt+F11."
            : resto > 0 ? $"•••   {resto} más" : "";
    }

    void TaskItem_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;   // que no inicie el arrastre de la isla
        if (sender is FrameworkElement fe && fe.DataContext is Tarea t)
        {
            _pendientes.Remove(t);
            MostrarTareas();
            BubbleText.Text = _pendientes.Count == 0 ? "¡Sin pendientes! Buen día." : "¡Bien! Una menos.";
        }
    }

    static string ResolverRutaTareas()
    {
        // En el spike: busca la raíz del proyecto (donde está el .csproj) para que edites tareas.json sin rebuild.
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "IslaSpike.csproj")))
                return Path.Combine(d.FullName, "tareas.json");
        return Path.Combine(AppContext.BaseDirectory, "tareas.json");
    }

    const string TareasPorDefecto = """
        [
          { "texto": "Hacer el wplace", "prioridad": "alta" },
          { "texto": "Hacer el wplace en navegador Helium", "prioridad": "baja" },
          { "texto": "Ordenar el escritorio", "prioridad": "alta" },
          { "texto": "Leer 10 páginas", "prioridad": "alta" },
          { "texto": "Estirar la espalda", "prioridad": "baja" }
        ]
        """;

    // ── Click-through ───────────────────────────────────────
    void ApplyExStyle()
    {
        if (_hwnd == IntPtr.Zero) return;
        SetWindowLongPtrW(_hwnd, GWL_EXSTYLE, new IntPtr(_exStyle));
        SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    void ToggleClickThrough()
    {
        _clickThrough = !_clickThrough;
        if (_clickThrough) _exStyle |= WS_EX_TRANSPARENT;
        else _exStyle &= ~WS_EX_TRANSPARENT;
        ApplyExStyle();
        BubbleText.Text = _clickThrough
            ? "Modo atravesar: ACTIVADO. Los clics pasan de largo."
            : "Modo atravesar: desactivado.";
    }

    // ── Mostrar / ocultar ───────────────────────────────────
    void ToggleUserHidden()
    {
        _userHidden = !_userHidden;
        ApplyVisibility();
    }

    void ApplyVisibility()
    {
        Visibility = (_userHidden || _fullscreenHidden) ? Visibility.Hidden : Visibility.Visible;
    }

    // ── Pantalla completa (heurística) ─────────────────────
    void CheckFullscreen()
    {
        if (_hwnd == IntPtr.Zero) return;
        bool fullscreen = false;

        var fg = GetForegroundWindow();
        if (fg != IntPtr.Zero && fg != _hwnd)
        {
            long style = GetWindowLongPtr(fg, GWL_STYLE).ToInt64();
            bool hasCaption = (style & WS_CAPTION) == WS_CAPTION;   // maximizada normal → no cuenta

            var cls = new StringBuilder(64);
            GetClassName(fg, cls, cls.Capacity);
            bool isShell = cls.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd";

            if (!hasCaption && !isShell && GetWindowRect(fg, out var r))
            {
                var mon = MonitorFromWindow(fg, 2 /*MONITOR_DEFAULTTONEAREST*/);
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(mon, ref mi))
                    fullscreen = r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top
                              && r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom;
            }
        }

        if (fullscreen != _fullscreenHidden)
        {
            _fullscreenHidden = fullscreen;
            ApplyVisibility();
        }
    }

    // ── Arrastre (manual, sin DragMove, para no activar) ───
    void Isla_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        _grabInWindow = e.GetPosition(this);
        _grabLeft = Left;
        _grabTop = Top;
        Isla.CaptureMouse();
    }

    void Isla_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        var p = e.GetPosition(this);
        Left = _grabLeft + (p.X - _grabInWindow.X);
        Top = _grabTop + (p.Y - _grabInWindow.Y);
    }

    void Isla_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => EndDrag();
    void Isla_MouseLeave(object sender, MouseEventArgs e) { if (_dragging) EndDrag(); }

    void EndDrag()
    {
        _dragging = false;
        if (Isla.IsMouseCaptured) Isla.ReleaseMouseCapture();
    }

    // ── Mascota: caminar por la isla (timer, no Storyboard) ─
    void StartWalking()
    {
        _clock.Restart();
        _lastTick = 0;
        _walkX = 4; _dir = 1; _stepPhase = 0; _pauseUntil = 0;

        _walkTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(_fps60 ? 16 : 100)
        };
        _walkTimer.Tick += (_, _) => WalkTick();
        _walkTimer.Start();
    }

    void WalkTick()
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(now - _lastTick, 0, 0.1);
        _lastTick = now;

        double laneW = PetLane.ActualWidth;
        if (laneW <= 0) return;

        double xMax = Math.Max(2, laneW - PetWidth - 2);
        bool walking = now >= _pauseUntil;

        if (walking)
        {
            _walkX += _dir * WalkSpeed * dt;
            if (_walkX >= xMax) { _walkX = xMax; _dir = -1; _pauseUntil = now + PauseAtEdge; }
            else if (_walkX <= 2) { _walkX = 2; _dir = 1; _pauseUntil = now + PauseAtEdge; }
            _stepPhase += WalkSpeed * dt / Stride;   // fase de paso ligada a lo que avanza
        }

        double s = Math.Sin(_stepPhase * Math.PI * 2);
        PetMove.X = _walkX;
        PetFlip.ScaleX = _dir >= 0 ? 1 : -1;
        PetMove.Y = walking ? -Math.Abs(s) * 1.5 : 0;
        FootLeftMove.Y = walking ? -Math.Max(0, s) * 3 : 0;
        FootRightMove.Y = walking ? -Math.Max(0, -s) * 3 : 0;

        Canvas.SetLeft(PetShadow, _walkX + PetWidth / 2 - 23);

        EyesScale.ScaleY = (now % 3.4) > 3.26 ? 0.1 : 1;
    }

    // ── Métricas propias (RNF-01 / RNF-09) ─────────────────
    void UpdateMetrics()
    {
        _me.Refresh();
        var now = DateTime.UtcNow;
        var cpu = _me.TotalProcessorTime;

        double ms = (now - _lastCpuTime).TotalMilliseconds;
        double pct = ms > 0 ? (cpu - _lastCpu).TotalMilliseconds / ms / Environment.ProcessorCount * 100.0 : 0;
        _lastCpu = cpu;
        _lastCpuTime = now;

        double mb = _me.WorkingSet64 / (1024.0 * 1024.0);
        MetricsText.Text = $"CPU {pct:0.0}%  ·  {mb:0} MB";
    }
}
