namespace SessionIntelligence.Core;

/// <summary>One price level of a bar with the traded volume there.</summary>
public readonly struct PriceLevelVolume
{
	public PriceLevelVolume(decimal price, decimal volume)
	{
		Price = price;
		Volume = volume;
	}

	public decimal Price { get; }
	public decimal Volume { get; }
}

/// <summary>
/// Minimal bar the engines need. It is built from an ATAS <c>IndicatorCandle</c>,
/// so the engines never depend on the platform.
/// </summary>
public readonly struct SessionCandle
{
	private readonly Func<IReadOnlyList<PriceLevelVolume>>? _levels;

	public SessionCandle(
		DateTime time,
		decimal open,
		decimal high,
		decimal low,
		decimal close,
		decimal volume,
		Func<IReadOnlyList<PriceLevelVolume>>? levels = null)
	{
		Time = time;
		Open = open;
		High = high;
		Low = low;
		Close = close;
		Volume = volume;
		_levels = levels;
	}

	/// <summary>Candle opening time, in the time base of the chart data.</summary>
	public DateTime Time { get; }

	public decimal Open { get; }
	public decimal High { get; }
	public decimal Low { get; }
	public decimal Close { get; }
	public decimal Volume { get; }

	public bool IsValid => High >= Low && High > 0m && Low > 0m;

	/// <summary>
	/// Volume by price of this bar. Called only when a profile is needed,
	/// so a chart without volume data does not pay for it.
	/// </summary>
	public IReadOnlyList<PriceLevelVolume>? GetLevels() => _levels?.Invoke();
}
