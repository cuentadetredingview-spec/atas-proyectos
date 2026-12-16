# 04 — Diseño del dashboard y del gráfico (1.6)

Rediseño visual de la 1.5 más las iteraciones de la 1.6. En 1.6.2 el panel es más
compacto (menos margen, filas y separación), separa ESTRUCTURA PRINCIPAL (30 MIN) de
MOVIMIENTO INMEDIATO (5 MIN) y usa desplazamiento interno con la rueda cuando no cabe
en el alto de la pantalla. No se elimina información ni secciones. Los cambios de
lógica contextual están en AMB-21 y AMB-22. Toda la interfaz visible está en español;
se conservan las abreviaturas técnicas del trading (POC, VAH, VAL, ORB, RTH, IB,
ONH/ONL, PH/PL, OTF, GAP, HG).

## 1. Paleta y tipografía

| Elemento | Color |
|---|---|
| Fondo principal del panel | `#11151D` |
| Fondo de módulo (tarjeta) | `#191F2B` |
| Texto principal | `#E8EDF5` |
| Texto secundario / etiquetas | `#8792A5` |
| Alcista | `#20C997` |
| Bajista | `#F05B70` |
| Neutral / advertencia | `#E5B85C` |
| Información | `#659BFF` |
| Bordes y pista de barra | `#2A3345` / `#232B3A` |

Reglas de uso: verde solo para estados alcistas, rojo para bajistas, amarillo para
neutral o aviso, azul para referencias informativas y gris para secundario. Sin
gradientes, sin sombras, sin fondos brillantes.

Tipografía: **Segoe UI** (la fuente sans de Windows; Inter/IBM Plex Sans no se
empaquetan en el DLL). Tamaños relativos al ajuste `Tamaño de letra del panel`
(9 por defecto): título +1,5, títulos de sección +0,2 en negrita, cuerpo = base,
insignias base −0,5 en negrita, notas base −1,0. Todo se mide con `MeasureString`; si
el texto no cabe, se recorta con `…` en la etiqueta, nunca en los valores.

## 2. Estructura del panel

```
┌──────────────────────────────────────────────────────┐
│ INTELIGENCIA DE SESIÓN                               │
├──────────────────────────────────────────────────────┤
│ ESTADO DEL MERCADO                                   │
│  INSTRUMENTO                                  NQ     │
│  SESIÓN                          [ RTH ]             │
│  FASE DE MERCADO     [ TENDENCIA ALCISTA ]           │
│  HORA NUEVA YORK                           14:05     │
├──────────────────────────────────────────────────────┤
│ RANGOS DE SESIÓN                                     │
│                 MÁXIMO      MÍNIMO         TAMAÑO    │
│  ONH / ONL   21010.00  20880.00            130.00    │
│  IBH / IBL   21050.00  20920.00            130.00    │
│  ORBH / ORBL 21030.00  20950.00             80.00    │
│  REFERENCIAS                                         │
│  PH / PL     21400.00  21100.00            300.00    │
│  CIERRE PREV                             21290.00    │
│  POC OVN                                 21250.00    │
│  POC RTH                                 21300.00    │
│  VAH RTH                                 21330.00    │
│  VAL RTH                                 21240.00    │
├──────────────────────────────────────────────────────┤
│ CONTEXTO DE MERCADO                                  │
│  UBICACIÓN APERTURA     [ DENTRO PREV ]              │
│  TIPO DE APERTURA       [ ORR BAJISTA ]              │
│  INVENTARIO APERTURA    [ BALANCEADO ]               │
│  OTF                    [ BAJISTA x2 ]               │
│  RUPTURA OVN            [ SOBRE ONH ]                │
│  GAP                  +55.25      LLENADO 40%        │
│  HALF GAP     [ ALCANZADO ]       21330.00           │
│  TAMAÑO DE BARRA                         1 MIN       │
│  PRECIO vs OVN          [ DENTRO ]                   │
├──────────────────────────────────────────────────────┤
│ PROBABILIDADES                                       │
│  REFERENCIA DEL CURSO          [ NO VERIFICADO ]     │
│  P-01 DENTRO PREV   64-70 %        [ PENDIENTE ]     │
│  ▓▓▓▓▓▓▓▓▓▓▓▓░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░     │
│  P-18 TEST PH/PL       76 %        [ PENDIENTE ]     │
│  ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓░░░░░░░░░░░░░░░░░░░░     │
├──────────────────────────────────────────────────────┤
│ OBJETIVOS                                            │
│  MÁXIMOS                                             │
│  PH                    21400.00    120T  [ PENDIENTE ]│
│  MÍNIMOS                                             │
│  PL                    21100.00    440T  [ PENDIENTE ]│
│  POC                                                 │
│  P-POC                 21250.00    160T  [ PENDIENTE ]│
├──────────────────────────────────────────────────────┤
│ PROBABILIDADES Y PROYECCIONES ACTIVAS                 │
│  PROBABILIDAD HISTÓRICA        [ NO ES SEÑAL ]       │
│  RTH ABIERTO → EXT. OVN   ONH  21010.00   97 % [ ALCANZADO ]│
│  ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓        │
│  ALCANCE ONH → OVN OPUESTO ONL 20880.00  28 % [ ACTIVO ]│
│  ▓▓▓▓▓▓▓▓▓▓▓▓▓▓░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░        │
│  OVN 612.50 PTS FUERA DE 80–130                       │
└──────────────────────────────────────────────────────┘
```

(Esquema; la alineación real la calcula el renderizador midiendo el texto.)

### A. ESTADO DEL MERCADO
Instrumento, sesión actual (`RTH`, `NOCTURNA (OVN)`, `CERRADA`) y hora de Nueva York.
Dos grupos separados: `ESTRUCTURA PRINCIPAL · 30 MIN` con tendencia estructural
(`ALCISTA`, `BAJISTA`, `LATERAL`, `INDETERMINADO`), fase de mercado (`TENDENCIA
ALCISTA`, `TENDENCIA BAJISTA`, `BALANCE`, `INDETERMINADO`) y OTF; y `MOVIMIENTO
INMEDIATO · 5 MIN` con dirección 5M e impulso inmediato. `INDETERMINADO` aparece
cuando la temporalidad no permite construir las velas o faltan datos. **No muestra el
precio actual**: ya está en el gráfico.

### B. RANGOS DE SESIÓN
ONH/ONL, IBH/IBL, ORBH/ORBL con máximo, mínimo y tamaño; y bajo el grupo
`REFERENCIAS` los del día anterior: PH/PL, CIERRE PREV, POC OVN, POC RTH, VAH RTH y
VAL RTH. Columnas alineadas a la derecha.

### C. CONTEXTO DE MERCADO
Ubicación de apertura, tipo de apertura, inventario de apertura, rango de balance,
ruptura y reingreso del OVN, tamaño OVN/IB, Normal Variation, día normal, GAP con llenado,
Half GAP, tamaño de barra, relación del precio con OVN/IB/ORB y avisos. Los estados
se pintan como **insignias** discretas.

### D. PROBABILIDADES
Cada fila: nombre del escenario a la izquierda, porcentaje original a la derecha,
insignia de estado y **barra horizontal** debajo. La barra representa el porcentaje
real leído del texto: `76 %` → 0,76; `64-70 %` → barra suave hasta 0,70 con banda
sólida 0,64–0,70; `45 % EST` → 0,45. La cifra nunca se recalcula y no es una señal.
El bloque abre con `REFERENCIA DEL CURSO` / `NO VERIFICADO`.

### E. OBJETIVOS
Todos los objetivos existentes, agrupados: `MÁXIMOS` (PH), `MÍNIMOS` (PL), `POC`
(P-POC), `VAH` (P-VAH), `VAL` (P-VAL), `HALF GAP` (HG), `EXTENSIONES IB` operativas,
`EXTENSIONES IB (REFERENCIA)` (lado contrario o contexto no operativo, con insignia
`REFERENCIA` y tono atenuado), `OBJETIVOS MANUALES` (T1–T3) y `OTROS NIVELES` (PC).
Cada fila: nombre, precio, ticks y estado (`PENDIENTE` / `ALCANZADO` / `REFERENCIA`).

### F. PROBABILIDADES Y PROYECCIONES ACTIVAS
Solo aparece si hay proyecciones. Fila fija `PROBABILIDAD HISTÓRICA` / `NO ES SEÑAL`
y una fila por proyección con las columnas: evento → escenario, objetivo, precio,
probabilidad, estado y barra horizontal del porcentaje. Comparte la misma lista
`_projections` que el gráfico (sin cálculos duplicados). Los estados son `ACTIVO`,
`ALCANZADO`, `INVALIDADO`, `DESCARTADO` y `NO APLICABLE`; los dos últimos no llevan
barra y muestran el motivo debajo (`OVN 612.50 PTS FUERA DE 80–130`,
`SIN CONDICIÓN: REQUIERE APERTURA FUERA DEL RANGO PREVIO`, etc.). Ver
sección 5, AMB-20 y AMB-21.

## 3. Insignias y jerarquía

- **Nivel 1:** estado de sesión, contexto, estados relevantes, probabilidades y
  proyecciones: color semántico + insignia.
- **Nivel 2:** rangos, niveles y objetivos: valores en texto principal, agrupados.
- **Nivel 3:** descripciones, estados `PENDIENTE`, avisos secundarios: gris.

Insignia: fondo del color al 12 % de opacidad, borde al 40 %, texto del color
semántico, fuente base −0,5 en negrita. No se usan etiquetas gigantes.

## 4. Etiquetas y proyecciones en el gráfico

- Las líneas de nivel se dibujan en su **precio real**; nunca se desplazan. Las
  proyecciones tampoco mueven el precio objetivo.
- **Dos columnas de etiquetas** a la derecha del último extremo visible: primero las
  etiquetas de niveles del mercado y, a su derecha, las etiquetas de proyecciones.
  Cada columna se ordena y separa con `LabelLayout.Arrange` (mínimo 3 px). Cuando
  una etiqueta se desplaza de su altura real, una **línea guía** fina la une al nivel
  para que no se pierda la referencia. Si el precio ya tiene una etiqueta de
  proyección, la etiqueta de nivel de ese precio no se repite.
- **Etiqueta de nivel:** una línea, fondo `#11151D` translúcido y barra vertical de
  2 px del color de la línea.
- **Etiqueta de proyección:** dos líneas y borde propio para distinguirla de los
  niveles. Línea 1: `ESCENARIO → OBJETIVO` y, a la derecha, la **probabilidad
  destacada** en negrita sobre una pastilla suave (o `SIN PROB.` si la regla no
  tiene cifra, T-06). Línea 2: `PRECIO · ESTADO`. Ejemplo:
  `EXT. OVN → ONH   97 %` / `21010.00 · ACTIVO`.
- Niveles primarios (ONH/ONL, IBH/IBL, ORBH/ORBL, PH/PL) con línea al 75 % de
  opacidad; secundarios (área de valor, Half GAP, objetivos) más finos y tenues.
- Proyecciones: línea sólida y algo más gruesa para el objetivo principal
  (verde `#20C997` si queda por encima del último precio, rojo `#F05B70` si por
  debajo); línea discontinua azul `#659BFF` y más fina para escenarios secundarios
  (extremo contrario P-15/P-17/P-19, cierre/POC previo y extensiones del IB).
  `ALCANZADO` se pinta en gris azulado tenue; `DESCARTADO` y `NO APLICABLE` no se
  dibujan en el gráfico (quedan en el panel con su motivo). La línea empieza en la
  barra donde se activa el escenario y termina en el extremo derecho configurado.
- Sombreado del rango OVN con opacidad propia (6 por defecto): se ve, pero no
  compite con las velas ni con las proyecciones. IB y ORB conservan su relleno.
- Un precio con proyección dibujada se dibuja una sola vez (la proyección sustituye
  a la línea de objetivo duplicada); si la proyección está descartada, el objetivo
  vuelve a dibujarse como nivel normal.
- Se puede ocultar con `Mostrar proyecciones en el gráfico` sin apagar cálculos.

## 5. Proyecciones: qué existe y qué no

Solo se proyecta lo que ya está definido en el catálogo o en T-01 (detalle en
AMB-20, AMB-21 y docs/01 sección H):

| Regla | Evento | Escenario | Objetivo | Probabilidad | Tipo |
|---|---|---|---|---|---|
| P-14 | RTH abierto, OVN completo | prueba de un extremo OVN | ONH, ONL | 97 % | principal |
| P-15 | primer extremo OVN alcanzado | extremo contrario OVN | ONL u ONH | 28 % si OVN en balance y 80–130 pts | secundario |
| P-16 | IB cerrado | prueba de un extremo IB tras la 1.ª hora | IBH, IBL | 96 % | principal |
| P-17 | primer extremo IB alcanzado | `EXTREMO CONTRARIO` IB | IBL o IBH | 21 % | secundario |
| P-18 | RTH abierto, PH/PL formados | prueba de un extremo PH/PL | PH, PL | 76 % | principal |
| P-19 | primer extremo PH/PL alcanzado | extremo contrario PH/PL | PL o PH | 11 % | secundario |
| P-22 | GAP vigente y apertura fuera del rango previo | Half GAP | HG | 94 % | principal |
| P-20 / P-21 | Apertura dentro / fuera | cierre previo o POC | PC, P-POC | 86 % / 55 % | secundario |
| T-01 | Ruptura del IB tras cerrarlo | extensión del IB | IB 50/100/150/200 % | sin probabilidad (T-06) | secundario |

**Filtros y pendientes:** P-15 se descarta si el OVN no está en balance o si su rango
sale de 80–130 pts (por ejemplo 612.50 pts). P-17 muestra 21 % con el escenario
`EXTREMO CONTRARIO` en cuanto se toca el primer extremo del IB. P-22 (Half GAP
94 %) solo aplica con la apertura fuera del rango previo: con `DENTRO PREV` queda
`NO APLICABLE`, sin 94 %, sin barra y sin dibujarse; el nivel `HG` sigue como
referencia. No hay proyección para la ruptura de ORB (sin regla ni estadística; AMB-07),
ni para el alcance de VAH/VAL, ni estado `INVALIDADO` (no hay regla de invalidación
escrita, M-02). La lista completa de relaciones pendientes está en docs/01 H.

## 6. Ajustes del panel y del gráfico

| Grupo | Ajuste | Por defecto |
|---|---|---|
| General | Mostrar panel / Esquina del panel | sí / TopRight |
| General | Tamaño de letra del panel | 9 |
| Gráfico | Mostrar OVN / IB / ORB / niveles del día anterior | sí |
| Gráfico | Mostrar área de valor RTH / GAP y Half GAP / objetivos | sí |
| Gráfico | Mostrar proyecciones en el gráfico | sí |
| Gráfico | Mostrar puntos medios / Mostrar etiquetas | no / sí |
| Gráfico | Extensión de niveles | SessionEnd |
| Gráfico | Opacidad de relleno / Opacidad de relleno OVN / Grosor de línea / Tamaño de letra de etiquetas | 14 / 6 / 1 / 8 |
| Panel | Mostrar bloque estado / rangos / contexto | sí |
| Panel | Mostrar bloque probabilidades / objetivos / proyecciones | sí |
| Objetivos | Mostrar objetivos por niveles / Extensiones del IB | sí / sí |
| Objetivos | Ancla de extensión del IB | BrokenExtreme |
| Objetivos | Mostrar extensiones IB de referencia | no |
| General | Modo diagnóstico (log) | no |

Cada bloque se apaga sin afectar a los demás. Si el panel no cabe en el ancho, se
recorta al ancho disponible y las etiquetas largas se acortan con `…`. Si no cabe en
el alto, el panel se limita a la pantalla, el título queda fijo y el contenido se
recorta y se desplaza con la rueda del ratón dentro del panel; una barra fina marca
la posición. Así no se pierde ninguna sección ni se reduce la tipografía por debajo
de la legibilidad.

## 7. Reglas de contenido (no cambiar)

- Una cifra del curso nunca aparece sola: lleva el evento y la fila
  `REFERENCIA DEL CURSO` / `NO VERIFICADO`.
- Una cifra se pinta solo si su condición existe (AMB-14).
- El estado de cada fila (`CUMPLIDO`, `PENDIENTE`, `CUMPL. CIERRE`, `CUMPL. POC`,
  `CUMPL. AMBOS`) describe el día en curso; no cambia la cifra.
- `INDETERMINADO` es una respuesta válida. `-` significa «sin datos».
- Configuración imposible: el panel muestra `AVISO` / `REVISAR HORARIO DE SESIÓN`.
- La fila `DÍA NORMAL` solo aparece cuando el IB supera el umbral.
- Con `Modo diagnóstico (log)` activo, una línea por barra en el log de ATAS con
  barra, hora NY, tamaño de barra, sesión, apertura, fase, OTF y contexto fiable.
- Las probabilidades son referencias históricas del curso, **no** señales de
  compra o venta; las proyecciones lo indican con la insignia `NO ES SEÑAL`.
