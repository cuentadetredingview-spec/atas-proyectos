# 03 — Datos de ATAS: API real verificada

Todo lo que sigue se comprobó en esta máquina, no se copió de otra plataforma.

**Método:** los ensamblados instalados en `C:\Program Files\ATAS X` se leyeron con
`System.Reflection.Metadata` (tipos, propiedades y firmas de métodos públicas) y se
contrastaron con la documentación oficial (`docs.atas.net`).

| Dato | Valor |
|---|---|
| ATAS instalado | `C:\Program Files\ATAS X` |
| Versión de `ATAS.Indicators.dll` | **8.0.15.656** |
| Referencias usadas | `ATAS.Indicators`, `ATAS.Types`, `OFT.Rendering`, `OFT.Attributes`, `Utils.Common` |
| .NET para compilar | SDK 10.0.405, destino `net10.0-windows` |

## 1. Clase base del indicador

`ATAS.Indicators.Indicator : ExtendedIndicator : BaseIndicator : ChartObject`

Miembros usados y confirmados:

| Miembro | Firma | Uso en este proyecto |
|---|---|---|
| `OnCalculate` | `protected override void OnCalculate(int bar, decimal value)` | alimenta el motor |
| `GetCandle` | `protected IndicatorCandle GetCandle(int bar)` | Open/High/Low/Close/Volume/Time |
| `CurrentBar` | `int` | límites de barras |
| `ChartInfo` | `IChart` | contenedor de precios, formato de precio |
| `InstrumentInfo` | `IInstrumentInfo` | símbolo |
| `EnableCustomDrawing` | `bool` | dibujo propio |
| `SubscribeToDrawingEvents` | `void (DrawingLayouts)` | redibujo |
| `OnRender` | `protected override void OnRender(RenderContext, DrawingLayouts)` | pintar |
| `OnInitialize` | `protected override void OnInitialize()` | limpiar estado |
| `DataSeries` | `List<IDataSeries>` | serie oculta obligatoria |
| `LogInfo` | extensión de `Utils.Common.Logging` (`this.LogInfo("{0}", texto)`) | línea de diagnóstico con `Debug mode` activo (compilado contra ATAS 8.0.15.656) |

`IndicatorCandle` (confirmado): `Open`, `High`, `Low`, `Close`, `Volume`, `Bid`, `Ask`,
`Delta`, `Ticks`, `Time`, `LastTime`, `VWAP`, `MaxDelta`, `MinDelta`, `OpenInterest`,
`GetAllPriceLevels()`.

## 2. Hora y zonas horarias

- `IndicatorCandle.Time` = hora de apertura de la barra, en la hora del *market data*
  del instrumento, `DateTimeKind.Unspecified`. **No** convertir con `ToLocalTime` /
  `ToUniversalTime` (documentación de ATAS, artículo «Time, sessions and timers»).
- `IInstrumentInfo.TimeZoneOffset` = `TimeSpan` con la zona elegida por el usuario
  para el gráfico, precisión de minutos (desde ATAS 8.0.15). `TimeZone` es la misma
  zona redondeada a horas.
- `ExtendedIndicator.MarketTime` / `UtcTime` = hora de mercado y hora UTC actuales.

**Consecuencia de diseño:** el indicador no asume la zona del usuario. Tiene el modo
`Time base` (ver `02-ambiguedades.md`, AMB-02) y convierte a Nueva York con
`TimeZoneInfo` («Eastern Standard Time», con respaldo «America/New_York»), así el
horario de verano de EE. UU. se aplica solo.

## 3. Dibujo

`IChart.PriceChartContainer` (`IChartContainer`, confirmado):

- `GetXByBar(int bar, bool)`, `GetYByPrice(decimal price, bool)`
- `BarsWidth` (`decimal`), `FirstVisibleBarNumber`, `LastVisibleBarNumber`

`OFT.Rendering.Context.RenderContext`:

- `FillRectangle(Color, Rectangle)`, `DrawRectangle(RenderPen, Rectangle)`
- `DrawLine(RenderPen, int, int, int, int)`
- `DrawString(string, RenderFont, Color, int, int)`, `MeasureString(string, RenderFont)`
- `Size` (tamaño del panel, útil para colocar el dashboard)
- `SetClip(Rectangle)` / `ResetClip()` (confirmado en 8.0.15.656): recorte del panel para el desplazamiento interno

`ChartObject` (base del indicador):

- `ProcessMouseWheel(int)` público y virtual: la rueda dentro del panel desplaza el dashboard y devuelve `true`; fuera del panel sigue la acción normal del gráfico.
- `MouseLocationInfo.LastPosition` (`Point`) para saber si el cursor está dentro del panel.
- `ExtendedIndicator.RedrawChart(RedrawArg)` con `new RedrawArg(rect) { ForceRedraw = true }` para repintar tras el desplazamiento.

`OFT.Rendering.Tools.RenderPen(Color, float)` y `RenderFont(string, float[, FontStyle])`.

`IChart.GetPriceString(decimal)` formatea el precio con los decimales del instrumento.

Este proyecto dibuja **todo** con `OnRender` (rectángulos rellenos, líneas y etiquetas).
No usa los objetos `HorizontalLinesTillTouch` / `Rectangles` del indicador porque el
dibujo propio da control exacto de opacidad y evita objetos duplicados al recargar.

## 4. Volumen por precio (perfil)

`ISupportedPriceInfo` (implementado por `IndicatorCandle`): `GetAllPriceLevels()`
devuelve `PriceVolumeInfo` (`Price`, `Volume`, `Ask`, `Bid`, …) y `ValueArea`
(`POC`, `VAH`, `VAL` del propio ATAS).

**Qué se usa hoy:** el POC y el value area del Overnight se calculan en nuestro código
a partir de `GetAllPriceLevels()` del Overnight, con un porcentaje configurable. No se
usa `ValueArea` de ATAS para el Overnight porque su value area es la del gráfico
completo, no la de una ventana arbitraria.

## 5. Límites reales encontrados

1. **No hay API de sesiones por nombre de sesión.** `Indicator.IsNewSession(int bar)` y
   `IOnlineDataProvider.GetSessionWorkingTime(DateTime)` existen, pero dependen de la
   sesión de trading configurada en ATAS, que puede ser la de la bolsa (17:00–16:00),
   no la de los apuntes. Por eso las ventanas se definen con horarios propios.
2. **El volumen por precio llega por barra**, agregado por precio, no como cada
   operación del tape. Sirve para POC/VA; no sirve para absorción real ni para
   identificar agresor por nivel sin footprint habilitado.
3. **Temporalidades grandes:** con barras de 1 hora no existe un ORB de 30 minutos. El
   dashboard lo avisa (`TF TOO LARGE`).
4. **Repintado:** ATAS vuelve a llamar `OnCalculate` para la barra en curso. El motor
   restaura el estado anterior a esa barra, así que no se duplica volumen y los rangos
   ya cerrados no se mueven.
5. **Footprint / delta / absorción / imbalances** existen en la API de datos
   (`IndicatorCandle.Delta`, `PriceVolumeInfo.Ask/Bid`), pero no se usan todavía: entran
   en V5 y solo si el dato de la conexión lo permite.

## 6. Cómo se compiló

```bash
dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release
```

El `.csproj` toma las DLL de ATAS de `ATAS_HOME` (por defecto `C:\Program Files\ATAS X`).
Con otra ruta: `--property:ATAS_HOME="D:\ATAS X"`.
