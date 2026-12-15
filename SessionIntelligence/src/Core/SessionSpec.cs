namespace SessionIntelligence.Core;

/// <summary>
/// All configurable rules of the indicator, kept free of any ATAS type so the
/// logic can be tested without a chart.
/// </summary>
public sealed class SessionSpec
{
	// ---- sessions, New York time ----
	public TimeSpan OvernightStart { get; set; } = new(18, 0, 0);
	public TimeSpan OvernightEnd { get; set; } = new(9, 30, 0);
	public TimeSpan RthStart { get; set; } = new(9, 30, 0);
	public TimeSpan RthEnd { get; set; } = new(16, 0, 0);
	public TimeSpan OpeningRangeEnd { get; set; } = new(10, 0, 0);
	public TimeSpan InitialBalanceEnd { get; set; } = new(10, 30, 0);

	public TimeBaseMode TimeBase { get; set; } = TimeBaseMode.Utc;

	// ---- holidays (S-09) ----

	/// <summary>Skip holiday and early-close sessions as reference for the previous day.</summary>
	public bool IgnoreHolidaySessions { get; set; } = true;

	/// <summary>Extra dates to skip as reference, on top of the internal CME calendar.</summary>
	public List<DateOnly> ExtraHolidayDates { get; set; } = new();

	// ---- range size references (points) ----
	public decimal OvernightNormalMin { get; set; } = 80m;
	public decimal OvernightNormalMax { get; set; } = 120m;
	public decimal OvernightExceptional { get; set; } = 130m;

	public decimal InitialBalanceNormalMin { get; set; } = 120m;
	public decimal InitialBalanceNormalMax { get; set; } = 150m;
	public decimal InitialBalanceLarge { get; set; } = 180m;

	// ---- profile classification ----
	public int ValueAreaPercent { get; set; } = 70;

	/// <summary>Value area width / range width above this value means balance.</summary>
	public double BalanceMinValueAreaRatio { get; set; } = 0.50;

	/// <summary>Half width of the central band where the POC may sit in balance (0.35 = central 70%).</summary>
	public double BalancePocBand { get; set; } = 0.35;

	// ---- V4 market context (30-minute candles) ----

	/// <summary>Open Drive: maximum first wick, as a fraction of the first 30m candle range.</summary>
	public double OpenDriveMaxWickRatio { get; set; } = 0.25;

	/// <summary>Open Drive: maximum distance from the close to the extreme, as a fraction of the range.</summary>
	public double OpenDriveCloseExtremeRatio { get; set; } = 0.25;

	/// <summary>Consecutive 30m candles that return 50 % or more of their range: Open Auction.</summary>
	public int AuctionReturnCount { get; set; } = 3;

	/// <summary>First 30m candle range that signals exhaustion and Open Auction (points).</summary>
	public decimal AuctionFirstCandleMin { get; set; } = 90m;

	public decimal AuctionFirstCandleMax { get; set; } = 120m;

	/// <summary>Initial balance above this size marks a Normal Day (points).</summary>
	public decimal NormalDayInitialBalance { get; set; } = 230m;

	public static SessionSpec Default => new();

	/// <summary>True when the session clock that uses this spec is coherent.</summary>
	public bool HasValidSessions =>
		OvernightStart != OvernightEnd
		&& RthStart < RthEnd
		&& RthStart <= OvernightEnd
		&& RthStart <= OpeningRangeEnd
		&& OpeningRangeEnd <= InitialBalanceEnd
		&& InitialBalanceEnd <= RthEnd;
}
