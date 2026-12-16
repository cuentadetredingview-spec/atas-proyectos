# 04 — Diseño del dashboard y del gráfico (1.5)

Rediseño visual completo hecho sin tocar cálculos, probabilidades, condiciones ni
niveles. Toda la interfaz visible está en español; se conservan las abreviaturas
técnicas del trading (POC, VAH, VAL, ORB, RTH, IB, ONB/ONL, PH/PL, OTF, GAP, HG).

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
(9 por defecto): título +2, títulos de sección +0,4 en negrita, cuerpo = base,
insignias base −0,5 en negrita. Todo se mide con `MeasureString`; si el texto no
cabe, se recorta con `…` en la etiqueta, nunca en los valores.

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
│ PROYECCIONES ACTIVAS                                 │
│  PROBABILIDAD HISTÓRICA        [ NO ES SEÑAL ]       │
│  P-14 TEST EXT. OVN → ONH  21010.00   97 % [ ALCANZADO ]│
│  P-18 TEST PH/PL → PH      21400.00   76 % [ ACTIVO ]│
└──────────────────────────────────────────────────────┘
```

(Esquema; la alineación real la calcula el renderizador midiendo el texto.)

### A. ESTADO DEL MERCADO
Instrumento, sesión actual (`RTH`, `NOCTURNA (OVN)`, `CERRADA`), fase de mercado
(`TENDENCIA ALCISTA`, `TENDENCIA BAJISTA`, `BALANCE`, `INDETERMINADO`) y hora de
Nueva York. **No muestra el precio actual**: ya está en el gráfico.

### B. RANGOS DE SESIÓN
ONH/ONL, IBH/IBL, ORBH/ORBL con máximo, mínimo y tamaño; y bajo el grupo
`REFERENCIAS` los del día anterior: PH/PL, CIERRE PREV, POC OVN, POC RTH, VAH RTH y
VAL RTH. Columnas alineadas a la derecha.

### C. CONTEXTO DE MERCADO
Ubicación de apertura, tipo de apertura, inventario de apertura, OTF, rango de
balance, ruptura y reingreso del OVN, tamaño OVN/IB, día normal, GAP con llenado,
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
(P-POC), `VAH` (P-VAH), `VAL` (P-VAL), `HALF GAP` (HG), `EXTENSIONES IB` (IB 50…200 %),
`OBJETIVOS MANUALES` (T1–T3) y `OTROS NIVELES` (PC). Cada fila: nombre, precio,
ticks y estado (`PENDIENTE` / `ALCANZADO`).

### F. PROYECCIONES ACTIVAS
Solo aparece si hay proyecciones. Fila fija `PROBABILIDAD HISTÓRICA` / `NO ES SEÑAL`
y una fila por proyección: identificador y evento `→` objetivo, precio, probabilidad
y estado (`ACTIVO` / `ALCANZADO`). Ver sección 5 y AMB-20.

## 3. Insignias y jerarquía

- **Nivel 1:** estado de sesión, contexto, estados relevantes, probabilidades y
  proyecciones: color semántico + insignia.
- **Nivel 2:** rangos, niveles y objetivos: valores en texto principal, agrupados.
- **Nivel 3:** descripciones, estados `PENDIENTE`, avisos secundarios: gris.

Insignia: fondo del color al 12 % de opacidad, borde al 40 %, texto del color
semántico, fuente base −0,5 en negrita. No se usan etiquetas gigantes.

## 4. Etiquetas y proyecciones en el gráfico

- Las líneas de nivel se dibujan en su **precio real**; nunca se desplazan.
- Las etiquetas se recogen y se colocan en una **columna a la derecha** del último
  extremo visible. `LabelLayout.Arrange` las ordena por altura y las separa cuando
  dos niveles están cerca (mínimo 2 px de separación), empujando hacia arriba las
  que quedan cerca del borde inferior. Si el precio ya tiene una etiqueta de
  proyección, la etiqueta de nivel de ese precio no se repite.
- Estilo de etiqueta: fondo `#11151D` translúcido, barra vertical de 2 px del color
  de la línea y texto del mismo color. Las principales van en negrita.
- Niveles primarios (ONH/ONL, IBH/IBL, ORBH/ORBL, PH/PL) con línea al 75 % de
  opacidad; secundarios (área de valor, Half GAP, objetivos) más finos y tenues.
- Proyecciones: línea sólida para el objetivo principal (verde `#20C997` si el
  objetivo está o queda por encima del último precio, rojo `#F05B70` si por debajo);
  línea discontinua azul `#659BFF` para referencias secundarias y para las
  extensiones del IB. La línea empieza en la barra donde se activa el escenario y
  termina en el extremo derecho configurado. Etiqueta:
  `EVENTO → OBJETIVO 97% precio` (con `· ALC` si ya se alcanzó).
- Un precio con proyección se dibuja una sola vez (la proyección sustituye a la
  línea de objetivo duplicada).
- Se puede ocultar con `Mostrar proyecciones en el gráfico` sin apagar cálculos.

## 5. Proyecciones: qué existe y qué no

Solo se proyecta lo que ya está definido en el catálogo o en T-01 (detalle en
AMB-20 y docs/01 sección H):

| Regla | Evento | Objetivo | Probabilidad | Tipo |
|---|---|---|---|---|
| P-14 | Extremos OVN testeados | ONH, ONL | 97 % | principal |
| P-18 | Extremos PH/PL testeados | PH, PL | 76 % | principal |
| P-16 | Extremos IB testeados (tras la 1.ª hora) | IBH, IBL | 96 % | principal |
| P-22 | Half GAP | HG | 94 % | principal |
| P-20 / P-21 | Cierre previo o POC testeado (dentro / fuera) | PC, P-POC | 86 % / 55 % | secundaria |
| T-01 | Ruptura del IB tras cerrarlo | IB 50/100/150/200 % | sin probabilidad (T-06) | secundaria |

**No implementado por falta de regla escrita:** ruptura de ORB (no hay regla ni
estadística; AMB-07), ruptura de OVN con objetivo asociado, estado `INVALIDADO`
(no hay regla de invalidación de targets) y P-15/P-19 como línea propia (su precio
coincide con ONH/ONL o PH/PL; el precio ya está proyectado por P-14/P-18 y no se
duplica; sus cifras siguen en PROBABILIDADES).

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
| Gráfico | Opacidad de relleno / Grosor de línea / Tamaño de letra de etiquetas | 14 / 1 / 8 |
| Panel | Mostrar bloque estado / rangos / contexto | sí |
| Panel | Mostrar bloque probabilidades / objetivos / proyecciones | sí |
| Objetivos | Mostrar objetivos por niveles / Extensiones del IB | sí / sí |
| Objetivos | Ancla de extensión del IB | BrokenExtreme |
| General | Modo diagnóstico (log) | no |

Cada bloque se apaga sin afectar a los demás. Si el panel no cabe en el ancho, se
recorta al ancho disponible y las etiquetas largas se acortan con `…`; si no cabe
en el alto, no se dibuja una fila a medias: se corta antes de la siguiente tarjeta.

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
