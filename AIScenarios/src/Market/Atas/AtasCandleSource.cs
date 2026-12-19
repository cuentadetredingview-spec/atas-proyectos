using ATAS.Indicators;

namespace AIScenarios.Market;

/// <summary>
/// ATAS adapter for AtasCandleReader. It reads IndicatorCandle through the
/// indicator's GetCandle and copies the fields to RawBar, including Bid, Ask,
/// Delta and the Ask/Bid of each price level. No Core type is touched here.
/// </summary>
public sealed class AtasCandleSource : ICandleSource
{
	private readonly Func<int, IndicatorCandle> _getCandle;
	private readonly Func<int> _count;

	public AtasCandleSource(Func<int, IndicatorCandle> getCandle, Func<int> count)
	{
		_getCandle = getCandle ?? throw new ArgumentNullException(nameof(getCandle));
		_count = count ?? throw new ArgumentNullException(nameof(count));
	}

	public int Count => _count();

	public RawBar? TryGetBar(int index)
	{
		var candle = _getCandle(index);

		if (candle is null)
			return null;

		return new RawBar
		{
			Time = candle.Time,
			Open = candle.Open,
			High = candle.High,
			Low = candle.Low,
			Close = candle.Close,
			Volume = candle.Volume,
			Bid = candle.Bid,
			Ask = candle.Ask,
			Delta = candle.Delta,
			Levels = () => MapLevels(candle)
		};
	}

	private static IReadOnlyList<RawPriceLevel> MapLevels(IndicatorCandle candle)
	{
		var levels = new List<RawPriceLevel>();

		foreach (var level in candle.GetAllPriceLevels())
		{
			if (level.Price <= 0m)
				continue;

			levels.Add(new RawPriceLevel(level.Price, level.Volume, level.Ask, level.Bid));
		}

		return levels;
	}
}
