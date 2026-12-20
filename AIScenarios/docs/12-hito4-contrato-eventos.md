# 12 — Hito 4 (Fase 2): contrato JSON de eventos para la IA

**Fecha:** 2026-12-20
**Rama:** `feat/ai-scenarios-fase2`.
**Alcance:** último bloque de código del plan de Fase 2 (§5): `EventContract`, solo
tipos y serialización del contrato JSON de lectura para el motor de IA. Sin cliente
HTTP, sin llamadas a IA y sin validación de la respuesta (Fase 6). No inicia la Fase 3
(motores de contexto/escenarios). No se tocó `SessionIntelligence/src`, `tests` ni
`dist`.

## 1. Archivos añadidos o cambiados

| Archivo | Responsabilidad |
|---|---|
| `AIScenarios/src/Events/EventContract.cs` | DTO del evento de entrada (`ai-scenarios.event.v1`) y de la respuesta esperada (`ai-scenarios.reasoning.v1`), tipos de disparador y versiones de esquema. |
| `AIScenarios/src/Events/EventContractJson.cs` | Serialización JSON canónica: orden fijo de claves, cultura invariante, decimales como texto exacto, UTF-8 sin BOM y salto `\n`. |
| `AIScenarios/src/Events/EventContractBuilder.cs` | Construye el evento desde `SessionSnapshot`, `SessionSpec`, `DataQualityReport` y `OrderFlowBar`. No inventa niveles ni reglas. |
| `AIScenarios/tests/AIScenarios.Tests/EventContractChecks.cs` | 33 comprobaciones del contrato con datos sintéticos. |
| `AIScenarios/tests/AIScenarios.Tests/AIScenarios.Tests.csproj` | Enlaza `src/Events/*.cs`. |
| `AIScenarios/tests/AIScenarios.Tests/Program.cs` | Llama a `EventContractChecks.Run()`. |

## 2. Decisiones del contrato

- **Evento de entrada:** `schemaVersion`, `eventId`, `sequence`, `occurredAtUtc`,
  `newYorkTime`, `instrument`, `timeframes`, `barIndex`, `trigger`, `dataQuality`,
  `context`, `probabilities`, `scenarios`, `entries`, `orderFlowMetrics` y
  `traceability`, en el orden del plan §5.2.
- **`eventId` determinista:** `evt-<yyyyMMdd>-<HHmmss>-<secuencia 4 dígitos>` con la
  hora de Nueva York. Mismo estado y misma secuencia → mismo id y mismo JSON.
  Sin hora (snapshot vacío): `evt-00000000-000000-<secuencia>`.
- **Horas:** `newYorkTime` con desplazamiento real de Nueva York (`-05:00` o `-04:00`
  según horario de verano) y `occurredAtUtc` en UTC con sufijo `Z`.
- **Decimales:** texto con cultura invariante; se conserva el valor exacto del
  snapshot. El porcentaje de área de valor es entero: 68 en producción, con fuente
  `AIScenariosSpec`.
- **Probabilidades:** texto original de `ProbabilityEngine.Build`, nunca convertido
  en probabilidad de ganar. P-09 se marca `official: false` con la fuente ya
  documentada (`estimado / pendiente de Sesión 3 Parte 2`) y `ruleIds` `P-09`,
  `AMB-05`. El Core no expone marca de oficial ni condición para el resto: quedan
  `official: null` y `condition: null`, con fuente
  `SessionIntelligence.Core.ProbabilityEngine`. No se rellenan con suposiciones.
- **Order Flow:** `informativeOnly: true` siempre; delta, Bid y Ask de la barra y
  delta acumulado opcional. Si no hay order flow, los valores son `null` (no cero) y
  `dataQuality` lleva `NO_ORDER_FLOW`. Si solo hay datos por nivel, la barra queda
  `null` y `orderFlowAvailable` es verdadero.
- **Datos ausentes:** niveles no formados, hueco inexistente o perfiles ausentes se
  escriben `null`; los campos de rango vacío quedan `null` y el hueco como `NONE`.
  El inventario OVN queda `null` porque su clasificador es de Fase 3; la trazabilidad
  lo dice explícitamente (`NO DISPONIBLE`).
- **Scenarios y entries:** `scenarios: []`, `entries.levelA: []`,
  `entries.levelB: null` y `entries.noTradeReason: "WAIT / NO TRADE: sin setup
  confirmado"`. No se inventan escenarios hasta la Fase 4/5.
- **Trazabilidad:** `snapshotBar`, `ruleIds` (disparador + hechos, sin duplicados) y
  `fieldSources` que apunta cada campo a su origen real (`SessionSnapshot.*`,
  `SessionSpec.*`, `DataQualityReport`, `OrderFlowBar`, `ProbabilityEngine.Build`).
- **Disparadores:** los seis tipos del plan §5.4 (`SESSION_EVENT`, `LEVEL_EVENT`,
  `STRUCTURE_CHANGE`, `SCENARIO_EVENT`, `DATA_QUALITY_EVENT`, `USER_REQUEST`); un tipo
  desconocido lanza `ArgumentException`.
- **Respuesta de IA:** DTO y serialización `ai-scenarios.reasoning.v1` con `summary`,
  escenario principal/alternativo, confirmaciones pendientes, invalidación,
  `whatChanged`, citas y `rejectedReason`. La validación de contenido (números,
  reglas, campos citados) queda para la Fase 6.

## 3. Comprobaciones nuevas (33)

- Determinismo del JSON y del `eventId`; sin BOM; saltos `\n`; UTF-8.
- Cabecera, `timeframes`, hora NY con horario de verano y UTC; disparador con reglas.
- Calidad de datos sana (`OK`, sin banderas) y con order flow ausente (`WARNING` +
  `NO_ORDER_FLOW`).
- Área de valor 68 % con fuente; niveles, rangos, hueco y OVN coinciden con el
  snapshot y se serializan como texto; inventario OVN `null`.
- Probabilidades: P-09 conserva texto, marca de no oficial y fuente; resto con
  `official`/`condition` `null` y texto del motor; sin lenguaje de probabilidad de
  ganar.
- Order Flow: `informativeOnly: true`, valores de barra y delta acumulado; ausente en
  `null`; solo por nivel con barra en `null`.
- Snapshot vacío: `eventId` placeholder, niveles `null`, sin probabilidades, estado
  `UNAVAILABLE` con `NO_DATA`, sin inventar nada.
- Hechos con texto, booleano y decimal; trazabilidad con reglas únicas y fuentes.
- Respuesta de IA: esquema, resumen, citas y determinismo.
- Seis disparadores conocidos y rechazo de uno desconocido.

## 4. Verificación ejecutada

| Comprobación | Resultado |
|---|---|
| `dotnet build AIScenarios/AIScenarios.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet build DeepTradesOrderFlow.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests -c Release` | `passed: 475, failed: 0` |
| `dotnet run --project AIScenarios/tests/AIScenarios.Tests -c Release` | `passed: 253, failed: 0` (220 anteriores + 33 nuevos) |
| `git diff -- SessionIntelligence/src SessionIntelligence/tests SessionIntelligence/dist` | vacío |

## 5. Comandos para validar en local

```bash
dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release
dotnet build DeepTradesOrderFlow.csproj -c Release
dotnet build AIScenarios/AIScenarios.csproj -c Release
dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests -c Release
dotnet run --project AIScenarios/tests/AIScenarios.Tests -c Release
git diff -- SessionIntelligence/src SessionIntelligence/tests SessionIntelligence/dist
```

Si `dotnet` no encuentra el SDK, usar `C:\Users\elsa_\.dotnet\dotnet.exe`. Los
proyectos de prueba son ejecutables de consola: se ejecutan con `dotnet run`, no con
`dotnet test`.

## 6. Pendiente (no implementado)

- Históricos de 10 días de NQ (Issue #1). El volcado del modo diagnóstico en un
  gráfico real de ATAS ya se hizo el 2026-12-19 (ver `08-hito2-diagnostico-atas.md`).
  Siguen pendientes en ATAS la validación de `Bid`/`Ask`/`Delta` reales (Order Flow,
  Issue #3) y el volcado JSON canónico de `ParitySnapshotWriter`; el volcado
  diagnóstico no incluye esos datos.
- Cliente HTTP y motor de IA, validación de respuestas y trazabilidad de citas
  (Fase 6).
- Motores de contexto, escenarios y entradas (Fases 3 a 5).
- Clasificador de inventario OVN (Fase 3) para completar `context.overnight.inventory`.
