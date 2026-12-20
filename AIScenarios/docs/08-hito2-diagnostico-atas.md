# 08 — Hito 2: modo diagnóstico para el volcado real en ATAS

Primer paso del Hito 2 (Fase 2). Sirve para la prueba de paridad en vivo del plan
(secciones 4.3 de `06-plan-fase2.md` y de `03-integracion-atas.md`): AI SCENARIOS
escribe una línea por barra con la hora de Nueva York y los niveles clave, y el
usuario la compara con el panel de Session Intelligence en el mismo gráfico y la
misma hora NY.

No se modifica el Core de Session Intelligence. El modo diagnóstico está apagado
por defecto (`DebugMode = false`).

## Cómo usarlo en ATAS

1. Compilar el indicador y copiar el DLL a la carpeta de indicadores de ATAS:

   ```bash
   dotnet build AIScenarios/AIScenarios.csproj -c Release
   # copiar AIScenarios/bin/Release/net10.0-windows/AIScenarios.dll
   ```

2. Abrir un gráfico de NQ / MNQ y añadir el indicador **AI SCENARIOS**.
3. En los ajustes del indicador, grupo **Diagnóstico**:
   - **Modo diagnóstico (una línea por barra):** activado (`true`).
   - **Ruta del volcado diagnóstico (vacío = archivo temporal):** opcional. Si se
     deja vacío, el archivo es `%TEMP%\ai-scenarios-diagnostic.log`
     (`Path.GetTempPath()` + `ai-scenarios-diagnostic.log`).
4. Cada barra nueva calculada por el indicador (también al cargar el historial)
   añade una línea al archivo y al registro de ATAS con el prefijo
   `[AI SCENARIOS]`. Al activarlo con historial largo se escriben muchas líneas;
   úsalo solo para la prueba y borra el archivo al terminar.
5. Desactivar el modo diagnóstico cuando termine la prueba.

## Formato de la línea

Una sola línea por barra, en orden fijo, campos separados por ` | `. Los precios
llevan dos decimales con cultura invariante. Si un dato no existe o no está
formado se escribe `-` (no se inventan niveles).

| Campo | Contenido |
|---|---|
| `bar` | índice de barra en el gráfico |
| `NY` | hora de Nueva York del Core (`yyyy-MM-dd HH:mm`) |
| `bar size` | minutos de la barra (mediana que usa el Core) |
| `session` | fase de sesión: `OVERNIGHT`, `RTH`, `CLOSED` |
| `close` | último cierre |
| `ONH` / `ONL` | máximo / mínimo del overnight |
| `IBH` / `IBL` | máximo / mínimo del Initial Balance |
| `ORBH` / `ORBL` | máximo / mínimo del Opening Range |
| `PH` / `PL` / `PC` | máximo / mínimo / cierre de la sesión RTH previa |
| `POC` / `VAH` / `VAL` | perfil del overnight (POC y área de valor) |
| `RTHPOC` / `RTHVAH` / `RTHVAL` | perfil RTH en curso |
| `gap`, `gap size`, `gap filled`, `half gap` | hueco, su tamaño, porcentaje relleno y su punto medio |
| `opening location` | posición de la apertura: `Inside`, `AboveRange`, `BelowRange`, `Unknown` |
| `opening type` | `OpenDriveUp`, `OpenDriveDown`, `OrrUp`, `OrrDown`, `OpenAuction`, `Unknown` |
| `OTF` | dirección y número de One Time Framing (`Up x2`, `None x0`, ...) |
| `market phase` | `TrendUp`, `TrendDown`, `Balance`, `Undetermined` |
| `balance` | rango de balance (`low-high`) o `-` |
| `day type` | `Normal`, `NormalVariation`, `NormalDay`, `Unknown` |
| `normal variation` | `yes` / `no` |
| `context reliable` | `yes` / `no` |
| `sessions valid` | `yes` / `no` |

Ejemplo sintético (datos de prueba del arnés, no de un gráfico real):

```text
bar 5 | NY 2026-03-11 10:30 | bar size 30 min | session RTH | close 20020.00 | ONH 20039.50 | ONL 20035.50 | IBH 20176.25 | IBL 20040.00 | ORBH 20060.00 | ORBL 20040.00 | PH 20175.00 | PL 19900.00 | PC 20037.50 | POC - | VAH - | VAL - | RTHPOC - | RTHVAH - | RTHVAL - | gap Up | gap size 12.50 | gap filled 100% | half gap 20043.75 | opening location Inside | opening type Unknown | OTF Up x2 | market phase TrendUp | balance - | day type Normal | normal variation no | context reliable yes | sessions valid yes
```

## Volcado JSON de paridad (Hito 3) desde ATAS

El indicador también escribe el volcado JSON canónico de `ParitySnapshotWriter`
(ver `10-hito3-informe.md`). Ajustes del grupo **Diagnóstico**:

- **Volcado JSON de paridad (última barra):** activado (`ParityDumpEnabled = true`).
- **Ruta del volcado JSON de paridad (vacío = archivo temporal):** si está vacío
  usa `%TEMP%\ai-scenarios-parity.json`.

En cada barra nueva (la última barra cargada) el indicador compone el JSON con
`ParitySnapshotWriter.Write` usando `InstrumentInfo.TickSize` e
`InstrumentInfo.Instrument`, y lo escribe con `ParityDumpWriter` (UTF-8 sin BOM,
un salto `\n` final). El archivo se sobrescribe en cada barra; el historial no
escribe archivos. Un error de disco se anota en el registro de ATAS y no detiene
el indicador. Igual que el modo diagnóstico, `settings_patch` no recalcula: hay
que cambiar el período del gráfico para forzar el cálculo.

Resultado real (2026-12-19): gráfico `ecenariosmnq` (MNQ 1m), barra 1379, NY
2026-12-18 16:59. Archivo de 31 468 bytes, JSON válido con `schemaVersion`
`ai-scenarios.parity.v1`, `instrument` `MNQ`, `snapshot`, 8 `targets`,
5 `probabilities`, 4 `projections` y 6 secciones de `dashboard`. Coincide con el
panel: sesión cerrada, cierre 28126.00, ONH/ONL 27644.00/27370.75, IBH/IBL
27798.50/27518.75, ORBH/ORBL 27760.25/27518.75, POC OVN 27430.00, POC RTH
28050.00, VAH RTH 28132.00, VAL RTH 27743.25 (68 %), día `NormalDay` y apertura
`Unknown`.

## Comparación con el panel de Session Intelligence

En el mismo gráfico, misma hora NY:

1. Toma una barra del volcado y busca su fila en el panel de Session Intelligence.
2. Compara `session`, `opening type`, `OTF`, `market phase`, `day type` y los
   niveles `ONH/ONL`, `IBH/IBL`, `ORBH/ORBL`, `PH/PL/PC`, `POC/VAH/VAL`,
   `RTHPOC/RTHVAH/RTHVAL`, `GAP` y `HG` (punto medio del hueco).
3. Diferencia esperada: AI SCENARIOS usa Área de Valor al **68 %** y Session
   Intelligence al **70 %**. Por eso `POC/VAH/VAL` y los niveles derivados pueden
   cambiar; es una diferencia esperada, no un fallo (ver
   `07-hito1-informe.md`). El resto de campos debe coincidir.
4. Si algo no coincide, anotar: instrumento, temporalidad, hora NY, campo, valor
   del panel y valor del volcado.

## Comprobaciones automáticas

El arnés `AIScenarios/tests/AIScenarios.Tests` incluye 14 comprobaciones nuevas:

- La línea es única, empieza por `bar` y `NY`, y es determinista.
- Incluye tamaño de barra, sesión, cierre y todos los niveles (o `-` si faltan).
- Incluye contexto: apertura, tipo de apertura, OTF, fase, balance, tipo de día,
  Normal Variation, contexto fiable y sesiones válidas.
- Con datos vacíos escribe `-` y no inventa niveles.
- El escritor añade una línea por barra, crea la carpeta si falta, escribe UTF-8
  sin BOM, usa la carpeta temporal si la ruta está vacía y respeta la ruta
  configurada.

```bash
dotnet build AIScenarios/AIScenarios.csproj -c Release
dotnet run --project AIScenarios/tests/AIScenarios.Tests
```

`AIScenarios.Tests` es un ejecutable de consola, no un proyecto de VSTest:
`dotnet test` **no** ejecuta estas comprobaciones.

## Resultado real en ATAS (2026-12-19)

Prueba hecha con el MCP de ATAS X 8.0.16.704 en el gráfico `ecenariosmnq`
(MNQ, 1 minuto, 1380 barras, datos demo AMP/CQG, última barra NY 2026-12-18
16:59, cierre 28126.00), con Session Intelligence y AI SCENARIOS en el mismo
gráfico.

- `AIScenarios.dll` compilado en Release (0 errores, 0 avisos) y cargado con
  `extensions_reload` (8 indicadores cargados, 0 fallidos).
- AI SCENARIOS añadido con `DebugMode = true` y `DiagnosticDumpPath` en
  `%TEMP%\ai-scenarios-diagnostic.log`.
- `settings_patch` no fuerza recálculo del indicador: hubo que cambiar el
  período del gráfico (1m → 2m → 1m) para recalcular.
- Volcado obtenido: 2070 líneas (1379 de 1m, barras 0..1379; 689 de 2m; 2 de
  `bar size 0 min` de cálculos intermedios). También hay entradas
  `[AI SCENARIOS]` en el registro de ATAS.

Comparación con el panel (última barra 1m, NY 2026-12-18 16:59):

| Campo | Panel | Volcado | Resultado |
|---|---|---|---|
| Hora NY | 16:59 | 16:59 | coincide |
| Sesión | CERRADA | CLOSED | coincide |
| Tamaño de barra | 1 MIN | 1 min | coincide |
| Cierre | 28126.00 | 28126.00 | coincide |
| ONH / ONL | 27644.00 / 27370.75 | 27644.00 / 27370.75 | coincide |
| IBH / IBL | 27798.50 / 27518.75 | 27798.50 / 27518.75 | coincide |
| ORBH / ORBL | 27760.25 / 27518.75 | 27760.25 / 27518.75 | coincide |
| POC OVN | 27430.00 | 27430.00 | coincide |
| POC RTH | 28050.00 | 28050.00 | coincide |
| VAH RTH | 28132.00 | 28132.00 | coincide |
| VAL RTH | 27725.50 | 27743.25 | diferencia esperada (70 % vs 68 %) |
| PH / PL / PC | no se muestra | `-` | no comparable (1 solo día cargado) |
| Gap | no se muestra | `-` | no comparable (1 solo día cargado) |
| Ubicación de apertura | `--` | Unknown | coincide (sin dato) |
| Tipo de apertura | `--` | Unknown | coincide (sin dato) |
| OTF | INDETERMINADO | None x0 | misma idea, distinta etiqueta |
| Fase de mercado | INDETERMINADO | Undetermined | coincide |
| Día normal | SÍ | NormalDay | coincide |

En la barra RTH 1319 (NY 15:59, cierre 28129.25) el volcado da OTF Up x5,
fase TrendUp y NormalDay.

Resumen: todos los campos comparables coinciden salvo VAL RTH, que es la
diferencia esperada de porcentaje de Área de Valor (68 % en AI SCENARIOS,
70 % en Session Intelligence). Los campos que dependen de días anteriores
(`PH/PL/PC`, `gap`) salen `-` porque el gráfico solo tenía un día cargado.
