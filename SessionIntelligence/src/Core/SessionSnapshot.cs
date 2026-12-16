namespace SessionIntelligence.Core;

/// <summary>Overnight gap of the active RTH day.</summary>
public readonly struct GapInfo
{
	public GapInfo(
		GapDirection direction,
		decimal previousClose,
		decimal open,
		decimal high,
		decimal low,
		decimal size,
		double filledFraction)
	{
		Direction = direction;
		PreviousClose = previousClose;
		Open = open;
		High = high;
		Low = low;
		Size = size;
		FilledFraction = filledFraction;
	}

	public static GapInfo Empty => default;

	public GapDirection Direction { get; }

	/// <summary>Close of the previous RTH session.</summary>
	public decimal PreviousClose { get; }

	public decimal Open { get; }
	public decimal High { get; }
	public decimal Low { get; }
	public decimal Size { get; }

	public decimal HalfGap => (High + Low) / 2m;

	/// <summary>0 = untouched, 1 = full gap closed. Half GAP is 0.5.</summary>
	public double FilledFraction { get; }

	public bool IsValid => Direction != GapDirection.None;

	/// <summary>The price reached 50 % of the gap. Shown as its own event.</summary>
	public bool HalfGapReached => IsValid && FilledFraction >= 0.5 - 1e-9;

	/// <summary>The gap is closed: the price returned to the previous close.</summary>
	public bool Filled => IsValid && FilledFraction >= 0.999;
}

/// <summary>Everything the drawing and the dashboard need, at one moment.</summary>
public sealed class SessionSnapshot
{
	public DateOnly? RthDate { get; init; }
	public DateTime NewYorkTime { get; init; }
	public SessionPhase Phase { get; init; }

	public SessionRange Overnight { get; init; } = SessionRange.Create("OVN");
	public SessionRange OpeningRange { get; init; } = SessionRange.Create("ORB");
	public SessionRange InitialBalance { get; init; } = SessionRange.Create("IB");
	public SessionRange Rth { get; init; } = SessionRange.Create("RTH");
	public SessionRange PreviousRth { get; init; } = SessionRange.Create("PREV");

	public decimal? PreviousClose { get; init; }

	/// <summary>POC of the previous RTH session, when its profile was built.</summary>
	public decimal? PreviousPoc { get; init; }

	public decimal? PreviousValueAreaHigh { get; init; }

	public decimal? PreviousValueAreaLow { get; init; }

	public bool PreviousValueAreaAvailable => PreviousPoc is not null;
	public decimal LastClose { get; init; }

	public OpeningLocation Opening { get; init; }
	public decimal? RthOpen { get; init; }

	/// <summary>RTH bars closed above the overnight high.</summary>
	public bool BrokeAboveOvernight { get; init; }

	/// <summary>RTH bars closed below the overnight low.</summary>
	public bool BrokeBelowOvernight { get; init; }

	/// <summary>The price closed back inside the overnight range after a break.</summary>
	public bool ReenteredOvernight { get; init; }

	public ProfileShape OvernightShape { get; init; }
	public decimal? Poc { get; init; }
	public decimal? ValueAreaHigh { get; init; }
	public decimal? ValueAreaLow { get; init; }

	/// <summary>POC of the RTH session built so far.</summary>
	public decimal? RthPoc { get; init; }

	public decimal? RthValueAreaHigh { get; init; }

	public decimal? RthValueAreaLow { get; init; }

	public bool RthValueAreaAvailable => RthPoc is not null && RthValueAreaHigh is not null && RthValueAreaLow is not null;

	public GapInfo Gap { get; init; }

	public RangeSizeClass OvernightSizeClass { get; init; }
	public RangeSizeClass InitialBalanceSizeClass { get; init; }

	/// <summary>Median length of the chart bars, in minutes. 0 = unknown.</summary>
	public int BarMinutes { get; init; }

	public bool OpeningRangeReliable { get; init; }
	public bool InitialBalanceReliable { get; init; }

	/// <summary>False when the configured windows contradict each other.</summary>
	public bool SessionsValid { get; init; } = true;

	// ---- V4 market context (30-minute candles) ----

	public OpeningType OpeningType { get; init; }
	public OtfDirection OtfDirection { get; init; }
	public int OtfCount { get; init; }
	public MarketPhase MarketPhase { get; init; }
	public decimal? BalanceHigh { get; init; }
	public decimal? BalanceLow { get; init; }

	/// <summary>Initial balance above the Normal Day threshold, once the first hour closed.</summary>
	public bool NormalDay { get; init; }

	/// <summary>Session type from the documented filters (C-08 partial, C-09).</summary>
	public DayType DayType { get; init; }

	public bool NormalVariation => DayType == DayType.NormalVariation;

	/// <summary>True when the chart bars can build 30-minute candles (C-03, C-04, C-07).</summary>
	public bool OpeningContextReliable { get; init; }

	// ---- immediate movement (5-minute candles, apart from the 30m structure) ----

	/// <summary>True when the chart bars can build 5-minute candles (1 and 5 min charts).</summary>
	public bool ImmediateReliable { get; init; }

	/// <summary>Direction of the last completed 5-minute candle (close versus open).</summary>
	public OtfDirection ImmediateDirection { get; init; }

	/// <summary>One Time Framing sequence of the completed 5-minute candles.</summary>
	public OtfDirection ImmediateImpulse { get; init; }

	public int ImmediateImpulseCount { get; init; }

	/// <summary>Completed 5-minute candles available. 0 = not enough data.</summary>
	public int ImmediateCandles { get; init; }

	// ---- presentation events (-1 = it did not happen yet) ----

	/// <summary>RTH bar where the range first touched ONH or ONL.</summary>
	public int OvernightFirstTouchBar { get; init; } = -1;

	/// <summary>RTH bar where the range first touched ONH.</summary>
	public int OvernightHighTouchBar { get; init; } = -1;

	/// <summary>RTH bar where the range first touched ONL.</summary>
	public int OvernightLowTouchBar { get; init; } = -1;

	/// <summary>RTH bar where the range first touched PH or PL.</summary>
	public int PreviousFirstTouchBar { get; init; } = -1;

	/// <summary>RTH bar where the range first touched PH.</summary>
	public int PreviousHighTouchBar { get; init; } = -1;

	/// <summary>RTH bar where the range first touched PL.</summary>
	public int PreviousLowTouchBar { get; init; } = -1;

	/// <summary>RTH bar where the range first broke the IB high after the IB closed.</summary>
	public int InitialBalanceBreakUpBar { get; init; } = -1;

	/// <summary>RTH bar where the range first broke the IB low after the IB closed.</summary>
	public int InitialBalanceBreakDownBar { get; init; } = -1;

	/// <summary>First bar after the IB closed that reached the IB high (P-16).</summary>
	public int InitialBalanceHighTestBar { get; init; } = -1;

	/// <summary>First bar after the IB closed that reached the IB low (P-16).</summary>
	public int InitialBalanceLowTestBar { get; init; } = -1;

	public decimal? OvernightMidpoint => Overnight.IsFormed ? Overnight.Midpoint : null;
	public decimal? InitialBalanceMidpoint => InitialBalance.IsFormed ? InitialBalance.Midpoint : null;
	public decimal? OpeningRangeMidpoint => OpeningRange.IsFormed ? OpeningRange.Midpoint : null;

	public bool HasData => Phase != SessionPhase.Closed || Overnight.IsFormed || Rth.IsFormed;

	/// <summary>Index of the last bar of the active sessions.</summary>
	public int LastBarIndex => Rth.IsFormed
		? Rth.EndBar
		: Overnight.IsFormed
			? Overnight.EndBar
			: Math.Max(0, PreviousRth.EndBar);

	public string PhaseLabel => Phase switch
	{
		SessionPhase.Overnight => "OVERNIGHT",
		SessionPhase.Rth => "RTH",
		_ => "CLOSED"
	};
}
