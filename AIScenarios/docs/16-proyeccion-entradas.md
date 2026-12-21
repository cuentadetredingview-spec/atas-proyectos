# 16 — Proyección de entradas: zona de entrada, objetivo y stop

**Fecha:** 2026-12-21
**Rama:** `feat/ai-scenarios-fase2`.
**Alcance:** corrige el enfoque de Fase 7 para que AI SCENARIOS sea un indicador
que analiza el dashboard original y proyecta en el gráfico una **zona de entrada**,
un **objetivo** y un **stop** de la hipótesis activa. El panel propio deja de ser
la vista principal: queda opcional y apagado por defecto. No se tocó
`SessionIntelligence/src`, `tests` ni `dist`.

## 1. Qué se corrige

El primer paso de Fase 7 había creado otro dashboard (`ShowDashboard = true`,
ocho bloques) y dibujaba flechas hacia todas las proyecciones activas del Core.
Eso repetía el panel de Session Intelligence. La vista principal pasa a ser el
gráfico:

- `ShowDashboard` queda **apagado por defecto** (`false`). El panel se conserva
  solo como opción para quien lo active.
- `ProjectionOverlay` (flechas a cada proyección) se sustituye por `SetupOverlay`,
  que dibuja la zona de entrada, la línea de objetivo y la línea de stop del
  setup principal.
- `EntryProjector` (Fase 5, nivel A) calcula la proyección a partir de lo que ya
  decidió el motor de reglas: `SessionSnapshot`, proyecciones del Core,
  `ScenarioEngine` y `MarketReading` (niveles observados con su regla).

## 2. Cálculo de la proyección (`src/Entries/EntryProjector.cs`)

Solo se proyectan escenarios en estado activo (`WAITING CONFIRMATION`,
`CONFIRMED` o `ENTRY ACTIVE`) y con dirección `LONG` o `SHORT`. Las vistas
previas antes de RTH (`DETECTED`) y los escenarios terminales (`COMPLETED`,
`DISCARDED`, `UNDETERMINED`, `INVALIDATED`) no reciben entrada, objetivo ni stop.

| Campo | Cálculo | Fuente |
|---|---|---|
| **Zona de entrada** | Nivel que originó la proyección (ONH/ONL, PH/PL, IBH/IBL, etc.) ± `EntryZoneTicks` ticks (por defecto 4 ticks = 1 punto en NQ/MNQ). `EntryZoneLow = nivel − ancho`, `EntryZoneHigh = nivel + ancho`. No se mueve con cada barra. | `Scenario.LevelPrice` (nivel del Core) + `EntryZoneTicks` (PROVISIONAL, configurable 0–20) |
| **Entrada** | Punto medio de la zona: el nivel de origen. | `Scenario.LevelPrice` |
| **Objetivo** | Siguiente objetivo no alcanzado del Core más allá de la zona en la dirección del escenario. El nivel de origen nunca se usa como objetivo. Si no hay objetivo del Core más allá (p. ej. P-18 PH/PL), se usa la extensión simétrica del rango definido por el nivel del Core más cercano al otro lado: `nivel + ancho` en LONG o `nivel − ancho` en SHORT, con nombre `<nivel> + RANGO` / `<nivel> - RANGO`. Se marca como objetivo derivado PROVISIONAL; no es un nivel del Core. | `TargetEngine` del Core (`ScenarioEngine.BuildTargets`); si no se pasa lista, `ScenarioTarget` del escenario; extensión derivada con precios del Core |
| **Stop** | Nivel observado más cercano de `MarketReading.Levels` al otro lado de la zona: en LONG el nivel más alto por debajo de `EntryZoneLow`; en SHORT el más bajo por encima de `EntryZoneHigh`. | `ContextInterpreter` (ONH/ONL, PH/PL, PC, OVN/VAH/VAL/POC, RTH-VAH/VAL/POC, IB/ORB, HG, P-*) |
| **Riesgo / objetivo / R:R** | Distancias absolutas entrada↔stop y entrada↔objetivo; cociente calculado. No se modifica ningún precio para forzar un R:R. | Cálculo determinista |

Si no hay ningún nivel observado en el lado del stop, no se proyecta nada
(`SIN NIVEL ESTRUCTURAL PARA EL STOP`); no se inventa una distancia fija.

**Setup principal para el gráfico:** se elige de forma determinista por estado
(activo primero), alineación con el régimen de 30 minutos (`MarketRegime`),
mayor R:R calculado, objetivo más cercano e id del escenario. Es una prioridad
de presentación, no una recomendación de operar.

**Nota obligatoria:** cada setup lleva `PROVISIONAL` y «No es una entrada
confirmada». La confirmación de entrada (R-10) y la invalidación estructural
(M-02) siguen `SIN REGLA`; el stop proyectado es un nivel observado de apoyo o
resistencia, no una regla M-02 inventada.

## 3. Dibujo en el gráfico (`src/Presentation/SetupOverlay.cs`)

Dibuja el setup principal desde la última barra hacia la derecha, sin tapar el
panel opcional si está visible:

- **Zona de entrada:** banda rellena con borde sólido, verde en LONG y roja en
  SHORT; etiqueta `ENTRADA PROYECTADA LONG/SHORT <nivel> <low>–<high>`.
- **Objetivo:** línea discontinua verde con etiqueta
  `OBJETIVO <nivel> <precio> (<distancia>)`.
- **Stop:** línea discontinua roja con etiqueta
  `STOP <nivel> <precio> (<distancia>)`.
- Áreas suaves de beneficio (entrada→objetivo) y riesgo (entrada→stop).
- Las etiquetas se anclan al inicio de la proyección, junto a la última barra,
  para quedar dentro del área del gráfico y no bajo la escala de precios ni bajo
  el panel opcional; si no caben, se alinean a la derecha del hueco disponible.
  Se separan si coinciden en altura; las líneas no se mueven.

Ajustes nuevos del grupo `Entradas`:

| Ajuste | Por defecto | Nota |
|---|---|---|
| `Dibujar entrada, objetivo y stop en el gráfico` (`ShowSetupLayer`) | `true` | Capa principal |
| `Media anchura de la zona de entrada (ticks, provisional)` (`EntryZoneTicks`) | `4` | 1 punto en NQ/MNQ; rango 0–20; PROVISIONAL |

`ShowProjectionLayer` (flechas) desaparece. `ShowDashboard` pasa a `false` por
defecto; si se activa, el bloque `ENTRADAS` muestra el setup principal o
`WAIT / NO TRADE` cuando no hay ninguno.

## 4. Contrato de eventos

- `scenarios[]`: `entryZone` pasa de `null` a `{ "low": "...", "high": "..." }`,
  `entry` y `stop` pasan a texto decimal invariante en escenarios activos con
  proyección completa. En el resto siguen `null`. `invalidation` sigue `SIN REGLA`
  con `level: null`. En todos los escenarios activos, `targets` se alinea con el
  objetivo proyectado del setup cuando existe proyección completa (mismo nombre,
  precio y `ruleId` del escenario, `reached: false`). Si un escenario activo no
  tiene proyección completa (por ejemplo, sin objetivo válido en la dirección en
  los fixtures `Opening-Closed` y `Holiday`), `targets` queda vacío en lugar de
  mostrar el nivel de origen como si fuera un objetivo proyectado. Las vistas
  previas (`DETECTED`) y los escenarios terminales conservan sus `targets` del
  Core. `EntryProjector` limpia los campos proyectados antes de recalcular para
  que una lista reutilizada no arrastre un objetivo antiguo al contrato.
- `entries.levelA`: lista de zonas proyectadas (`PROJECTED`, `confirmed: false`)
  con `scenarioId`, `direction`, `sourceRuleId`, `level` (nivel de origen),
  `entryZone`, `entry`,
  `target`, `stop`, `stopLevel`, `stopRuleId`, `riskPoints`, `rewardPoints`,
  `rewardRisk`, `status`, `confirmed`, `source` y `note`.
- `entries.levelB`: sigue `null` porque no hay setup confirmado.
- `entries.noTradeReason`: se mantiene `WAIT / NO TRADE: sin setup confirmado`.
- `traceability.fieldSources`: añade `entries.levelA`, `scenarios.entryZone`,
  `scenarios.entry`, `scenarios.stop` y `scenarios.projectedTarget` con fuente
  `AIScenarios.Entries.EntryProjector`.

## 5. Comprobaciones

`EntryChecks.cs` añade 28 comprobaciones: zona de entrada anclada al nivel de
origen por ticks, zona que no cambia al mover el último cierre, objetivo del
Core más allá de la zona, extensión simétrica derivada para P-18 PH/PL,
objetivo derivado marcado como tal, stop estructural más cercano con su nivel y
regla, R:R calculado, alineación con el régimen, espejo SHORT, exclusión de
escenarios terminales y vistas previas, opción `EntryZoneTicks` y su límite,
ausencia de nivel de stop, contrato `entries.levelA`, campos de escenario,
`targets` alineados con el objetivo proyectado, comprobación exhaustiva de todos
los escenarios activos en los contratos alcista, bajista y con toques,
trazabilidad y determinismo. `EventContractChecks.cs` añade una comprobación
exhaustiva equivalente sobre todos los fixtures expandidos: cada escenario
activo con setup tiene `targets[0]` igual al objetivo proyectado y a
`entries.levelA[].target`; cada escenario activo sin setup tiene `targets` vacío
y no aparece en `levelA`.

| Comprobación | Resultado |
|---|---|
| `dotnet build AIScenarios/AIScenarios.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet build AIScenarios/tests/AIScenarios.Tests/AIScenarios.Tests.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| Arnés `AIScenarios.Tests` | `passed: 418, failed: 0` (389 anteriores + 29 nuevos) |
| `git diff -- SessionIntelligence/src SessionIntelligence/tests SessionIntelligence/dist` | vacío |

## 6. Límites

- Comprobado en ATAS X con el gráfico real `ecenariosmnq` (MNQ 1m) en replay
  (2026-12-18, 10:30 NY): el setup LONG IBH dibuja la zona 27797.5–27799.5,
  el objetivo derivado `IBH + RANGO 28242.5 (+444)` y el stop `ORBH 27760.25
  (-38.25)`. Las etiquetas se movieron al inicio de la proyección porque en la
  primera captura quedaban cortadas por la escala de precios.
- El objetivo 28242.5 queda fuera del rango visible de esa captura: la línea se
  dibuja en el borde superior y la etiqueta lleva el precio exacto.
- R-10 (confirmación de entrada) y M-02 (invalidación estructural) siguen sin
  regla; por eso no hay setups confirmados (`levelB` nulo) ni estados `CONFIRMED`
  o `ENTRY ACTIVE`.
- El stop proyectado es un nivel observado, no una regla de invalidación del
  curso. Si el material define M-02, se sustituirá por esa regla.
- La zona de entrada y los ticks son un parámetro PROVISIONAL de AI SCENARIOS
  pendiente de calibrar con datos reales (Issue #1).
- El escenario P-18 PH/PL no tiene otro objetivo del Core más allá de PH/PL.
  Para que no desaparezca, su objetivo es la extensión simétrica del rango PH/PL
  (precios del Core) marcada como derivada PROVISIONAL. No es un nivel del Core
  ni una regla del curso; si el Core proyecta un objetivo posterior en esa
  dirección, se usa ese objetivo.
