# 02 — Ambigüedades de los apuntes y decisiones tomadas

Regla: cuando los apuntes no definen algo, no se inventa. Se documenta aquí, se
crea un parámetro y **el valor por defecto es el más conservador**.

## AMB-01 — Horario del RTH y del cierre del día

**Conflicto en los apuntes.** El perfil RTH se describe como 09:30–18:00, pero la
liquidación de cierre se describe entre 15:30 y 16:10 NY. Si se usa 18:00 como cierre,
el GAP se calcula contra un precio de las 18:00, no contra el cierre de la sesión.

**Decisión.** El cierre del RTH es un parámetro. Por defecto **16:00**, que es el
cierre de la sesión regular de CME. La ventana de liquidación (15:30–16:10) queda
documentada y se usará en V4 para el escenario de cierre; no cambia el cálculo del GAP.

**Parámetros:** `RTH end`, `RTH start`.

## AMB-02 — Base horaria de la barra (`IndicatorCandle.Time`)

**Hecho verificado.** ATAS entrega la hora de la barra en la hora del *market data*
del instrumento, normalmente UTC en futuros CME, con `DateTimeKind.Unspecified`. La
documentación de ATAS pide no convertirla con `ToLocalTime` ni `ToUniversalTime`.
La hora que muestra el gráfico es la de la barra más `InstrumentInfo.TimeZoneOffset`.

**Decisión.** Dos modos, uno por defecto:

- `Utc` (por defecto): se interpreta que la barra viene en UTC y se convierte a la
  zona real de Nueva York, con horario de verano.
- `MarketTimeZoneIsNewYork`: la hora de la barra ya es hora de pared de Nueva York
  (caso del usuario que configuró el instrumento en zona Nueva York).

**Cómo comprobarlo:** el bloque ESTADO DEL MERCADO muestra la hora de Nueva York de la
última barra. Si no coincide con el reloj de Nueva York, cambia `Time base`.

## AMB-03 — Clasificación del tamaño del IB

Los apuntes dan 120–150 pts como normal y «180–250 puede descartar Normal Variation».
El tramo 150–180 no está definido.

**Decisión.** Cuatro clases: below normal (< 120), normal (120–150), above normal
(150–180, tramo intermedio sin etiqueta estadística) y large (≥ 180). Ningún valor se
usa como límite rígido: los cuatro cortes son parámetros.

## AMB-04 — Forma del inventario Overnight (D / P / b)

Los apuntes describen la forma con palabras y no dan umbrales numéricos. El prompt
prohíbe decidir la forma solo por una imagen aproximada cuando hay volumen.

**Decisión.** `ProfileClassifier` calcula POC y value area al 70 % sobre el volumen
por precio real y clasifica con dos parámetros:

- `Balance: value area / range (%)` = **50**. El value area del 70 % debe cubrir al
  menos la mitad del rango (perfil ancho, tipo D).
- `Balance: POC band (%)` = **35**. El POC debe estar en la banda central
  (35 %–65 % del rango). Fuera de esa banda: desequilibrio hacia ese extremo.

Si no hay volumen por precio (instrumento o temporalidad sin datos), la forma queda
`UNKNOWN` y el dashboard muestra `-`. **Estos dos umbrales son nuestros, no del
curso.** Se marcan en la documentación como provisionales hasta calibrarlos con
datos de NQ.

## AMB-05 — Porcentaje de Open Auction

**Falta en los apuntes** (Sesión 3, Parte 2). El usuario autorizó un valor estimado por
complemento: 100 − 33 (Open Drive) − 22 (Open Rejection Reverse) = **45 %**. La fila
P-09 se muestra como `45 % EST` y el catálogo dice «estimado, pendiente Sesión 3 Parte 2».
No es una cifra del curso: se cambia en cuanto llegue la clase.

## AMB-06 — Porcentajes de apertura 64–70 %

Los apuntes dan un rango, no un número. **Decisión:** se muestra como «64–70 %» tal
cual, nunca como una cifra única. Tampoco se convierte en probabilidad de ganar.

## AMB-07 — ORB vs IB

El prompt es explícito: son módulos distintos y el ORB no tiene estadística propia.
**Decisión:** el ORB se calcula y se dibuja por separado, sin porcentajes y sin
atribuirle los datos del IB. En el gráfico el ORB va **sin relleno** para no tapar el IB,
que ocupa la misma franja horaria inicial.

## AMB-08 — Punto de anclaje de las extensiones

«Extensión del 150 %» puede significar varias cosas (multiplicar el rango, medirlo
desde la apertura, medirlo desde el extremo roto). **Decisión:** V1 no proyecta
extensiones. En V4 el anclaje será un parámetro con tres opciones documentadas
(desde el extremo roto, desde el punto medio, desde la apertura) y el valor por
defecto será el extremo roto.

**Aplicado en la 1.4.6.0 (T-01):** `ExtensionAnchor` con `BrokenExtreme` (por
defecto), `Midpoint` y `RthOpen`. Los detalles de cuándo existe la extensión están en
AMB-19.

## AMB-09 — Días sin sesión (feriados y rollover)

No definido en los apuntes. **Decisión:** el motor no rellena días vacíos. Si no llegan
barras para un día RTH, no hay rango y no hay GAP. Un contrato con hueco no genera
rangos falsos porque todo se deriva de las barras presentes.

## AMB-12 — Desde dónde se mide una distancia manual

Un target por distancia («100 puntos») necesita un punto de partida. Si se mide desde el
precio actual, el target se mueve con el precio y deja de servir.

**Decisión.** El ancla es un parámetro con dos opciones: **apertura del RTH** (por
defecto, fija durante el día) y **precio actual** (para un target relativo al momento de
mirar). Si hay precio, el precio manda y la distancia se ignora.

## AMB-13 — Cuándo se recalcula el value area del RTH

El value area necesita ordenar los precios del perfil. Hacerlo en cada tick costaría
trabajo sin cambiar el resultado que el trader ve.

**Decisión.** POC/VAH/VAL del RTH se recalculan **en cada barra nueva**, no en cada
tick. Dentro de la barra en curso el value area puede quedar un tick atrás; la barra
siguiente lo corrige. El value area de una sesión abierta es provisional por naturaleza:
cambia mientras llega volumen.

## AMB-14 — Qué estadísticas del catálogo se muestran y cuáles no

El catálogo tiene 23 cifras. Mostrar todas a la vez sería ruido: una cifra de Open
Drive no dice nada si no se sabe el tipo de apertura.

**Decisión.** Se muestra una cifra solo cuando su condición existe en los datos:

- P-01 / P-20 solo con apertura dentro del rango anterior; P-02, P-03 y P-21 solo con
apertura fuera.
- P-04 con inventario en balance; P-05 y P-06 con desequilibrio.
- P-15 solo con OVN en balance **y** rango 80–120 (máximo 130, la condición escrita en el manual; V4.4).
- P-19 solo cuando un PH/PL ya se testeó.
- P-14, P-16, P-18 y P-22 solo cuando el rango que comparan ya está formado.
- P-07, P-08 y P-09 se muestran cuando C-03 conoce el tipo de apertura. P-10 a P-13,
  P-17 y P-23 esperan a la fase completa, el exceso o el tipo de día (V4 y V5).

Ninguna cifra se inventa para rellenar un bloque.

## AMB-15 — P-23 no tiene fila propia

P-23 (6 %) es el complemento de P-22. Pintar las dos en el mismo panel es la misma
información dos veces, y la regla del catálogo prohíbe sumar o multiplicar
probabilidades condicionales. **Decisión:** se muestra P-22 con su estado; P-23 queda
en la documentación, sin fila en el dashboard.

## AMB-11 — Qué cuenta como ruptura del Overnight

Los apuntes hablan de ruptura y de reingreso, sin decir si basta una mecha o hace falta
cierre.

**Decisión.** Ruptura = **cierre de una barra RTH fuera de ONH/ONL**. Reingreso = cierre
de vuelta dentro del rango después de esa ruptura. Una mecha que toca el nivel no cuenta:
si contara, casi todos los días marcarían ruptura en los dos lados. Las dos marcas duran
hasta el final del día y el dashboard las muestra como `OVN BREAK` y `OVN REENTRY`.

## AMB-10 — Temporalidad mayor que la sesión

Con barras de 1 hora el ORB de 30 minutos no se puede medir. **Decisión:** el motor
calcula la mediana de la duración de las barras y marca `TF TOO LARGE` en el
dashboard cuando el ORB o el IB no son medibles. No oculta el dato: lo avisa.

## AMB-16 — Qué niveles son targets automáticos

**Falta en los apuntes.** Las reglas T-03 y T-04 dicen «GAP y Half GAP» y «PH / PL,
POC / VAH / VAL» como target, sin decir cuál POC/VAH/VAL ni si conviven con los
targets manuales.

**Decisión.** Los targets automáticos salen solo de niveles que el motor ya calculó,
nunca de precios inventados: PH, PL, PC, POC/VAH/VAL del día anterior (fijos durante
el día) y Half GAP cuando hay GAP. El POC/VAH/VAL del RTH en curso no se usa como
target porque se mueve con cada barra. Si un precio ya es un target manual o de otro
nivel, no se repite. Se pueden apagar con el ajuste `Show level targets`. El estado
(pendiente / alcanzado) es el mismo que en los manuales: alcanzado si el rango RTH lo
tocó. Sin probabilidad propia (T-06).

## AMB-17 — Parámetros de V4 (apertura, OTF, fase, Normal Day)

El manual del curso describe las reglas con palabras y el usuario autorizó fijar valores
por defecto configurables. Todo se mide con **velas de 30 minutos** construidas desde
las barras del gráfico (cualquier temporalidad que divida 30 minutos: 1, 2, 3, 5, 6,
10, 15 o 30). Con barras de 60 minutos o más el contexto queda `-` / `UNDETERMINED`.

**C-03, tipo de apertura.** Se calcula con las dos primeras velas de 30 min completas
(09:30–10:00 y 10:00–10:30) y se recalcula al cerrar cada vela nueva. Orden de prioridad:

1. **Open Auction por agotamiento:** rango de la primera vela de 30 min entre 90 y 120
   puntos (ambos incluidos). Parámetros `Open Auction: first candle min/max`.
2. **Open Auction por regla del 50 %:** 3 velas de 30 min seguidas que devuelven ≥ 50 %
   de su recorrido. «Devuelve ≥ 50 %» = la mecha contra la dirección del cuerpo cubre
   al menos la mitad del rango de la vela (alcista: máximo − cierre; bajista: cierre −
   mínimo). Si aparece después, invalida Open Drive/ORR y cambia el tipo a Open Auction.
   Parámetro `Open Auction: returns in a row` (3 por defecto; 2 también se puede poner).
3. **Open Drive:** primera vela direccional con mecha inicial ≤ 25 % del rango y cierre
   a ≤ 25 % del extremo; ninguna de las dos primeras velas devuelve ≥ 50 %; la segunda
   vela extiende el extremo en la misma dirección sin vulnerar el extremo opuesto de la
   primera (OTF). Parámetros `Open Drive max first wick` y `close near extreme` (25 %).
   El 25 % y el «cierre cerca del extremo» son nuestros: el curso no da el número.
4. **Open Rejection Reverse (ORR):** en las dos primeras velas el precio toca cualquier
   nivel clave (ONH, ONL, VAH o VAL del día anterior), esté del lado del Open que esté.
   ORR bajista: el máximo de las dos velas llega al nivel o lo supera y la segunda vela
   cierra por debajo del nivel y del Open. ORR alcista: el mínimo de las dos velas llega
   al nivel o lo baja y la segunda vela cierra por encima del nivel y del Open. Si no hay
   ningún nivel clave disponible, no se clasifica.

Si ninguna regla se cumple, el tipo queda `-` (desconocido). No se fuerza Open Auction.

**C-07, One Time Framing.** Secuencia de velas de 30 min completas: alza = máximo mayor
y mínimo no menor que la vela anterior; baja = mínimo menor y máximo no mayor. El
dashboard muestra la dirección y el número de velas de la racha (`OTF UP x3`).

**C-04, fase.** Con la última pareja de velas de 30 min completas:

- vela dentro de la anterior (máximo ≤ máximo previo y mínimo ≥ mínimo previo) →
  `BALANCE`; el rango de las dos velas (máximo y mínimo de la anterior) es el rango
  inicial de balance y se muestra en la fila `BALANCE`;
- si no, y hay OTF activo → `TREND UP` / `TREND DOWN`;
- si no → `UNDETERMINED`.

**C-09, Normal Day.** Rango del IB (primera hora) **mayor** que 230 puntos, solo cuando
el IB ya cerró (10:30 NY). Parámetro `Normal Day: IB min` (230). Exactamente 230 no es
Normal Day.

## AMB-18 — Festivos y cierres tempranos (S-09)

El manual no trae el calendario. El usuario autorizó una lista interna de fechas CME/US.
`HolidayCalendar` incluye **2024, 2025, 2026 y 2027**: festivos de mercado (Año Nuevo,
MLK, Presidentes, Viernes Santo, Memorial, Juneteenth, Independencia, Trabajo,
Acción de Gracias, Navidad) y cierres tempranos CME (día antes/después de
Independencia, día después de Acción de Gracias, Nochebuena).

**Decisión conservadora:** una fecha de la lista no se usa como día de referencia. La
sesión siguiente toma PH/PL, cierre, POC/VAH/VAL y GAP de la sesión americana normal
anterior. El día de cierre temprano sigue aceptando barras (el indicador no cambia el
horario de cierre por fecha); solo se omite como referencia, porque el curso no da la
hora exacta de cierre temprano. El filtro se puede apagar (`Skip holiday sessions as
reference`) y se pueden añadir fechas con `Extra holiday dates` (formato `yyyy-MM-dd`
separadas por coma).

**Calendario revisado (2026-12-15):** las fechas de 2024–2026 son el calendario CME/US
estándar. Las de 2027 se contrastaron con el calendario CME publicado: festivos con
cierre temprano (MLK, Presidentes, Memorial, Juneteenth 18-jun, Independencia observada
5-jul, Trabajo, Acción de Gracias 25-nov), cierres completos (Año Nuevo, Viernes Santo
26-mar, Navidad observada 24-dic) y un cierre temprano extra (26-nov). No hay cierre
temprano el 2-jul ni el 23-dic.

## AMB-19 — Cuándo existe la extensión del IB (T-01)

La regla T-01 dice «extensión del IB: 50 %, 100 %, 150 %, 200 % (anclaje configurable)»,
pero no dice desde qué extremo, ni si se pintan los dos lados, ni desde cuándo.

**Decisión (actualizada en 1.6.2).**

- La extensión se calcula solo cuando el IB ya cerró (10:30 NY) y hubo una ruptura
  después del cierre: ruptura de IBH → serie `U`; ruptura de IBL → serie `D`. Se
  calculan las dos series, pero solo las del lado de la primera ruptura son
  operativas y solo en un Normal Variation Day. El lado contrario queda como
  `REFERENCIA`; en un Normal Day o sin filtros de Normal Variation todas las
  extensiones son `REFERENCIA`. Mientras el precio siga dentro del IB no hay
  extensiones (AMB-22).
- Cada nivel es `ancla ± k × rango del IB`, con k = 50, 100, 150 y 200 % del rango.
- Anclaje (`ExtensionAnchor`): el **extremo roto** (IBH arriba, IBL abajo) por defecto,
  el **punto medio** del IB o la **apertura del RTH** (AMB-08).
- Desde 1.6.2 el nombre siempre lleva la dirección (`IB 50% U`, `IB 50% D`), porque
  ambas series existen en cuanto hay una ruptura válida.
- Son targets automáticos con la misma regla de estado que los demás: alcanzado si el
  rango RTH ya lo tocó. Si un precio ya es target manual o de otra serie, no se repite.
- No tienen probabilidad propia (T-06). Se apagan con `Show IB extensions`.
- El IB es el del día en curso y el ancla no cambia durante el día (el extremo roto
  es un valor fijo desde el cierre del IB).

## AMB-20 — Proyecciones dinámicas de objetivos (V4.3)

El pedido pide proyectar sobre el gráfico el objetivo y la probabilidad de un evento,
sin inventar asociaciones. Repaso del material existente:

**Asociaciones que sí están escritas y se proyectan:**

| Regla | Evento que la activa | Objetivo(s) | Probabilidad | Condición de la regla |
|---|---|---|---|---|
| P-14 | RTH abierto con el OVN cerrado | ONH, ONL | 97 % | OVN formado y completo |
| P-18 | RTH abierto con día anterior formado | PH, PL | 76 % | PreviousRth formado |
| P-16 | IB cerrado (10:30) | IBH, IBL | 96 % | IB completo |
| P-22 | GAP vigente | HG (Half GAP) | 94 % | Gap.IsValid y apertura fuera del rango previo |
| P-20 / P-21 | Apertura dentro / fuera del rango previo | PC, P-POC | 86 % / 55 % | PreviousRth formado |
| T-01 | Ruptura de un extremo del IB tras cerrarlo | IB 50/100/150/200 % | sin probabilidad (T-06) | extensión calculada por `TargetEngine.BuildExtensions` |

- **Estado `ACTIVO` / `ALCANZADO`**: mismo criterio que ya usan `ProbabilityEngine` y
  `TargetEngine` (el rango RTH tocó el nivel; en las extensiones, el estado del
  target). Se conserva el registro al alcanzarlo; solo cambia la etiqueta.
- **`INVALIDADO`**: el pedido lo define «según las reglas existentes», pero no hay
  ninguna regla escrita de invalidación de targets (M-02 sigue en V4). No se inventa:
  el estado existe en el modelo pero ninguna regla lo asigna hoy.
- **Un precio, una línea**: si dos reglas apuntan al mismo precio (por ejemplo P-15 o
  P-19 con ONH/ONL o PH/PL), se conserva la proyección principal (P-14 / P-18) y no
  se duplica la línea. Las cifras P-15/P-19 siguen en PROBABILIDADES.
- **Inicio de la línea**: barra del evento cuando el motor la conoce (primera barra
  que toca ONH/ONL o PH/PL, primera barra que rompe el IB tras cerrarlo; campos
  `OvernightFirstTouchBar`, `PreviousFirstTouchBar`, `InitialBalanceBreakUpBar`,
  `InitialBalanceBreakDownBar` de `SessionSnapshot`). Son solo números de barra para
  dibujar; no cambian rangos ni señales. Si el evento es la apertura del RTH o el
  cierre del IB, se usa la barra de inicio del RTH o la última barra del IB.
- **Sin asociación escrita, no hay proyección:** la ruptura de ORB High/Low que cita
  el pedido no tiene regla ni estadística en el proyecto (AMB-07: el ORB no tiene
  cifras propias). Queda pendiente de configuración; no se le asigna objetivo ni
  porcentaje. Tampoco se inventan objetivos para la ruptura del OVN ni para P-03
  (su objetivo PH/PL ya lo cubre P-18 con el mismo 76 %).
- **La probabilidad no es señal:** cada proyección muestra la cifra del catálogo,
  con la marca `NO ES SEÑAL` en el bloque y `NO VERIFICADO` en PROBABILIDADES.
- **Ajustes:** `Mostrar proyecciones en el gráfico` y `Mostrar bloque proyecciones`
  apagan solo la presentación; el cálculo sigue igual.

Lo que falta para ampliar proyecciones: regla de ruptura de ORB con objetivo y
estadística, regla de invalidación (M-02) y umbral de exceso (R-12).

## AMB-21 — Motor de escenarios condicionales (V4.4)

El pedido pide interpretar los eventos del mercado y actualizar las probabilidades
de los extremos contrarios sin inventar nada. Se implementó solo lo que está
escrito en el manual y en el catálogo.

**Transiciones documentadas.**

| Par | Inicial | Contraria | Condición de la contraria |
|---|---:|---:|---|
| ONH / ONL | 97 % (P-14) | 28 % (P-15) | OVN en balance y rango 80–120 pts (máximo 130) |
| IBH / IBL | 96 % (P-16) | 21 % (P-17) | al alcanzar el primer extremo del IB |
| PH / PL | 76 % (P-18) | 11 % (P-19) | sin condición adicional escrita |

- **ONH / ONL.** Antes de tocar ningún extremo, ONH y ONL muestran 97 %. Al tocar
  el primero, ese extremo queda `ALCANZADO` con 97 % y el contrario pasa a P-15 con
  28 % si el OVN está en balance y su rango está entre 80 y 130 puntos (el manual
  dice «80–120 (máximo 130)»). Si el rango es 612.50 puntos, P-15 queda `DESCARTADO`
  con el motivo `OVN 612.50 PTS FUERA DE 80–130`; si no hay perfil de volumen para
  evaluar el balance, `NO APLICABLE`. La cifra inicial 97 % no se muestra en el
  extremo contrario después del primer toque.
- **IBH / IBL.** Antes de tocar ningún extremo tras cerrar la primera hora, ambos
  muestran 96 %. El toque se mide **después de las 10:30**, no durante la primera
  hora: el IB es la primera hora y su rango siempre tocaría IBH/IBL. Antes de esta
  versión P-16 usaba el rango RTH completo y daba `CUMPLIDO` siempre; se corrigió.
  Al tocar el primero, el contrario pasa a P-17 con **21 %** y escenario
  `EXTREMO CONTRARIO` (`ACTIVO`, o `ALCANZADO` si después se toca el contrario),
  se dibuja en el gráfico y aparece en el bloque compartido. Ya no se exige Open
  Auction ni Poor High/Low detectado para mostrar la cifra (corrección pedida por
  el usuario en 1.6.1); el extremo contrario nunca queda como línea sin cifra ni
  conserva el 96 %. El toque se sigue midiendo después de cerrar la primera hora.
- **PH / PL.** Antes de tocar ninguno, ambos muestran 76 %. Al tocar el primero, el
  contrario pasa a P-19 con 11 % (sin condición adicional escrita). La excepción
  del manual sobre una sesión previa muy estrecha (~144 pts) no tiene regla
  cuantitativa: no se aplica y queda pendiente.
- **Un extremo alcanzado no cambia la cifra inicial del propio extremo:** P-14,
  P-16 y P-18 son «alcanzar al menos uno»; la cifra de agotamiento es la del
  contrario (P-15, P-17, P-19). No se confunden.
- **Si los dos extremos se tocan en la misma barra** no hay orden «primero»:
  ambos conservan la cifra inicial P-14/P-16/P-18 como `ALCANZADO`.

**Estados nuevos.** `ACTIVO` y `ALCANZADO` como antes; `DESCARTADO` cuando falla un
filtro escrito; `NO APLICABLE` cuando falta un dato o una condición pendiente;
`INVALIDADO` sigue sin regla que lo asigne (M-02). El gráfico dibuja solo `ACTIVO`
y `ALCANZADO`; `DESCARTADO` y `NO APLICABLE` se ven en el panel con su motivo.

**Eventos detectados y su uso:**

- Alcance de ONH / ONL → P-14 y, tras el primero, P-15.
- Alcance de PH / PL → P-18 y, tras el primero, P-19.
- Test de IBH / IBL tras las 10:30 → P-16 y, tras el primero, P-17.
- Ruptura de IBH / IBL tras cerrar el IB → extensiones T-01 (sin probabilidad).
- Alcance de Half GAP → P-22.
- Alcance de cierre previo o POC → P-20 / P-21.
- Ruptura o test de ORB → sin regla ni estadística: no se proyecta.
- Alcance de VAH / VAL → solo se usa en ORR (C-03); sin probabilidad ni objetivo
  asociado: no se proyecta.
- Rechazo, aceptación e invalidación → sin regla escrita: no se proyecta.

**Cambio de cálculo corregido:** P-16/P-17 usan la primera barra posterior al cierre
del IB que toca IBH o IBL (campos `InitialBalanceHighTestBar` y
`InitialBalanceLowTestBar`). Los toques de OVN y PH/PL usan la barra concreta
(`OvernightHighTouchBar`, `OvernightLowTouchBar`, `PreviousHighTouchBar`,
`PreviousLowTouchBar`). Son solo números de barra para dibujar y evaluar eventos;
no cambian rangos, niveles ni probabilidades.

**Panel y gráfico:** el bloque `PROBABILIDADES Y PROYECCIONES ACTIVAS` muestra
evento → escenario, objetivo, precio, probabilidad, estado y barra; comparte la
misma lista `_projections` que el gráfico. Los escenarios descartados no tienen
barra y llevan su motivo debajo. Las etiquetas del gráfico van en dos líneas
(escenario → objetivo y probabilidad destacada; precio y estado) y en una columna
separada de las etiquetas de niveles, con línea guía cuando la etiqueta se separa
del precio real. El sombreado del OVN baja a opacidad 6 por defecto.

**Half GAP (P-22 94 %).** La estadística corresponde a «alcanzar el 50 % del GAP
cuando intenta cerrarlo desde fuera del rango». En 1.6.1 se aplica el filtro de
ubicación de apertura: con `DENTRO PREV` la proyección P-22 queda `NO APLICABLE`
con la nota `SIN CONDICIÓN: REQUIERE APERTURA FUERA DEL RANGO PREVIO`, sin barra,
sin 94 % y sin dibujarse; la figura P-22 tampoco se añade al catálogo
`PROBABILIDADES`. El nivel `HG` sigue como referencia de precio (TargetEngine no
cambia). Con `ENCIMA PREV` o `DEBAJO PREV` (apertura fuera) y GAP vigente, P-22
muestra 94 % como antes. Si no hay ubicación de apertura, queda `NO APLICABLE`
con la nota `SIN UBICACIÓN DE APERTURA`.

## AMB-22 — Estructura de 30 min, movimiento de 5 min y extensiones contextuales (1.6.2)

**Estructura principal.** El manual define tipo de apertura, One Time Framing y fase
con velas de 30 minutos. Desde 1.6.2 `SessionEngine` construye siempre sus propias
velas de 30 min (`RthCandles30`) agrupando las barras del gráfico por reloj de Nueva
York, sea cual sea la temporalidad visual (1, 3, 5, 15 o 30 min; con 60 min o más no
se puede construir y todo queda `INDETERMINADO`). Solo se usan velas de 30 min
completas; la vela en curso nunca cambia OTF ni fase. Si no hay dos velas completas
suficientes, la fase y el OTF quedan `INDETERMINADO`. Un retroceso de dos velas de 5
min dentro de la vela de 30 min en curso no cambia la estructura principal.

**Movimiento inmediato.** La lectura inmediata (dirección de la última vela de 5 min
completada e impulso por One Time Framing de 5 min) se calcula aparte con
`RthCandles5` y `MarketContextEngine.EvaluateImmediate`. Solo existe en gráficos de
1 o 5 min (temporalidades que dividen 5 min); en 3 y 15 min se muestra
`INDETERMINADO`. No altera la estructura de 30 min.

**Normal Variation Day (C-08 parcial).** Se confirma con los filtros escritos que se
pueden medir: 1) apertura direccional (Open Drive u ORR); 2) IB formado y cerrado con
tamaño positivo y no mayor que el máximo normal configurado (150 pts por defecto; «un
IB menor no preocupa», y el tramo 150–180 no está definido, así que solo se confirma
hasta el máximo normal); 3) exceso de apertura: espacio entre el extremo de la primera
vela de 30 min en la dirección de la apertura y la segunda vela (`segunda.Open` o
`segunda.Low` por encima de `primera.High` en alcista; espejo en bajista). El umbral
cuantitativo del exceso (R-12) sigue pendiente y este criterio es la lectura mínima
binaria de la frase del manual. Normal Day (IB > 230) tiene prioridad sobre Normal
Variation.

**Extensiones IB contextuales.** Con el IB cerrado y una ruptura posterior de IBH o
IBL (campos `InitialBalanceBreakUpBar` / `InitialBalanceBreakDownBar`), se calculan
las cuatro extensiones de cada lado con el ancla configurada. Solo son operativas y
se proyectan como T-01 las del lado de la primera ruptura (si ambas rompen en la
misma barra, se prioriza `U`) y solo si el día es Normal Variation. El lado contrario,
los días Normal Day y los días sin filtros de Normal Variation quedan marcados
`IsReference` con nota de contexto; el panel los muestra en `EXTENSIONES IB
(REFERENCIA)` con insignia `REFERENCIA`, y el gráfico solo los dibuja si se activa
`Mostrar extensiones IB de referencia` (por defecto no). No hay extensiones si no
hay ruptura válida tras cerrar el IB.

**Pendientes de documentación:** los de la tabla de `docs/01` sección H
(ruptura/test de ORB, VAH/VAL, excepción de P-19, invalidación M-02,
rechazo/aceptación, ruptura del OVN, P-03, P-23, P-09 formal). R-12 sigue
pendiente para el exceso y P-13, pero ya no bloquea P-17.
