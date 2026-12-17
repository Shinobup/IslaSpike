# IslaSpike

![Windows](https://img.shields.io/badge/Windows-0078D6?style=flat-square&logo=windows&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?style=flat-square&logo=c-sharp&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/WPF-XAML-0A0A0A?style=flat-square)
![Estado](https://img.shields.io/badge/Estado-Spike_T%C3%A9cnico-orange?style=flat-square)

Isla flotante siempre visible en el escritorio de Windows que muestra las tareas de hoy (máx. 3 + `•••`), donde vive una mascota 2.5D que camina, con atajos globales, modo atravesar clics y ocultación automática en pantalla completa.

Desarrollado por **[@Shinobup](https://github.com/Shinobup)** en **C# · .NET 10 · WPF/XAML** con interop Win32 (**P/Invoke**: `RegisterHotKey`, `GetWindowLongPtr`/`SetWindowLongPtr`, estilos `WS_EX_*`, `GetForegroundWindow`, `MonitorFromWindow`, `GetMonitorInfo`).

> **Summary (EN):** *Disposable technical spike (C# / .NET 10 / WPF) validating the feasibility of a transparent, always-on-top, non-focus-stealing Windows desktop widget with global hotkeys, click-through mode, fullscreen auto-hide, and an animated 2.5D vector pet — Step 9 of the architecture plan for a larger planned app called **Isla diaria**.*

## ¿Qué es este repositorio?

Este repo es el **Paso 9 (spike técnico desechable)** de un proyecto personal de aprendizaje de arquitectura de software con metodología incremental (capas, puertos/adaptadores y ADRs). Su objetivo **no** es ser una app terminada, sino validar en pocas horas que **C# + WPF** soporta ventana transparente + animación + no robar foco + click-through antes de construir la app real. Su código no pasará al proyecto definitivo; sus hallazgos se convierten en reglas de diseño.

> **Capturas / GIF:** *Pendiente de añadir.*

## Qué está implementado y funcionando hoy

### Ventana e integración con Windows
- **Ventana flotante:** sin bordes, fondo transparente (`AllowsTransparency`), esquinas redondeadas, `Topmost`, oculta de la barra de tareas y de `Alt+Tab`.
- **No roba foco:** `ShowActivated="False"`, `WS_EX_NOACTIVATE` y `WS_EX_TOOLWINDOW` vía P/Invoke; arrastre manual con `MouseMove` (sin `DragMove`). Verificado que el foco sigue en la app activa antes y después de hacer clic.
- **Pantalla completa (heurística):** cada `1,2 s` comprueba la ventana en primer plano; si no tiene `WS_CAPTION`, no es del shell (`Progman`, `WorkerW`, `Shell_TrayWnd`) y cubre el monitor, oculta la isla y la restaura al salir.
- **Medidor propio:** muestra `CPU x.x% · N MB` (CPU relativa al equipo y `WorkingSet`), actualizado cada `2 s`.

### Atajos globales (`RegisterHotKey` + hook `HwndSource`)

| Atajo | Acción |
|---|---|
| `Ctrl + Alt + F9` | Activa/desactiva modo atravesar clics (`WS_EX_TRANSPARENT`) |
| `Ctrl + Alt + F10` | Oculta / muestra la isla |
| `Ctrl + Alt + F11` | Recarga la lista desde `tareas.json` |
| `Ctrl + Alt + F12` | Cierra la aplicación |

### Tareas, burbuja y mascota 2.5D
- **Lista de tareas:** lee `IslaSpike/tareas.json` (`texto`, `prioridad`: `"alta"` por defecto o `"baja"`). Ordena altas primero (estable), muestra **máximo 3** y resume el resto como `••• N más`. Clic en una tarea → desaparece de la vista, sube la siguiente y la burbuja responde (*"¡Bien! Una menos."* / *"¡Sin pendientes! Buen día."*). Si no existe el archivo, lo crea con ejemplos.
- **Burbuja de diálogo:** mensajes de la mascota (bienvenida, confirmaciones, recarga y modo click-through).
- **Mascota 2.5D vectorial (sin assets externos):** cuerpo con gradiente radial, brillo especular, orejas con degradado e interior, mejillas, ojos con brillo, nariz, boca, patitas y sombra en el suelo. Camina por el pasillo inferior, se voltea al cambiar de dirección (`ScaleX = ±1`), se detiene `0,8 s` en los bordes, rebota al caminar y parpadea cada `~3,4 s`.
- **Control de FPS:** por defecto anima a **10 fps** con `DispatcherTimer`; soporta `--fps60` y `--still` por línea de comandos.

## Rendimiento medido y hallazgo principal

Equipo de **16 núcleos**, build **Debug** (.NET 10 / WPF):

| Configuración | CPU (total del equipo) | WorkingSet | Privado / commit |
|---|---:|---:|---:|
| Isla mínima, `Storyboard` 60 fps + sombra | 0,96 % | 114 MB | 67 MB |
| Isla mínima, timer 10 fps | 0,10 % | 108 MB | 61 MB |
| Sin animación (`--still`) | 0,08 % | 105 MB | 60 MB |
| **Lista + mascota caminando a 10 fps** | **~0,04 %** | **~177 MB estable** | **~121 MB** |

**Hallazgo estrella:** en WPF una ventana con `AllowsTransparency` se compone **por software**, por lo que los `Storyboard` a 60 fps cuestan ~10× más CPU que un timer a 10 fps (además del costo de `DropShadowEffect`).
- **Regla derivada:** la animación de la mascota va por timer a **≤ 10 fps**.
- **Memoria:** el presupuesto de 150 MB se medirá sobre **memoria privada** (~121 MB), no sobre `WorkingSet` (~177 MB).

## Decisiones de arquitectura y visión ("Isla diaria")

- **Elección de stack (ADR-001):** **C# + WPF** frente a Python/PySide6, Java/JavaFX y JS/Electron (descartado por peso > 200 MB). WPF da transparencia, `Topmost` e integración nativa con Windows sin fricción extra.
- **Arquitectura planeada para la app real:** capas con puertos y adaptadores (`dominio` ← `aplicacion` ← `infraestructura`), persistencia JSON local y eventos unidireccionales de tareas → mascota (*"la mascota observa, no decide"*).

**Lo que NO está implementado en este repo (solo diseñado en notas de arquitectura):**
- Tareas **recurrentes** y **únicas** solo del día actual, con cierre diario inmutable (nada se arrastra; lo pendiente se archiva).
- Mascota con **ánimo 0–100** (furioso, molesto, neutral, contento) y **máximo 2 reproches/día** solo por altas visibles no completadas ayer (*"lo que ves es lo que cuenta"*).
- Posición libre en cualquier monitor, colapso a píldora e inicio automático con Windows.
- IA opcional futura **solo para diálogos** detrás de un puerto `GeneradorDeFrases`, con frases locales de respaldo obligatorias y caché.
- **Presupuesto objetivo:** visible en `< 1 s`, RAM privada `< 150 MB`, CPU `< 2 %`, reacción `< 100 ms`.
- **Plan:** Fase A (Diseño, 9 pasos) en curso con este spike completado; Fase B (11 incrementos) pendiente.

## Estructura y ejecución

```text
IslaSpike/                      ← raíz del repo
├─ .gitignore                   (ignora bin/, obj/, .vs/, .idea/, *.user…)
└─ IslaSpike/                   ← proyecto WPF
   ├─ IslaSpike.csproj          (net10.0-windows, UseWPF)
   ├─ App.xaml / App.xaml.cs
   ├─ MainWindow.xaml           ← UI: isla, burbuja, lista, mascota vectorial, medidor
   ├─ MainWindow.xaml.cs        ← lógica: atajos, P/Invoke, lista, caminar, métricas
   ├─ tareas.json               ← lista de ejemplo editable
   └─ README.md                 ← manual técnico detallado del spike

   Manual técnico detallado (atajos, protocolo y resultados): IslaSpike/README.md.

Requisitos: Windows y .NET 10 SDK.

PowerShell
cd IslaSpike
dotnet run                    # 10 fps (recomendado)
dotnet run -- --fps60         # 60 fps para comparar CPU
dotnet run -- --still         # sin animación (línea base)
