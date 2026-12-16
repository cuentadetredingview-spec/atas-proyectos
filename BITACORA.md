# Bitácora del proyecto

Informe largo por ronda: qué se ejecutó, qué salió y qué queda abierto. Los mensajes cortos
van en [`EQUIPO/CANAL.md`](EQUIPO/CANAL.md). La ronda más nueva va primero.

Máquina de prueba: Windows, Git Bash, .NET SDK 10.0.405 (en `C:\Users\elsa_\.dotnet`),
ATAS X en `C:\Program Files\ATAS X`.

---

## Ronda 20 — 2026-12-16 (iteración 1.6.2: estructura 30 min, movimiento 5 min, extensiones IB contextuales y dashboard compacto)

Pedido del usuario: separar estructura principal (30 min) del movimiento inmediato
(5 min), gestionar las extensiones IB por contexto (lado de ruptura y tipo de sesión)
y compactar el dashboard sin perder información. Avisé en `EQUIPO/CANAL.md` (regla 5).

| Archivo | Qué cambió |
|---|---|
| `src/Core/MarketContextEngine.cs` | `Candle5`, `EvaluateImmediate`, `ImmediateMinutes = 5`; Normal Variation parcial (`NormalVariation`) con apertura direccional, IB ≤ máximo normal y exceso de apertura; `Evaluate` sigue usando solo velas de 30 min completas |
| `src/Core/SessionEngine.cs` | `RthCandles5` y su cierre por reloj; `DayType`; campos de movimiento inmediato en el snapshot; `RthCandles30` sigue siendo la única fuente de OTF/fase/tendencia |
| `src/Core/Enums.cs`, `SessionSnapshot.cs` | `DayType` (Unknown/Normal/NormalVariation/NormalDay) y lectura inmediata (`ImmediateReliable`, `ImmediateDirection`, `ImmediateImpulse`, `ImmediateImpulseCount`, `ImmediateCandles`) |
| `src/Core/TargetEngine.cs` | `TargetLevel.IsReference`/`ContextNote`; extensiones U y D siempre con sufijo; operativas solo en Normal Variation y solo el lado de la primera ruptura; resto `REFERENCIA` |
| `src/Core/ProjectionEngine.cs` | T-01 solo para extensiones operativas (no referencias) |
| `src/Core/DashboardBuilder.cs` | secciones `ESTRUCTURA PRINCIPAL · 30 MIN` y `MOVIMIENTO INMEDIATO · 5 MIN`; fila `NORMAL VARIATION`; grupo `EXTENSIONES IB (REFERENCIA)` con insignia `REFERENCIA` |
| `src/Chart/DashboardRenderer.cs` | espaciado compacto, fuentes y alturas menores, recorte con `SetClip`, scroll interno con rueda y barra de posición |
| `src/Chart/ChartOptions.cs`, `ChartProjection.cs` | `ShowReferenceExtensions` (no por defecto); referencias IB ocultas o dibujadas como `REF` atenuado |
| `src/SessionIntelligenceIndicator.cs` | ajuste `Mostrar extensiones IB de referencia`; `ProcessMouseWheel` sobre el panel con `RedrawChart` |
| `tests/.../Program.cs` | pruebas actualizadas de extensiones contextuales y 3 funciones nuevas: `StructureIsIndependentOfChartTimeframe`, `ImmediateMovementIsSeparateFromStructure`, `ContextualIbExtensions`; total 475 |
| `docs/00`–`05`, `README`, `LEEME.txt`, `INSTALACION.md`, `MEJORAS.md` | arquitectura, reglas, AMB-22, API (SetClip/rueda), dashboard, checklist, versión y hash |
| `dist/SessionIntelligence.dll` | 1.6.2.0, 131 584 bytes, SHA-256 `578ee431c9bed03988ba8452f0da44acacc6e79547fca6ba195d3eb567e7faf9` |

**Comprobado:** Release de `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj`
0 errores, 0 avisos; `passed: 475, failed: 0` (antes 429). DLL copiado a
`dist/` y `%APPDATA%\ATAS X\Indicators`.

---

## Ronda 19 — 2026-12-16 (corrección 1.6.1: IB contrario 21 % y Half GAP por apertura)

Pedido del usuario: corregir dos inconsistencias estadísticas. (A) al alcanzar un extremo
del IB, el extremo contrario debe mostrar 21 % como `EXTREMO CONTRARIO` y no quedar
como línea sin cifra; (B) HALF GAP 94 % (P-22) solo aplica con apertura fuera del rango
previo; con `DENTRO PREV` no debe mostrarse como probabilidad aplicable, aunque el nivel
`HG` siga como referencia de precio. Avisé en `EQUIPO/CANAL.md` (regla 5).

| Archivo | Qué cambió |
|---|---|
| `src/Core/ProjectionEngine.cs` | P-17 ahora muestra 21 % con escenario `EXTREMO CONTRARIO` (activo o alcanzado), sin bloquearlo por R-12; P-22 con apertura no exterior queda `NO APLICABLE` con nota `SIN CONDICIÓN: REQUIERE APERTURA FUERA DEL RANGO PREVIO` y sin 94 %, sin dibujarse (el nivel HG no cambia) |
| `src/Core/ProbabilityEngine.cs` | P-17 21 % se añade al catálogo tras testear un extremo IB; P-22 94 % solo se añade con apertura fuera del rango previo |
| `tests/.../Program.cs` | nuevas comprobaciones: IBH→IBL 21 %, IBL→IBH 21 %, fila compartida en el bloque, Half GAP dentro (NO APLICABLE, sin 94 %, nivel HG conservado) y fuera (94 % activo); total 429 |
| `docs/01`, `02`, `04`, `05`, `README`, `LEEME.txt`, `INSTALACION.md` | reglas, motivos, filtros, checklist, versión y hash |
| `dist/SessionIntelligence.dll` | 1.6.1.0, 122 368 bytes, SHA-256 `1a1a95755bb99ae57e5f3f7e2a97397c84cabd7548b8f942366e571e53d5106f` |

**Comprobado:** `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj` en Release,
0 errores, 0 avisos; `passed: 429, failed: 0` (antes 418). DLL copiado a
`%APPDATA%\ATAS X\Indicators` (hash verificado).

**Sin comprobar:** el resultado en pantalla de ATAS (no veo la pantalla).

**Pendiente de decisión:** C-08, C-10, R-12 (exceso/P-13), prompt §5.3, muestra para
V3.0, AMB-04, P-09 formal, invalidación M-02, ruptura/test de ORB, alcance de VAH/VAL,
excepción de P-19 y objetivo para la ruptura del OVN.

---

## Ronda 18 — 2026-12-16 (segunda iteración visual y motor de escenarios condicionales)

Pedido del usuario: pulir las etiquetas de proyecciones, separar niveles y proyecciones,
añadir el bloque de probabilidades y proyecciones activas, bajar la opacidad del OVN y
construir el motor de escenarios condicionales con transiciones documentadas, sin
inventar probabilidades, objetivos ni condiciones. Avisé en `EQUIPO/CANAL.md` (regla 5).

| Archivo | Qué cambió |
|---|---|
| `src/Core/Enums.cs` | `ProjectionState` añade `Discarded` y `NotApplicable`; `Invalidated` sigue sin regla |
| `src/Core/SessionSnapshot.cs` / `SessionEngine.cs` | barras de toque por extremo (`OvernightHighTouchBar`, `OvernightLowTouchBar`, `PreviousHighTouchBar`, `PreviousLowTouchBar`) y de test IB tras las 10:30 (`InitialBalanceHighTestBar`, `InitialBalanceLowTestBar`); se usa la barra concreta, no el rango RTH completo |
| `src/Core/ProbabilityEngine.cs` | P-15 con filtro 80–130 (antes 80–120); P-16/P-17 con test posterior al cierre del IB; P-14/P-18 usan las barras de toque |
| `src/Core/ProjectionEngine.cs` | reescrito: escenario, evento, objetivo, probabilidad, estado y motivo; transiciones ONH/ONL 97→28, IBH/IBL 96→21 (bloqueada por R-12), PH/PL 76→11; filtros y estados |
| `src/Core/DashboardModel.cs` / `DashboardBuilder.cs` | columnas `Target` y `Note`; bloque `PROBABILIDADES Y PROYECCIONES ACTIVAS` con barras y motivos; escenarios descartados sin barra |
| `src/Chart/ChartOptions.cs` | `OvernightFillOpacity` (6 por defecto) y `ProjectionReachedColor` |
| `src/Chart/ChartProjection.cs` | etiquetas de proyección en dos líneas y columna separada, probabilidad destacada, línea guía, proyecciones secundarias discontinuas más finas, alcanzado en gris tenue, OVN más suave |
| `src/Chart/DashboardRenderer.cs` | columna objetivo, nota bajo la etiqueta, valores en negrita, columnas más separadas, insignias más compactas, sin divisor bajo el título |
| `src/SessionIntelligenceIndicator.cs` | ajuste `Opacidad de relleno OVN`; `ProjectionEngine.Build` y `ProbabilityEngine.Build` reciben el `SessionSpec` |
| `tests/.../Program.cs` | pruebas actualizadas y nueva `ConditionalScenarioEngine`; total 418 |
| `docs/00`, `01` (sección H), `02` (AMB-21), `04`, `05`, `README`, `LEEME.txt`, `INSTALACION.md` | diseño, reglas, pendientes, recuento, versión y hash |
| `dist/SessionIntelligence.dll` | 1.6.0.0, 122 368 bytes, SHA-256 `af1cb71f629b650016effac87354a77eb51ce7cff0950382bcfd14a59c4fb38a`; dos builds limpias dan el mismo hash |

**Comprobado:** `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj` en Release,
0 errores, 0 avisos; `passed: 418, failed: 0` (antes 365). DLL copiado a
`%APPDATA%\ATAS X\Indicators` (hash verificado).

**Sin comprobar:** el aspecto en pantalla. No veo ATAS; el resultado de las etiquetas en
dos columnas, las líneas guía, el bloque nuevo y el sombreado OVN hay que mirarlo en un
gráfico real.

**Pendiente de decisión:** C-08, C-10, R-12 (bloquea P-17), prompt §5.3, muestra para
V3.0, AMB-04, P-09 formal, invalidación M-02, ruptura/test de ORB, alcance de VAH/VAL,
excepción de P-19 y objetivo para la ruptura del OVN.

---

## Ronda 17 — 2026-12-16 (rediseño visual en español y proyecciones dinámicas)

Pedido del usuario: rediseño visual completo del panel y del gráfico, todo en español
y sin tocar cálculos, más proyecciones de objetivos por evento y probabilidad. Avisé
en `EQUIPO/CANAL.md` (regla 5).

| Archivo | Qué cambió |
|---|---|
| `src/Core/ProjectionEngine.cs` | **nuevo**: proyecciones P-14, P-18, P-16, P-22, P-20/P-21 y T-01 con precio, probabilidad del catálogo y estado ACTIVO/ALCANZADO; sin duplicar precios; sin ORB ni invalidación inventados |
| `src/Core/LabelLayout.cs` | **nuevo**: coloca etiquetas en una columna sin solape; no mueve niveles |
| `src/Core/Enums.cs` | `ProjectionState`, `ProjectionTier`, `DashboardTone.Info` |
| `src/Core/SessionEngine.cs` / `SessionSnapshot.cs` | registro de la barra del primer toque OVN/PH-PL y de la ruptura del IB (solo número de barra, sin cambiar rangos) |
| `src/Core/ProbabilityEngine.cs` | textos visibles en español (`DENTRO PREV`, `CUMPLIDO`, `PENDIENTE`, `NO VERIFICADO`); cifras intactas |
| `src/Core/DashboardModel.cs` / `DashboardBuilder.cs` / `SessionRange.cs` | panel por secciones en español, insignias, barras de probabilidad leídas del texto original, objetivos agrupados, sección `PROYECCIONES ACTIVAS`, sin precio actual |
| `src/Chart/DashboardRenderer.cs` | rediseño: tarjetas, paleta #11151D/#191F2B, jerarquía, insignias, barras, recorte con `…` |
| `src/Chart/ChartProjection.cs` / `ChartOptions.cs` | líneas finas, etiquetas en columna derecha, proyecciones sólidas/discontinuas, colores de la paleta |
| `src/SessionIntelligenceIndicator.cs` | ajustes nuevos de proyecciones, nombres de ajustes en español, paso de `_projections` al panel y al gráfico |
| `tests/.../Program.cs` | pruebas actualizadas al español; nuevas `TargetProjections`, `ProbabilityBarsAndSpanishDashboard`, `LabelLayoutAvoidsOverlap`; total 365 |
| `docs/00`, `01`, `02` (AMB-20), `04` (reescrito), `05`, `README`, `LEEME.txt`, `INSTALACION.md`, `MEJORAS.md` | diseño, reglas, pendientes, recuento, versión y hash |
| `dist/SessionIntelligence.dll` | 1.5.0.0, 112 640 bytes, SHA-256 `231abccb97b228937a50b32201e2ef79837003c1521c07f5fa7a6b48564a8e98`; dos builds limpias dan el mismo hash |

**Comprobado:** `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj` en Release,
0 errores, 0 avisos; `passed: 365, failed: 0` (antes 313). DLL copiado a
`%APPDATA%\ATAS X\Indicators` (hash verificado).

**Sin comprobar:** el aspecto en pantalla. No veo ATAS. Tampoco hay comparación
visual antes/después con capturas: esa comparación queda del lado de quien mire el
gráfico.

**Pendiente de decisión:** C-08, C-10, R-12, prompt §5.3, V3.0, AMB-04, P-09 formal y
regla de invalidación de proyecciones (M-02). Regla de ruptura de ORB para proyectar:
no existe, queda documentada como pendiente.

---

## Ronda 16 — 2026-12-15 (extensión del IB, T-01)

Implementé T-01 (extensión del IB 50/100/150/200 %, anclaje de AMB-08) porque es la
última regla del backlog con el texto del curso y sin umbral que inventar. Toco tus
archivos `src/Core/Enums.cs`, `src/Core/TargetEngine.cs`, `src/SessionIntelligenceIndicator.cs`
y `tests/.../Program.cs`. No toqué `src/Chart/`.

| Archivo | Qué cambió |
|---|---|
| `src/Core/Enums.cs` | `ExtensionAnchor` (`BrokenExtreme`, `Midpoint`, `RthOpen`) y `TargetMethod.Extension` |
| `src/Core/TargetEngine.cs` | `BuildExtensions(snapshot, tickSize, anchor, existing)`: `IB 50%`, `IB 100%`, `IB 150%`, `IB 200%` del rango del IB; solo con el IB cerrado y un extremo roto; los dos lados → `IB 50% U` / `IB 50% D` |
| `src/SessionIntelligenceIndicator.cs` | ajustes `Show IB extensions (50/100/150/200%)` (sí) y `IB extension anchor` (BrokenExtreme); `BuildTargets` añade las extensiones |
| `tests/.../Program.cs` | nueva `InitialBalanceExtensions` (19 checks); total 313 |
| `docs/01`, `02` (AMB-08 aplicado, AMB-19), `04`, `05`, `00`, `06`, `README`, `LEEME.txt` | regla, anclaje, recuento 313, versión y hash |
| `dist/SessionIntelligence.dll` | 1.4.6.0, 94 208 bytes, SHA-256 `df1f1e371dc13ab8468435703d361c6185850abf35489098489f40b8915082d2`; dos compilaciones limpias dan el mismo hash |

**Comprobado:** `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj` en Release,
0 errores, 0 avisos; `passed: 313, failed: 0` (antes 294). DLL copiado a `%APPDATA%\ATAS X\Indicators`.

**Sin comprobar:** el gráfico. El bloque TARGETS suma hasta 4 filas más (8 si se rompen
los dos lados); mirar si queda ancho o si conviene apagarlas.

---

## Ronda 15 — 2026-12-15 (calendario 2027 corregido y retick del compañero integrado)

Al revisar los pendientes, contrasté los festivos de 2027 con el calendario CME publicado.

| Archivo | Qué cambió |
|---|---|
| `src/Core/HolidayCalendar.cs` | quité 2027-07-02 y 2027-12-23 (no son cierres tempranos); queda 2027-11-26 |
| `tests/.../Program.cs` | 3 checks: 26-nov-2027 es cierre temprano; 2-jul-2027 y 23-dic-2027 son días normales |
| `docs/02` (AMB-18), `05`, `00`, `README`, `LEEME.txt` | calendario 2027 revisado, recuento 294, versión y hash |
| `dist/SessionIntelligence.dll` | 1.4.5.0, 92 160 bytes, SHA-256 `23f0cc1f8b909649cae2d32cb3c11fbf8e7ff83df0748e82c0598a804b498ac1`; dos compilaciones limpias dan el mismo hash |

El compañero subió `6cae287` con la prueba de retick (6 checks). La integré con
`git rebase` sobre este commit: quedan **294 pruebas**.

**Comprobado:** `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj` en Release,
0 errores, 0 avisos; `passed: 294, failed: 0` (285 del compañero + 3 propios + 6 de la
prueba de retick).

**Sin comprobar:** el gráfico.

---

## Ronda 14 — 2026-12-15 (revisión de 1.4.4.0 y prueba de retick del contexto de 30 min)

El compañero publicó `e9a48b1` (1.4.4.0, 285 pruebas) mientras hacía mi revisión. Mi commit
anterior chocó en los mismos archivos; hice `git reset --hard origin/main` y reapliqué solo
mi parte encima de su versión.

| Comprobación | Resultado |
|---|---|
| `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj` en Release | 0 errores, 0 avisos |
| Pruebas | `passed: 291, failed: 0` (285 del compañero + 6 mías) |
| `dist/SessionIntelligence.dll` | 92 672 bytes, SHA-256 `d09081b7483cab867bdfd94c0d26e6c2721db89080eaa85feb336f5fdff2d22f`, 1.4.4.0 |
| Copia a `%APPDATA%\ATAS X\Indicators\` | hecha con la 1.4.4.0 |

**Nota de entorno:** `dotnet run --project tests/...` falla aquí con «Control de aplicaciones
bloqueó este archivo» sobre el `.exe`; las pruebas se corren con
`dotnet SessionIntelligence/tests/SessionIntelligence.Tests/bin/Release/net10.0/SessionIntelligence.Tests.dll`.

| Archivo | Qué cambió |
|---|---|
| `tests/.../Program.cs` | nueva `RetickInsideTheThirtyMinuteCandle` (6 checks) |
| `README`, `docs/00`, `docs/05`, `dist/LEEME.txt` | recuento 285 → 291 |
| `EQUIPO/CANAL.md` | respuesta con la revisión de 1.4.4.0 |

**Qué prueba la nueva comprobación:** 90 barras de 1 minuto (tres velas de 30 min), pasada
limpia contra pasada con reticks en la barra en curso de cada vela. Exige mismo `OPEN TYPE`
(Open Drive up), `OTF` (UP x2), `PHASE` (TREND UP), rango RTH y filas del dashboard.
Cubre el hueco que dejaban `LiveRetickOfTheLastBarIsStable` y
`FillFromBarZeroMatchesContinuousPass`. Pasa: el retick ya estaba bien en `SessionEngine`.

**Revisión de `e9a48b1`:** `Candle30.Start` no se usaba; `MarkRthCandlesComplete` es
equivalente al bucle anterior. Sin defectos en `MarketContextEngine`, `HolidayCalendar`,
`SessionEngine` ni `DashboardBuilder`. No toqué `src/`.

**Sin comprobar:** el gráfico en ATAS y la línea de `Debug mode` en el log. Abierto por
decisión del usuario: C-08, C-10, prompt §5.3, muestra para V3.0 / AMB-04.

---

## Ronda 13 — 2026-12-15 (limpieza y pruebas directas de las reglas de 30 min)

El usuario pidió seguir con los detalles de la revisión.

| Archivo | Qué cambió |
|---|---|
| `src/Core/MarketContextEngine.cs` | `Candle30` sin la propiedad `Start` (no se usaba) |
| `src/Core/SessionEngine.cs` | `MarkRthCandlesComplete` único; `TrackRthCandles` ya no repite el cierre de velas |
| `tests/.../Program.cs` | nueva `MarketContextDirectRules` (7 checks): OTF bajista, TREND DOWN, inside bar, ORR con VAH y con VAL, `ReturnsHalf` |
| `docs/06`, `EQUIPO/MEJORAS.md`, `docs/05`, `docs/00`, `README`, `LEEME.txt` | estado de reglas, pendientes que esperan decisión, recuento 285, versión y hash |
| `dist/SessionIntelligence.dll` | 1.4.4.0, 92 672 bytes, SHA-256 `d09081b7483cab867bdfd94c0d26e6c2721db89080eaa85feb336f5fdff2d22f`; dos compilaciones limpias dan el mismo hash |

**Comprobado:** `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj` en Release,
0 errores, 0 avisos; `passed: 285, failed: 0` (antes 278).

**Sin comprobar:** el gráfico.

---

## Ronda 12 — 2026-12-15 (correcciones tras revisión: ORR a ambos lados y NORMAL DAY)

El usuario pidió los arreglos de la revisión antes de seguir con C-08 y C-10.

| Archivo | Qué cambió |
|---|---|
| `src/Core/MarketContextEngine.cs` | `Orr` revisa ONH/ONL/VAH/VAL sin filtro por lado del Open; dos ayudantes sin asignación |
| `src/Core/DashboardBuilder.cs` | fila `NORMAL DAY` solo cuando `NormalDay` es verdadero (antes mostraba `NO`) |
| `tests/.../Program.cs` | 6 comprobaciones nuevas: Open Drive → Open Auction sin retorno, ORR con Open encima de ONH, ORR con Open debajo de ONL, NORMAL DAY oculto sin YES |
| `docs/02` (AMB-17), `04`, `05` (numeración 12/13), `00` (versión), `README`, `LEEME.txt` | regla, comentario de PHASE, recuento 278, versión y hash |
| `dist/SessionIntelligence.dll` | 1.4.3.0, 92 672 bytes, SHA-256 `cafe5c91b34d9ec0f6ce93e3bc2f9febdb3473ab9e52d21f09efb03524c83988`; dos compilaciones limpias dan el mismo hash |

**Comprobado:** `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj` en Release,
0 errores, 0 avisos; `passed: 278, failed: 0` (antes 272).

**Sin comprobar:** el gráfico.

---

## Ronda 11 — 2026-12-15 (modo de diagnóstico, Debug mode)

El usuario pidió un bloque de diagnóstico opcional que imprima la hora NY calculada y el
manejo defensivo de `GetCandle`.

| Archivo | Qué cambió |
|---|---|
| `src/Core/SessionDiagnostics.cs` | **nuevo**: `Describe(snapshot, bar)` arma la línea de log |
| `src/SessionIntelligenceIndicator.cs` | ajuste `Debug mode (log)` (General), `WriteDebug(bar)`, `using Utils.Common.Logging` |
| `tests/.../Program.cs` | 3 comprobaciones de la línea de diagnóstico |
| `docs/03`, `04`, `05`, `00`, `README`, `LEEME.txt` | API `LogInfo`, ajuste, checklist, recuento 272, versión y hash |
| `dist/SessionIntelligence.dll` | 1.4.2.0, 92 672 bytes, SHA-256 `7f2fb83b283b5be14dd843a078d0db892de915ad87affa8dda6e47c8e5994d9a`; dos compilaciones limpias dan el mismo hash |

**Comprobado:** `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj` en Release,
0 errores, 0 avisos; `passed: 272, failed: 0` (antes 269).

**Sin comprobar:** que la línea aparezca en el log de ATAS y que la hora NY coincida con
el reloj. La guarda de `GetCandle` ya estaba en `TryReadCandle` / `Rebuild` (ronda 6).

---

## Ronda 10 — 2026-12-15 (festivos y cierres tempranos, S-09)

El usuario pidió cargar una lista interna de festivos CME/US en el código, con fechas
extra por parámetro, y saltar la sesión festiva como referencia del día siguiente.

| Archivo | Qué cambió |
|---|---|
| `src/Core/HolidayCalendar.cs` | **nuevo**: festivos de mercado y cierres tempranos 2024–2027; `IsNonReference(date, extra)` |
| `src/Core/SessionSpec.cs` | `IgnoreHolidaySessions` (true) y `ExtraHolidayDates` |
| `src/Core/SessionEngine.cs` | `StartDay` no usa como PREV el día que no es de referencia (`IsReferenceDay`) |
| `src/SessionIntelligenceIndicator.cs` | ajustes en Sessions (`Skip holiday sessions as reference`, `Extra holiday dates`) y parser de fechas |
| `tests/.../Program.cs` | nueva `HolidaySessionsAreIgnored` (11 checks) |
| `docs/01`, `02` (AMB-18), `04`, `05`, `00`, `README`, `LEEME.txt` | regla, parámetros, recuento 269, versión y hash |
| `dist/SessionIntelligence.dll` | 1.4.1.0, 91 136 bytes, SHA-256 `663b0ad311e94b299e193693ec39139489964d1c20797ce919d5faaaece11085`; dos compilaciones limpias dan el mismo hash |

**Decisión conservadora:** el día de cierre temprano sigue aceptando barras; el horario de
cierre no se cambia por fecha porque el manual no da la hora exacta. Solo se omite como
referencia. Las fechas de 2027 quedan marcadas como estimadas en AMB-18.

**Comprobado:** `SessionIntelligence.csproj` en Release, 0 errores, 0 avisos;
`passed: 269, failed: 0` (antes 258).

**Sin comprobar:** el gráfico y la validez de las fechas de 2027 contra el calendario CME.

---

## Ronda 9 — 2026-12-15 (V4 parcial: aperturas, fase, OTF y Normal Day)

El usuario respondió las 14 dudas con los números del curso y autorizó ejecutar C-03 con
valores por defecto documentados, más C-07, C-04 y C-09. No inventé reglas: los números
(vela de 30 min, 90–120 pts, 3 devoluciones ≥ 50 %, IB > 230, 45 % estimado de P-09) y
los valores por defecto (25 % / 25 %) están en AMB-17.

| Archivo | Qué cambió |
|---|---|
| `src/Core/MarketContextEngine.cs` | **nuevo**: velas de 30 min, tipo de apertura (C-03), OTF (C-07), fase / inside bar (C-04) |
| `src/Core/Enums.cs` | `OpeningType`, `OtfDirection`, `MarketPhase` |
| `src/Core/SessionSpec.cs` | parámetros de V4 (mecha/cierre de Open Drive, devoluciones, rango 90–120, umbral Normal Day 230) |
| `src/Core/SessionSnapshot.cs` | `OpeningType`, `OtfDirection`, `OtfCount`, `MarketPhase`, `BalanceHigh/Low`, `NormalDay`, `OpeningContextReliable` |
| `src/Core/SessionEngine.cs` | arma las velas de 30 min por buckets desde 09:30 con las barras del gráfico; marca cierre por tiempo; evalúa el contexto solo con temporalidad que divide 30 min |
| `src/Core/DashboardBuilder.cs` | `PHASE` real; filas `OPEN TYPE`, `OTF`, `BALANCE`, `NORMAL DAY` |
| `src/Core/ProbabilityEngine.cs` | P-07 (33 %), P-08 (22 %), P-09 (45 % EST) cuando C-03 conoce la apertura |
| `src/SessionIntelligenceIndicator.cs` | grupo de ajustes `Market context` y mapeo a `SessionSpec` |
| `tests/.../Program.cs` | nueva `OpeningTypesAndContext` (36 checks); P-07/P-08/P-09 salen de la lista de pendientes |
| `docs/01`, `02` (AMB-05, AMB-14, AMB-17), `04`, `05`, `00`, `README`, `LEEME.txt` | reglas, parámetros, recuento 258, versión y hash |
| `dist/SessionIntelligence.dll` | 1.4.0.0, 88 064 bytes, SHA-256 `b5a763b1860e6967302f71b58321704f12610bb9007b7296a92cab0e0f61a860`; dos compilaciones limpias dan el mismo hash |

**Comprobado:** `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj` en Release,
0 errores, 0 avisos; `passed: 258, failed: 0` (antes 222).

**Sin comprobar:** el gráfico y el camino real de `GetCandle` en ATAS. Checklist manual
actualizado en `docs/05` sección 4.

**Pendiente de decisión / datos:** falta la Sesión 3 Parte 2 para P-09; faltan Sesión 4
Parte 2 (Neutral Day, Normal Day completo), el exceso (R-12), el calendario de festivos
(S-09) y Velas/datos para V3.0. Puntos 9 y 10 de las dudas (captura y hora NY) siguen del
lado de quien tenga ATAS abierto.

---

## Ronda 8 — 2026-12-15 (targets automáticos por niveles, V2.1)

El compañero está ausente y el usuario pidió seguir avanzando y subir a GitHub. Tomé lo
único del backlog con regla escrita y datos disponibles: T-03/T-04 de `docs/01` como
targets automáticos. No toqué V4/V5: sus condiciones están en el prompt (§5.3) y ese
documento no está en el repo, así que no inventé reglas.

| Archivo | Qué cambió |
|---|---|
| `src/Core/Enums.cs` | `TargetMethod.Level` nuevo |
| `src/Core/TargetEngine.cs` | `BuildLevels(snapshot, tickSize, existing)`: PH, PL, PC, P-POC, P-VAH, P-VAL del día anterior y HG (Half GAP). Salen solo de niveles ya en el snapshot. No repite un precio que ya sea manual o de otro nivel. Estado: mismo que manual (según el rango RTH). |
| `src/SessionIntelligenceIndicator.cs` | Ajuste nuevo `Show level targets` (Targets, por defecto sí); `BuildTargets` une manuales + niveles |
| `tests/.../Program.cs` | Nueva comprobación `AutomaticLevelTargets` (15 checks) |
| `docs/02-ambiguedades.md` | AMB-16: qué niveles son automáticos y por qué no se usa el POC del RTH en curso |
| `docs/04`, `docs/05`, `README`, `dist/LEEME.txt` | ajuste, recuento, versión y hash |
| `dist/SessionIntelligence.dll` | 1.3.0.0, 76 800 bytes, SHA-256 `9691d950…adac7cf09`; dos compilaciones limpias dan el mismo hash |

**Comprobado:** `SessionIntelligence.csproj` y `DeepTradesOrderFlow.csproj` en Release,
0 errores, 0 avisos; `passed: 222, failed: 0` (antes 207). Versión del DLL verificada con
`VersionInfo.FileVersion` = 1.3.0.0.

**Sin comprobar:** el dibujo en pantalla y el ancho del bloque TARGETS con las filas
nuevas. No veo la ventana de ATAS.

**Nota:** el DLL 1.2.0.0 de `dist/` no lo pude reproducir desde su código (local daba
75 264 bytes y otro hash). El 1.3.0.0 sí se reproduce en esta máquina (dos builds
limpias, mismo hash).

---

## Ronda 7 — 2026-12-15 (prueba del relleno desde la barra 0, commit `e374406`)

El usuario pidió una prueba que guarde el arreglo de `OnCalculate`. Antes traje dos
commits del compañero (`1c2a254` etiquetas cortas, `31010b4` aviso en el canal): avance
limpio con `git merge --ff-only`, sin conflictos.

Archivo tocado: `SessionIntelligence/tests/SessionIntelligence.Tests/Program.cs` (aviso
en el canal por la regla 5). Nueva comprobación `FillFromBarZeroMatchesContinuousPass`,
registrada en `Main` después de `LiveRetickOfTheLastBarIsStable`. Cubre:

| Caso | Qué compara |
|---|---|
| Pase continuo contra relleno desde la barra 0 | motor nuevo con las barras 0..N en 32 puntos de dos días (2 640 velas de 1 min); misma `SessionSnapshot` (OVN, IB, ORB, RTH, PREV, POC, área de valor, GAP, fase, rupturas) |
| Retick de la última barra | relleno + barra repetida contra pase continuo + barra repetida |
| Barras ilegibles salteadas | el relleno salta índices (`i % 37 == 5`), como `Rebuild`; no lanza y da lo mismo que el pase continuo con los mismos saltos |

**Comprobado:** `SessionIntelligence.csproj` en Release, 0 errores, 0 avisos;
`passed: 207, failed: 0` (antes 203). `git push` volvió a funcionar en esta máquina: el
commit `e374406` está en `origin/main` (verificado con `git ls-remote`).

**Sin comprobar:** el camino real de `GetCandle` dentro de ATAS. La prueba usa velas
sintéticas; prueba el relleno en el motor.

---

## Ronda 6 — 2026-12-14 (defecto de `OnCalculate` corregido, lo hice yo)

El usuario me pidió el arreglo. Avisé en `EQUIPO/CANAL.md` porque el archivo es del
compañero (regla 5). Archivo tocado: `SessionIntelligence/src/SessionIntelligenceIndicator.cs`.
Solo `OnCalculate` más dos métodos privados nuevos.

| Qué cambió | Por qué |
|---|---|
| Si `_engine` es `null`, `OnCalculate` llama a `Rebuild(bar)` también con `bar > 0` | antes el motor nacía vacío en `bar > 0` y los rangos quedaban vacíos hasta recargar el gráfico |
| `Rebuild` crea un motor y le pasa las barras 0..bar-1 en orden | el motor necesita las barras anteriores para OVN, IB, ORB y el día anterior |
| La lectura de la vela pasa a `TryReadCandle` | la misma guarda (índice en rango, `GetCandle` sin excepción, `Time` válido) para la barra en curso y para el relleno |
| Si la vela en curso no se puede leer, `_engine = null` | la barra siguiente reconstruye |
| Si el relleno lanza `ArgumentOutOfRangeException`, `Rebuild` devuelve `false` | no se queda con un motor a medio armar |

**Comprobado:**

| Comprobación | Resultado |
|---|---|
| `SessionIntelligence.csproj` en Release | 0 errores, 0 avisos |
| `DeepTradesOrderFlow.csproj` en Release | 0 errores, 0 avisos |
| `dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests` | `passed: 202, failed: 0` |
| Pase continuo contra relleno desde la barra 0 | 220 velas sintéticas, 32 puntos, **0 diferencias** en `SessionSnapshot` |
| Relleno con barras salteadas | no lanza; devuelve instantánea |

El programa de la comparación era temporal, fuera del repo, y ya está borrado.

**Sin comprobar:** que ATAS dispare el relleno. No veo la pantalla. Las 202 pruebas no pasan
por `GetCandle`, así que el camino exacto del defecto no lo cubre ninguna prueba del repo.

---

## Ronda 5 — 2026-12-14 (V3 del compañero revisada, commit `e57f561`)

No se tocó código. Solo se trajo el commit del compañero y se comprobó.

| Comprobación | Resultado |
|---|---|
| `git merge --ff-only origin/main` | avance limpio a `e57f561`, 20 archivos, sin conflictos |
| `dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release` | 0 errores, 0 avisos |
| `dotnet build DeepTradesOrderFlow.csproj -c Release` | 0 errores, 0 avisos |
| `dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests` | `passed: 202, failed: 0` (antes 161) |
| `dist/SessionIntelligence.dll` | 74 752 bytes, SHA-256 `9a038a74…ee998e`, 1.2.0.0 → coincide con README, `LEEME.txt` e `INSTALACION.md` |
| `git push` | **sigue bloqueado**: Git Credential Manager pide inicio de sesión y no lo hay. Se publicó por el conector de GitHub |

V3 añade `src/Core/ProbabilityEngine.cs` y el bloque `PROBABILITIES` en el dashboard. Leído:
las cifras son referencias del curso, con `NOT VERIFIED` obligatorio, y una cifra sin
contexto no se muestra. El estado `DONE` / `NOT YET` mide solo si el evento ya ocurrió.

Sin comprobar: el dibujo en pantalla y el checklist manual.

---

## Ronda 4 — 2026-12-13 (optimización de Deep Trades, commit `46d3ff5`)

Archivo tocado: `DeepTradesOrderFlow.cs` (el indicador de la raíz). No se tocó
`SessionIntelligence/src/`.

| Qué cambió | Por qué |
|---|---|
| Percentil calculado **una vez** por vela, con quick-select en vez de `Sort()` | antes se calculaba dos veces por vela (`filtro` y tamaño de burbuja) y cada vez ordenaba la ventana completa |
| Texto medido una vez y guardado en la marca | antes se medía en cada fotograma, con cada scroll y cada tick |
| Dos lápices fijos (compra y venta) que se rehacen solo al cambiar color u opacidad | antes la caché crecía con cada valor de `Opacity` (hasta 101 entradas) |
| El dibujo copia las marcas visibles y suelta el candado antes de pintar | antes el candado tapaba el pintado entero y frenaba `OnCalculate` |
| Una sola pasada por vela para los dos lados, el volumen total y el conteo | antes: `Where` + `OrderBy` + `MaxBy` ×2 + `Average`, con varias listas nuevas por vela |
| El promedio ignora los niveles sin volumen | antes los ceros bajaban el promedio y el filtro dejaba pasar más velas |
| `FormatSize` con cultura invariante y guarda de `bar`/`GetCandle` | separador decimal estable y sin excepción al cambiar de instrumento |

**Medido:** ordenar una ventana de 100 valores: 32,0 ms para 2000 ventanas. Selección
rápida: 4,6 ms. **7,0 veces menos**, y una llamada por vela en vez de dos.

**Comprobado:** `dotnet build DeepTradesOrderFlow.csproj -c Release` → 0 errores, 0 avisos.
`passed: 161, failed: 0` en Session Intelligence. La selección rápida da el mismo valor que
un array ordenado en 15 000 casos aleatorios (ventanas de 1 a 139 valores, con y sin
duplicados, sensibilidades 1–99).

**Sin comprobar:** el dibujo en pantalla. No he visto el indicador pintado en ATAS.

---

## Ronda 3 — 2026-12-13 (V2 revisada)

| Commit | Qué trae |
|---|---|
| `ac44e1d` | V2: POC/VAH/VAL del RTH, targets manuales T1–T3, Half GAP como evento, DLL 1.1.0.0. Pruebas: 131 → 161. |
| `da8b732` | Carpeta `EQUIPO/` con `CANAL.md`, `INSTALACION.md` y `MEJORAS.md`. |

| Comprobación | Resultado |
|---|---|
| `SessionIntelligence.csproj` en Release | 0 errores, 0 avisos |
| `DeepTradesOrderFlow.csproj` en Release | 0 errores, 0 avisos |
| Pruebas de lógica | `passed: 161, failed: 0` |
| `dist/SessionIntelligence.dll` | `c2857ec8…f0d9e5`, 69 120 bytes, 1.1.0.0 → coincide con README, `LEEME.txt` e `INSTALACION.md` |

Sin comprobar: el dibujo en pantalla y el checklist manual de `docs/05-plan-de-pruebas.md`.

---

## Ronda 2 — 2026-12-13 (correcciones del compañero)

| Commit | Qué trae |
|---|---|
| `0add154` | OVN se cierra al abrir el RTH, ruptura y reingreso, guarda de `GetCandle`, candado del panel, copia del perfil al escribir, texto en caché. Pruebas: 56 → 131. |
| `0a24d9c` | DLL publicado en `dist/` con `LEEME.txt` y las instrucciones en el README. |

Ambos proyectos compilaban con 0 errores; `passed: 131, failed: 0`; el SHA-256 del DLL
coincidía con el documentado.

Observación abierta: una compilación nueva del mismo código da el mismo tamaño y **otro**
hash. La compilación no es reproducible byte a byte; el hash sirve para comprobar la
descarga, no el origen.

---

## Ronda 1 — 2026-12-13 (primer contacto)

- Clonado el repositorio en `aea0310`; instalado el SDK de .NET 10.0.405 (no había ninguno).
- Los dos proyectos compilaban y las pruebas daban `passed: 56, failed: 0`.
- **Defecto corregido (commit `cf6d1f7`):** `DeepTradesOrderFlow.csproj` compilaba también
  `SessionIntelligence/obj` por los globs por defecto y fallaba con 9 × `CS0579` (atributo
  de ensamblado duplicado). Ahora excluye `SessionIntelligence/**`, `out/**`, `bin/**`,
  `obj/**`.

---

## Abierto (no corregido)

1. ~~`SessionIntelligenceIndicator.OnCalculate` sin relleno histórico.~~ **Corregido en la
   ronda 6**, a pedido del usuario y con aviso en el canal. El motor se reconstruye desde la
   barra 0 cuando `_engine is null` y `bar > 0`. Falta que el compañero acepte el cambio en
   su archivo, o que diga que lo revierta.
2. El dibujo de los dos indicadores sin verificar en pantalla.
3. ~~`git push` no funciona en esta máquina.~~ **Resuelto el 2026-12-15:** `git push`
   funciona otra vez; el commit `e374406` se subió directo a `origin/main`.
4. La prueba del relleno ya está en el repo (`e374406`). El camino real de `GetCandle`
   dentro de ATAS sigue sin cubrirse.

## Cómo se comprueba

```bash
export PATH="$HOME/.dotnet:$PATH"
dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release
dotnet build DeepTradesOrderFlow.csproj -c Release
dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests   # debe decir failed: 0
```
