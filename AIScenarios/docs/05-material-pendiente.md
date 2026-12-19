# 05 — Material pendiente y parámetros confirmados

**Fecha:** 2026-12-19
**Origen:** decisiones del responsable técnico para cerrar las brechas de la Fase 1
y destrabar el Issue #4.
**Alcance:** define los objetivos y parámetros de AI SCENARIOS. **No** cambia
`SessionIntelligence/src/`, `tests/` ni `dist/`. El Core enlazado se mantiene como
código fuente de solo lectura.

Estados de cada punto:

- `DOCUMENTADO`: la definición existe en el material del curso.
- `DECIDIDO`: el curso no da un número; el responsable confirmó el criterio o parámetro
  para AI SCENARIOS.
- `PENDIENTE`: falta material del curso. No se inventa el valor.

## 1. Lista cerrada del Issue #4

| # | Punto | Qué hay en el material del curso | Estado | Decisión / parámetro de AI SCENARIOS |
|---|---|---|---|---|
| 1 | Umbral de exceso (R-12 / filtro 3 de C-08) | Manual §5 y §7: «espacio en el cuerpo o una mecha entre el extremo de la primera y la segunda vela de 30 minutos». No fija mínimo en puntos | **DECIDIDO** | `ExcessMinTicks` configurable en ticks o puntos. Valor inicial **0 ticks** (solo exige que exista el espacio). 1 tick = 0.25 pts en NQ/MNQ. No es cifra del curso. Exceso y Poor High/Low son **mutuamente excluyentes**: una diferencia de 0 ticks es Poor High/Low y nunca exceso (ver 2.3 y 2.5) |
| 2 | Neutral Day (C-10) | Manual §5: prueba o expande un extremo del IB, la ruptura falla y el precio cruza todo el IB hasta el extremo opuesto. Sin porcentajes | **DECIDIDO** (mecánica) / **PENDIENTE** (cifras) | Se detecta solo la mecánica: testea/expande un extremo del IB, falla y cruza el IB hasta el extremo opuesto. Los porcentajes oficiales quedan pendientes de Sesión 4 Parte 2; no se muestra ninguna cifra |
| 3 | P-09 Open Auction | Manual §4: «porcentaje formal pendiente; falta la Parte 2 de la Sesión 3». Solo existe 45 % estimado por complemento | **PENDIENTE** (cifra oficial) | Se mantiene el texto «45 % (estimado / pendiente de Sesión 3 Parte 2)». `official = false`. Nunca se presenta como cifra oficial ni como probabilidad de ganar |
| 4 | Aceptación / rechazo | Manual §7 y §9 hablan de reacción y fallo, sin umbrales numéricos de tiempo, volumen o cierres | **DECIDIDO** | Sin filtro duro. Se expone como métrica informativa o parámetro configurable. No confirma escenarios hasta que exista un umbral definido |
| 5 | Poor / Weak High/Low | Manual §7: Poor = dos o más velas con máximos/mínimos planos o iguales; Weak = reacción mecánica exacta al tick o a 1–2 ticks en niveles obvios, o estancamiento de 1–2 puntos durante 1–3 horas / 2–4 intentos | **DECIDIDO** | Ver definiciones exactas en la sección 2.5. Tolerancias y rangos configurables |
| 6 | Excepción de P-19 | Manual §6: sesión previa extremadamente estrecha (~144 pts frente a 250–300 habituales). Sin regla cuantitativa | **DECIDIDO (provisional)** | Umbral provisional **configurable**: rango RTH previo **≤ 150 puntos**. Referencia: 144.75 pts del ejemplo del curso frente a 250–300 puntos normales. Ver sección 2.7. No es cifra oficial del curso; se calibra con datos reales (Issue #1) |
| 7 | Inventario OVN (AMB-04) | Manual §4: balance = oscila y abre/cierra cerca de niveles similares, perfil parecido a una D aunque no sea perfecto; desequilibrio = se desplaza en una dirección, cierra en un extremo y forma perfil P, b o alargado. Sin cortes fijos de 50 % / 35 % | **DECIDIDO** | Criterio combinado y configurable en la sección 2.4. El Core original no se altera |
| 8 | Área de Valor (68 % vs 70 %) | Manual §3 y §7: el estándar del curso es 68 %. El indicador original usa 70 % por defecto | **DECIDIDO** | AI SCENARIOS usa **68 % por defecto**, configurable. El original sigue en 70 %. Las pruebas de paridad usan 70 % y la diferencia con 68 % se documenta |
| 9 | Order Flow (Bid/Ask/Delta), HVN/LVN | Manual §9: Footprint de 10 min solo como apoyo visual opcional. No hay umbrales numéricos para absorción, agotamiento, divergencias, aceptación, HVN ni LVN | **DECIDIDO** | Se capturan `Bid`, `Ask` y `Delta` de ATAS. Se exponen como métricas informativas o parámetros configurables. Sin filtros duros ni confirmaciones automáticas hasta que exista definición |

## 2. Definiciones y parámetros confirmados

### 2.1 Área de Valor al 68 %

- **Original (sin cambios):** `SessionSpec.ValueAreaPercent = 70` en
  `SessionIntelligence/src/Core/SessionSpec.cs`. Afecta a R-08, R-09 y R-09b.
- **AI SCENARIOS:** su propia configuración (`AIScenariosSpec`) pasa
  `ValueAreaPercent = 68` al `SessionSpec` enlazado. El valor queda configurable.
- **Campos que pueden cambiar entre 68 % y 70 %:** POC, VAH y VAL del OVN, del RTH y
  del día anterior; la forma del perfil OVN (`ValueAreaRatio` → `OvernightShape`);
  ORR (usa VAH/VAL previos); y todo lo derivado (estadísticas, proyecciones y
  extensiones que usan esos niveles).
- **Pruebas de igualdad de Fase 2:**
  1. Paridad exacta con `ValueAreaPercent = 70` y el resto de parámetros iguales al
     original: 0 diferencias.
  2. Ejecución con 68 % frente al original (70 %): se registra la lista de campos que
     cambian. Es una diferencia esperada y documentada, no un fallo de paridad.
- El original no se modifica.

### 2.2 P-09 Open Auction

- Texto permitido: `45 % (estimado / pendiente de Sesión 3 Parte 2)`.
- En el contrato JSON: `official: false` y la fuente «estimado / pendiente de Sesión 3
  Parte 2».
- Prohibido mostrarlo como cifra oficial, como probabilidad de ganar o sin la marca de
  no oficial.

### 2.3 Normal Variation Day y exceso

Los tres filtros confirmados, con velas de 30 minutos de la sesión RTH:

1. **Apertura direccional:** `OpeningType` es Open Drive u ORR (alcista o bajista).
2. **Rango del IB:** IB formado y cerrado, con rango dentro de **120–150 puntos**
   (`InitialBalanceNormalMin = 120`, `InitialBalanceNormalMax = 150`). Un IB mayor de
   **230 puntos** activa Normal Day (C-09) y descarta continuaciones
   (`NormalDayInitialBalance = 230`). El tramo 150–230 no confirma Normal Variation.
   Nota del manual: «un IB menor no preocupa»; el original acepta hasta 150 como
   máximo. Se documenta esa diferencia con el filtro confirmado de 120–150.
3. **Exceso:** espacio entre el extremo de la primera vela de 30 min en la dirección
   de la apertura y la segunda vela.
   - Alcista: `max(0, segunda.Low - primera.High)`.
   - Bajista: `max(0, primera.Low - segunda.High)`.
   - Parámetro `ExcessMinTicks` (se puede expresar en ticks o en puntos; 1 tick =
     0.25 pts en NQ/MNQ). El curso no fija mínimo: valor inicial **0 ticks** (basta con
     que exista espacio). Cualquier otro valor es una decisión de configuración, no
     una regla del curso.

**Exceso y Poor High/Low son mutuamente excluyentes:**

- Una diferencia de **0 ticks** entre los extremos (máximos o mínimos exactamente
  iguales) corresponde a **Poor High/Low** y **nunca** a exceso.
- Para contar como exceso, la diferencia debe superar la tolerancia vigente de Poor
  High/Low. Con la tolerancia inicial de 0 ticks basta con un espacio real de
  **≥ 1 tick**.
- Por eso el valor inicial `ExcessMinTicks = 0` significa «existe espacio real
  (> 0 ticks)», no «diferencia 0». Si la medición da 0 ticks, el resultado es Poor
  High/Low y el exceso no aplica.

Normal Day (C-09) tiene prioridad sobre Normal Variation.

### 2.4 Inventario OVN

Criterio combinado confirmado para AI SCENARIOS (no usa cortes fijos de 50 % / 35 %):

- **Balance:**
  - la apertura y el cierre del Overnight están casi al mismo nivel, con perfil tipo
    «D» (aunque no sea simétrico);
  - rango del Overnight entre **80 y 120 puntos**, con máximo **130 puntos**.
- **Desequilibrio:**
  - el cierre del Overnight está cerca de un extremo (ONH u ONL);
  - el perfil no es «D»: «P», «b» o alargado/delgado.

Parámetros y lectura:

- `OvernightNormalMin = 80`, `OvernightNormalMax = 120`, `OvernightExceptional = 130`
  (del curso).
- La tolerancia de «casi al mismo nivel» y la de «cerca del extremo» son parámetros
  configurables. El curso no da su número; los valores iniciales se marcan
  `PROVISIONAL` y se calibran con días reales de NQ (Issue #1).
- El Core original sigue usando `ProfileClassifier` con sus umbrales propios
  (VA/rango ≥ 50 %, banda central del POC 35 %, AMB-04) y **no se toca**. AI SCENARIOS
  añade su propio clasificador (`OvnInventoryClassifier`) y muestra la fuente de su
  lectura; no sobrescribe `SessionSnapshot.OvernightShape`.

### 2.5 Poor High/Low, Weak High/Low, regla del 50 % y Neutral Day

Todas las velas son de **30 minutos** de la sesión RTH.

| Concepto | Definición confirmada | Parámetros |
|---|---|---|
| **Poor High / Poor Low** | Dos o más velas de 30 min con máximos o mínimos planos o casi iguales. Una diferencia de **0 ticks** es siempre Poor y **nunca** exceso (mutuamente excluyentes; ver 2.3) | Tolerancia `0–2 ticks`. Valor inicial `0 ticks` (igualdad exacta) |
| **Weak High / Weak Low** | (a) Reacción mecánica exacta en una referencia obvia: POC, ONH/ONL, PH/PL, VAH/VAL o Half GAP. (b) Estancamiento a 1–2 puntos durante 1–3 horas o 2–4 intentos | Tolerancia de toque `0–2 ticks`; distancia de estancamiento `1–2 puntos`; duración `1–3 horas`; intentos `2–4` |
| **Regla del 50 %** | Vela de 30 min que devuelve ≥ 50 % de su recorrido, repetida 2 a 3 veces seguidas. «Devuelve ≥ 50 %» = la mecha contra la dirección del cuerpo cubre al menos la mitad del rango (alcista: máximo − cierre; bajista: cierre − mínimo), igual que `MarketContextEngine.ReturnsHalf`. La detección es **intravela**: se evalúa durante la primera vela de 30 minutos (sin esperar su cierre) y durante la validación de liquidaciones de cierre. El criterio por **velas cerradas** queda solo como **fallback degradado**, cuando no hay datos intravela suficientes; la trazabilidad indica qué criterio se usó | `ReturnsHalfRun = 2–3`; valor inicial `3` (coherente con C-03) |
| **Neutral Day (C-10)** | Testea o expande un extremo del IB, la ruptura falla y el precio cruza todo el IB hasta el extremo opuesto | Solo mecánica; cifras oficiales pendientes de Sesión 4 Parte 2. No se muestra porcentaje |

Referencias obvias para Weak High/Low: las disponibles en el snapshot y en la capa
propia (POC, ONH/ONL, PH/PL, VAH/VAL, Half GAP). Las velas 4H que cita el manual no
forman parte de la base de 30 minutos de AI SCENARIOS.

### 2.6 Order Flow, aceptación y HVN/LVN

- **Datos a capturar de ATAS:** `IndicatorCandle.Bid`, `Ask`, `Delta` por barra, y
  `PriceVolumeInfo.Ask` / `Bid` por precio cuando la conexión los entregue (lo
  confirma el Issue #3).
- **Uso:** métricas informativas o parámetros configurables. El curso no fija
  umbrales numéricos para absorción, agotamiento, divergencias, aceptación ni
  HVN/LVN.
- **Prohibido en esta fase:** convertirlos en filtros duros o en confirmación
  automática de escenarios. Footprint de 10 min solo como apoyo visual.
- **Aceptación / rechazo:** se registra como observación informativa; no cambia el
  estado de un escenario hasta que exista un umbral definido.
- **HVN / LVN:** nodos de volumen alto/bajo expuestos como información con
  prominencia configurable; sin confirmación automática.

### 2.7 Excepción de P-19 (umbral provisional)

- **P-19** es el extremo contrario de PH/PL después de tocar PH o PL. El manual (§6)
  menciona una excepción cuando la sesión RTH previa es extremadamente estrecha
  (~144 pts frente a 250–300 normales), pero no da una regla numérica.
- **Decisión provisional para AI SCENARIOS:** parámetro configurable
  `PreviousRthNarrowThresholdPoints = 150` (en puntos). La excepción se activa cuando
  el rango RTH previo es **≤ 150 puntos**.
- **Referencia del curso:** ejemplo de sesión previa de **144.75 puntos** frente a
  rangos normales de **250–300 puntos**. El valor 144.75 no es un corte oficial; el
  corte de 150 puntos es una decisión provisional del responsable técnico.
- **Estado:** `PROVISIONAL`. Se calibra con datos reales de NQ (Issue #1). No se
  presenta como cifra oficial del curso ni como probabilidad.
- **Alcance:** el Core original (`ProbabilityEngine`) no aplica esta excepción y no
  se modifica. AI SCENARIOS la expone en su propia capa.

## 3. Pendientes reales (no bloquean la Fase 2)

| Pendiente | Estado | Fuente necesaria |
|---|---|---|
| P-09 formal (Open Auction) | `PENDIENTE` | Sesión 3 Parte 2 |
| Neutral Day: porcentajes y condición final | `PENDIENTE` | Sesión 4 Parte 2 |
| Excepción P-19: umbral de rango RTH previo ≤ 150 pts | `PROVISIONAL` | Datos reales de NQ (Issue #1); 144.75 pts es solo el ejemplo del curso |
| Umbral numérico de aceptación / rechazo | `NO ENCONTRADO` | Decisión futura |
| Umbrales de HVN / LVN | `NO ENCONTRADO` | Decisión futura |
| Tolerancias de inventario OVN (apertura≈cierre, cierre≈extremo) | `PROVISIONAL` | Datos reales de NQ (Issue #1) |
| Regla de invalidación estructural (M-02) | `PENDIENTE` | Material del curso |
| Regla de migración del área de valor (C-05) | `PENDIENTE` | Material del curso |
| Disponibilidad real de Bid/Ask/Delta | `PENDIENTE` | Issue #3 en ATAS |
| Calibración del valor del exceso y su exclusión mutua con Poor High/Low | `PROVISIONAL` | Datos reales de NQ (Issue #1) |

Ningún pendiente autoriza a inventar un número. Si falta el dato, AI SCENARIOS lo
marca como informativo, `NO APLICABLE` o `INDETERMINADO`.

## 4. Fuentes

- `SessionIntelligence/docs/06-manual-operativo-nq-mnq.md` (§3, §4, §5, §6, §7, §9).
- `SessionIntelligence/docs/02-ambiguedades.md` (AMB-04, AMB-05, AMB-17, AMB-22).
- `SessionIntelligence/src/Core/` (comportamiento real del indicador original).
- Decisiones del responsable técnico del 2026-12-19.
- Revisión técnica de Gemini (2026-12-19): exclusión mutua exceso / Poor, regla del
  50 % intravela, umbral provisional de P-19 y pruebas de diagnóstico de paridad.
