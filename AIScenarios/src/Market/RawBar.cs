namespace AIScenarios.Market;

/// <summary>One price level of a raw bar with volume and, when present, Ask/Bid.</summary>
public readonly struct RawPriceLevel
{
	public RawPriceLevel(decimal price, decimal volume, decimal ask, decimal bid)
	{
		Price = price;
		Volume = volume;
		Ask = ask;
		Bid = bid;
	}

	public decimal Price { get; }
	public decimal Volume { get; }
	public decimal Ask { get; }
	public decimal Bid { get; }
}

/// <summary>
/// Platform-independent raw bar. The ATAS adapter fills it from an
/// <c>IndicatorCandle</c>; tests fill it with synthetic data. The linked Core
/// never sees this type: it receives a SessionCandle from SessionCandleFactory.
/// </summary>
public sealed class RawBar
{
	public DateTime Time { get; init; }
	public decimal Open { get; init; }
	public decimal High { get; init; }
	public decimal Low { get; init; }
	public decimal Close { get; init; }
	public decimal Volume { get; init; }

	/// <summary>Bar Bid from the data connection. 0 when the provider gives no value.</summary>
	public decimal Bid { get; init; }

	/// <summary>Bar Ask from the data connection. 0 when the provider gives no value.</summary>
	public decimal Ask { get; init; }

	/// <summary>Bar Delta from the data connection. 0 when the provider gives no value.</summary>
	public decimal Delta { get; init; }

	/// <summary>Lazy price levels, so a chart without volume data pays nothing.</summary>
	public Func<IReadOnlyList<RawPriceLevel>>? Levels { get; init; }

	public IReadOnlyList<RawPriceLevel> GetLevels() => Levels?.Invoke() ?? Array.Empty<RawPriceLevel>();
}
