# Spike — Isla fantasma (DESECHABLE)

> Paso 9 del [[Plan incremental]]. **Esto no es el proyecto**: es un experimento para validar el stack (ventana transparente + no robar foco + mascota animada + click-through + atajos globales + lista). No se importa código de aquí al proyecto real.

## Archivos (dónde está el C#)

| Archivo | Qué contiene |
|---|---|
| `IslaSpike.csproj` | Proyecto (.NET 10, `UseWPF`) |
| `App.xaml` · `App.xaml.cs` | Arranque de la aplicación |
| **`MainWindow.xaml`** | **Toda la parte visual**: isla, burbuja, lista, mascota (formas vectoriales), medidor |
| **`MainWindow.xaml.cs`** | **Toda la lógica del spike**: atajos, click-through, arrastre, detección de pantalla completa, lectura de tareas, caminar de la mascota, métricas |
| **`tareas.json`** | **La lista**: edita esto para poner tus tareas |
| `README.md` | Este manual |

Ruta: `C:\Users\Gamer\Desktop\Proyectos programacion\IslaSpike\IslaSpike\`
(la raíz del repo es la carpeta de arriba, `C:\Users\Gamer\Desktop\Proyectos programacion\IslaSpike\`, donde está el `.gitignore`)

## Cómo ejecutar

Desde esta carpeta (la del `.csproj`):

```
dotnet run              # caminar a 10 fps (recomendado, el modo normal)
dotnet run -- --fps60   # misma animación a 60 fps (para comparar CPU)
dotnet run -- --still   # sin animación (línea base)
```

O desde la raíz del repo: `dotnet run --project IslaSpike\IslaSpike.csproj`.

También sirve el ejecutable: `bin\Debug\net10.0-windows\IslaSpike.exe` (acepta los mismos flags).

---

## Manual de atajos

Los atajos son **globales**: funcionan aunque la isla no tenga el foco y con cualquier otra ventana activa (incluso en pantalla completa mientras la isla está visible).

| Atajo | Acción | Detalle |
|---|---|---|
| **Ctrl+Alt+F9** | **Modo atravesar** (on/off) | Con el modo activo los clics pasan a través de la isla a la ventana de abajo. La burbuja lo confirma. |
| **Ctrl+Alt+F10** | **Ocultar / mostrar** la isla | Se oculta/muestra sin activar ninguna ventana. |
| **Ctrl+Alt+F11** | **Recargar `tareas.json`** | Después de editar tus tareas. También restaura las que ya marcaste. |
| **Ctrl+Alt+F12** | **Salir** | Cierra el spike por completo. |

### Ratón

| Acción | Qué hace |
|---|---|
| **Arrastrar** la isla (cualquier zona libre) | Moverla a cualquier punto, sin robar el foco a la ventana activa. |
| **Clic en una tarea** | Marcarla como hecha → desaparece y sube la siguiente de la cola. |

### Notas

- Si `Ctrl+Alt+F9` está ocupado por otra app, la burbuja lo avisa al abrir.
- `Ctrl+Alt+F10` / `F11` / `F12` no muestran aviso si fallan al registrarse (solo `F9`).
- La isla se **oculta sola** cuando una app sin bordes ocupa toda la pantalla (juego/video) y vuelve al salir.

---

## La lista de tareas (`tareas.json`)

Edita `IslaSpike\tareas.json` (junto al `.csproj`). Formato:

```json
[
  { "texto": "Hacer el wplace", "prioridad": "alta" },
  { "texto": "Estirar la espalda", "prioridad": "baja" }
]
```

- `prioridad`: `"alta"` (por defecto) o `"baja"`. El punto de color lo indica: naranja = alta, gris = baja.
- Se muestran **máximo 3** tareas; las altas van primero. Si hay más, aparece **`••• N más`**.
- Al pulsar una tarea se marca como hecha: **desaparece** de la vista y la cola sube.
- Pulsa **Ctrl+Alt+F11** para recargar tras editar el archivo (o reinicia la app).
- Si el archivo no existe, la app lo crea con las tareas de ejemplo.

> Esto es la versión **spike** de la lista: toda en memoria + JSON plano. En el proyecto real la lista vivirá en el dominio (`Tarea`, `Dia`, recurrentes/únicas, vencimiento…) detrás de un repositorio (ver [[Requerimientos]] RF-L01…RF-L11).

## La mascota (2.5D + caminar)

- **2.5D vectorial**, sin assets ni motores 3D: cuerpo con `RadialGradientBrush` (volumen), brillo especular, orejas con degradado y parte interna, mejillas, ojos con brillo, nariz, boquita, patitas y **sombra suave** en el suelo.
- **Camina** por el pasillo inferior de la isla: va de izquierda a derecha, se gira (flip horizontal), se detiene 0,8 s en cada borde y vuelve. Las patitas y el cuerpo se mueven al ritmo del paso (`_stepPhase`), y parpadea cada ~3,4 s.
- **Animación por timer a 10 fps** (`WalkTick`), no por Storyboard: el spike demostró que en ventana transparente (render por software) un Storyboard a 60 fps cuesta ~10× más CPU.
- Constantes ajustables en `MainWindow.xaml.cs`: `WalkSpeed` (px/s), `Stride` (px por ciclo de paso), `PauseAtEdge` (s), y el intervalo del timer.
- ¿3D de verdad? Dos caminos: (a) **sprite sheet pre-renderizado** (Blender/arte) con frames de caminata a 10 fps — recomendado, barato en render; (b) `Viewport3D` en WPF — caro en render por software. El vector 2.5D es el placeholder de hoy.

## Protocolo de prueba

1. **Transparencia y topmost:** queda encima con esquinas redondeadas.
2. **No roba foco:** escribe en otra ventana y abre la isla; el foco sigue donde estaba.
3. **Arrastre:** muévela; la ventana activa no cambia.
4. **Lista:** edita `tareas.json` y pulsa `Ctrl+Alt+F11`; aparecen máximo 3 + `••• N más`; clic en una → desaparece y sube la siguiente.
5. **Mascota:** camina, se gira, se detiene en los bordes, mueve las patas; mira el zoom.
6. **Click-through:** `Ctrl+Alt+F9` → los clics atraviesan; vuelve a pulsar para desactivarlo.
7. **Ocultar:** `Ctrl+Alt+F10` dos veces con otra ventana activa.
8. **Pantalla completa:** video en F11 o juego borderless; la isla debe esconderse y volver.
9. **CPU/RAM:** mira el medidor `CPU x.x% · NNN MB` o mide con el Administrador de tareas.

## Resultado (medido el 16-12-2026 · .NET 10/WPF · 16 núcleos)

**Validación funcional (automatizada con clics/teclas simuladas):**

| Prueba | Resultado |
|---|---|
| Ventana transparente + topmost | ✅ |
| No roba foco al abrir ni al hacer clic | ✅ (`chrome` → `chrome`; `OpenCode` → `OpenCode`) |
| Click-through `Ctrl+Alt+F9` | ✅ |
| Mostrar/ocultar `Ctrl+Alt+F10` | ✅ |
| Ocultarse con una ventana sin bordes a pantalla completa | ✅ |
| Lista: top-3, `••• N más`, clic → desaparece y sube la siguiente | ✅ |
| Mascota camina, gira y avanza el paso | ✅ |

**Rendimiento:**

| Modo | CPU (total equipo) | WorkingSet | Privado/commit |
|---|---|---|---|
| Isla mínima, Storyboard 60 fps + sombra | 0,96 % | 114 MB | 67 MB |
| Isla mínima, timer 10 fps | 0,10 % | 108 MB | 61 MB |
| **Isla con lista + mascota caminando, timer 10 fps** | **~0,04 %** | **177 MB estable** | **121 MB** |
| Sin animación (`--still`) | 0,08 % | 105 MB | 60 MB |

**Hallazgos:**
- Ventana `AllowsTransparency` = composición **por software** → los Storyboards a 60 fps cuestan ~10× más que un timer a 10 fps. La animación de la mascota va **por timer a ≤ 10 fps** (RNF-09).
- La sombra `DropShadowEffect` es parte del costo de CPU; con render por software conviene usarla con moderación.
- **La RAM es el número ajustado:** con la lista y la mascota el WorkingSet sube a ~177 MB (el privado/commit es ~121 MB). El límite de 150 MB de RNF-01 hay que medirlo como **memoria privada** (la columna Memoria del Administrador de tareas), no como WorkingSet total; si se mide como WorkingSet, hoy se pasa.
- La detección de pantalla completa es una **heurística** (cubre el monitor + sin `WS_CAPTION`): funciona con ventanas/Form sin bordes y videos; falta probar con juegos reales.

## Veredicto

✅ **WPF aguanta.** Se sigue con C# + WPF (ADR-001).

**Lo que el spike deja para el diseño real:**
- Animación por timer a ≤ 10 fps; sombra con moderación.
- `WS_EX_NOACTIVATE` + `ShowActivated=False` + arrastre manual resuelven "no molestar" sin trucos.
- Hotkeys globales con `RegisterHotKey` + hook de `HwndSource`, sin librerías.
- El presupuesto de RAM (150 MB) es el límite a vigilar cuando se sumen historial, ánimo y burbujas.
