# 15 — Fase 3: reglas informativas de docs/05 (exceso, Poor/Weak High/Low y regla del 50 %)

**Fecha:** 2026-12-21
**Rama:** `feat/ai-scenarios-fase2`.
**Alcance:** implementa como **condiciones informativas** del motor de escenarios las
reglas de `docs/05 §2.3` y `§2.5` que aún no tenían código: exceso de apertura,
Poor High/Low, Weak High/Low y regla del 50 % intravela. No se tocó
`SessionIntelligence/src`, `tests` ni `dist`. Sin llamadas a IA y sin envío de
órdenes. Ninguna de estas reglas confirma, invalida ni cambia el estado de un
escenario.

## 1. Archivos añadidos o cambiados

| Archivo | Responsabilidad |
|---|---|
| `src/Method/MethodOptions.cs` | Parámetros configurables con los rangos de docs/05 y valores iniciales marcados PROVISIONAL; `Normalized()` limita al rango documentado. |
| `src/Method/MethodReadings.cs` | Modelos de lectura: `ExcessReading`, `PoorHighLowReading`, `WeakHighLowReading`, `ReturnsHalfReading` y `MethodReading`. Todos con `IsInformative = true`. |
| `src/Method/RthCandleTracker.cs` | Construye velas RTH de 30 min propias desde `RawBar`, sin tocar el Core; soporta reticks, ignora OVN, reinicia por día RTH, marca si hay datos intravela (`< 30 min`), completa la última vela al cerrar RTH y devuelve motivo fuera de RTH. `Apply`/`Snapshot`/`Reset` usan un lock para convivir con el render. |
| `src/Method/MethodAnalyzers.cs` | Analizadores `ExcessAnalyzer`, `PoorHighLowAnalyzer`, `WeakHighLowAnalyzer`, `ReturnsHalfAnalyzer` y `MethodEngine` (referencias del snapshot). |
| `src/Scenarios/Scenario.cs` | `ScenarioConditionKind.Informative`, `IsInformative`, `AffectsState`; `Scenario.InformativeConditions`; `ScenarioReport.Method`. |
| `src/Scenarios/ScenarioEngine.cs` | Añade 4 condiciones informativas por escenario; los ids y estados no dependen de ellas; `RuleIds` incluye `R-12` y `C-06`. |
| `src/Presentation/PanelModel.cs` | Filas `EXCESO`, `POOR HIGH/LOW`, `WEAK HIGH/LOW` y `REGLA 50 %` en el bloque `ESCENARIOS`, con insignia `INFO`. |
| `src/Events/ScenarioContractJson.cs` | Serializa `informativeConditions` con `kind = "INFORMATIVE"`. |
| `src/Events/EventContractBuilder.cs` | Acepta `MethodReading? method` y añade la fuente de trazabilidad `scenarios.informativeConditions`. |
| `src/AIScenariosIndicator.cs` | Alimenta `RthCandleTracker` en `Rebuild` y en `OnCalculate`; ajustes del grupo `Método (informativo)`; pasa la lectura al panel. |
| `tests/AIScenarios.Tests/MethodChecks.cs` | 55 comprobaciones nuevas de reglas, tracker, integración, panel, contrato y determinismo. |
| `tests/AIScenarios.Tests/Program.cs` | Ejecuta `MethodChecks.Run()`. |
| `AIScenarios.Tests.csproj` | Enlaza `src/Method/*.cs`. |

## 2. Flujo

```text
Barras ATAS → AtasCandleReader → RawBar ────────────────→ RthCandleTracker
                                      │                         ↓
                                      └→ SessionEngine → SessionSnapshot
                                                                 ↓
                                      MethodEngine ← SessionSnapshot + MethodCandleSet
                                           ↓
                              MethodReading (informativa, nunca cambia estados)
                                           ↓
                 ScenarioEngine (InformativeConditions) / PanelModel / EventContractBuilder
```

`RthCandleTracker` usa `SessionClock` y el mismo índice de 30 min que
`SessionEngine.TrackRthCandles`: `floor((horaNY − RthStart) / 30)`. Guarda las
barras RTH del día en curso, recalcula la vela del cubo al recibir un retick y
descarta las barras OVN. `Completed` son los cubos anteriores al cubo de la última
barra; `Forming` es el cubo en curso. `HasIntradayBars` es verdadero cuando el
intervalo de barra es menor de 30 min (gráficos 1m, 5m, etc.); en 30m o 60m queda
falso y la regla del 50 % usa el fallback de velas cerradas.

Al cerrar RTH (16:00 NY) la última vela de 30 min se marca completa
(`Complete = true`, `Forming = null`), `IsInRth = false` y `HasRthData = false`.
Antes de la siguiente apertura `MethodEngine.Build` devuelve las cuatro lecturas
`INDETERMINADO` con el motivo de sesión (`RTH CERRADA: ESPERANDO APERTURA` de
16:00 a 18:00 NY; `OVN EN CURSO: ESPERANDO APERTURA RTH` en OVN o antes de
09:30 NY), sin evaluar reglas con velas de una RTH anterior. `Apply`, `Snapshot`
y `Reset` están protegidos por un lock porque `OnRender` puede pedir el snapshot
mientras `OnCalculate` aplica barras.

## 3. Reglas y parámetros

Rangos y valores iniciales salen de `docs/05 §2.3` y `§2.5`. Los valores iniciales
son **PROVISIONAL** (configuración de AI SCENARIOS dentro del rango documentado,
no cifras oficiales del curso) y se pueden cambiar en el grupo
`Método (informativo)` del indicador. `MethodOptions.Normalized()` limita cualquier
valor fuera de rango.

| Regla | Cálculo | Parámetro | Inicial | Rango docs/05 |
|---|---|---|---|---|
| **Exceso** (R-12 / C-08) | Alcista: `max(0, segunda.Low − primera.High)`. Bajista: `max(0, primera.Low − segunda.High)`. Solo con `OpeningType` Open Drive u ORR; primeras dos velas de 30m cerradas | `ExcessMinTicks` | `0` (existe espacio real) | sin mínimo del curso; configurable |
| **Poor High / Poor Low** (R-12) | Dos o más velas de 30m **consecutivas** con máximos o mínimos iguales dentro de la tolerancia | `PoorToleranceTicks` | `0` ticks | 0–2 ticks |
| **Weak High / Weak Low** (R-12) | (a) Reacción mecánica: mecha a la referencia dentro de tolerancia y cierre en el lado opuesto. Referencias: POC, ONH/ONL, PH/PL, VAH/VAL (OVN, RTH y previa), HALF-GAP. (b) Estancamiento: velas consecutivas dentro de la banda de distancia alrededor de una referencia, con duración o intentos suficientes | `WeakTouchToleranceTicks`, `WeakStagnationDistancePoints`, `WeakStagnationMinHours`, `WeakStagnationAttempts` | `0` ticks, `2` pts, `1` h, `2` intentos | 0–2 ticks, 1–2 pts, 1–3 h, 2–4 intentos |
| **Regla del 50 %** (C-06) | Vela de 30m que devuelve ≥ 50 % de su recorrido: alcista `(High − Close) × 2 ≥ Range`; bajista `(Close − Low) × 2 ≥ Range` (misma fórmula que `MarketContextEngine.ReturnsHalf`). Racha de 2–3 velas seguidas | `ReturnsHalfRun` | `3` | 2–3 |

### 3.1 Exclusión mutua exceso / Poor

- Diferencia de **0 ticks** entre los extremos: `SIN EXCESO: EXTREMOS IGUALES
  (POOR HIGH/LOW)`; Poor High/Low puede detectarse y el exceso nunca aplica.
- El exceso debe **superar** la tolerancia vigente de Poor: con `PoorToleranceTicks = 2`,
  un espacio de 1–2 ticks no es exceso; con tolerancia 0 basta un espacio real de
  ≥ 1 tick. Además debe cumplir `ExcessMinTicks`.
- Si falta dirección de apertura (Open Auction o desconocida), velas de apertura o
  tick size, el exceso queda `INDETERMINADO`.

### 3.2 Poor High/Low

- Se evalúan las velas de 30m RTH **cerradas**. Un máximo/mínimo plano de una sola
  vela no basta; la racha se corta si las velas no son consecutivas o si el extremo
  se separa más que la tolerancia.
- El precio informado es el último extremo de la racha; la nota indica número de
  velas, índices y tolerancia.

### 3.3 Weak High/Low

- **Reacción en referencia:** Weak High si `|High − nivel| ≤ tolerancia` y
  `Close < nivel`; Weak Low si `|Low − nivel| ≤ tolerancia` y `Close > nivel`. Se
  informa la referencia, su precio, el índice de vela y la distancia en ticks. Si
  hay varias, se elige la vela más reciente; en empate, la reacción sobre la
  estancamiento y luego la menor distancia.
- **Estancamiento:** racha de velas consecutivas cuya vela completa cabe en
  `[nivel − distancia, nivel + distancia]`. Cuenta intentos como velas que tocan el
  nivel dentro de la tolerancia de toque. Se detecta si `duración ≥ horas mínimas`
  **o** `intentos ≥ intentos mínimos`. Se etiqueta Weak High si el nivel está en o
  por encima del punto medio de la racha; si no, Weak Low.
- Las referencias salen de `SessionSnapshot`: ONH/ONL, PH/PL, POC/VAH/VAL del OVN,
  POC/VAH/VAL RTH, POC/VAH/VAL de la RTH previa y Half GAP. Solo niveles formados con
  precio > 0. Las velas 4H del manual no forman parte de la base de 30 min de
  AI SCENARIOS. Sin referencias o sin velas cerradas: `INDETERMINADO`.

### 3.4 Regla del 50 % intravela y fallback

- **Intravela:** con datos intravela (`HasIntradayBars`), la vela en curso
  (`Forming`) entra en la racha sin esperar su cierre. Así se evalúa durante la
  primera vela de 30 min (racha 1 de 3, `INDETERMINADO`/no detectada) y en la
  validación de liquidaciones de cierre (última vela en curso).
- **Fallback degradado:** sin datos intravela (gráfico de 30m o 60m, o sin vela en
  curso) solo se usan velas cerradas. La lectura y la nota lo indican con
  `Criterion = VELAS_CERRADAS_FALLBACK` (`FALLBACK` en el panel).
- Si la racha se rompe por una vela que no devuelve el 50 %, se reinicia. Sin velas:
  `INDETERMINADO` (`SIN VELAS 30M RTH`).
- **Fuera de RTH:** `HasRthData` es falso y las cuatro lecturas quedan
  `INDETERMINADO` con el motivo de cierre u OVN; nunca se reutiliza la última vela
  de una RTH anterior. El snapshot vacío sin sesión conserva `SIN VELAS 30M RTH`.

## 4. Integración como condición informativa

### 4.1 Motor de escenarios

Cada escenario recibe `InformativeConditions` (4 entradas, `Kind = Informative`,
`AffectsState = false`):

| Code | RuleId | Status | Observado |
|---|---|---|---|
| `EXCESO_APERTURA` | `R-12` | MET / NOT_MET / UNKNOWN | `ALCISTA`/`BAJISTA` + puntos y ticks, o `NO`/`INDETERMINADO` |
| `POOR_HIGH_LOW` | `R-12` | MET / NOT_MET / UNKNOWN | `POOR HIGH`, `POOR LOW`, `POOR HIGH + LOW`, `NO` o `INDETERMINADO` |
| `WEAK_HIGH_LOW` | `R-12` | MET / NOT_MET / UNKNOWN | `WEAK HIGH`, `WEAK LOW`, `WEAK HIGH + LOW`, `NO` o `INDETERMINADO` |
| `REGLA_50` | `C-06` | MET / NOT_MET / UNKNOWN | `SÍ N VELAS (INTRAVELA/FALLBACK)` o `NO`/`INDETERMINADO` |

`ScenarioEngine` calcula los estados exactamente igual que antes de estas reglas:
`NeededConditions` y `Confirmations` no cambian, y ningún escenario llega a
`CONFIRMED` ni `ENTRY ACTIVE`. `RuleIds` del escenario y del informe incluyen `R-12`
y `C-06` para trazabilidad.

### 4.2 Panel

El bloque `ESCENARIOS` muestra, después de `OVN`, cuatro filas con insignia `INFO`:
`EXCESO`, `POOR HIGH/LOW`, `WEAK HIGH/LOW` y `REGLA 50 %`. La nota de cada fila es
la del analizador (fórmula, referencia, tolerancia, criterio intravela/fallback o
motivo de `INDETERMINADO`). No se añade lenguaje de probabilidad de ganar.

### 4.3 Contrato de eventos

- Cada escenario en `scenarios[]` incluye `informativeConditions[]` con `ruleId`,
  `code`, `kind = "INFORMATIVE"`, `status`, `observed` y `note`.
- `traceability.fieldSources["scenarios.informativeConditions"]` =
  `AIScenarios.Method.MethodEngine`.
- `EventContractBuilder.Build` acepta `method` opcional; sin él, el motor recibe
  `MethodReading.Empty` y las cuatro condiciones quedan `UNKNOWN` con
  `SIN VELAS 30M RTH`, sin inventar valores.

## 5. Comprobaciones

| Comprobación | Resultado |
|---|---|
| `dotnet build AIScenarios/AIScenarios.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet build AIScenarios/tests/AIScenarios.Tests/AIScenarios.Tests.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet AIScenarios/tests/AIScenarios.Tests/bin/Release/net10.0/AIScenarios.Tests.dll` | `passed: 386, failed: 0` |
| `git diff -- SessionIntelligence/src SessionIntelligence/tests SessionIntelligence/dist` | vacío |

Comprobaciones nuevas de `MethodChecks` (55):

- **Opciones (2):** valores iniciales dentro de rango y límite de valores fuera de
  rango.
- **Exceso (6):** alcista, bajista, 0 ticks = Poor nunca exceso, espacio dentro de
  tolerancia Poor, mínimo configurable, apertura sin dirección / sin velas / sin
  tick.
- **Poor (5):** máximos iguales, tolerancia 0 vs 1 tick, tres mínimos planos,
  extremos no consecutivos, sin velas.
- **Weak (7):** reacción exacta en ONH y ONL, tolerancia 0 vs 1 tick, cierre al otro
  lado, estancamiento 1 h / 2 intentos, parámetros configurables (2 velas
  rechazadas, 4 intentos aceptados), sin referencias / sin velas.
- **Regla del 50 % (8):** fórmula, primera vela de 30 min evaluada intravela,
  intravela con vela en curso, fallback con 2 velas, fallback con 3 velas, racha
  rota, racha configurable de 2, sin velas.
- **Tracker (10):** agregación OHLC 1m→30m, cierre al cambiar de cubo, retick sin
  duplicar, reinicio de día RTH, OVN ignorado, gráfico de 30m sin intravela, última
  vela en formación antes de las 16:00, cierre a las 16:00 con última vela completa,
  motivo OVN antes de la siguiente apertura y `Snapshot` seguro mientras `Apply`
  corre en otro hilo.
- **MethodEngine (8):** exceso, Poor no detectado, Weak High en PH, regla 50 %
  intravela, lectura informativa con `R-12`/`C-06`, sin velas → todo
  `INDETERMINADO` (`SIN VELAS 30M RTH`), fuera de RTH → todo `INDETERMINADO` con
  motivo de sesión, referencias del snapshot.
- **Integración (8):** escenarios presentes, estados e ids idénticos con y sin
  lectura, 4 condiciones `Informative`, lecturas reales sin confirmar, filas `INFO`
  en el panel, condiciones `UNKNOWN` y panel `INDETERMINADO` fuera de RTH con motivo,
  `informativeConditions` en el contrato, fuente de trazabilidad y ausencia de
  lenguaje de probabilidad de ganar.
- **Determinismo (1):** mismos datos → mismas lecturas y notas.

## 6. Verificación en ATAS

### 6.1 Prueba inicial de reglas informativas (2026-12-20, 19:46–19:49 NY)

- `AIScenarios.dll` (Release, sha256
  `0d10481b4dd58b7529090bac5af62d052c54b7080407b6662b15927350da872c`) copiada a
  `C:\Users\isaia\AppData\Roaming\ATAS X\Indicators\`.
- `extensions_reload` (`indicators`): 8 cargados, 0 omitidos, 0 bloqueados,
  0 fallidos. `AIScenarios` cargado como versión `0.1.0.0`.
- Gráfico `ecenariosmnq` (pestaña `tab-6`, MNQ demo, 5 días cargados), domingo
  19:46–19:49 NY, OVN en curso y RTH cerrada.
- **MNQ 1m:** bloque `ESCENARIOS` con las cuatro filas `INFO`: `EXCESO`
  `INDETERMINADO` (`APERTURA SIN DIRECCIÓN (C-03)`), `POOR HIGH/LOW` `NO`,
  `WEAK HIGH/LOW` `WEAK LOW` (reacción en `PL 27518.75`, `C= 0`) y `REGLA 50 %`
  `NO` con extra `INTRAVELA` y nota `SIN REGLA 50 %: 0 DE 3 VELAS (INTRAVELA)`.
- **MNQ 30m:** mismas cuatro filas `INFO`; `REGLA 50 %` `NO` con extra `FALLBACK`
  y nota `SIN REGLA 50 %: 0 DE 3 VELAS (VELAS_CERRADAS_FALLBACK)`.
- **Ajustes:** `settings_get` del indicador devuelve las 7 propiedades del grupo
  (`ExcessMinTicks = 0`, `PoorToleranceTicks = 0`, `WeakTouchToleranceTicks = 0`,
  `WeakStagnationDistancePoints = 2.0`, `WeakStagnationMinHours = 1`,
  `WeakStagnationAttempts = 2`, `ReturnsHalfRun = 3`). El texto del grupo
  `Método (informativo)` está presente en la DLL. Probar `ReturnsHalfRun` 3→2→3
  con `settings_patch` devuelve 2 y luego 3 al leerlo: el ajuste se aplica y se
  restaura.
- **Logs:** sin avisos ni errores recientes de `AIScenarios`.
- **Límite de la prueba inicial:** al estar la RTH cerrada no se vio una vela RTH
  en formación durante la sesión; se confirmó el criterio `INTRAVELA` en 1m y el
  fallback `VELAS_CERRADAS_FALLBACK` en 30m. Quedó cubierto con la corrección y el
  replay de §6.2.

### 6.2 Cierre/OVN y replay RTH (2026-12-21, 19:58–20:15 NY)

- **Build final:** `AIScenarios.dll` Release (sha256
  `2068a7b7e9ec3600f6b1d27cc96640b2e3106422aa1ceac1885e3c3277cc665a`) copiada a
  `C:\Users\isaia\AppData\Roaming\ATAS X\Indicators\`; `extensions_reload`
  (`indicators`): 8 cargados, 0 fallidos. Incluye la corrección de cierre/OVN y el
  lock de `RthCandleTracker` (commit `6bcd1cf`).
- **OVN en vivo (`ecenariosmnq`, MNQ 1m demo, 5 días, 19:58 NY):** las cuatro filas
  `INFO` (`EXCESO`, `POOR HIGH/LOW`, `WEAK HIGH/LOW`, `REGLA 50 %`) muestran
  `INDETERMINADO` con nota `OVN EN CURSO: ESPERANDO APERTURA RTH`; no se evalúan
  velas de la RTH anterior. Escenarios e ids no cambian.
- **Replay MNQ 1m (RTH histórica del miércoles 2026-12-16, 14:00–21:15 UTC,
  `dataType = candles`):** con RTH abierta a las 14:15 NY (19:15:54 UTC), vela de
  30m 14:00–14:30 en formación que devuelve ≥ 50 % en ese momento, el panel muestra
  `REGLA 50 %` `NO` con extra `INTRAVELA` y nota
  `SIN REGLA 50 %: 1 DE 3 VELAS (INTRAVELA)`; las otras tres filas `INFO` siguen
  en `NO` con sus notas. Confirma que la vela en curso entra en la racha sin esperar
  su cierre.
- **Cierre de RTH en replay:** a las 16:00 NY (21:00:30 UTC) el panel muestra
  `SESIÓN` `CERRADA` y las cuatro filas `INFO` en `INDETERMINADO` con motivo
  `RTH CERRADA: ESPERANDO APERTURA`; la última vela de 30m queda completa.
- **Carrera corregida:** la primera pasada de replay registró errores
  `AIScenariosIndicator render error. Collection was modified after the enumerator
  was instantiated.` porque `OnRender` leía el tracker mientras `OnCalculate`
  aplicaba barras. Con el lock y la prueba de concurrencia, las pasadas finales de
  replay (play, seek, cierre y salida) dejan 0 errores y 0 avisos de `AIScenarios`
  en logs.
- **Salida de replay:** `replay_exit` restaura los datos live; el gráfico conserva
  `Session Intelligence` y `AI SCENARIOS` y vuelve a MNQ 1m demo.

## 7. Límites y pendiente

- Los valores iniciales de tolerancias y umbrales son PROVISIONAL y están pendientes
  de calibrar con datos reales (Issue #1).
- Las reglas son solo informativas: la confirmación de entrada (R-10), la
  invalidación estructural (M-02) y el resto de familias siguen `SIN REGLA` o
  pendientes.
- Las velas de 4H citadas por el manual para Weak High/Low no se construyen en esta
  fase; solo se usan las referencias disponibles en el snapshot.
- El tracker reinicia por día RTH y no conserva velas de sesiones anteriores; fuera
  de RTH marca completa la última vela, `HasRthData = false` y las reglas quedan
  `INDETERMINADO` con el motivo de cierre u OVN.
- Fases 5 (entradas), 6 (IA) y el resto de la Fase 7 siguen pendientes.

## 8. Comandos para validar en local

```bash
dotnet build AIScenarios/AIScenarios.csproj -c Release
dotnet build AIScenarios/tests/AIScenarios.Tests/AIScenarios.Tests.csproj -c Release
dotnet AIScenarios/tests/AIScenarios.Tests/bin/Release/net10.0/AIScenarios.Tests.dll
git diff -- SessionIntelligence/src SessionIntelligence/tests SessionIntelligence/dist
```

Los proyectos de prueba son ejecutables de consola: se ejecutan con `dotnet run` o
con el DLL, no con `dotnet test`.
