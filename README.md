# DeepTradesOrderFlow — ATAS Custom Indicator

Indicador para **ATAS X** que copia el indicador **Deep Trades** del video
*The Best Trading Indicator Ever? [Full Guide Orderflow]* (deepcharts).

## Qué hace

- Busca las **deep trades** de cada vela: los niveles de precio con más volumen comprado
  (ask) y más volumen vendido (bid).
- Dibuja un **punto relleno** en el precio de la operación, con el **tamaño dentro** del punto.
- Dibuja una **cola corta** hacia la derecha, de `Number of bars` velas, en el mismo color.
- Color **cian** si compró el agresor (ask) y **magenta** si vendió (bid).
- El punto crece con el tamaño: más grande = más volumen.
- Máximo **un punto por lado y por vela**, para que el gráfico no se sature.

## Estructura

```
├── DeepTradesOrderFlow.csproj
├── DeepTradesOrderFlow.cs
├── README.md
└── out/
    └── DeepTradesOrderFlow.deps.json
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
| Data | Days to load | 5 | Días de historial que se cargan. |
| Data | Filter mode | Manual | `Manual` usa un tamaño mínimo fijo; `Automatic` usa desviación estándar. |
| Data | Automatic - intensity | Low | Sensibilidad del modo automático: Low, Medium o Strong. |
| Data | Manual - filter min (lots) | 60 | Volumen mínimo de una deep trade. |
| Data | Manual - filter max | 0 | Volumen máximo; 0 = sin límite. |
| Plot | Show size text | sí | Muestra el número dentro del punto. |
| Plot | Text size | 8 | Tamaño del número. |
| Plot | Number of bars | 10 | Largo de la cola y de la línea de nivel. |
| Plot | Size for the largest dot | 200 | Volumen que llega al punto más grande. |
| Color | Opacity | 100 | Opacidad del punto y de la cola (0–100). |
| Color | Ask / Bid color | cian / magenta | Color del punto según el lado. |
| Color | Text color | negro | Color del número. |

## Cómo dibuja

El indicador usa dibujo propio (`OnRender` y `EnableCustomDrawing`): `FillEllipse` para el
punto, `DrawString` para el número y `DrawLine` para la cola. Así el punto es redondo como
en el video. Solo dibuja las velas visibles.

## Limitaciones conocidas

- Una deep trade es el **nivel de precio** con más volumen de la vela, no una impresión
  individual del tape. ATAS entrega a los indicadores el volumen por precio, no cada trade.
- Falta la parte de **zonas** del video (los rectángulos alrededor de los bloques grandes).
