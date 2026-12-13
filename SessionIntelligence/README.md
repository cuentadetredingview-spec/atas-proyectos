# Session Intelligence — ATAS

Indicador para **ATAS X** (NQ / MNQ) que dibuja las sesiones de la metodología y muestra
un dashboard de contexto de mercado.

Proyecto en curso, por versiones. **Esta entrega es la V1**: sesiones, rangos, niveles,
dibujo y dashboard. Las probabilidades, escenarios y targets están diseñados y
documentados, todavía no programados.

## Estado por versiones

| Versión | Contenido | Estado |
|---|---|---|
| **V1** | OVN, IB, ORB, PH/PL/PC, GAP, inventario OVN (por volumen), POC del OVN, rectángulos, líneas, etiquetas, dashboard (3 bloques), ajustes de horarios | **hecho** |
| V2 | POC/VAH/VAL del RTH, targets manuales, Half GAP como evento, aviso de cobro | siguiente |
| V3 | Motor de probabilidades: catálogo del curso + estadísticas empíricas con N real | pendiente |
| V4 | Escenarios (fase, tipos de apertura, Normal Variation, Normal Day, Neutral Day), targets automáticos | pendiente |
| V5 | Excess, poor/weak high-low, regla del 50 %, footprint/delta si el dato lo permite | pendiente |

## Documentos de diseño

- [`docs/00-arquitectura.md`](docs/00-arquitectura.md) — módulos y clases.
- [`docs/01-reglas-programables.md`](docs/01-reglas-programables.md) — tabla de reglas y
  catálogo de probabilidades del curso.
- [`docs/02-ambiguedades.md`](docs/02-ambiguedades.md) — lo que los apuntes no definen y
  cómo se resolvió.
- [`docs/03-datos-atas.md`](docs/03-datos-atas.md) — API real de ATAS verificada, con versión.
- [`docs/04-dashboard.md`](docs/04-dashboard.md) — diseño del dashboard.
- [`docs/05-plan-de-pruebas.md`](docs/05-plan-de-pruebas.md) — pruebas automáticas y checklist manual.

## Compilar

Necesita el SDK de .NET 10. El proyecto busca ATAS solo en las carpetas habituales
(`Program Files\ATAS X`, `Program Files\ATAS`, `%LOCALAPPDATA%\Programs\ATAS X`). Si no
la encuentra, se para con un mensaje claro. Para otra ruta:

```bash
dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release
# o
dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release --property:ATAS_HOME="D:\ATAS X"
```

## Probar la lógica (sin ATAS)

```bash
dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests
```

131 comprobaciones sobre sesiones, rangos, GAP, DST, perfil, rupturas del OVN,
dashboard y cinco sesiones completas seguidas.

## Instalar sin compilar (DLL listo)

El DLL compilado está en el repositorio: **`SessionIntelligence/dist/SessionIntelligence.dll`**.
No hace falta compilar nada.

**Carpeta donde se copia el DLL:**

| Plataforma | Carpeta |
|---|---|
| ATAS X (Windows) | `%APPDATA%\ATAS X\Indicators` |
| ATAS clásico (Windows) | `%APPDATA%\ATAS\Indicators` |

`%APPDATA%` es `C:\Users\<tu usuario>\AppData\Roaming`. La carpeta `Extensions` que está
al lado también sirve: las dos se leen igual. Deja **una sola copia** del DLL.

Pasos:

1. Descarga `SessionIntelligence.dll` de `SessionIntelligence/dist/`.
2. Copia el archivo en la carpeta de la tabla. Si la carpeta `Indicators` no existe, créala.
3. Abre ATAS (si estaba abierto, no hace falta cerrarlo: ATAS X carga el archivo solo en
   uno o dos segundos, y avisa el resultado).
4. En el gráfico de NQ o MNQ abre la lista de indicadores y agrega **Session Intelligence**.
   Aparece en el grupo *Clusters / Profiles / Levels*.

Alternativa sin tocar carpetas: en la ventana de indicadores, botón **Add custom indicator**
(abajo a la izquierda) y elige el archivo. ATAS lo copia y lo carga al instante.

**Requisitos:** ATAS 8.0.16 o más nuevo (el DLL está compilado contra
`ATAS.Indicators 8.0.16.689`) y Windows con .NET 10 (lo trae ATAS X).

**Versión del archivo:** 1.0.0.0, 54 272 bytes.
**SHA-256:** `1514e3b071bbddc393556b6ea40d6caa01366a4f3422b02e0325ef96eba89b76`

Para comprobarlo en Windows:

```
certutil -hashfile SessionIntelligence.dll SHA256
```

El DLL es la compilación del código de este repositorio. Si el indicador no aparece en la
lista, revisa el log de ATAS: un DLL rechazado queda anotado ahí con el motivo.

## Ajustes

| Grupo | Ajuste | Por defecto |
|---|---|---|
| General | Time base of bar time | Utc |
| General | Show dashboard / corner / font size | sí / TopRight / 8,5 |
| Sessions | Overnight start–end (NY) | 18:00 – 09:30 |
| Sessions | RTH start–end (NY) | 09:30 – 16:00 |
| Sessions | Opening range end / Initial balance end | 10:00 / 10:30 |
| Chart display | Show OVN / IB / ORB / previous levels | sí |
| Chart display | Show midpoints / labels | no / sí |
| Chart display | Level extension | SessionEnd |
| Chart display | Fill opacity / line width / label font size | 18 / 1 / 7,5 |
| Chart display | Colors OVN / IB / ORB / previous | gris azul / azul / morado / gris |
| Dashboard | Show status / ranges / context block | sí / sí / sí |
| Reference metrics | OVN normal 80–120, máximo citado 130 | configurable |
| Behavioral notes | Ruptura del OVN = cierre fuera de ONH/ONL; reingreso = cierre de vuelta dentro | fijo, ver AMB-11 |
| Reference metrics | IB normal 120–150, grande 180 | configurable |
| Profile | Value area % / balance VA-ratio % / POC band % | 70 / 50 / 35 |

## Cosas importantes

- **Hora:** la barra de ATAS viene en la hora del *market data* (UTC en futuros CME). Si
  el dashboard muestra una hora de Nueva York que no coincide con el reloj, cambia
  `Time base`.
- **RTH:** el cierre por defecto es 16:00 NY. Los apuntes también describen la
  liquidación 15:30–16:10; ver `docs/02-ambiguedades.md` (AMB-01).
- **Estadísticas del curso:** ninguna cifra de los apuntes está verificada con datos.
  Cuando se muestren (V3) llevarán la etiqueta `COURSE REFERENCE — NOT INDEPENDENTLY
  VERIFIED`.
- **No envía órdenes.** Es una herramienta de lectura de mercado.
- El indicador dibuja la sesión activa y los niveles del día anterior. No dibuja
  sesiones antiguas al navegar hacia atrás.
