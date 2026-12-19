# 01 — Reglas y condiciones programables

Cada regla tiene un identificador estable. El código y las pruebas citan ese
identificador, para que una regla del curso se pueda rastrear siempre.

**Estados:** `V1` implementado y probado · `V2`…`V5` planificado · `AMB` ambiguo,
ver `02-ambiguedades.md`. El material base del curso está en
`06-manual-operativo-nq-mnq.md`, con el cotejo de lo que falta por definir.

## A. Sesiones y ventanas (todas configurables)

| ID | Regla | Parámetro | Estado |
|---|---|---|---|
| S-01 | Overnight de 18:00 a 09:29:59 NY (cruza medianoche) | `Overnight start / end` | V1 |
| S-02 | IB = primera hora RTH, 09:30–10:29:59 NY | `Initial balance end` | V1 |
| S-03 | ORB = 09:30–09:59:59 NY, módulo independiente del IB | `Opening range end` | V1 |
| S-04 | El IB no se marca completo antes de las 10:30 | `Initial balance end` | V1 |
| S-05 | RTH por defecto 09:30–15:59:59 NY (cierre del día anterior) | `RTH start / end` | V1 + AMB-01 |
| S-06 | Entre el cierre RTH y las 18:00 no crece ningún rango | `Overnight start` | V1 |
| S-07 | Horario de verano real de Nueva York (zona del sistema) | `Time base` | V1 |
| S-08 | Día RTH = el día al que pertenece la ventana, aunque la barra sea del día anterior | — | V1 |
| S-09 | Tras un festivo de EE. UU. se ignora el rango de la sesión festiva (y de los cierres tempranos) y se toma como referencia la sesión americana normal anterior | `Skip holiday sessions as reference` + fechas extra | V4 (calendario interno 2024–2027, AMB-18) |

## B. Rangos y niveles

| ID | Regla | Estado |
|---|---|---|
| R-01 | OVN High / Low / Midpoint / amplitud en puntos | V1 |
| R-02 | IB High / Low / Midpoint / amplitud | V1 |
| R-03 | ORB High / Low / Midpoint / amplitud | V1 |
| R-04 | Previous High / Low / Close del RTH anterior | V1 |
| R-05 | Clasificación del OVN: below normal / normal 80–120 / above normal 120–130 / large ≥ 130 | V1 |
| R-06 | Clasificación del IB: below normal / normal 120–150 / above normal 150–180 / large ≥ 180 | V1 + AMB-03 |
| R-07 | Posición del precio respecto a ONH/ONL, IBH/IBL, ORH/ORL | V1 |
| R-08 | POC y value area (70 %) del Overnight, con volumen por precio | V1 |
| R-09 | POC / VAH / VAL del RTH (se rehace en cada barra nueva) | **V2** |
| R-09b | POC / VAH / VAL del día anterior (perfil del día RTH cerrado) | **V3** |
| R-10 | Rupturas, reingresos y aceptación fuera de rango | **V1 parcial** — solo ruptura/reingreso del OVN por cierre (`BrokeAbove/BelowOvernight`, `ReenteredOvernight`); aceptación fuera de rango y ruptura/test de IB/ORB no existen |
| R-11 | Extensiones IB / OVN / ORB / measured move | V4 parcial (solo extensión del IB, T-01; OVN, ORB y measured move pendientes) |
| R-12 | Poor high/low, weak high/low, excess | **pendiente** (no existe en este indicador; definiciones de AI SCENARIOS en `AIScenarios/docs/05-material-pendiente.md`) |
| R-13 | Ruptura del OVN: una barra RTH cierra fuera de ONH/ONL. Queda marcada hasta el final del día | V1 |
| R-14 | Reingreso al OVN: después de una ruptura, una barra cierra de vuelta dentro del rango | V1 |

## C. GAP clásico

| ID | Regla | Estado |
|---|---|---|
| G-01 | GAP = apertura RTH − cierre RTH anterior | V1 |
| G-02 | GAP High/Low y Half GAP (50 %) | V1 |
| G-03 | Dirección y tamaño en puntos | V1 |
| G-04 | Estado de llenado en % (0 = intacto, 100 = cerrado) | V1 |
| G-05 | Evento «Half GAP alcanzado» mostrado por separado | **V2** |
| G-06 | No confundir con Fair Value Gap de ICT | V1 (no existe FVG en el código) |

## D. Apertura y contexto

| ID | Regla | Estado |
|---|---|---|
| C-01 | Apertura dentro / encima / debajo del rango RTH anterior | V1 |
| C-02 | Inventario OVN: balance (D) / desequilibrio alcista (P) / bajista (b), por distribución de volumen | V1 + AMB-04 (umbrales provisionales propios, no del curso; el criterio confirmado para AI SCENARIOS está en `AIScenarios/docs/05-material-pendiente.md`) |
| C-03 | Tipo de apertura: Open Drive / ORR / Open Auction (velas de 30 min) | V4 (umbrales en AMB-17) |
| C-04 | Fase del mercado: balance / trend / undetermined (inside bar de 30 min = inicio de balance) | V4 (AMB-17) |
| C-05 | Migración del área de valor | **pendiente** (no existe código ni prueba; solo se guardan VA de ayer y de hoy) |
| C-06 | Regla del 50 % (vela que devuelve ≥ 50 % de su recorrido) | V4 parcial (dentro de C-03; uso general en V5) |
| C-07 | One Time Framing (secuencia de extremos de 30 min que no vulneran la vela anterior) | V4 (AMB-17) |
| C-08 | Normal Variation Day (3 filtros) | V4 parcial: apertura direccional, IB dentro del máximo normal y exceso de apertura (umbral R-12 pendiente). Ver AMB-22 |
| C-09 | Normal Day (rango del IB > 230 pts) | V4 (umbral configurable) |
| C-10 | Neutral Day (expansión, fallo, reingreso, extremo opuesto) | **pendiente** (no existe código ni prueba; mecánica definida para AI SCENARIOS en `AIScenarios/docs/05-material-pendiente.md`; porcentajes oficiales pendientes de Sesión 4 Parte 2) |

## E. Estadísticas del curso

Estado de verificación de **todas** las cifras: `COURSE REFERENCE — NOT INDEPENDENTLY
VERIFIED`. Son referencias del mentor, no resultados medidos en ATAS. Cuando el motor
empírico (V3) tenga muestras, se mostrarán por separado y nunca se mezclarán.

| ID | Evento | Condición / contexto | Valor | Estado |
|---|---|---|---:|---|
| P-01 | Abrir dentro del rango RTH anterior | — | 64–70 % | **V3** |
| P-02 | Abrir fuera del rango RTH anterior | — | 36 % | **V3** |
| P-03 | Reingresar al rango tras abrir fuera | condicional al escenario | 76 % | **V3** |
| P-04 | Overnight en balance | inventario D | 75 % | **V3** |
| P-05 | Overnight en desequilibrio | inventario P o b | 25 % | **V3** |
| P-06 | Corrección del inventario | tras OVN desequilibrado | 75 % | **V3** |
| P-07 | Open Drive | sesión RTH | 33 % | **V4** (con C-03) |
| P-08 | Open Rejection Reverse | sesión RTH | 22 % | **V4** (con C-03) |
| P-09 | Open Auction | sesión RTH | 45 % (estimado / pendiente de Sesión 3 Parte 2) | **V4** + AMB-05 — **no oficial**, valor estimado por complemento |
| P-10 | Trend Day | sesión completa | 4 % | **pendiente** (no existe fila en `ProbabilityEngine`; falta clasificar el tipo de día al cierre) |
| P-11 | Estructuras rotacionales | sesión completa | 96 % | **pendiente** (no existe fila en `ProbabilityEngine`; falta clasificar el tipo de día al cierre) |
| P-12 | Normal Variation Day | 3 filtros | 42 % promedio | **pendiente** (solo existe `DayType.NormalVariation` con C-08 parcial; no hay fila P-12 en `ProbabilityEngine` ni se muestra como cifra) |
| P-13 | Confianza del exceso de apertura para techo/suelo | — | 79 % | V5 (necesita el exceso, R-12) |
| P-14 | Al menos un extremo OVN testeado en RTH | — | 97 % | **V3** |
| P-15 | Extremo OVN contrario testeado | OVN en balance, 80–120 pts (máx. 130) | 28 % | **V3** |
| P-16 | Al menos un extremo IB testeado | tras la primera hora | 96 % | **V3** |
| P-17 | Extremo IB contrario testeado | tras el primer extremo IB | 21 % | **V4.4** |
| P-18 | Al menos un PH/PL testeado | — | 76 % | **V3** |
| P-19 | PH/PL contrario testeado | — | 11 % | **V3** |
| P-20 | Testear cierre RTH anterior o POC | dentro del rango | 86 % | **V3** |
| P-21 | Testear cierre RTH anterior o POC | fuera del rango | 55 % | **V3** |
| P-22 | Alcanzar Half GAP al intentar cerrar el gap | desde fuera | 94 % | **V3** |
| P-23 | Fallo de Half GAP por pocos ticks | complemento de P-22 | 6 % | documentado, sin fila propia (AMB-15) |

Reglas de presentación obligatorias para P-01…P-23:

1. Cada cifra se muestra con la etiqueta del evento al que se refiere, no como
   «probabilidad de ganar».
2. P-15, P-17 y P-19 son **condicionales**: si falta la condición, no se muestran.
3. No se multiplican probabilidades condicionales.
4. Una frecuencia histórica no es una garantía de movimiento futuro.
5. El bloque `PROBABILIDADES` lleva siempre la fila `REFERENCIA DEL CURSO` con la
   insignia `NO VERIFICADO` (antes `COURSE REFERENCE` / `NOT VERIFIED`). La cifra
   nunca se pinta sin esa marca.
6. Cada fila dice qué hizo el mercado hasta ahora: `CUMPLIDO` (el evento ya ocurrió),
   `PENDIENTE` (todavía no), sus variantes `CUMPL. CIERRE` / `CUMPL. POC` / `CUMPL.
   AMBOS`, o vacío (el evento todavía no se puede medir). El estado no cambia la
   cifra: la cifra es una referencia, no un resultado del día.
7. La barra horizontal de cada fila usa el texto original del porcentaje: `76 %`
   → 0,76; `64-70 %` → rango 0,64–0,70; `45 % EST` → 0,45. No se recalcula nada.

## F. Targets

| ID | Regla | Estado |
|---|---|---|
| T-01 | Extensión del IB: 50 %, 100 %, 150 %, 200 % (anclaje configurable) | V4 (hecho, AMB-08 y AMB-19) |
| T-02 | Target manual por precio o por distancia en puntos, con ancla configurable | **V2** |
| T-03 | Gap y Half GAP como target | V2 |
| T-04 | PH / PL, POC / VAH / VAL como target | V2 |
| T-05 | Estado de cada target: pendiente / alcanzado (invalidado llega con los escenarios) | **V2 parcial** |
| T-06 | Sin probabilidad propia para targets sin estadística | siempre |
| T-07 | Las proyecciones usan la probabilidad y el objetivo solo cuando la relación está escrita en el catálogo o en T-01; si no, no se proyecta (AMB-20) | V4.3 |

## G. Gestión (solo informativa)

| ID | Regla | Estado |
|---|---|---|
| M-01 | Destination Trade antes de Trade Location | documentación |
| M-02 | Invalidación según estructura; sin ratios fijos | V4 |
| M-03 | Cobrar al acercarse a Half GAP, sin exigir el tick exacto | V2 (aviso) |
| M-04 | Cambio de sesgo si el extremo falla 2–4 veces por 1–2 pts | V5 |
| M-05 | El indicador no envía órdenes | V1 (no existe código de órdenes) |

## H. Motor de escenarios condicionales y proyecciones (V4.4)

Solo se proyecta una relación evento → regla → probabilidad → objetivo que ya esté
escrita en el catálogo (sección E) o en T-01. El motor es `ProjectionEngine`; las
decisiones y los pendientes están en AMB-20 y AMB-21.

| ID | Evento | Escenario | Objetivo | Probabilidad | Tipo |
|---|---|---|---|---|---|
| PR-14 | RTH abierto, OVN completo | prueba de un extremo OVN | ONH, ONL | 97 % (P-14) | principal |
| PR-15 | Primer extremo OVN alcanzado | extremo OVN contrario | ONL u ONH | 28 % (P-15) si OVN en balance y rango 80–130 | secundario |
| PR-16 | IB cerrado | prueba de un extremo IB tras la 1.ª hora | IBH, IBL | 96 % (P-16) | principal |
| PR-17 | Primer extremo IB alcanzado | extremo IB contrario (`EXTREMO CONTRARIO`) | IBL o IBH | 21 % (P-17) | secundario |
| PR-18 | RTH abierto, PH/PL formados | prueba de un extremo PH/PL | PH, PL | 76 % (P-18) | principal |
| PR-19 | Primer extremo PH/PL alcanzado | extremo PH/PL contrario | PL o PH | 11 % (P-19) | secundario |
| PR-22 | GAP vigente y apertura fuera del rango previo | alcanzar Half GAP | HG | 94 % (P-22); con apertura dentro prev: `NO APLICABLE` | principal |
| PR-20/21 | Apertura dentro / fuera | probar cierre previo o POC | PC, P-POC | 86 % / 55 % (P-20/P-21) | secundario |
| PR-T01 | Ruptura del IB tras cerrarlo, solo en Normal Variation Day y solo el lado de la primera ruptura | extensión del IB | IB 50/100/150/200 % U o D | sin probabilidad (T-06) | secundario |

- **Contexto de las extensiones IB (1.6.2):** tras cualquier ruptura válida se calculan las
dos series (`U` y `D`), pero solo las del lado de la primera ruptura y solo en un
Normal Variation Day son objetivos operativos y proyecciones T-01. El lado contrario,
un Normal Day y los días sin filtros de Normal Variation quedan como `REFERENCIA` en
el panel y solo se dibujan con `Mostrar extensiones IB de referencia`. Sin ruptura
tras cerrar el IB no hay extensiones.
- **Estructura principal y movimiento inmediato (1.6.2):** OTF, fase de mercado, tipo
de apertura y tendencia estructural usan siempre velas de 30 min, con independencia
de la temporalidad visual. El movimiento inmediato (dirección e impulso) usa velas
de 5 min y no modifica la estructura principal. Ver AMB-22.

### Transiciones de extremos contrarios

| Par | Probabilidad inicial | Probabilidad contraria | Condición de la contraria |
|---|---:|---:|---|
| ONH / ONL | 97 % (P-14) | 28 % (P-15) | OVN en balance y rango 80–120 pts (máximo 130) |
| IBH / IBL | 96 % (P-16) | 21 % (P-17) | al alcanzar el primer extremo del IB |
| PH / PL | 76 % (P-18) | 11 % (P-19) | sin condición adicional escrita |

- Mientras ningún extremo se alcance, los dos muestran la probabilidad inicial.
- Al alcanzar el primero, ese extremo queda `ALCANZADO` con la cifra inicial y el
  contrario pasa al escenario de agotamiento con su cifra documentada, si cumple
  la condición. Si no la cumple queda `DESCARTADO` (la condición falla) o
  `NO APLICABLE` (no hay datos para evaluarla) y **no** muestra la cifra inicial.
- ONH/ONL: la prueba se mide en barras RTH que tocan ONH u ONL (mecha incluida).
- IBH/IBL: la prueba se mide **después** de cerrar la primera hora (10:30), no
  durante ella. La primera hora es el propio IB y siempre tocaría sus extremos.
- PH/PL: la prueba se mide en barras RTH que tocan PH o PL.
- P-17 muestra 21 % con el escenario `EXTREMO CONTRARIO` en cuanto se alcanza el
  primer extremo del IB, aunque no haya Open Auction ni Poor High/Low detectado
  (corrección pedida por el usuario en 1.6.1): nunca se deja el extremo contrario
  como una línea sin cifra ni conserva el 96 %.
- P-22 (Half GAP 94 %) solo aplica si la apertura está **fuera** del rango previo.
  Con apertura `DENTRO PREV` queda `NO APLICABLE` con la nota
  `SIN CONDICIÓN: REQUIERE APERTURA FUERA DEL RANGO PREVIO`, sin barra, sin 94 % y
  sin dibujarse; el nivel `HG` sigue como referencia de precio. La figura P-22
  tampoco aparece en el catálogo `PROBABILIDADES` en ese caso.
- P-15 con rango OVN 612.50 pts: `DESCARTADO`, sin barra y con el motivo en el panel.

### Estados

| Estado | Significado |
|---|---|
| `ACTIVO` | Escenario válido, objetivo pendiente. |
| `ALCANZADO` | El precio alcanzó el objetivo; el registro se conserva. |
| `INVALIDADO` | Existe en el modelo, pero **ninguna regla escrita lo asigna** (M-02 pendiente). |
| `DESCARTADO` | El filtro documentado del escenario no se cumple. |
| `NO APLICABLE` | No hay datos o una condición pendiente para evaluar el escenario. |

- Sin duplicados: un precio se proyecta una sola vez.
- El bloque `PROBABILIDADES Y PROYECCIONES ACTIVAS` y las líneas del gráfico usan
  la misma lista (`_projections`) y el mismo estado. El gráfico solo dibuja
  `ACTIVO` y `ALCANZADO`; `DESCARTADO` y `NO APLICABLE` quedan en el panel con su
  motivo.

### Relaciones pendientes de documentación

| Evento o relación | Qué falta |
|---|---|
| Ruptura de ORB High/Low | regla, objetivo y probabilidad (AMB-07: el ORB no tiene cifras propias) |
| Test de ORB High/Low | regla y estadística |
| Alcance de VAH/VAL | probabilidad y objetivo asociado (solo se usan en ORR, C-03) |
| Excepción de P-19 | sesión previa muy estrecha (~144 pts): no hay regla cuantitativa |
| Invalidación de proyecciones | regla M-02 |
| Invalidación de targets por estructura | regla M-02 |
| Rechazo / aceptación | definición y regla de proyección |
| Ruptura del OVN | objetivo y probabilidad asociados |
| P-03 (reingreso 76 %) | su objetivo PH/PL ya lo cubre P-18; no se duplica |
| P-23 (6 %) | complemento de P-22, sin fila propia (AMB-15) |
| P-09 (45 % EST) | porcentaje formal, Sesión 3 Parte 2 |
