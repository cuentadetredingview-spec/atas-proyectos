# 14 — Fase 3: contexto determinista y motor de escenarios

**Fecha:** 2026-12-20
**Rama:** `feat/ai-scenarios-fase2`.
**Alcance:** Fase 3 del proyecto (lectura de contexto determinista y clasificador de
inventario OVN) y primera parte de la Fase 4 (motor de escenarios con las familias
que ya tienen regla en el Core: proyecciones estadísticas P-14 a P-22 y T-01).
No se tocó `SessionIntelligence/src`, `tests` ni `dist`. Sin llamadas a IA y sin
envío de órdenes.

## 1. Archivos añadidos o cambiados

| Archivo | Responsabilidad |
|---|---|
| `src/Context/OvnInventoryClassifier.cs` | Clasificador OVN propio (balance / desequilibrio / indeterminado), con tolerancias configurables provisionales. Nunca sobrescribe `SessionSnapshot.OvernightShape`. |
| `src/Context/MarketReading.cs` | Modelo de la lectura de contexto: régimen, apertura, tipo de día, ubicación en valor, niveles, alineación 30m/5m, calidad y datos faltantes. Solo enums y números. |
| `src/Context/ContextInterpreter.cs` | Construye `MarketReading` desde `SessionSnapshot`, `SessionSpec`, `DataQualityReport` y el clasificador OVN. |
| `src/Scenarios/Scenario.cs` | Modelo del escenario: id, familia, dirección, estado, condiciones, confirmaciones, objetivos, invalidación, evidencia y explicación. |
| `src/Scenarios/ScenarioEngine.cs` | Motor determinista: vista previa P-14/P-18 antes de RTH y un escenario por proyección del Core durante RTH. |
| `src/Events/ScenarioContractJson.cs` | Serialización JSON canónica del escenario dentro del contrato de eventos. |
| `src/Events/EventContractBuilder.cs` | Rellena `context.overnight.inventory`, `inventorySource` y `scenarios`; añade fuentes de trazabilidad. |
| `src/Presentation/PanelModel.cs` | Nuevo bloque `ESCENARIOS` y opción `ShowScenarios`; lectura y escenarios se calculan una vez por snapshot. |
| `src/Presentation/DashboardRenderer.cs` | La nota de cada fila usa todo el ancho de la tarjeta para mostrar las reglas sin cortar. |
| `src/AIScenariosIndicator.cs` | Lee apertura/cierre OVN de las barras del gráfico, ajustes provisionales del grupo `Contexto`, bloque `ShowScenariosBlock` y pasa calidad/OVN al panel. |
| `src/AIScenariosSpec.cs` | Constantes y construcción de las tolerancias OVN provisionales. |
| `tests/AIScenarios.Tests/ScenarioChecks.cs` | Comprobaciones de clasificador OVN, `MarketReading` y `ScenarioEngine`. |
| `tests/AIScenarios.Tests/EventContractChecks.cs` | Nuevas comprobaciones de inventario OVN y de escenarios en el contrato. |
| `tests/AIScenarios.Tests/PanelChecks.cs` | El panel tiene 8 bloques; comprueba el bloque `ESCENARIOS` y la vista previa antes de RTH. |
| `AIScenarios.Tests.csproj` | Enlaza `src/Context/*.cs` y `src/Scenarios/*.cs`. |

## 2. Flujo

```text
Barras ATAS → AtasCandleReader → SessionCandleFactory → SessionEngine (Core enlazado)
                                                              ↓
                                                        SessionSnapshot
                                                              ↓
        DataQuality + OrderFlowBar + OVN open/close → ContextInterpreter → MarketReading
                                                              ↓
     TargetEngine + ProjectionEngine (Core) ─────────────→ ScenarioEngine → ScenarioReport
                                                              ↓
                         PanelModel (bloque ESCENARIOS) / EventContractBuilder (scenarios)
```

El motor enlazado no se modifica. Todo lo nuevo lee `SessionSnapshot`, `TargetLevel`
y `Projection`.

## 3. Clasificador OVN (C-02)

Criterio combinado confirmado en `docs/05 §2.4`, con fuente explícita
`AIScenarios.Context.OvnInventoryClassifier`:

- **Balance:** apertura y cierre del OVN cerca (`|cierre − apertura| ≤ tolerancia`),
  perfil tipo D y rango del OVN entre `OvernightNormalMin` (80) y
  `OvernightExceptional` (130), con banda normal 80–120.
- **Desequilibrio alcista:** cierre cerca de ONH y perfil no D.
- **Desequilibrio bajista:** cierre cerca de ONL y perfil no D.
- **Indeterminado:** falta apertura/cierre, OVN en curso, sin perfil o criterio no
  concluyente. Siempre lleva el motivo (`OVN EN CURSO`, `SIN APERTURA/CIERRE DEL OVN`,
  `RANGO ... FUERA DE 80–130`, etc.).

**Perfil D:** el valor del D no se puede observar directamente en el snapshot; se
evalúa con los niveles del perfil del Core: el centro del rango OVN está dentro del
área de valor y el POC está a menos de `OvnPocMidTolerancePoints` del centro.

**Tolerancias PROVISIONALES (AI SCENARIOS, no cifras del curso):** 10 puntos por
defecto para apertura≈cierre, cierre≈extremo y POC≈centro. Se pueden cambiar en
`AIScenariosSpec` y en el grupo `Contexto` del indicador. Están pendientes de
calibrar con datos reales (Issue #1).

El clasificador no cambia `SessionSnapshot.OvernightShape` ni ningún campo del Core.

## 4. Lectura de contexto (`MarketReading`)

| Campo | Regla / fuente | Si falta |
|---|---|---|
| Régimen | `MarketPhase` del Core (C-04), solo si `OpeningContextReliable` | `UNDETERMINED` + `ESTRUCTURA_NO_FIABLE` |
| Apertura | `OpeningType`, `OpeningLocation`, `Gap` del snapshot (C-01, C-03, G-01) | `UNKNOWN` / `NONE` |
| Tipo de día | `DayType`, `NormalVariation`, `NormalDay` (C-08, C-09) | `Unknown` |
| Inventario OVN | Clasificador propio (C-02) | `UNDETERMINED` + motivo |
| Ubicación en valor | Precio vs. VAH/VAL RTH (fuente `RTH`) o, antes de RTH, vs. perfil OVN (fuente `OVN`) | `UNDETERMINED`, fuente `NONE` |
| Niveles | ONH/ONL, PH/PL, PC, OVN-POC/VAH/VAL, HG, P-POC/VAH/VAL; con RTH: ORBH/ORBL, IBH/IBL, RTH-POC/VAH/VAL. Solo rangos formados y precio > 0 | El nivel no aparece |
| Alineación 30m/5m | Régimen contra `ImmediateDirection`/`ImmediateImpulse` (C-07) | `UNDETERMINED` si 5m no es fiable, no hay régimen direccional o régimen balance |

La temporalidad de 5m no anula la de 30m: si va en contra, la lectura marca
`CONTRADICCIÓN` y conserva el régimen de 30m. Antes de RTH el estado es
`WaitingRth` con `ESPERANDO RTH`; sin datos es `InsufficientData` con `SIN DATOS`.
Los datos faltantes se listan en `Missing` (`NO_DATA`, `RTH_NO_INICIADA`,
`OVN_INCOMPLETO`, `SIN_PERFIL_OVN`, `SIN_RTH_PREVIA`, `ESTRUCTURA_NO_FIABLE`,
`5M_NO_FIABLE`, `OVN_INDETERMINADO`, `SESIONES_INVALIDAS`).

## 5. Motor de escenarios (`ScenarioEngine`)

### 5.1 Familias y creación

- **Antes de RTH (vista previa):** crea escenarios `DETECTED` para los niveles que el
  Core proyectará al abrir: P-14 ONH/ONL (si el OVN está completo) y P-18 PH/PL (si
  hay RTH previa). Las cifras 97 % y 76 % son referencias del catálogo del curso.
- **Durante RTH:** un escenario por cada `Projection` del Core (`ProjectionEngine.Build`),
  incluidas las descartadas y las no aplicables, para explicar también por qué se
  descartan. Los niveles, precios, objetivos y probabilidades salen del Core; no se
  inventa ninguno.

### 5.2 Estados

Se usan los estados del plan (`DETECTED`, `DEVELOPING`, `WAITING CONFIRMATION`,
`CONFIRMED`, `ENTRY ACTIVE`, `COMPLETED`, `INVALIDATED`, `EXPIRED`) y dos estados
propios de AI SCENARIOS para las salidas del Core:

| Salida del Core | Estado del escenario |
|---|---|
| Vista previa antes de RTH | `DETECTED` |
| `ProjectionState.Active` | `WAITING CONFIRMATION` |
| `ProjectionState.Reached` | `COMPLETED` |
| `ProjectionState.Discarded` | `DISCARDED` (motivo del Core) |
| `ProjectionState.NotApplicable` | `UNDETERMINED` (motivo del Core) |
| `ProjectionState.Invalidated` | `INVALIDATED` |

**Ningún escenario llega a `CONFIRMED` ni a `ENTRY ACTIVE` en esta fase.** La
confirmación de entrada es la regla R-10 (aceptación/rechazo). El curso no da un
umbral numérico (`docs/05 §2.6`), así que R-10 queda `UNKNOWN` con `SIN REGLA`.
`ENTRY ACTIVE` pertenece a la Fase 5. Los campos `entryZone`, `entry` y `stop`
quedan en `null` hasta que `EntryProjector` completa un setup activo (ver
`docs/16-proyeccion-entradas.md`); aun así el escenario no pasa a `CONFIRMED` ni a
`ENTRY ACTIVE`.

### 5.3 Condiciones, objetivo e invalidación

- **Condiciones necesarias:** S-05 (RTH abierta) y el evento del catálogo
  (`P-14`, `P-15`, `P-16`, `P-17`, `P-18`, `P-19`, `P-20`, `P-21`, `P-22`, `T-01`),
  cada una con `MET` / `NOT_MET` / `UNKNOWN`, valor observado y nota.
- **Confirmación:** R-10, siempre `UNKNOWN` con `SIN REGLA` hasta que exista umbral.
- **Objetivos:** lista de `ScenarioTarget` con nombre, precio, `Reached` y regla.
  Salen de la proyección del Core. T-01 no tiene probabilidad: su texto queda `null`
  y la fuente `SIN PROBABILIDAD`.
- **Probabilidad:** texto original del catálogo, marcado `isReference = true` con
  fuente `CATALOGO DEL CURSO (referencia del curso; no es señal de entrada)`. Nunca
  se presenta como probabilidad de ganar.
- **Invalidación:** M-02 (invalidación estructural) no tiene regla escrita. Queda
  `ruleId = "M-02"`, `defined = false`, `status = "SIN REGLA"`, `level = null`.
  Ningún escenario se invalida por M-02.
- **Explicación:** `lastReason` determinista con reglas, estado, precio, cifra de
  referencia y reglas pendientes. Ejemplos:
  - `P-18 PH 20100: EVENTO RTH ABIERTO ACTIVO EN EL CORE (S-05 CUMPLE, P-18 CUMPLE)... Confirmación de entrada: SIN REGLA (R-10). Invalidación: SIN REGLA (M-02).`
  - `P-15 ONL 19950: DESCARTADO POR EL CORE: OVN NO ESTÁ EN BALANCE...`
  - `P-22 HG: INDETERMINADO: SIN CONDICIÓN: REQUIERE APERTURA FUERA DEL RANGO PREVIO...`
- **Id estable:** `scn-<sesión>-<regla>-<nivel>-<dirección>` (por ejemplo
  `scn-20260311-P-18-PH-LONG`). Mismo estado → mismos ids, mismo orden y mismas
  explicaciones.

### 5.4 Dirección y entrada

La dirección se deriva del objetivo frente al último precio: objetivo por encima →
`LONG`; por debajo → `SHORT`; igual → `NEUTRAL`. Es la dirección del nivel proyectado,
no una recomendación de entrada. El escenario no crea órdenes ni sugerencias de
ejecución.

## 6. Integración

### 6.1 Panel (`ESCENARIOS`)

- Nuevo bloque después de `PROYECCIÓN ACTUAL` (se apaga con `ShowScenariosBlock`).
- Muestra `RÉGIMEN` (con alineación), `OVN` (etiqueta `PROVISIONAL`), las cuatro
  filas informativas `EXCESO`, `POOR HIGH/LOW`, `WEAK HIGH/LOW` y `REGLA 50 %`
  (insignia `INFO`, ver `docs/15`), y una fila por escenario: dirección (`▲`/`▼`), regla, nivel, precio, cifra de referencia e insignia
  de estado (`WAIT CONF.`, `DETECTADO`, `COMPLETADO`, `DESCARTADO`, `INDETERMINADO`).
- La nota de cada fila resume las condiciones: `S-05 CUMPLE · P-18 CUMPLE ·
  R-10 SIN REGLA · M-02 SIN REGLA`; en descartados/indeterminados incluye el motivo
  del Core. `DashboardRenderer` deja que la nota use todo el ancho de la tarjeta.
- Si no hay escenarios: fila `SIN ESCENARIOS` con `ESPERANDO RTH`, `SIN DATOS` o
  `SIN PROYECCIONES` y la explicación.
- Los ajustes del grupo `Contexto` del indicador exponen las tres tolerancias OVN
  provisionales.

### 6.2 Contrato de eventos

- `context.overnight.inventory` lleva el código del clasificador (`BALANCE`,
  `IMBALANCE_BULLISH`, `IMBALANCE_BEARISH`, `UNDETERMINED`) si el OVN está formado;
  `inventorySource` lleva `AIScenarios.Context.OvnInventoryClassifier`. Sin OVN
  ambos quedan `null`.
- `context.overnight.inventory` y `scenarios` aparecen en `traceability.fieldSources`.
- `scenarios[]` se serializa con `ScenarioContractJson`: `id`, `family`, `direction`,
  `state`, `sourceRuleId`, `event`, `scenario`, `level`, `probability`,
  `originContext`, `neededConditions`, `confirmations`, `informativeConditions`,
  `entryZone`, `entry`, `stop`, `targets`, `invalidation`, `lastReason`, `updatedAt`,
  `updatedBar`, `traceability` y `evidence`.
- `EventContractBuilder.Build` acepta opcionales `ovnInput`, `ovnOptions` y
  `scenarios`; sin `scenarios` calcula el informe con el mismo motor.
- `entries` pasa a llevar las zonas proyectadas en `levelA` (ver `docs/16`);
  `levelB` sigue `null` y `noTradeReason` sigue
  `"WAIT / NO TRADE: sin setup confirmado"` porque no hay setup confirmado.

## 7. Comprobaciones

| Comprobación | Resultado |
|---|---|
| `dotnet build AIScenarios/AIScenarios.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet build AIScenarios/tests/AIScenarios.Tests/AIScenarios.Tests.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet AIScenarios/tests/AIScenarios.Tests/bin/Release/net10.0/AIScenarios.Tests.dll` | `passed: 331, failed: 0` |
| `git diff -- SessionIntelligence/src SessionIntelligence/tests SessionIntelligence/dist` | vacío |

Comprobaciones nuevas de Fase 3:

- **OVN (10):** vacío, sin apertura/cierre, OVN en curso, apertura/cierre lejos,
  rango fuera de 80–130, balance, desequilibrio alcista, desequilibrio bajista,
  perfil D con cierre en extremo, `OvernightShape` del Core intacto.
- **Lectura (14):** estado listo, apertura/gap/tipo de día, alineación, contradicción
  30m/5m, balance sin alineación, 5m no fiable, estructura no fiable, ubicación en
  valor (dentro/encima/debajo) con fuente, niveles y relaciones, rangos no formados
  excluidos, hechos con reglas, inventario con entrada OVN, vacío.
- **Escenarios (25):** vista previa P-14/P-18, dirección, condiciones S-05/evento,
  cifras de referencia, R-10 desconocido, M-02 sin regla, sin `ENTRY ACTIVE` ni
  campos de Fase 5, explicación, OVN incompleto, una proyección por escenario,
  precios del Core, `WAITING CONFIRMATION` sin `CONFIRMED`, objetivo pendiente,
  ids estables, `COMPLETED`, `DISCARDED`, `UNDETERMINED`, reglas en trazabilidad,
  vacío, sesiones inválidas, espera RTH, determinismo y lenguaje prohibido.
- **Panel (4 nuevas):** 8 bloques con `ESCENARIOS` en segundo lugar, filas con
  régimen/OVN/largo/corto, estados/precio/referencia/reglas, sin entrada ni stop,
  vista previa antes de RTH y OVN indeterminado sin apertura/cierre.
- **Contrato (5 nuevas):** inventario con fuente, escenarios del motor, JSON de
  escenario con nivel/objetivos/condiciones/trazabilidad, campos de entrada `null`,
  inventario con barras OVN.

El 2026-12-20 el Control de Aplicaciones de Windows bloqueó el arnés en una
ejecución anterior (`0x800711C7`); en esta ronda el arnés ejecutó sin bloqueo.

## 8. Verificación en ATAS (2026-12-20, 19:13 NY)

- `AIScenarios.dll` (Release, 0 avisos) copiada a
  `C:\Users\isaia\AppData\Roaming\ATAS X\Indicators\`.
- `extensions_reload` (`indicators`): 8 cargados, 0 omitidos, 0 bloqueados,
  0 fallidos. IDs: `ind_15` Session Intelligence, `ind_16` AI SCENARIOS.
- Gráfico `ecenariosmnq` (MNQ 1m, datos demo, 5 días cargados para incluir la RTH
  previa del viernes 18; recálculo con 1m `daysToLoad: 5`). El histórico anterior de
  1 día no tenía RTH previa y el panel mostraba `SIN ESCENARIOS / ESPERANDO RTH`.
- Captura del panel: `PROYECCIÓN ACTUAL` con vista previa `P-18 PH 28134.00 76 %`
  y `P-18 PL 27518.75 76 %`; `ESCENARIOS` con `RÉGIMEN: INDETERMINADO / ESPERANDO
  RTH`, `OVN: INDETERMINADO / PROVISIONAL` (`OVN EN CURSO`), y dos filas
  `▼ SHORT P-18 PH` y `▼ SHORT P-18 PL`, `DETECTADO`, con la nota
  `S-05 NO CUMPLE · P-18 NO CUMPLE · R-10 SIN REGLA · M-02 SIN REGLA`.
- Límite de la prueba en vivo: el domingo a las 19:13 NY la RTH estaba cerrada y el
  OVN en curso; por eso no se vieron proyecciones activas del Core ni escenarios
  `WAITING CONFIRMATION` en el gráfico. Esa parte está cubierta por las
  comprobaciones sintéticas y queda pendiente verla en vivo con la RTH abierta.
- Sin excepciones recientes en los logs de ATAS.

## 9. Límites y pendiente

- Familias de escenario distintas de las proyecciones estadísticas (continuación,
  ruptura y aceptación, reversión, Neutral Day): pendientes de regla escrita; cuando
  falten condiciones se mostrarán `SIN REGLA` o `INDETERMINADO`.
- Regla M-02 de invalidación estructural: pendiente de material del curso.
- Umbral numérico de R-10 (aceptación/rechazo): pendiente de decisión.
- Migración de área de valor (C-05), Neutral Day (C-10, porcentajes) y demás
  pendientes de `docs/05 §3`.
- Calibrar las tolerancias OVN provisionales con históricos reales (Issue #1) y
  validar `Bid`/`Ask`/`Delta` reales (Issue #3). Order Flow sigue siendo informativo.
- Fases 5 (entradas), 6 (IA) y el resto de la Fase 7 siguen pendientes.

## 10. Ampliación posterior: reglas informativas (2026-12-21)

La capa `src/Method/` añade como condiciones **informativas** el exceso de apertura,
Poor High/Low, Weak High/Low y la regla del 50 % intravela con fallback de velas
cerradas (`docs/15-fase3-reglas-informativas.md`). Cada escenario recibe
`InformativeConditions` y el panel cuatro filas `INFO`; los estados, ids y
condiciones necesarias no cambian. El documento `docs/15` describe fórmulas,
parámetros PROVISIONAL, tracker de velas de 30 min y pruebas.

## 11. Comandos para validar en local

```bash
dotnet build AIScenarios/AIScenarios.csproj -c Release
dotnet build AIScenarios/tests/AIScenarios.Tests/AIScenarios.Tests.csproj -c Release
dotnet AIScenarios/tests/AIScenarios.Tests/bin/Release/net10.0/AIScenarios.Tests.dll
git diff -- SessionIntelligence/src SessionIntelligence/tests SessionIntelligence/dist
```

Los proyectos de prueba son ejecutables de consola: se ejecutan con `dotnet run` o
con el DLL, no con `dotnet test`.
