# 01 — Auditoría del indicador original (Session Intelligence)

**Auditado:** rama `main`, commit `c25e063`, DLL 1.6.2.0 (131 584 bytes).
Actualizado el 2026-12-19 con las decisiones del responsable técnico: ver
[`05-material-pendiente.md`](05-material-pendiente.md). La tabla de estados de
`SessionIntelligence/docs/01-reglas-programables.md` se corrigió para mostrar solo lo
que existe en el código (Issue #2).
**Entorno de esta auditoría:** ATAS X instalado en `C:\Program Files\ATAS X`;
`ATAS.Indicators.dll` 8.0.15.656 (según `SessionIntelligence/docs/03-datos-atas.md`);
**en esta máquina no hay .NET SDK**, así que aquí no se pudo compilar ni ejecutar
la batería de 475 pruebas. Eso queda para una máquina con SDK.

No se modificó ningún archivo de `SessionIntelligence/`.

## 1. Qué es el indicador original

`SessionIntelligenceIndicator` es un indicador de gráfico de ATAS X (NQ / MNQ) que
dibuja las sesiones de la metodología (OVN, IB, ORB, PH/PL/PC, GAP, área de valor)
y muestra un panel de contexto. Está en la versión 1.6.2.0 y tiene V1, V2, V3 y V4
parcial implementadas.

### Estructura

| Carpeta | Contenido | Depende de ATAS |
|---|---|---|
| `src/Core/` | Toda la lógica: sesiones, rangos, perfiles, contexto, probabilidades, proyecciones, texto del panel | **No** |
| `src/Chart/` | Dibujo: rectángulos, niveles, etiquetas, panel | Sí |
| `src/SessionIntelligenceIndicator.cs` | Ajustes, `OnCalculate`, `OnRender`, pegamento con ATAS | Sí |
| `tests/` | 475 comprobaciones sobre `src/Core` con datos sintéticos | No |
| `dist/` | DLL compilado que se instala en ATAS | — |

### Flujo de datos real

```
ATAS IndicatorCandle (GetCandle(bar))
  → SessionCandle (Open, High, Low, Close, Volume; niveles de volumen en diferido)
  → SessionEngine.Apply(bar)
      SessionClock (UTC → Nueva York con DST, día RTH)
      DayState: OVN / ORB / IB / RTH / PREV, perfil OVN, gap, apertura
      velas de 30 min y de 5 min construidas dentro del motor
  → SessionSnapshot (inmutable)
      → TargetEngine.Build / BuildLevels / BuildExtensions
      → ProjectionEngine.Build
      → ProbabilityEngine.Build (solo para el panel)
  → ChartProjection.Render + DashboardBuilder.Build + DashboardRenderer.Render
```

## 2. Qué información SÍ existe ya en `SessionSnapshot`

Todo es `get`/`init` público. Un consumidor que construya el mismo motor lee esto
directamente:

| Grupo | Campos |
|---|---|
| Sesión | `RthDate`, `NewYorkTime`, `Phase`, `SessionsValid`, `BarMinutes` |
| Rangos | `Overnight`, `OpeningRange`, `InitialBalance`, `Rth`, `PreviousRth` (`High`, `Low`, `Midpoint`, `Size`, `StartBar`, `EndBar`, `IsFormed`, `IsComplete`) |
| Niveles previos | `PreviousClose`, `PreviousPoc`, `PreviousValueAreaHigh/Low` |
| Niveles RTH | `RthPoc`, `RthValueAreaHigh/Low`, `RthValueAreaAvailable` |
| Perfil OVN | `Poc`, `ValueAreaHigh/Low`, `OvernightShape` (D / P / b / Unknown) |
| Apertura | `OpeningLocation` (Inside / AboveRange / BelowRange), `RthOpen` |
| GAP | `Gap` (`Direction`, `PreviousClose`, `Open`, `High`, `Low`, `Size`, `HalfGap`, `FilledFraction`, `HalfGapReached`, `Filled`) |
| Ruptura OVN | `BrokeAboveOvernight`, `BrokeBelowOvernight`, `ReenteredOvernight` |
| Tamaños | `OvernightSizeClass`, `InitialBalanceSizeClass` |
| Estructura 30m | `OpeningType` (OpenDrive up/down, Orr up/down, OpenAuction), `OtfDirection`, `OtfCount`, `MarketPhase` (TrendUp/Down, Balance, Undetermined), `BalanceHigh/Low`, `OpeningContextReliable` |
| Tipo de día | `NormalDay`, `DayType` (Normal, NormalVariation, NormalDay, Unknown) |
| Movimiento 5m | `ImmediateDirection`, `ImmediateImpulse`, `ImmediateImpulseCount`, `ImmediateCandles`, `ImmediateReliable` |
| Eventos (barra) | `OvernightFirstTouchBar`, `OvernightHigh/LowTouchBar`, `PreviousFirstTouchBar`, `PreviousHigh/LowTouchBar`, `InitialBalanceBreakUp/DownBar`, `InitialBalanceHigh/LowTestBar` |
| Datos | `LastClose`, `HasData`, `LastBarIndex` |

Además, los otros motores puros devuelven:

- `TargetEngine`: objetivos manuales, por nivel (PH, PL, PC, POC/VAH/VAL previos, HG) y extensiones del IB (50/100/150/200 %), con estado `Pending`/`Reached` y marca de referencia.
- `ProjectionEngine`: proyecciones (P-14, P-15, P-16, P-17, P-18, P-19, P-20/21, P-22 y T-01) con `SourceId`, `Event`, `Scenario`, `Target`, `Price`, `Probability`, `HasProbability`, `State` (Active/Reached/Invalidated/Discarded/NotApplicable), `Tier`, `ActivationBar`, `Note`.
- `ProbabilityEngine`: filas de catálogo (P-01…P-09, P-14…P-22) con estado del día.
- `DashboardBuilder`: el mismo estado en forma de secciones de texto.

## 3. Qué NO se puede leer del indicador en ejecución

Comprobado en `SessionIntelligenceIndicator.cs`:

- El snapshot (`_snapshot`), los targets, las estadísticas y las proyecciones son
  **campos privados** de la instancia del indicador.
- La clase **no expone** propiedades, eventos, métodos estáticos ni un canal de
  salida. Su superficie pública son solo los ajustes `[Display]`.
- No hay archivo de exportación, ni pipe, ni servicio local.

**Conclusión:** otro indicador de ATAS no puede leer el estado del indicador
original sin modificarlo. Ver opciones y decisión en `03-integracion-atas.md`.

## 4. Datos que AI SCENARIOS necesita y que el original no calcula hoy

| Necesidad (metodología / prompt) | Estado en el original | Qué haría falta |
|---|---|---|
| Order Flow: bid/ask por nivel, delta, CVD, absorción, agotamiento, divergencias | `IndicatorCandle` trae `Bid`, `Ask`, `Delta`, y `GetAllPriceLevels()` trae `Ask`/`Bid` por precio, pero `ToSessionCandle`/`MapLevels` **solo pasan `Volume`** | Leer `Ask`/`Bid`/`Delta` en AI SCENARIOS con una capa de datos propia. El curso no da umbrales numéricos: se exponen métricas informativas o parámetros configurables, sin filtros duros (docs/05). Footprint 10m solo como apoyo visual |
| Footprint por barra de 10 min | No existe | Capa propia de datos |
| Exceso (mecha/brecha entre extremos de velas), Poor/Weak High/Low | Pendiente en el original (V5, R-12) | Detección propia en AI SCENARIOS con definiciones confirmadas: exceso con umbral configurable en ticks/puntos; Poor con tolerancia 0–2 ticks; Weak a 0–2 ticks o estancamiento 1–2 pts / 1–3 h / 2–4 intentos (docs/05) |
| Aceptación / rechazo de nivel (tiempo y volumen fuera del nivel) | No existe; solo ruptura por cierre y reingreso del OVN | El curso no fija umbrales numéricos: métricas informativas o parámetros configurables; no confirma escenarios hasta definir el umbral (docs/05) |
| Migración del área de valor (valor previo vs. valor actual) | No existe (solo POC/VAH/VAL de hoy y de ayer) | Comparación propia de áreas de valor entre sesiones |
| Neutral Day (C-10) | No existe | Mecánica definida (testea/expande un extremo del IB, falla y cruza todo el IB hasta el extremo opuesto); porcentajes oficiales pendientes de Sesión 4 Parte 2 (docs/05) |
| HVN / LVN | No existe | Capa propia sobre volumen por precio; el curso no da umbral, se expone como informativo/configurable (docs/05) |
| Lista de velas de 30 min y 5 min | Son privadas del `SessionEngine`; el snapshot solo guarda el resultado | Reconstruir desde la misma fuente o ampliar la capa de datos de AI SCENARIOS |
| Ruptura / test de ORB y de VAH/VAL | No hay evento ni estadística | Regla pendiente; no inventar |
| Invalidación estructural (M-02) | Solo existe el estado `Invalidated` sin regla | Definir reglas de invalidación en el motor de escenarios |
| Datos de calidad | `SessionsValid`, `*Reliable`, `HasData` | Reutilizarlos y añadir controles propios (datos viejos, sesión cerrada, cambio de instrumento) |
| Festivo / cierre temprano de la sesión en curso | `HolidayCalendar` existe pero solo se usa para omitir la sesión de referencia | Exponer el estado del día en la capa de datos |
| GEX u otros niveles externos | No existe | Fuente externa opcional; sin peso si la metodología no lo respalda |

## 5. Restricciones reales de la plataforma (de `docs/03-datos-atas.md`, verificado en esta máquina antes)

1. `IndicatorCandle.Time` viene en hora del *market data* (UTC en CME), `Unspecified`.
2. No hay API de sesiones por nombre; las ventanas se definen por horario propio.
3. El volumen por precio llega agregado por barra; no hay tape trade a trade.
4. En temporalidades ≥ 60 min no se puede construir la estructura de 30 min ni el
   movimiento de 5 min; el original los marca `INDETERMINADO`.
5. `OnCalculate` se repite para la barra en curso; el motor restaura el estado previo.
6. El dibujo es propio con `OnRender` (Skia/OFT); `ProcessMouseWheel` permite
   desplazar el panel.

## 6. Decisión de la auditoría

AI SCENARIOS será **un indicador independiente** que:

- enlaza los archivos de `SessionIntelligence/src/Core/` **tal cual, como código
  fuente de solo lectura** (mismo cálculo determinista, mismos valores que el original);
- añade su propia capa de datos para lo que falta (order flow, extremos, calidad);
- añade sus motores de contexto interpretado, escenarios, entradas y razón (IA);
- tiene su propio panel y sus propias capas de gráfico, ocultables.

Ver el detalle y las alternativas descartadas en `03-integracion-atas.md`.
