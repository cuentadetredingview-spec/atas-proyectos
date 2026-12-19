# 06 — Plan técnico de Fase 2

**Estado:** propuesta. **No se escribe código de Fase 2 hasta que el responsable
confirme el merge del PR de la Fase 1.**

## 1. Objetivo de la Fase 2

Crear el proyecto independiente `AIScenarios`, su capa de datos de ATAS y la prueba de
paridad exacta contra `SessionIntelligence`. Fuera de la Fase 2: contexto interpretado
(Fase 3), escenarios (Fase 4), entradas (Fase 5), llamadas a IA (Fase 6) y dibujo
(Fase 7).

Reglas fijas:

- `SessionIntelligence/src/` se enlaza como código fuente de solo lectura. No se
  edita, no se copia y no se incluyen `src/Chart/` ni `SessionIntelligenceIndicator.cs`.
- La capa de datos no pasa `Bid`/`Ask`/`Delta` al `SessionCandle` del Core: esos datos
  van a una capa propia para no alterar la paridad.
- AI SCENARIOS usa su propia configuración con Área de Valor al 68 %; la paridad se
  prueba con 70 % (ver `05-material-pendiente.md`).
- La excepción P-19 usa el umbral provisional configurable de rango RTH previo
  ≤ 150 puntos (144.75 puntos es el ejemplo del curso; ver `05` §2.7). Esa excepción
  vive en la capa de AI SCENARIOS y no modifica el Core.
- La regla del 50 % se detecta intravela (primera vela de 30 min y validación de
  liquidaciones de cierre); el criterio por velas cerradas es solo fallback degradado
  (ver `05` §2.5).
- Exceso y Poor High/Low son mutuamente excluyentes: 0 ticks es Poor, nunca exceso
  (ver `05` §2.3 y §2.5).

## 2. Estructura del proyecto

```text
AIScenarios/
├── AIScenarios.csproj
├── src/
│   ├── AIScenariosIndicator.cs        # Indicador ATAS; sin lógica de reglas
│   ├── AIScenariosSpec.cs             # 68 % por defecto + parámetros propios
│   ├── Market/
│   │   ├── AtasCandleReader.cs        # GetCandle con guardas, igual que el original
│   │   ├── SessionCandleFactory.cs    # Mismo mapeo SessionCandle que el original
│   │   ├── OrderFlowBar.cs            # Bid/Ask/Delta y niveles Ask/Bid por precio
│   │   └── DataQuality.cs             # stale, temporalidad, sesión, volumen
│   ├── Events/
│   │   └── EventContract.cs           # DTO del contrato JSON (sin llamadas a IA)
│   └── Diagnostics/
│       └── ParitySnapshotWriter.cs    # Volcado determinista para diagnóstico
├── tests/
│   ├── AIScenarios.Tests/
│   │   ├── AIScenarios.Tests.csproj
│   │   └── Program.cs                 # Arnes de paridad y pruebas
│   └── data/                          # CSV históricos (Issue #1)
└── docs/
```

### `AIScenarios.csproj`

- `TargetFramework`: `net10.0-windows`; `OutputType`: `Library`; `UseWindowsForms`:
  `true`; `Nullable` y `ImplicitUsings` activos; `Version` propia; referencia a las
  mismas DLL de ATAS que el original (ruta `ATAS_HOME` con las mismas alternativas).
- Enlace de Core, sin copia:
  ```xml
  <Compile Include="..\SessionIntelligence\src\Core\*.cs"
           Link="LinkedCore\%(Filename)%(Extension)" />
  ```
- Excluir `tests\**` de la compilación del indicador, como hace el proyecto original.
- **Exclusión en la raíz:** añadir `AIScenarios\**` a `Compile Remove` y `None Remove`
  en `DeepTradesOrderFlow.csproj`. Sin eso, el proyecto de la raíz recogería los
  archivos de `AIScenarios` y fallaría. No es el indicador original.

### Clases de la Fase 2

| Archivo | Responsabilidad |
|---|---|
| `AIScenariosIndicator.cs` | Mínimo: ajustes, `OnCalculate`, `OnInitialize`, `DataSeries`. Lee cada barra con `AtasCandleReader`, alimenta el `SessionEngine` enlazado y reconstruye desde la barra 0 si el motor es `null`. Sin panel ni dibujo todavía |
| `AIScenariosSpec.cs` | Convierte los ajustes en `SessionSpec` con `ValueAreaPercent = 68` por defecto. Método `Parity()` que devuelve el mismo `SessionSpec` que el original (70 %) solo para pruebas |
| `AtasCandleReader.cs` | Envoltorio de `GetCandle(bar)` con las mismas guardas del original: índice en rango, `Time` válido, `try/catch`. Devuelve el `SessionCandle` y un `OrderFlowBar` |
| `SessionCandleFactory.cs` | Mapeo idéntico a `ToSessionCandle` + `MapLevels` del original: `Time`, `Open`, `High`, `Low`, `Close`, `Volume`, niveles solo con `Price > 0` y `Volume > 0` |
| `OrderFlowBar.cs` | Guarda `Bid`, `Ask`, `Delta` y, si existen, `Ask`/`Bid` por precio. No se pasa al Core |
| `DataQuality.cs` | Marca `HasData`, `SessionsValid`, `OpeningContextReliable`, temporalidad insuficiente, barra vieja con mercado abierto y ausencia de volumen por precio o de order flow |
| `EventContract.cs` | Solo tipos y serialización del contrato JSON de la sección 5. Sin cliente HTTP todavía |
| `ParitySnapshotWriter.cs` | Serializa en JSON canónico e invariante el `SessionSnapshot`, targets, proyecciones, probabilidades y dashboard para comparar |

## 3. Capa de datos

Por cada barra:

1. `IndicatorCandle candle = GetCandle(bar)` (con guardas).
2. `SessionCandle sc = SessionCandleFactory.From(candle)`. Se conserva el mismo orden
   de campos y el mismo filtro de niveles que el original.
3. `engine.Apply(sc, bar)` sobre el `SessionEngine` enlazado.
4. Aparte, `OrderFlowBar` guarda `candle.Bid`, `candle.Ask`, `candle.Delta` y los
   niveles `PriceVolumeInfo.Ask/Bid` con `Price > 0`. Si la conexión devuelve ceros,
   se marca `orderFlowAvailable = false`; no se rompe nada.
5. En `OnCalculate` repetido para la barra en curso se usa el mismo camino que el
   original (el motor restaura el estado previo a esa barra). Si `GetCandle` falla, el
   motor queda `null` y la barra siguiente reconstruye desde 0..bar-1.

La ventana de sesiones, festivos y horarios usa exactamente `SessionSpec` del Core con
los ajustes de AI SCENARIOS. La hora sigue el modo `TimeBase` del original (UTC por
defecto).

## 4. Estrategia para comprobar igualdad exacta

### 4.1 Paridad de fuentes y compilación

- Un solo origen: el `.csproj` enlaza `SessionIntelligence/src/Core/*.cs` y no existe
  copia local de esos archivos.
- Comprobación obligatoria antes de cada commit de Fase 2:
  ```bash
  git diff -- SessionIntelligence/src SessionIntelligence/tests SessionIntelligence/dist
  ```
  debe salir vacío.
- Compilar los tres proyectos en la máquina con .NET SDK y ATAS:
  ```bash
  dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release
  dotnet build DeepTradesOrderFlow.csproj -c Release
  dotnet build AIScenarios/AIScenarios.csproj -c Release
  ```
- Añadir la referencia a `AIScenarios` en el README raíz solo cuando exista el
  proyecto y compile.

### 4.2 Paridad del Core (0 diferencias)

El proyecto de pruebas de AI SCENARIOS compara dos ensamblados con los mismos tipos
`SessionIntelligence.Core` usando alias de C# (`extern alias`):

- **Original:** `SessionIntelligence/dist/SessionIntelligence.dll` (1.6.2.0, construida
  desde `c25e063`), alias `Original`.
- **AI SCENARIOS:** `AIScenarios.csproj`, alias `Current`.

Si la carga del DLL original falla por dependencias de ATAS en una máquina sin ATAS,
se usa el plan B: dos ejecutables separados que enlazan cada uno el mismo
`src/Core` (el original desde el proyecto original y el actual desde `AIScenarios`) y
se comparan sus volcados JSON canónicos.

Para cada barra de entrada se ejecutan ambos motores y se comparan:

- todos los campos públicos de `SessionSnapshot` (rangos, niveles, perfiles, GAP,
  apertura, tipo de apertura, OTF, fase, tipo de día, barras de toque/ruptura);
- `TargetEngine.Build`, `BuildLevels` y `BuildExtensions`;
- `ProjectionEngine.Build` (incluidos estados y notas);
- `ProbabilityEngine.Build` (texto, estado y tono);
- texto de `DashboardBuilder.Build`.

Cada salida se serializa con orden de propiedades fijo, cultura invariante y
decimales sin redondeo. Un fallo imprime barra, campo, valor original y valor actual.

**Juegos de entrada:**

1. Sintéticos: rollover de sesión, OVN/RTH, apertura dentro/fuera/apagada, GAP y Half
   GAP, todos los tipos de apertura, OTF alcista/bajista, balance, Normal Day, Normal
   Variation, festivo, gráfico de 60 min y retick de la barra en curso.
2. Históricos: los 10 días de NQ del Issue #1 en `AIScenarios/tests/data/`, cuando
   estén disponibles.

**Criterio de aceptación:** 0 diferencias en todos los campos con el perfil de paridad
(VA 70 %, demás parámetros iguales al original). Además, las 475 pruebas originales
siguen en verde en la máquina del responsable:
`dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests`.

**Pruebas de diagnóstico (solo registran y comparan; no cambian el original):**

1. **P-18 (`TEST PH/PL`, 76 %):** casos con PH tocado solo, PL tocado solo, ambos
   tocados y ninguno; con sesión RTH previa amplia (250–300 pts) y estrecha
   (≤ 150 pts, umbral provisional de P-19; referencia 144.75 pts del curso). Registra
   el estado de P-18 (`CUMPLIDO` / `PENDIENTE`), la aparición de P-19 y si se activa
   la excepción de sesión previa estrecha. Compara original y AI SCENARIOS: toda
   diferencia en el perfil 70 % se documenta como hallazgo; no se corrige el Core.
2. **OTF y Fase de Mercado en 30 minutos durante rangos dentro del IB:** secuencias de
   velas de 30 min que se mueven dentro del rango del IB (consolidación, inside bars,
   rupturas fallidas que vuelven dentro del IB). Registra `OpeningType`,
   `OtfDirection`/`OtfCount`, `Phase`, `BalanceHigh`/`BalanceLow` y `NormalVariation`.
   Comprueba que original y AI SCENARIOS coinciden y documenta si el Core actual marca
   OTF o fase de tendencia dentro del IB; ese comportamiento se documenta sin alterar
   el Core.

### 4.3 Paridad del puente de datos

- El mapeo `IndicatorCandle` → `SessionCandle` debe ser línea por línea equivalente al
  original (`ToSessionCandle` + `MapLevels`). Una prueba con barras de prueba y un
  volcado en modo diagnóstico de ATAS comprueba que los campos coinciden.
- El modo diagnóstico de AI SCENARIOS (solo para pruebas) escribe una línea por barra
  con hora NY y niveles clave. Se compara con el panel de Session Intelligence en la
  misma hora NY, como ya prevé `03-integracion-atas.md`.
- `Bid`/`Ask`/`Delta` se comprueban por separado con el Issue #3 y **no** se comparan
  contra el original porque el original no los usa.

### 4.4 Diferencia esperada 68 % vs 70 %

- Ejecución A: perfil de paridad (70 %) → 0 diferencias.
- Ejecución B: `ValueAreaPercent = 68` frente al original (70 %) → se genera un
  informe de diferencias con los campos afectados (POC/VAH/VAL OVN, RTH y día previo,
  forma OVN, OPEN TYPE si cambia por VAH/VAL previos, y proyecciones derivadas).
- El informe se guarda en la documentación de la Fase 2 como diferencia esperada. No
  es un fallo de paridad y no se corrige cambiando el original.

### 4.5 Criterios de aceptación de Fase 2

- Los tres proyectos compilan en Release con 0 errores y 0 avisos.
- 0 diferencias de paridad con el perfil de 70 % sobre sintéticos y, si están, los 10
  días históricos.
- Las 475 pruebas del original pasan sin cambios.
- El informe de diferencias 68 % vs 70 % existe y está revisado.
- No hay cambios en `SessionIntelligence/src`, `SessionIntelligence/tests` ni
  `SessionIntelligence/dist` (solo el documento `docs/01` de este PR).
- La capa de order flow expone disponibilidad y valores sin afectar al Core.

## 5. Contrato JSON de eventos para la IA

Es un contrato de **entrada de solo lectura** para el motor de IA. La IA no calcula
precios, niveles ni probabilidades: interpreta lo que ya decidieron las reglas.

### 5.1 Principios

- Un evento se emite solo cuando cambia algo relevante (nivel, rango, apertura, fase,
  OTF, escenario, confirmación, invalidación, calidad) o cuando el usuario lo pide.
  No se envía tick a tick.
- El evento es determinista e idempotente: mismo estado → mismo `eventId`.
- Todos los precios y cifras salen del motor de reglas y llevan su fuente o ID.
- Los porcentajes se envían como texto original, con `official` y
  `source`. Nunca se convierten en probabilidad de ganar.
- Los datos sin regla (order flow, aceptación, HVN/LVN) llevan
  `informativeOnly: true` y no pueden activar estados.
- Los decimales se serializan como texto con formato invariante para no perder
  precisión.

### 5.2 Evento de entrada (ejemplo)

```json
{
  "schemaVersion": "ai-scenarios.event.v1",
  "eventId": "evt-20261219-103000-0007",
  "sequence": 7,
  "occurredAtUtc": "2026-12-19T15:30:00Z",
  "newYorkTime": "2026-12-19T10:30:00-05:00",
  "instrument": "NQ",
  "timeframes": { "structure": "30m", "movement": "5m", "execution": "1m" },
  "barIndex": 412,
  "trigger": {
    "type": "RANGE_CLOSED",
    "ruleIds": ["S-02", "P-16"],
    "summary": "Cierra el IB (09:30-10:30 NY)"
  },
  "dataQuality": {
    "status": "OK",
    "flags": [],
    "sessionsValid": true,
    "structureReliable": true,
    "hasVolumeProfile": true,
    "orderFlowAvailable": true
  },
  "context": {
    "phase": "UNDETERMINED",
    "opening": { "type": "OPEN_DRIVE_UP", "location": "INSIDE_PREV" },
    "overnight": {
      "high": "25120.25",
      "low": "24980.00",
      "poc": "25040.00",
      "vah": "25090.00",
      "val": "25000.00",
      "sizePoints": "140.25",
      "inventory": "IMBALANCE_BULLISH",
      "inventorySource": "AIScenarios.OvnInventoryClassifier"
    },
    "ranges": {
      "ib": { "high": "25110.50", "low": "24990.25", "sizePoints": "120.25" },
      "orb": { "high": "25095.00", "low": "25010.00", "sizePoints": "85.00" },
      "previousRth": { "high": "25150.00", "low": "24880.00", "close": "25020.00" },
      "rth": { "high": "25110.50", "low": "24990.25" }
    },
    "gap": {
      "direction": "UP",
      "sizePoints": "0.00",
      "halfGap": null,
      "filledFraction": "0.00"
    },
    "valueArea": { "percent": 68, "source": "AIScenariosSpec" },
    "facts": [
      { "ruleId": "C-01", "value": "INSIDE_PREV" },
      { "ruleId": "C-09", "value": false },
      { "ruleId": "C-08", "value": "PARTIAL_PENDING_EXCESS" }
    ]
  },
  "probabilities": [
    {
      "id": "P-09",
      "event": "OPEN AUCTION",
      "text": "45 % EST",
      "official": false,
      "condition": null,
      "state": "",
      "source": "estimado / pendiente de Sesión 3 Parte 2",
      "ruleIds": ["P-09", "AMB-05"]
    }
  ],
  "scenarios": [],
  "entries": {
    "levelA": [],
    "levelB": null,
    "noTradeReason": "WAIT / NO TRADE: sin setup confirmado"
  },
  "orderFlowMetrics": {
    "informativeOnly": true,
    "barDelta": "1250",
    "cumulativeDelta": "8420",
    "bidVolume": "18320",
    "askVolume": "19570",
    "note": "Sin umbrales del curso; no confirma escenarios"
  },
  "traceability": {
    "snapshotBar": 412,
    "ruleIds": ["S-02", "P-16", "C-01", "C-09"],
    "fieldSources": {
      "context.overnight.high": "SessionSnapshot.Overnight.High",
      "context.opening.type": "SessionSnapshot.OpeningType"
    }
  }
}
```

Campos de `scenarios` cuando existan (Fase 4): `id`, `family`, `direction`,
`state` (`DETECTED`, `DEVELOPING`, `WAITING CONFIRMATION`, `CONFIRMED`,
`ENTRY ACTIVE`, `COMPLETED`, `INVALIDATED`, `EXPIRED`), `level`, `neededConditions`,
`confirmations`, `entryZone`, `entry`, `stop`, `targets`, `invalidation`,
`lastReason`, `updatedAt`, `evidence` (IDs de regla y valores). Todos los niveles
ya vienen calculados por el motor.

### 5.3 Respuesta de la IA (validada)

```json
{
  "schemaVersion": "ai-scenarios.reasoning.v1",
  "eventId": "evt-20261219-103000-0007",
  "summary": "Texto corto basado solo en la entrada.",
  "primaryScenarioId": null,
  "alternativeScenarioId": null,
  "missingConfirmations": [],
  "invalidation": null,
  "whatChanged": "Cerró el IB; no hay regla de invalidación definida.",
  "citations": {
    "ruleIds": ["S-02", "P-16"],
    "scenarioIds": [],
    "fields": ["context.ranges.ib.high", "probabilities[0].text"]
  },
  "rejectedReason": null
}
```

Reglas de validación:

- Se rechaza la respuesta si cita un precio, nivel o número que no esté en la entrada,
  o un `ruleId`/`scenarioId` desconocido.
- La IA no cambia estados, no crea escenarios ni entradas, no calcula probabilidades y
  no recomienda órdenes.
- Si falta un dato o una regla, la respuesta debe decir «sin datos» o «sin regla».
- Los porcentajes solo se citan con su texto y su marca de no oficial cuando aplique.
- La respuesta se guarda con `eventId`, `ruleIds` y campos citados para trazabilidad.

### 5.4 Disparadores de evento (borrador para Fase 4/6)

| Tipo | Ejemplos | Cambia estado |
|---|---|---|
| `SESSION_EVENT` | Inicio de RTH, cierre de OVN/ORB/IB | No por sí solo |
| `LEVEL_EVENT` | Toque, ruptura o reingreso de ONH/ONL, IBH/IBL, PH/PL, POC/VAH/VAL, GAP/HG, ORB | Sí, solo si hay regla |
| `STRUCTURE_CHANGE` | Cambio de `OpeningType`, fase, OTF, dirección 5m | Sí, según regla |
| `SCENARIO_EVENT` | Cambio de estado, confirmación, invalidación | Sí, por el motor de reglas |
| `DATA_QUALITY_EVENT` | Dato viejo, sin perfil, sin order flow, temporalidad insuficiente | Suspende lo afectado |
| `USER_REQUEST` | Petición explícita o intervalo mínimo | Solo explica |

## 6. Orden de trabajo propuesto para la Fase 2

1. Esperar la confirmación del merge del PR de Fase 1. Crear rama
   `feat/ai-scenarios-fase2`.
2. Crear `AIScenarios.csproj`, la exclusión en `DeepTradesOrderFlow.csproj` y el
   esqueleto de `AIScenariosIndicator.cs`.
3. Implementar `AIScenariosSpec`, `SessionCandleFactory`, `AtasCandleReader`,
   `OrderFlowBar` y `DataQuality`.
4. Implementar el arnés de paridad y el volcado canónico; correrlo con sintéticos.
5. Correr el arnés con los 10 días históricos cuando existan; generar el informe
   68 % vs 70 %.
6. Compilar y probar en la máquina con .NET SDK/ATAS; documentar resultados y riesgos
   abiertos (disponibilidad de Bid/Ask/Delta, Issue #3).

## 7. Riesgos de la Fase 2

| Riesgo | Control |
|---|---|
| La raíz `DeepTradesOrderFlow.csproj` recoge archivos de `AIScenarios` | Añadir `AIScenarios\**` a `Compile Remove` y `None Remove` |
| El DLL original de `dist/` no coincide con el commit del repo | Fijar la paridad a `c25e063` / 1.6.2.0 y anotar la versión en el resultado de pruebas |
| El DLL original arrastra dependencias de ATAS en las pruebas | Plan B: dos ejecutables separados con el mismo Core enlazado y comparación de volcados JSON |
| `Bid`/`Ask`/`Delta` vienen en cero según el proveedor | `orderFlowAvailable = false`; no afecta el Core ni la paridad; se resuelve con el Issue #3 |
| Cambios futuros en `SessionIntelligence/src/Core` | El enlace compila contra la versión actual; el arnés de paridad detecta cualquier diferencia al actualizar |
| Diferencia 68 % vs 70 % confundida con fallo | Se separan los perfiles de paridad (70 %) y producción (68 %) y se guarda el informe de diferencias |
