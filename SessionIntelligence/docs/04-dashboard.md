# 04 — Diseño del dashboard

Tamaño **mediano**, esquina superior derecha por defecto, fondo oscuro, tipografía
pequeña (8,5 por defecto) y un color reservado solo para estados con significado.

## 1. Estructura dibujada (V1)

```
┌────────────────────────────────────────────────┐
│ SESSION INTELLIGENCE                           │  ← título, negrita
├────────────────────────────────────────────────┤
│ MARKET STATUS                                  │  ← gris azulado, sección
│ INSTRUMENT                             NQ      │
│ PRICE                            21 345.25     │
│ NEW YORK                             14:05     │
│ SESSION                                 RTH    │
│ PHASE                            UNDETERMINED    │  ← necesita dos velas de 30 min (10:30)
├────────────────────────────────────────────────┤
│ SESSION RANGES                                 │
│                                     HIGH        LOW      SIZE
│ OVN                        21 345.25  21 180.00    165.25
│ IB                         21 350.00  21 220.00    130.00
│ ORB                        21 330.00  21 250.00     80.00
│ PREV                       21 400.00  21 100.00    300.00
│ PREV CLOSE                              21 290.00
│ OVN POC                                 21 250.00
│ RTH POC                                 21 300.00
│ RTH VAH                                 21 330.00
│ RTH VAL                                 21 240.00
│ PX vs OVN                                INSIDE
│ PX vs IB                                 INSIDE
│ PX vs ORB                                 ABOVE
├────────────────────────────────────────────────┤
│ MARKET CONTEXT                                 │
│ OPEN LOCATION                       INSIDE PREV
│ OPEN TYPE                                 ORR DN
│ OVN INVENTORY                         BALANCED
│ OTF                                      DOWN x2
│ OVN BREAK                           ABOVE ONH
│ OVN REENTRY                                 YES
│ OVN RANGE                                NORMAL
│ IB RANGE                                NORMAL
│ GAP                            +55.25   FILL 40%
│ HALF GAP                     REACHED  21 330.00
│ BAR SIZE                                 1 MIN
├────────────────────────────────────────────────┤
│ PROBABILITIES                                  │
│ COURSE REFERENCE                NOT VERIFIED   │  ← fila fija, ámbar
│ P-01 IN PREV              64-70 %  DONE CLOSE  │
│ P-18 PH/PL TST               76 %     NOT YET  │
│ P-22 HALF GAP                94 %        DONE  │
├────────────────────────────────────────────────┤
│ TARGETS                                        │
│ T1                              21 345.25   181T WAIT
│ T2                              21 400.00   364T WAIT
│ T3                              21 180.00   504T REACHED
└────────────────────────────────────────────────┘
```

(La alineación real la calcula el renderizador midiendo el texto; aquí se muestra
esquemática.)

La etiqueta de cada cifra es el id del catálogo más un nombre muy corto (`P-20 PREV
CL/POC`), para que el bloque quepa en el gráfico sin taparlo.

## 2. Bloques del prompt y estado

| Bloque | V1 |
|---|---|
| 1. MARKET STATUS | hecho (instrumento, precio, hora NY, sesión, fase). `PHASE` sale `TREND UP`, `TREND DOWN`, `BALANCE` o `UNDETERMINED`. |
| 2. SESSION RANGES | hecho (OVN, IB, ORB, PREV + precio frente a cada rango + POC/VAH/VAL del RTH) |
| 3. MARKET CONTEXT | hecho (apertura, tipo de apertura, OTF, balance, inventario OVN, Normal Day, ruptura y reingreso del OVN, tamaño, GAP y mitad del GAP, tamaño de barra, avisos) |
| 4. ACTIVE SCENARIO | V4 parcial: tipo de apertura, fase (inside bar / OTF) y Normal Day. Faltan Normal Variation y Neutral Day. |
| 5. PROBABILITY STATISTICS | hecho: bloque `PROBABILITIES` con las cifras del catálogo que aplican al contexto, siempre bajo `COURSE REFERENCE — NOT VERIFIED` |
| 6. TARGETS | hecho para manuales (T1–T3, precio o distancia, estado pendiente/alcanzado), niveles automáticos (PH, PL, PC, POC/VAH/VAL del día anterior, Half GAP) y extensiones del IB (`IB 50%` … `IB 200%`, T-01). Por escenario en V4. |
| 7. CONFIRMATIONS | V4–V5 |

No se muestran bloques vacíos ni datos de relleno: lo que no existe, no se pinta.

## 3. Colores

| Elemento | Color |
|---|---|
| Verde `#5FBE7D` | escenario o valor alcista |
| Rojo `#DC6969` | escenario o valor bajista |
| Amarillo `#E4BA5A` | aviso (temporalidad, escenario pendiente) |
| Gris azulado `#9199A6` | información neutra o no confirmada |
| Fondo `#14181F` (240 alfa) | panel del dashboard |
| Borde `#3E4654` | marco y separadores |

En el gráfico: OVN gris azulado, IB azul, ORB morado sin relleno, día anterior gris
neutro. Opacidad del relleno 18 % por defecto.

## 4. Ajustes del dashboard

| Ajuste | Por defecto |
|---|---|
| Show dashboard | sí |
| Dashboard corner | TopRight |
| Dashboard font size | 8,5 |
| Show status block | sí |
| Show ranges block | sí |
| Show context block | sí |
| Show probabilities block | sí |
| Show targets block | sí |
| Show level targets (grupo Targets) | sí |
| Show IB extensions (50/100/150/200%) (grupo Targets) | sí |
| IB extension anchor (grupo Targets) | BrokenExtreme |
| Market context: Open Drive max first wick / close near extreme (%) | 25 / 25 |
| Market context: Open Auction returns in a row | 3 |
| Market context: Open Auction first candle min–max (pts) | 90 – 120 |
| Market context: Normal Day IB min (pts) | 230 |
| Sessions: Skip holiday sessions as reference | sí |
| Sessions: Extra holiday dates (yyyy-MM-dd, comma) | vacío |
| General: Debug mode (log) | no |

Cada bloque se apaga sin afectar a los demás. Si el ancho del panel supera el del
gráfico, el panel se recorta al ancho disponible.

## 5. Reglas de contenido

- Una cifra del curso nunca aparece sola: lleva la etiqueta del evento y el bloque
  empieza con `COURSE REFERENCE` / `NOT VERIFIED`.
- Una cifra solo se pinta si su condición existe. P-07, P-08 y P-09 salen cuando C-03
  conoce el tipo de apertura (P-09 lleva `45 % EST`). P-10…P-13, P-17 y P-23 esperan a
  V4/V5 (ver AMB-14 y AMB-15).
- El estado de cada fila (`DONE`, `NOT YET`) describe el día en curso. No cambia la cifra:
  la cifra es una referencia del curso, no un resultado medido en ATAS.
- `UNDETERMINED` es una respuesta válida y se usa cuando no hay 30 minutos completos
  o la temporalidad no permite construir velas de 30 min.
- `-` significa «sin datos», no «cero».
- Configuración imposible (por ejemplo, inicio del RTH después de su fin): el dashboard
  muestra `CHECK SESSION HOURS` y no se calcula ningún rango.
- Los valores sin confirmar del curso llevan `COURSE REFERENCE — NOT INDEPENDENTLY
  VERIFIED`. En el panel se abrevia a `COURSE REFERENCE` + `NOT VERIFIED` para no
  romper el ancho; el texto completo está en el log y en esta documentación.
- La fila `NORMAL DAY` solo aparece cuando el IB supera el umbral y el valor es `YES`;
  si no, se omite.
- Sin gráficos ni decoración dentro del panel.
- Con `Debug mode` activo, el indicador escribe una línea por barra nueva en el log de
  ATAS: barra, hora NY, tamaño de barra, sesión, tipo de apertura, fase, OTF y si el
  contexto de 30 min es fiable. Sirve para confirmar la hora y el modo `Time base`.
