# AI SCENARIOS — ATAS

Sistema independiente de contexto de mercado, escenarios operativos y proyección
de oportunidades para NQ / MNQ. Trabaja **sobre** Session Intelligence: no lo
modifica, no lo sustituye y no lo recompila desde aquí.

## Estado

| Fase | Contenido | Estado |
|---|---|---|
| Fase 1 | Research & code audit: indicador original, metodología, API de ATAS, arquitectura | **hecho (solo documentación)** |
| Fase 2 | Data integration: puente de datos verificado contra el indicador original | **Hitos 1 a 4 hechos** (proyecto, Core enlazado, spec, arnés de paridad, capa de datos, modo diagnóstico, volcado canónico, paridad contra el DLL original y contrato de eventos; ver `docs/07` a `docs/12`) |
| Fase 3 | Context engine determinista (lectura de contexto y clasificador OVN) | **hecho** (ver `docs/14`) |
| Fase 4 | Scenario engine: familias, estados, invalidaciones | **parcial** (familias de proyección estadística; el resto queda `SIN REGLA`, ver `docs/14`) |
| Fase 5 | Entry projection: zonas (nivel A) y setups completos (nivel B) | **parcial** (zonas proyectadas en el gráfico; setups completos pendientes de R-10/M-02, ver `docs/16`) |
| Fase 6 | AI reasoning engine con trazabilidad | pendiente |
| Fase 7 | Visualización: gráfico y panel opcional | **en curso** (gráfico primero: entrada, objetivo y stop proyectados; panel opcional apagado por defecto) |
| Fase 8 | Testing y validación | pendiente |

**Hitos 1 a 4 de Fase 2 hechos:** existen `AIScenarios.csproj`,
`AIScenariosIndicator`, `AIScenariosSpec` (68 % en producción, 70 % en paridad),
el arnés de paridad con diagnósticos de P-18/P-19 y OTF/fase dentro del IB, la
capa de datos (`AtasCandleReader`, `SessionCandleFactory`, `OrderFlowBar`,
`DataQuality`) con fixtures sintéticos de Bid/Ask/Delta, el volcado canónico
`ParitySnapshotWriter`, la paridad contra el DLL original, el informe 68 % vs
70 % y el contrato JSON de eventos `EventContract` (solo tipos y serialización,
sin cliente HTTP ni llamadas a IA).

**Hito 2 (modo diagnóstico):** el indicador tiene un ajuste `DebugMode` (por
defecto apagado) y una ruta de volcado. Con el modo activado escribe una línea
por barra con la hora NY y los niveles clave (`DiagnosticDump`) en el registro
de ATAS y en un archivo de texto (`DiagnosticDumpWriter`), para comparar con el
panel de Session Intelligence. Ver
[`docs/08-hito2-diagnostico-atas.md`](docs/08-hito2-diagnostico-atas.md).
El 2026-12-19 se probó en ATAS con el gráfico real `ecenariosmnq` (MNQ 1m,
1379 barras): todos los campos comparables del panel coinciden salvo VAL RTH
(diferencia esperada 68 % vs 70 %). El indicador también escribe el volcado
JSON canónico de `ParitySnapshotWriter` (`ParityDumpEnabled` / `ParityDumpPath`),
y se probó en el mismo gráfico. Resultado en
[`docs/08-hito2-diagnostico-atas.md`](docs/08-hito2-diagnostico-atas.md).
**Fase 7 (enfoque corregido, gráfico primero):** AI SCENARIOS analiza el
resultado del Core y proyecta en el gráfico la **zona de entrada, el objetivo y el
stop** del setup activo principal (`src/Entries/EntryProjector.cs` y
`src/Presentation/SetupOverlay.cs`). El panel propio `AI SCENARIOS` queda
opcional y **apagado por defecto** (`ShowDashboard = false`); si se activa,
muestra estado, rangos, contexto, probabilidades, objetivos, proyecciones,
escenarios y el bloque `ENTRADAS` con el setup proyectado o `WAIT / NO TRADE`.
Las flechas anteriores (`ProjectionOverlay`, `ShowProjectionLayer`) se
sustituyen por la capa de entrada, objetivo y stop (`ShowSetupLayer`), con
`EntryZoneTicks` provisional. Ver [`docs/16-proyeccion-entradas.md`](docs/16-proyeccion-entradas.md).

**Fase 3 (hecha):** `OvnInventoryClassifier` aplica el criterio combinado de
inventario OVN con tolerancias provisionales; `ContextInterpreter` construye
`MarketReading` (régimen, apertura, tipo de día, ubicación en valor, niveles y
alineación 30m/5m) con regla y fuente; y `ScenarioEngine` crea una vista previa
P-14/P-18 antes de RTH y un escenario por proyección del Core durante RTH, con
condiciones, objetivo, explicación y `R-10`/`M-02` como `SIN REGLA`. El panel
tiene el bloque `ESCENARIOS` (`ShowScenariosBlock`) y el contrato de eventos ya
rellena `context.overnight.inventory` y `scenarios`. Ver
[`docs/14-fase3-contexto-escenarios.md`](docs/14-fase3-contexto-escenarios.md).

**Reglas informativas de `docs/05` (hechas):** la capa `src/Method/` implementa
el exceso de apertura, Poor High/Low, Weak High/Low y la regla del 50 %
(intravela con fallback de velas cerradas) con velas RTH de 30 min propias
construidas desde `RawBar`, sin tocar el Core. Se muestran como cuatro filas
`INFO` en `ESCENARIOS`, como `informativeConditions` en el contrato y como
condiciones informativas de cada escenario; nunca confirman ni cambian un estado.
Los parámetros están en el grupo `Método (informativo)` y son PROVISIONAL. Ver
[`docs/15-fase3-reglas-informativas.md`](docs/15-fase3-reglas-informativas.md).

La proyección de entrada (nivel A) ya está hecha: zona anclada al nivel que
originó la proyección (ONH/ONL, PH/PL, IBH/IBL, etc.), siguiente objetivo del
Core más allá de la zona o, si no existe (P-18 PH/PL), extensión simétrica
derivada del rango opuesto del Core, y stop en el nivel observado más cercano
en contra, marcados `PROVISIONAL` y sin confirmar (R-10/M-02 siguen `SIN
REGLA`). El contrato alinea `scenarios[].targets` con el objetivo proyectado
en todos los escenarios activos con setup; un escenario activo sin proyección
completa no emite `targets`. Siguen pendientes los setups confirmados (nivel B), el motor de IA (Fase 6) y
las familias de escenario sin regla escrita.
`SessionIntelligence/src`, `tests` y `dist` siguen sin cambios.

## Compilar y probar

```bash
dotnet build AIScenarios/AIScenarios.csproj -c Release
dotnet run --project AIScenarios/tests/AIScenarios.Tests
```

`AIScenarios.Tests` es un ejecutable de consola, no un proyecto de VSTest:
**`dotnet test` no ejecuta las comprobaciones**. El comando real es
`dotnet run --project AIScenarios/tests/AIScenarios.Tests`; código de salida 1 =
alguna comprobación falló. Si el `.exe` queda bloqueado por Control de
Aplicaciones, ejecutar el DLL: `dotnet AIScenarios/tests/AIScenarios.Tests/bin/Release/net10.0/AIScenarios.Tests.dll`.

## Documentos de la Fase 1

- [`docs/01-auditoria-indicador-original.md`](docs/01-auditoria-indicador-original.md) — qué hace Session Intelligence, qué datos deja disponibles y qué falta.
- [`docs/02-mapa-metodologia-codigo.md`](docs/02-mapa-metodologia-codigo.md) — correspondencia regla documentada ↔ función real, con contradicciones y huecos.
- [`docs/03-integracion-atas.md`](docs/03-integracion-atas.md) — opciones de conexión con ATAS evaluadas y la decisión tomada.
- [`docs/04-arquitectura-propuesta.md`](docs/04-arquitectura-propuesta.md) — arquitectura propuesta de AI SCENARIOS (motores, estados, eventos, interfaz).
- [`docs/05-material-pendiente.md`](docs/05-material-pendiente.md) — material pendiente y parámetros confirmados (68 % de valor, P-09, Normal Variation, inventario OVN, Poor/Weak, regla del 50 %, Neutral Day, order flow).
- [`docs/06-plan-fase2.md`](docs/06-plan-fase2.md) — plan técnico de la Fase 2: proyecto, capa de datos, contrato JSON de eventos para la IA y prueba de paridad exacta contra Session Intelligence.
- [`docs/07-hito1-informe.md`](docs/07-hito1-informe.md) — informe del Hito 1: estructura, enlace de solo lectura al Core, spec 68/70, arnés de paridad y diagnósticos P-18/P-19 y OTF/fase dentro del IB.
- [`docs/08-hito2-diagnostico-atas.md`](docs/08-hito2-diagnostico-atas.md) — Hito 2: modo diagnóstico para el volcado real en ATAS (ajustes, formato de línea, comparación con el panel y comprobaciones).
- [`docs/09-hito2-capa-datos.md`](docs/09-hito2-capa-datos.md) — Hito 2: capa de datos, interfaz sin ATAS, Order Flow separado, calidad de datos y fixtures sintéticos.
- [`docs/10-hito3-informe.md`](docs/10-hito3-informe.md) — Hito 3: volcado JSON canónico, paridad completa contra el DLL original y juegos sintéticos ampliados.
- [`docs/11-informe-diferencias-68-70.md`](docs/11-informe-diferencias-68-70.md) — diferencias esperadas entre el perfil de producción (68 %) y el original (70 %).
- [`docs/12-hito4-contrato-eventos.md`](docs/12-hito4-contrato-eventos.md) — Hito 4: contrato JSON de eventos para la IA (entrada y respuesta), builder sin invenciones y pruebas.
- [`docs/13-fase7-panel.md`](docs/13-fase7-panel.md) — Fase 7: panel propio `AI SCENARIOS`, bloque `PROYECCIÓN ACTUAL`, scroll y flechas de proyección.
- [`docs/14-fase3-contexto-escenarios.md`](docs/14-fase3-contexto-escenarios.md) — Fase 3: clasificador OVN, lectura de contexto determinista y motor de escenarios de proyección.
- [`docs/15-fase3-reglas-informativas.md`](docs/15-fase3-reglas-informativas.md) — Fase 3: reglas informativas de docs/05 (exceso, Poor/Weak High/Low y regla del 50 % intravela).
- [`docs/16-proyeccion-entradas.md`](docs/16-proyeccion-entradas.md) — proyección de entradas en el gráfico: zona de entrada, objetivo y stop; panel opcional apagado por defecto.

## Reglas que no se rompen

1. El indicador original (`SessionIntelligence/`) no se modifica.
2. Las probabilidades del curso se conservan con su texto y su fuente. Nunca se
   reinterpretan como probabilidad de ganar una entrada.
3. El motor de reglas decide condiciones objetivas; la IA solo interpreta y explica
   datos que ya existen. La IA no inventa precios, niveles ni probabilidades.
4. Si falta un dato o una regla, el sistema lo dice (`INDETERMINADO`, `WAIT / NO TRADE`)
   en lugar de rellenar el hueco.
5. El sistema no envía órdenes.
