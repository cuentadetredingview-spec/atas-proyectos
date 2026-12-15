namespace SessionIntelligence.Core;

/// <summary>
/// One 30-minute candle of the RTH session, built from the chart bars. The
/// course rules of the opening type, One Time Framing and the inside bar use
/// 30-minute candles.
/// </summary>
public readonly struct Candle30
{
	public Candle30(
		int index,
		DateTime start,
		decimal open,
		decimal high,
		decimal low,
		decimal close,
		bool complete)
	{
		Index = index;
		Start = start;
		Open = open;
		High = high;
		Low = low;
		Close = close;
		Complete = complete;
	}

	/// <summary>Position of the candle inside the RTH session: 0 = 09:30–10:00 NY.</summary>
	public int Index { get; }

	/// <summary>New York start time of the 30-minute window.</summary>
	public DateTime Start { get; }

	public decimal Open { get; }
	public decimal High { get; }
	public decimal Low { get; }
	public decimal Close { get; }
	public bool Complete { get; }

	public decimal Range => High - Low;

	public Candle30 Merge(decimal high, decimal low, decimal close) =>
		new(Index, Start, Open, high, low, close, Complete);

	public Candle30 CompleteCandle() =>
		new(Index, Start, Open, High, Low, Close, true);
}

/// <summary>V4 context derived from the 30-minute candles of the RTH session.</summary>
public sealed class MarketContext
{
	public static readonly MarketContext Empty = new();

	public OpeningType OpeningType { get; init; }
	public OtfDirection OtfDirection { get; init; }
	public int OtfCount { get; init; }
	public MarketPhase Phase { get; init; }
	public decimal? BalanceHigh { get; init; }
	public decimal? BalanceLow { get; init; }
}

/// <summary>
/// Opening type (C-03), One Time Framing (C-07), inside bar / balance phase
/// (C-04) and the state of the 30-minute sequence. It reads only completed
/// candles, so a live bar never changes a classification halfway.
/// </summary>
public static class MarketContextEngine
{
	public const int CandleMinutes = 30;

	public static MarketContext Evaluate(
		IReadOnlyList<Candle30>? candles,
		decimal? rthOpen,
		decimal? overnightHigh,
		decimal? overnightLow,
		decimal? previousValueAreaHigh,
		decimal? previousValueAreaLow,
		SessionSpec spec)
	{
		if (candles is null || candles.Count == 0 || spec is null)
			return MarketContext.Empty;

		var completed = new List<Candle30>(candles.Count);

		foreach (var candle in candles)
		{
			if (candle.Complete)
				completed.Add(candle);
		}

		if (completed.Count == 0)
			return MarketContext.Empty;

		var otfDirection = OtfDirection.None;
		var otfCount = 0;
		var phase = MarketPhase.Undetermined;
		decimal? balanceHigh = null;
		decimal? balanceLow = null;

		if (completed.Count >= 2)
		{
			var runDirection = OtfDirection.None;
			var runCount = 0;

			for (var i = 1; i < completed.Count; i++)
			{
				var previous = completed[i - 1];
				var current = completed[i];

				if (current.Index != previous.Index + 1)
				{
					runDirection = OtfDirection.None;
					runCount = 0;

					continue;
				}

				var step = Step(previous, current);

				if (step == OtfDirection.None)
				{
					runDirection = OtfDirection.None;
					runCount = 0;
				}
				else if (step == runDirection)
				{
					runCount++;
				}
				else
				{
					runDirection = step;
					runCount = 2;
				}
			}

			otfDirection = runDirection;
			otfCount = runCount;

			var last = completed[^1];
			var beforeLast = completed[^2];

			if (last.Index == beforeLast.Index + 1)
			{
				if (last.High <= beforeLast.High && last.Low >= beforeLast.Low)
				{
					// Inside bar: the range of the two candles is the first balance range.
					phase = MarketPhase.Balance;
					balanceHigh = beforeLast.High;
					balanceLow = beforeLast.Low;
				}
				else if (otfDirection != OtfDirection.None)
				{
					phase = otfDirection == OtfDirection.Up
						? MarketPhase.TrendUp
						: MarketPhase.TrendDown;
				}
			}
		}

		return new MarketContext
		{
			OpeningType = ClassifyOpening(
				completed,
				rthOpen,
				overnightHigh,
				overnightLow,
				previousValueAreaHigh,
				previousValueAreaLow,
				spec),
			OtfDirection = otfDirection,
			OtfCount = otfCount,
			Phase = phase,
			BalanceHigh = balanceHigh,
			BalanceLow = balanceLow
		};
	}

	/// <summary>
	/// The candle gives back 50 % or more of its range: the wick against its
	/// body direction covers at least half of the range.
	/// </summary>
	public static bool ReturnsHalf(Candle30 candle)
	{
		if (candle.Range <= 0m)
			return false;

		return candle.Close >= candle.Open
			? (candle.High - candle.Close) * 2m >= candle.Range
			: (candle.Close - candle.Low) * 2m >= candle.Range;
	}

	private static OpeningType ClassifyOpening(
		IReadOnlyList<Candle30> completed,
		decimal? rthOpen,
		decimal? overnightHigh,
		decimal? overnightLow,
		decimal? previousValueAreaHigh,
		decimal? previousValueAreaLow,
		SessionSpec spec)
	{
		Candle30? first = null;
		Candle30? second = null;

		foreach (var candle in completed)
		{
			if (candle.Index == 0)
				first = candle;
			else if (candle.Index == 1)
				second = candle;
		}

		if (first is null || second is null)
			return OpeningType.Unknown;

		var c0 = first.Value;
		var c1 = second.Value;

		if (c0.Range <= 0m || c1.Range <= 0m)
			return OpeningType.Unknown;

		// Rule 1: the first 30m candle reaches 90–120 points: exhaustion, Open Auction.
		var min = Math.Min(spec.AuctionFirstCandleMin, spec.AuctionFirstCandleMax);
		var max = Math.Max(spec.AuctionFirstCandleMin, spec.AuctionFirstCandleMax);

		if (c0.Range >= min && c0.Range <= max)
			return OpeningType.OpenAuction;

		// Rule 2: the candle returns 50 % or more of its range, repeated in a row.
		if (HasReturnRun(completed, Math.Max(1, spec.AuctionReturnCount)))
			return OpeningType.OpenAuction;

		// Rule 3: Open Drive, with the first two 30m candles.
		var drive = OpenDrive(c0, c1, spec);

		if (drive != OpeningType.Unknown)
			return drive;

		// Rule 4: Open Rejection Reverse around a key level.
		if (rthOpen is { } open && open > 0m)
		{
			return Orr(
				c0,
				c1,
				open,
				overnightHigh,
				overnightLow,
				previousValueAreaHigh,
				previousValueAreaLow);
		}

		return OpeningType.Unknown;
	}

	private static OtfDirection Step(Candle30 previous, Candle30 current)
	{
		if (current.High > previous.High && current.Low >= previous.Low)
			return OtfDirection.Up;

		if (current.Low < previous.Low && current.High <= previous.High)
			return OtfDirection.Down;

		return OtfDirection.None;
	}

	private static bool HasReturnRun(IReadOnlyList<Candle30> completed, int needed)
	{
		var run = 0;
		var lastIndex = int.MinValue;

		foreach (var candle in completed)
		{
			if (candle.Index != lastIndex + 1)
				run = 0;

			if (ReturnsHalf(candle))
			{
				run++;

				if (run >= needed)
					return true;
			}
			else
			{
				run = 0;
			}

			lastIndex = candle.Index;
		}

		return false;
	}

	private static OpeningType OpenDrive(Candle30 first, Candle30 second, SessionSpec spec)
	{
		if (ReturnsHalf(first) || ReturnsHalf(second))
			return OpeningType.Unknown;

		var maxWick = (decimal)spec.OpenDriveMaxWickRatio * first.Range;
		var maxClose = (decimal)spec.OpenDriveCloseExtremeRatio * first.Range;

		if (first.Close > first.Open)
		{
			var initialWick = first.Open - first.Low;
			var closeFromExtreme = first.High - first.Close;

			if (initialWick <= maxWick
				&& closeFromExtreme <= maxClose
				&& second.High > first.High
				&& second.Low >= first.Low)
			{
				return OpeningType.OpenDriveUp;
			}
		}
		else if (first.Close < first.Open)
		{
			var initialWick = first.High - first.Open;
			var closeFromExtreme = first.Close - first.Low;

			if (initialWick <= maxWick
				&& closeFromExtreme <= maxClose
				&& second.Low < first.Low
				&& second.High <= first.High)
			{
				return OpeningType.OpenDriveDown;
			}
		}

		return OpeningType.Unknown;
	}

	private static OpeningType Orr(
		Candle30 first,
		Candle30 second,
		decimal open,
		decimal? overnightHigh,
		decimal? overnightLow,
		decimal? previousValueAreaHigh,
		decimal? previousValueAreaLow)
	{
		var high = Math.Max(first.High, second.High);
		var low = Math.Min(first.Low, second.Low);
		var close = second.Close;

		// Any key level counts, on either side of the open: ONH / previous VAH
		// rejected from above, ONL / previous VAL rejected from below.
		var rejectedHigh = TouchedFromAbove(overnightHigh, high, close, open)
			|| TouchedFromAbove(previousValueAreaHigh, high, close, open);
		var rejectedLow = TouchedFromBelow(overnightLow, low, close, open)
			|| TouchedFromBelow(previousValueAreaLow, low, close, open);

		if (rejectedHigh && !rejectedLow)
			return OpeningType.OrrDown;

		if (rejectedLow && !rejectedHigh)
			return OpeningType.OrrUp;

		return OpeningType.Unknown;
	}

	private static bool TouchedFromAbove(decimal? level, decimal high, decimal close, decimal open) =>
		level is { } value
		&& high >= value
		&& close < value
		&& close < open;

	private static bool TouchedFromBelow(decimal? level, decimal low, decimal close, decimal open) =>
		level is { } value
		&& low <= value
		&& close > value
		&& close > open;
}
