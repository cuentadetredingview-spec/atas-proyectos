# 09 — Hito 2 (Fase 2): capa de datos

**Fecha:** 2026-12-19
**Rama:** `feat/ai-scenarios-fase2`.
**Alcance:** capa de datos del Hito 2 con interfaz limpia y fixtures sintéticos de
Bid/Ask/Delta. La otra parte del Hito 2 en la rama (modo diagnóstico para el volcado
real en ATAS, commit `b5d7737`) está en `08-hito2-diagnostico-atas.md`. No incluye
el Hito 3 (ParitySnapshotWriter, paridad completa contra el DLL original, informe
68 % vs 70 %) ni el contrato de eventos.

## 1. Archivos añadidos o cambiados

| Archivo | Responsabilidad |
|---|---|
| `AIScenarios/src/Market/RawBar.cs` | `RawBar` y `RawPriceLevel`: barra cruda sin tipos de ATAS. Incluye OHLC, volumen, `Bid`/`Ask`/`Delta` y niveles con `Ask`/`Bid` en diferido (`Levels`). |
| `AIScenarios/src/Market/ICandleSource.cs` | Interfaz `Count` + `TryGetBar(index)` para leer barras. En producción la implementa el adaptador de ATAS; en pruebas una lista falsa. |
| `AIScenarios/src/Market/AtasCandleReader.cs` | Guardas iguales a `TryReadCandle` del original: índice en rango, captura de excepciones de la fuente, barra nula o sin hora se descartan. Sin tipos de ATAS. |
| `AIScenarios/src/Market/Atas/AtasCandleSource.cs` | Adaptador ATAS: llama a `GetCandle`, copia OHLC, volumen, `Bid`/`Ask`/`Delta` y los niveles con `Ask`/`Bid` (`Price > 0`). Solo lo compila el proyecto del indicador. |
| `AIScenarios/src/Market/SessionCandleFactory.cs` | Mapeo `RawBar` → `SessionCandle` idéntico al original: mismos campos, niveles en diferido y filtro `Price > 0` y `Volume > 0`. **No pasa `Bid`/`Ask`/`Delta` al Core.** |
| `AIScenarios/src/Market/OrderFlowBar.cs` | `OrderFlowBar` y `OrderFlowLevel`: guarda `Bid`, `Ask`, `Delta` y `Ask`/`Bid` por precio (`Price > 0`). `IsAvailable` es verdadero si hay algún valor de barra distinto de cero o algún nivel con `Ask`/`Bid` positivo; si todo es cero queda no disponible (caso del Issue #3). |
| `AIScenarios/src/Market/DataQuality.cs` | `DataQuality.Evaluate`: devuelve estado (`Ok`, `Warning`, `Unavailable`), banderas y los campos `HasData`, `SessionsValid`, `StructureReliable`, `HasVolumeProfile`, `OrderFlowAvailable`, `Stale`, `SessionClosed`. |
| `AIScenarios/src/AIScenariosIndicator.cs` | Usa `AtasCandleReader` + `AtasCandleSource`, `SessionCandleFactory`, `OrderFlowBar` y `DataQuality`, y conserva el modo diagnóstico (`DebugMode`). Expone `Snapshot`, `OrderFlow` y `Quality` en solo lectura. |
| `AIScenarios/tests/AIScenarios.Tests/AIScenarios.Tests.csproj` | Enlaza la capa de datos sin ATAS (`src/Market/*.cs`); excluye el adaptador `Market/Atas`. |
| `AIScenarios/tests/AIScenarios.Tests/MarketDataChecks.cs` | Comprobaciones de la capa de datos con fixtures sintéticos. |
| `AIScenarios/tests/AIScenarios.Tests/Program.cs` | Llama a `MarketDataChecks.Run()` y comparte `Check` y `SnapshotDiffs`. |

## 2. Reglas de la capa de datos

- **Paridad del puente:** `SessionCandleFactory` hace el mismo mapeo que
  `ToSessionCandle` + `MapLevels` del original. Los niveles se calculan solo cuando
  el Core los pide.
- **Order Flow separado:** `Bid`/`Ask`/`Delta` y `Ask`/`Bid` por nivel viven solo en
  `OrderFlowBar`. El `SessionCandle` que recibe el Core no los contiene.
- **Sin order flow:** si la conexión devuelve ceros, `OrderFlowBar.IsAvailable` es
  `false` y `DataQuality` añade `NO_ORDER_FLOW` con estado `Warning`; el Core y la
  paridad no se rompen.
- **Banderas de calidad:** `NO_DATA`, `SESSIONS_INVALID`, `TIMEFRAME_TOO_LARGE`,
  `STALE_BAR`, `NO_VOLUME_PROFILE`, `NO_ORDER_FLOW`.
  - `Unavailable` si no hay datos o las sesiones son inválidas.
  - `Warning` si hay alguna bandera.
  - `Ok` sin banderas.
- **Barra vieja:** `STALE_BAR` solo se evalúa con mercado abierto, cuando se pasa la
  hora actual de Nueva York y la última barra supera `staleAfterMinutes`
  (configurable, valor operativo por defecto 5; no es regla del curso).
- **Sin cambios al original:** no se tocó `SessionIntelligence/src`, `tests` ni
  `dist`. El parámetro provisional de P-19 sigue en `AIScenariosSpec` sin aplicarse
  al Core.

## 3. Fixtures sintéticos y comprobaciones

- **Fábrica de velas:** copia de campos, niveles en diferido, filtro de precio y
  volumen y lista vacía cuando no hay niveles.
- **Order Flow:** captura de `Bid`/`Ask`/`Delta`, niveles con `Ask`/`Bid`, delta
  negativo, y detección de no disponible cuando todo es cero.
- **Lector:** índice negativo, índice fuera de rango, barra nula, barra sin hora,
  excepción de la fuente capturada y barra válida.
- **Calidad de datos con una sesión sintética completa** (OVN con perfil, 5 velas
  RTH de 30 min, `Bid=120`, `Ask=150`, `Delta=30` y niveles con `Ask=3`, `Bid=2`):
  - sesión sana: `Ok` sin banderas y order flow disponible;
  - sin order flow: `Warning` + `NO_ORDER_FLOW`;
  - sin perfil de volumen: `Warning` + `NO_VOLUME_PROFILE`;
  - velas de 60 min: `Warning` + `TIMEFRAME_TOO_LARGE`;
  - sesiones inválidas: `Unavailable` + `SESSIONS_INVALID` + `NO_DATA`;
  - barra vieja: `STALE_BAR`; barra reciente o umbral mayor: sin `STALE_BAR`;
  - mercado cerrado: `SessionClosed`, sin `STALE_BAR`, estado `Ok`;
  - snapshot nulo: `Unavailable` + `NO_DATA`.
- **Aislamiento del Core:** dos sesiones idénticas con y sin `Bid`/`Ask`/`Delta`
  producen exactamente el mismo `SessionSnapshot` (0 diferencias).

## 4. Verificación ejecutada

| Comprobación | Resultado |
|---|---|
| `dotnet build AIScenarios/AIScenarios.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet build DeepTradesOrderFlow.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests -c Release` | `passed: 475, failed: 0` |
| `dotnet run --project AIScenarios/tests/AIScenarios.Tests -c Release` | `passed: 146, failed: 0` (93 del Hito 1 + 14 del modo diagnóstico + 39 de la capa de datos) |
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

Los proyectos de prueba son ejecutables de consola: se ejecutan con `dotnet run`,
no con `dotnet test`. Si `dotnet` no encuentra el SDK, usar
`C:\Users\elsa_\.dotnet\dotnet.exe`.

## 6. Pendiente para el Hito 3 (no implementado)

- `ParitySnapshotWriter` con JSON canónico e invariante.
- Paridad completa contra el DLL original (plan A con alias o plan B con dos
  ejecutables) y juegos sintéticos ampliados.
- Informe de diferencias 68 % vs 70 % con perfiles de volumen más ricos.
- Contrato de eventos `EventContract` (Hito 5 según el plan).
- Validación real de `Bid`/`Ask`/`Delta` en ATAS (Issue #3), pendiente del
  colaborador; la interfaz ya tolera valores en cero.
