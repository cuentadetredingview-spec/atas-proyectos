# DeepTradesOrderFlow — ATAS Custom Indicator

Indicador para **ATAS X** que copia el indicador **Deep Trades** del video
*The Best Trading Indicator Ever? [Full Guide Orderflow]* (deepcharts).

## Seguimiento

Los avances y las comprobaciones de cada ronda se anotan en [`BITACORA.md`](BITACORA.md).
El informe de la última revisión local está en [`VERIFICACION.md`](VERIFICACION.md).

## Indicadores en este repositorio

| Carpeta | Indicador | Estado |
|---|---|---|
| raíz | **Deep Trades** (order flow) | listo |
| [`SessionIntelligence/`](SessionIntelligence/README.md) | **Session Intelligence** (sesiones, rangos y contexto para NQ / MNQ) | V3 |
| [`AIScenarios/`](AIScenarios/README.md) | **AI SCENARIOS** (analiza Session Intelligence y proyecta entrada, objetivo y stop en el gráfico; usa el Core sin modificarlo) | Fases 2–4 hechas y Fase 5 parcial: entrada proyectada en el gráfico, panel opcional apagado por defecto |

## Canal del equipo

El trabajo con el compañero se coordina dentro del repositorio, en [`EQUIPO/`](EQUIPO/CANAL.md):

- [`EQUIPO/CANAL.md`](EQUIPO/CANAL.md) — mensajes por commit y respuestas.
- [`EQUIPO/INSTALACION.md`](EQUIPO/INSTALACION.md) — instalar el DLL y primera prueba.
- [`EQUIPO/MEJORAS.md`](EQUIPO/MEJORAS.md) — cómo trabajar aquí y qué sigue.

## Qué hace

- Busca las **deep trades** de cada vela: los niveles de precio con más volumen comprado
  (ask) y más volumen vendido (bid).
- Dibuja una **burbuja redonda** en el precio de la operación, con el **tamaño dentro**.
- Dibuja una **línea fina** hacia la derecha, de `Number of bars` velas, en el color de la línea.
- Burbuja **verde** si compró el agresor (ask) y **violeta** si vendió (bid).
- La burbuja crece poco con el tamaño: 13 a 17 px.
- Máximo **una burbuja por lado y por vela**, para que el gráfico no se sature.

## Estructura

```
├── DeepTradesOrderFlow.csproj
├── DeepTradesOrderFlow.cs
├── README.md
└── out/            (se genera al compilar; no se sube)
```

## Compilar

El proyecto referencia las DLLs de ATAS. Por defecto usa `C:\Program Files\ATAS X`.
Para otra ruta, pasa `ATAS_HOME`:

```bash
dotnet build -c Release -o out --property:ATAS_HOME="C:\Program Files\ATAS X"
```

Se necesita el SDK de .NET 10.

## Instalar

1. Cierra ATAS.
2. Copia `out/DeepTradesOrderFlow.dll` a `%APPDATA%\ATAS X\Indicators\`.
3. Abre ATAS y agrega el indicador **Deep Trades** al gráfico.

## Ajustes

| Grupo | Ajuste | Por defecto | Qué hace |
|---|---|---|---|
| Filter | Sensitivity (percentile) | 90 | Solo marca las velas por encima de este percentil de fuerza. 90 = el 10% más fuerte. |
| Filter | Bars to compare | 100 | Cuántas velas entran en el cálculo del percentil. |
| Filter | Minimum times the bar average | 2.0 | El nivel debe tener al menos este múltiplo del promedio de la vela. |
| Filter | Minimum size (lots) | 60 | Piso absoluto de volumen. |
| Filter | Size for the largest bubble | 200 | Volumen en el que la burbuja llega a su diámetro máximo (17 px). |
| Plot | Show size text | sí | Muestra el número dentro de la burbuja. |
| Plot | Text size | 6 | Tamaño del número. |
| Plot | Bubble padding | 2 | Espacio alrededor del número dentro de la burbuja. |
| Plot | Number of bars | 6 | Largo de la línea de nivel. |
| Color | Opacity | 100 | Opacidad de la burbuja y de la línea (0–100). |
| Color | Buy bubble color | verde (26, 140, 20) | Color de la burbuja de compra. |
| Color | Sell bubble color | violeta (122, 40, 216) | Color de la burbuja de venta. |
| Color | Buy line color | turquesa (45, 200, 185) | Color de la línea de compra. |
| Color | Sell line color | violeta claro (170, 110, 255) | Color de la línea de venta. |

El color del número no es un ajuste: se calcula como un tono claro del color de la burbuja,
como en el video.

## Cómo filtra

El volumen por precio de ATAS suma todas las operaciones de ese precio, así que un umbral
fijo deja pasar casi todas las velas. Por eso el filtro principal es un **percentil**:

1. Cada vela aporta su fuerza: el mayor volumen de un solo lado (ask o bid).
2. La vela se marca solo si su fuerza está por encima del percentil `Sensitivity` de las
   últimas `Bars to compare` velas.
3. Además, ese nivel debe ser al menos `Minimum times the bar average` veces el promedio
   de la vela, y superar `Minimum size`.
4. Se dibuja **una sola burbuja por vela**: el nivel más fuerte.

## Cómo dibuja

El indicador usa dibujo propio (`OnRender` y `EnableCustomDrawing`): `FillEllipse` para la
burbuja, `DrawString` para el número y `DrawLine` para la línea. Solo dibuja las velas
visibles.

La estética copia el gráfico de Deep Trades:

- Círculo lleno, sin borde, con borde suave por el antialias de Skia.
- Diámetro 13 a 17 px: crece poco con el volumen.
- Número en un tono claro del color de la burbuja, centrado.
- Línea fina de 2 px desde el borde derecho del círculo, en el color de la línea.
- El círculo crece si hace falta para que el número entre:
  `max(diámetro por tamaño, lado mayor del texto + relleno + 4 px)`.

## Limitaciones conocidas

- Una deep trade es el **nivel de precio** con más volumen de la vela, no una impresión
  individual del tape. ATAS entrega a los indicadores el volumen por precio, no cada trade.
- Falta la parte de **zonas** del video (los rectángulos alrededor de los bloques grandes).
