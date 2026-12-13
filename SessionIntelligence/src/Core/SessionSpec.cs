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

	public static SessionSpec Default => new();

	public SessionSpec Clone() => (SessionSpec)MemberwiseClone();

	/// <summary>True when the session clock that uses this spec is coherent.</summary>
	public bool HasValidSessions =>
		OvernightStart != OvernightEnd
		&& RthStart < RthEnd
		&& RthStart <= OvernightEnd
		&& RthStart <= OpeningRangeEnd
		&& OpeningRangeEnd <= InitialBalanceEnd
		&& InitialBalanceEnd <= RthEnd;
}
