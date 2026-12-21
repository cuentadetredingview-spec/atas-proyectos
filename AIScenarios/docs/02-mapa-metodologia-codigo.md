# 02 — Mapa: metodología documentada ↔ función real

Fuentes: `SessionIntelligence/docs/01-reglas-programables.md` y
`docs/06-manual-operativo-nq-mnq.md` (manual del curso), y el código de
`SessionIntelligence/src/Core/`.

Estados: **HECHO** (código + prueba lógica) · **PARCIAL** · **NO EXISTE** ·
**SIN REGLA** (falta documentación para programar).

**Decisiones del 2026-12-19:** los parámetros y definiciones confirmados para AI
SCENARIOS están en [`05-material-pendiente.md`](05-material-pendiente.md). No cambian
el código del indicador original; solo fijan lo que AI SCENARIOS debe calcular. La
tabla de estados de `SessionIntelligence/docs/01` se corrigió (Issue #2).

## 1. Sesiones, rangos y niveles

| Regla | Documento | Dónde está en el código | Estado real |
|---|---|---|---|
| S-01 OVN 18:00–09:29:59 NY | docs/01 A | `SessionClock` + `SessionEngine.Apply` | HECHO |
| S-02 IB 09:30–10:29:59 NY | docs/01 A | `SessionEngine.Apply` | HECHO |
| S-03 ORB 09:30–09:59:59 NY | docs/01 A | `SessionEngine.Apply` | HECHO |
| S-05 RTH 09:30–15:59:59 NY | docs/01 A, AMB-01 | `SessionClock` | HECHO (cierre 16:00 por defecto) |
| S-09 Festivo / cierre temprano como referencia | AMB-18 | `HolidayCalendar.IsNonReference` | HECHO (calendario 2024–2027) |
| R-01…R-04 OVN/IB/ORB/PH/PL/PC | docs/01 B | `SessionRange`, `SessionEngine` | HECHO |
| R-05 / R-06 Clasificación de tamaño OVN / IB | docs/01 B | `RangeSizeClassifier.Overnight/InitialBalance` | HECHO |
| R-07 Posición del precio vs. rangos | docs/01 B | se calcula en `DashboardBuilder` (texto) | PARCIAL: se deriva del snapshot al mostrar |
| R-08 POC y VA del OVN | AMB-04 | `ProfileClassifier` | HECHO (VA 70 % por defecto) |
| R-09 / R-09b POC/VAH/VAL RTH y día anterior | docs/01 B | `SessionEngine` (se recalcula por barra) | HECHO |
| R-10 Rupturas, reingresos y **aceptación** | docs/01 B | solo `BrokeAbove/BelowOvernight`, `ReenteredOvernight` | **PARCIAL**: ruptura/reingreso OVN por cierre; aceptación y ORB/IB sin regla |
| R-11 Extensiones IB (T-01) | AMB-08/19 | `TargetEngine.BuildExtensions` | HECHO (OVN, ORB y measured move NO existen) |
| R-12 Exceso, Poor/Weak High/Low | V5 | AI SCENARIOS: `src/Method/*` | **HECHO como condición informativa** en AI SCENARIOS (docs/05 §2.3 y §2.5, docs/15): exceso, Poor y Weak High/Low. Parámetros configurables PROVISIONAL; no confirma ni invalida escenarios |
| R-13 / R-14 Ruptura/reingreso OVN | docs/01 B | `SessionEngine` | HECHO |

## 2. GAP

| Regla | Dónde | Estado |
|---|---|---|
| G-01…G-04 (gap, rango, dirección, % llenado) | `GapInfo` en `SessionSnapshot` | HECHO |
| G-05 Half GAP como evento | `GapInfo.HalfGapReached` | HECHO |
| G-06 no es FVG de ICT | — | HECHO (no existe FVG) |

## 3. Apertura y contexto (30 min)

| Regla | Documento | Dónde | Estado real |
|---|---|---|---|
| C-01 Apertura dentro/encima/debajo del rango previo | docs/01 D | `SessionEngine` → `OpeningLocation` | HECHO |
| C-02 Inventario OVN (balance / desequilibrio) | AMB-04 | `ProfileClassifier` (umbrales propios, provisionales) | HECHO con umbrales **no del curso**. En AI SCENARIOS: criterio combinado confirmado (D + rango 80–120/máx 130 = balance; cierre cerca del extremo + perfil no D = desequilibrio), configurable (docs/05) |
| C-03 Tipo de apertura (Open Drive / ORR / Open Auction) | AMB-17 | `MarketContextEngine.ClassifyOpening` | HECHO (dos primeras velas de 30 min cerradas) |
| C-04 Fase: inside bar → balance; OTF → tendencia | AMB-17 | `MarketContextEngine.Evaluate` | HECHO (inside bar de las dos últimas velas cerradas) |
| C-05 Migración del área de valor | docs/01 D (corregido: pendiente) | — | **NO EXISTE**. Solo se guardan VA de ayer y de hoy; no hay clasificación de migración |
| C-06 Regla del 50 % | docs/01 D | `MarketContextEngine.ReturnsHalf`; AI SCENARIOS: `src/Method/ReturnsHalfAnalyzer` | HECHO dentro de C-03 en el original; en AI SCENARIOS **HECHO como condición informativa** (intravela con fallback de velas cerradas, docs/15) |
| C-07 One Time Framing | AMB-17 | `MarketContextEngine.Step` + secuencia | HECHO (última racha de velas cerradas) |
| C-08 Normal Variation Day | AMB-22 | `MarketContextEngine.IsNormalVariation` + `SessionEngine` (`DayType`) | **PARCIAL** en el original: 2 de 3 filtros con umbrales; el exceso usa «separación entre extremo de v1 y apertura de v2», umbral R-12 pendiente. En AI SCENARIOS el exceso configurable está definido en docs/05 e implementado como lectura informativa en `src/Method/ExcessAnalyzer` (docs/15); los 3 filtros de C-08 siguen en docs/05 |
| C-09 Normal Day (IB > 230) | docs/01 D | `SessionEngine` → `NormalDay` | HECHO |
| C-10 Neutral Day | docs/01 D (corregido: pendiente) | — | **NO EXISTE**; mecánica definida para AI SCENARIOS (docs/05), porcentajes oficiales pendientes de Sesión 4 Parte 2 |

## 4. Estadísticas del curso (catálogo)

Motor: `ProbabilityEngine.Build`. Texto original del porcentaje conservado.
Todas llevan la marca `REFERENCIA DEL CURSO / NO VERIFICADO`.

| Código | Evento | Dónde se usa | Estado real |
|---|---|---|---|
| P-01 / P-02 | Abrir dentro / fuera del rango previo | `ProbabilityEngine` (según `OpeningLocation`) | HECHO |
| P-03 | Reingreso 76 % | `ProbabilityEngine` (tras abrir fuera) | HECHO |
| P-04 / P-05 / P-06 | OVN balance / desequilibrio / corrección de inventario | `ProbabilityEngine` (según `OvernightShape`) | HECHO |
| P-07 / P-08 / P-09 | Open Drive 33 %, ORR 22 %, Open Auction 45 % EST | `ProbabilityEngine` + `ProjectionEngine` | HECHO; **P-09 es estimado** (falta Sesión 3 Parte 2) |
| P-10 / P-11 | Trend Day 4 % / rotacionales 96 % | — | **NO EXISTE** como fila; el tipo de día no se clasifica al cierre |
| P-12 | Normal Variation 42 % | no se muestra como cifra | **PARCIAL** (solo el tipo de día) |
| P-13 | Confianza del exceso 79 % | — | **NO EXISTE** en el original; el exceso se define para AI SCENARIOS en docs/05 y P-13 sigue sin fila en `ProbabilityEngine` |
| P-14 / P-15 | Extremos OVN 97 % → contrario 28 % | `ProbabilityEngine` + `ProjectionEngine` (filtro balance + 80–130 pts) | HECHO |
| P-16 / P-17 | Extremos IB 96 % → contrario 21 % | `ProbabilityEngine` + `ProjectionEngine` (solo después de cerrar IB) | HECHO |
| P-18 / P-19 | Extremos PH/PL 76 % → contrario 11 % | `ProbabilityEngine` + `ProjectionEngine` | HECHO (sin la excepción de sesión previa estrecha) |
| P-20 / P-21 | Cierre previo o POC 86 % / 55 % | `ProbabilityEngine` + `ProjectionEngine` | HECHO |
| P-22 / P-23 | Half GAP 94 % / fallo 6 % | `ProjectionEngine` y `ProbabilityEngine`; filtro: apertura fuera del rango previo | HECHO (P-23 solo documentado) |

## 5. Órdenes, gestión y setup (metodología)

| Concepto del manual | Estado en el código |
|---|---|
| Destination Trade antes de Trade Location (M-01) | Sin implementar; es criterio de diseño y se usará en AI SCENARIOS |
| Invalidación estructural (M-02) | **SIN REGLA**. `ProjectionState.Invalidated` existe pero nadie lo asigna |
| Cobrar cerca de Half GAP (M-03) | Documentado; sin lógica de salida |
| Cambio de sesgo si un extremo falla 2–4 veces (M-04) | Sin implementar (V5) |
| Los 10 setups del manual (§6 del informe) | No existen como setups; hay proyecciones estadísticas de niveles, no entradas |
| Order Flow (absorción, agotamiento, delta, CVD, divergencias) | No existe; el dato Bid/Ask/Delta no se pasa a Core. En AI SCENARIOS se captura y se expone como métrica informativa o parámetro configurable, sin filtros duros (docs/05) |
| GEX | No existe en el material del proyecto |
| Big Trades | `DeepTradesOrderFlow` es otro indicador del repo (burbujas de mayor volumen por precio). No está conectado a Session Intelligence |

## 6. Contradicciones y huecos detectados (para no resolverlos inventando)

| ID | Qué se encontró | Evidencia | Qué falta para resolverlo |
|---|---|---|---|
| DIS-01 | `docs/01` marca **C-05 (migración de valor)** y **C-10 (Neutral Day)** como «V4», pero no existe código ni prueba de ninguna de las dos. El README y `EQUIPO/MEJORAS.md` dicen que Neutral Day está pendiente | grep de `Neutral`/`Migración` en `src/Core` no devuelve lógica | **Corregido en `SessionIntelligence/docs/01` (Issue #2)**: C-05 y C-10 quedan pendientes. C-10 tiene mecánica confirmada para AI SCENARIOS (docs/05); sus porcentajes siguen pendientes de Sesión 4 Parte 2. C-05 sigue sin regla |
| DIS-02 | `docs/01` marca **R-10** como «V4», pero solo existe ruptura/reingreso del OVN por cierre; no hay «aceptación» | `SessionSnapshot` solo tiene `BrokeAbove/BelowOvernight`, `ReenteredOvernight` | **Corregido en `SessionIntelligence/docs/01` (Issue #2)**: R-10 queda como V1 parcial. Aceptación: el curso no da umbral; AI SCENARIOS la expone como informativa/configurable sin filtro duro (docs/05) |
| DIS-03 | `docs/01` marca **P-10/P-11** como «V4 (necesita la fase)» y la fase ya existe, pero no se calcula el tipo de día final ni se muestran esas cifras | `ProbabilityEngine` no contiene P-10/P-11 | **Corregido en `SessionIntelligence/docs/01` (Issue #2)**: P-10, P-11 y P-12 quedan pendientes. Sigue faltando la clasificación del tipo de día al cierre |
| DIS-04 | **Normal Variation** usa 2 filtros completos y un «exceso» provisional (separación entre extremos de vela 1 y 2) sin umbral | `MarketContextEngine.IsNormalVariation` | **Decidido (docs/05)**: 3 filtros confirmados (apertura direccional; IB 120–150 con IB > 230 = Normal Day; exceso entre extremos de la 1.ª y 2.ª vela de 30m). El curso no fija mínimo para el exceso: parámetro configurable en ticks/puntos (inicial 0 ticks = existe espacio) |
| DIS-05 | **P-09** (Open Auction 45 %) es estimado por complemento; falta la Sesión 3 Parte 2 | AMB-05 | **Decidido (docs/05)**: se conserva como «45 % (estimado / pendiente de Sesión 3 Parte 2)», no oficial, hasta el material de la sesión |
| DIS-06 | El manual describe **Área de Valor al 68 %**; el indicador usa **70 %** por defecto | README «Perfil» y §7 del informe | **Decidido (docs/05)**: AI SCENARIOS usa 68 % por defecto, configurable; el original sigue en 70 %. Las pruebas de paridad usan 70 % y la diferencia con 68 % se documenta como diferencia esperada |
| DIS-07 | El manual habla de **ORB de 30 min del gráfico** y luego dice que «los rangos ORB de 30m están fuera de la metodología»; los apuntes definen ORB 09:30–10:00 y el informe lo llama módulo sin estadística | AMB-07 | Confirmar si el ORB se usa como estructura o solo como referencia. No tiene probabilidad asociada |
| DIS-08 | **Inventario OVN** (balance vs. desequilibrio) se clasifica con umbrales propios (VA/rango ≥ 50 %, POC en banda central 35 %), no del curso | AMB-04 | **Decidido (docs/05)**: AI SCENARIOS usa el criterio combinado (balance = apertura/cierre ON casi iguales + perfil D + rango 80–120/máx 130; desequilibrio = cierre cerca del extremo + perfil no D), configurable. El Core no se toca; las tolerancias sin cifra del curso quedan provisionales y se calibran con días reales |
| DIS-09 | **RTH cierra a las 16:00** en el indicador; el manual describe perfil RTH 09:30–18:00 y liquidación 15:30–16:10 | AMB-01 | Consistente para CME; documentar en AI SCENARIOS que la ventana de liquidación no se modela aún |
| DIS-10 | La **Estructura 30m** solo se puede construir con barras de gráfico de 1 a 30 min; con 60 min todo queda `INDETERMINADO` | README y pruebas | En AI SCENARIOS, avisar y no proyectar si la estructura no es fiable |
| DIS-11 | **Datos de Order Flow** existen en la API (`IndicatorCandle.Delta`, `PriceVolumeInfo.Ask/Bid`) pero el original los descarta | `ToSessionCandle`/`MapLevels` | Capa de datos propia de AI SCENARIOS; probar en ATAS qué trae la conexión real |
| DIS-12 | **Los 10 setups** del informe tienen rango, contexto y destino, pero sin umbrales cerrados para «mecha pequeña», «retroceso pequeño», «repetidamente» | §8 del informe, AMB-17 | Parametrizar tolerancias y documentarlas como interpretación |

**Regla para AI SCENARIOS:** estas contradicciones no se resuelven por código. Se
muestran como «sin regla» o «no verificable» hasta que exista el material o la
decisión. Las decisiones del 2026-12-19 están en
[`05-material-pendiente.md`](05-material-pendiente.md); no autorizan a inventar
ningún umbral que el curso no dé.
