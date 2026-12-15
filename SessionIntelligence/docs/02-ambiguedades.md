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

**Cómo comprobarlo:** el bloque MARKET STATUS muestra la hora de Nueva York de la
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

**Falta en los apuntes.** No se inventa. La fila existe en el catálogo (P-09) con la
marca «pendiente en los apuntes» y no se mostrará hasta que se conozca el valor.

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
- P-15 solo con OVN en balance **y** tamaño normal (80–120).
- P-19 solo cuando un PH/PL ya se testeó.
- P-14, P-16, P-18 y P-22 solo cuando el rango que comparan ya está formado.
- P-07 a P-13, P-17 y P-23 necesitan el tipo de apertura, la fase del día o el exceso
  (V4 y V5). No se muestran y el catálogo dice por qué.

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
