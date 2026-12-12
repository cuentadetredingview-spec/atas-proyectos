# DeepTradesOrderFlow — ATAS Custom Indicator

Indicador para **ATAS X** inspirado en la metodología *Deep Trades*: marca las operaciones
grandes de cada vela, su tamaño y el nivel de precio donde ocurrieron.

## Qué hace

- Busca las **deep trades**: niveles de precio de cada vela cuyo volumen supera el promedio
  más un múltiplo de la desviación estándar. El promedio se calcula con varias velas
  (por defecto las 20 anteriores), no solo con la vela actual.
- Muestra el **tamaño** de la operación sobre la vela (número de lotes).
- Dibuja una **línea de nivel** desde la vela hacia la derecha, en el precio de la operación.
- Colorea la línea y el texto según el lado: color *ask* si compró el agresor, color *bid* si vendió.
- La **opacidad** sube con el tamaño: una operación más grande se ve más fuerte.
- **Pinta las velas** por delta: verde si delta > 0, violeta si delta < 0.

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
3. Abre ATAS y agrega el indicador **Deep Trades Order Flow** al gráfico.

## Ajustes

| Grupo | Ajuste | Por defecto | Qué hace |
|---|---|---|---|
| Plot | Show size text | sí | Muestra el tamaño de la deep trade. |
| Plot | Draw level lines | sí | Dibuja la línea del nivel. |
| Plot | Level length (bars) | 8 | Cuántas velas avanza la línea. |
| Plot | Text size | 12 | Tamaño del número. |
| Size | Bars for average | 20 | Cuántas velas anteriores se usan para el umbral. |
| Size | Standard deviations | 2.5 | Múltiplo de desviación estándar para el umbral. |
| Size | Minimum size (lots) | 10 | Volumen mínimo para marcar una deep trade. |
| Size | Size for full opacity | 200 | Volumen que llega a la opacidad máxima. |
| Color | Minimum / Maximum opacity | 30 / 100 | Rango de opacidad. |
| Color | Ask (buy) / Bid (sell) color | cian / magenta | Color de la deep trade. |
| Bars | Paint bars by delta | sí | Colorea las velas por delta. |
| Bars | Buy / Sell bar color | verde / violeta | Colores de las velas. |

## Limitaciones conocidas

- Una deep trade es el **nivel de precio** con más volumen de la vela, no una impresión
  individual del tape. ATAS entrega a los indicadores el volumen por precio, no cada trade suelto.
- Se marcan como máximo **2 niveles por vela**: los de mayor volumen.
