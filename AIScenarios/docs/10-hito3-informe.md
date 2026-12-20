# 10 — Hito 3 (Fase 2): paridad completa y volcado canónico

**Fecha:** 2026-12-19
**Rama:** `feat/ai-scenarios-fase2`.
**Alcance:** Hito 3 del plan de Fase 2: `ParitySnapshotWriter`, paridad completa contra
el DLL original (`SessionIntelligence/dist/SessionIntelligence.dll`), juegos
sintéticos ampliados y ejecución del arnés. No incluye el Hito 4 (motores de contexto
y escenarios), el contrato de eventos `EventContract` ni la prueba con gráfico real de
ATAS. No se tocó `SessionIntelligence/src`, `tests` ni `dist`.

## 1. Archivos añadidos o cambiados

| Archivo | Responsabilidad |
|---|---|
| `AIScenarios/src/Diagnostics/ParitySnapshotWriter.cs` | Volcado JSON canónico e invariante de `SessionSnapshot`, targets, probabilidades, proyecciones y dashboard. |
| `AIScenarios/tests/AIScenarios.Tests/ParityChecks.cs` | Comprobaciones del Hito 3: escritor, paridad contra el DLL original, retick, cobertura de fixtures e informe 68 % vs 70 %. |
| `AIScenarios/tests/AIScenarios.Tests/AIScenarios.Tests.csproj` | Referencia al DLL original con alias `Original`; `CA1416` silenciado porque el DLL original lleva el atributo de plataforma de ATAS/WinForms. |
| `AIScenarios/tests/AIScenarios.Tests/Program.cs` | Llama a `ParityChecks.Run()` y comparte `AllFixtures` y `Fixture`. |
| `AIScenarios/docs/11-informe-diferencias-68-70.md` | Informe de diferencias esperadas entre el perfil de producción (68 %) y el original (70 %). |

## 2. Volcado canónico (`ParitySnapshotWriter`)

- `Write(snapshot, spec, barIndex, tickSize, instrument)`: construye los targets
  (`TargetEngine.Build` con objetivos manuales vacíos, `BuildLevels` y
  `BuildExtensions`), `ProbabilityEngine.Build`, `ProjectionEngine.Build` y
  `DashboardBuilder.Build` (opciones por defecto, instrumento `NQ`), y los serializa.
- `Compose(...)`: serializa salidas ya construidas por cualquier ensamblado del Core
  (el enlazado o el DLL original) con el mismo formato, para comparar los textos
  carácter por carácter.
- `Serialize(...)`: útil para comparar un bloque o una lista suelta.
- Formato:
  - Claves superiores fijas: `schemaVersion` (`ai-scenarios.parity.v1`), `barIndex`,
    `instrument`, `snapshot`, `targets`, `probabilities`, `projections`, `dashboard`.
  - Propiedades internas ordenadas alfabéticamente (ordinal).
  - Decimales como texto invariante `G29`; `double` como `G17`; fechas `DateTime` y
    `DateOnly` en formato `O`; `TimeSpan` en formato `c`; enums por su nombre.
  - `SessionRange` se escribe campo a campo (incluidos `Size` y `Midpoint`) porque
    sus datos son campos públicos, no propiedades.
  - `Utf8JsonWriter` con sangría y salto `\n` fijo.
- Comprobado: misma entrada → mismo texto; texto idéntico con cultura `es-ES`;
  snapshot vacío escribe sin error y conserva `null` (no inventa niveles).
- Integración en ATAS (2026-12-19): `AIScenariosIndicator` escribe el JSON de la
  última barra con `ParityDumpEnabled` / `ParityDumpPath` y `ParityDumpWriter`
  (4 comprobaciones nuevas en el arnés). Probado en `ecenariosmnq` (MNQ 1m) con
  el MCP; resultado en `08-hito2-diagnostico-atas.md`.

## 3. Paridad contra el DLL original (plan A)

Se ejecutó el plan A: el arnés referencia
`SessionIntelligence/dist/SessionIntelligence.dll` (versión 1.6.2.0) con alias C#
`Original`. No hizo falta el plan B (dos ejecutables).

Para cada fixture y cada barra:

1. Motor original con `Original::SessionIntelligence.Core.SessionEngine` y
   `SessionSpec.Default` (70 %).
2. Motor actual con el Core enlazado y `SessionSpec.Default` (70 %).
3. Ambos producen el volcado completo con `ParitySnapshotWriter`; se comparan los
   textos completos. Un fallo imprime barra, línea, valor original y valor actual.

**Resultado:** 29 fixtures, 210 comprobaciones de barra, 0 diferencias y 0 fixtures
fallidos. Incluye `SessionSnapshot` (todos sus campos públicos, rangos, perfiles,
gap, apertura, OTF, fase, tipo de día y barras de toque/ruptura), targets,
probabilidades, proyecciones y dashboard.

**Retick:** en `OTF-Down` se reaplica la barra en curso con otro cierre, máximo,
mínimo y volumen. Original y actual dan 0 diferencias. Un segundo retick idéntico
produce el mismo volcado (actualización repetible).

## 4. Juegos sintéticos

Se conservan los 11 fixtures del Hito 1 (8 de P-18/P-19, OTF dentro del IB, ruptura
fallida del IB y perfil OVN) y se añaden 18:

| Fixture | Qué cubre |
|---|---|
| `Rollover-OVN-RTH` | Cambio de día, OVN con perfil y RTH siguiente. |
| `Opening-Inside` / `Opening-AboveRange` / `Opening-BelowRange` | Apertura dentro, por encima y por debajo del RTH previo. |
| `Opening-Closed` | Barra en ventana cerrada, sin apertura. |
| `Gap-Up-Half` / `Gap-Down` | Hueco alcista y bajista que alcanza el Half GAP. |
| `OpenDriveUp` / `OpenDriveDown` | Los dos tipos Open Drive. |
| `OrrUp` / `OrrDown` | Los dos tipos Open Rejection Reverse. |
| `OpenAuction` | Primera vela de 30 min con rango 90–120. |
| `NormalVariation` | IB normal con apertura direccional y exceso de apertura. |
| `Balance` | Barra interior: fase Balance con rango de dos velas. |
| `OTF-Down` | One Time Framing bajista y fase TrendDown. |
| `Holiday` | Sesión de cierre temprano (2026-07-03) ignorada como referencia; el RTH previo queda en 2026-06-30. |
| `Chart60m` | Gráfico de 60 minutos (`BarMinutes = 60`). |
| `RichProfile` | Perfiles de volumen ricos en RTH previo, OVN y RTH actual (disparan la diferencia 68 % vs 70 %). |

Cada fixture nuevo tiene una comprobación de que de verdad ejercita el caso (tipo de
apertura, localización, gap, fase, OTF, festivo, 60 min o perfil).

## 5. Verificación ejecutada

| Comprobación | Resultado |
|---|---|
| `dotnet build AIScenarios/AIScenarios.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet build DeepTradesOrderFlow.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests -c Release` | `passed: 475, failed: 0` |
| `dotnet run --project AIScenarios/tests/AIScenarios.Tests -c Release` | `passed: 220, failed: 0` (146 anteriores + 74 nuevos) |
| Paridad 70 % contra el DLL original | 29 fixtures, 210 barras, 0 diferencias |
| `git diff -- SessionIntelligence/src SessionIntelligence/tests SessionIntelligence/dist` | vacío |

Los 74 checks nuevos son: 4 del escritor, 29 de paridad con el DLL original (uno por
fixture), 2 de retick, 36 de presencia y cobertura de fixtures y 3 del informe
68 % vs 70 %.

## 6. Comandos para validar en local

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

## 7. Pendiente (no implementado en este hito)

- Históricos de 10 días de NQ (Issue #1) para repetir la paridad con datos reales.
- Prueba del volcado real en ATAS: el modo diagnóstico y el volcado JSON
  canónico ya se probaron el 2026-12-19 (`08-hito2-diagnostico-atas.md`); sigue
  pendiente validar `Bid`/`Ask`/`Delta` reales (Order Flow, Issue #3).
- Contrato de eventos `EventContract` y motores (Hito 4 en adelante).
- Revisión del informe de diferencias `11-informe-diferencias-68-70.md`.
