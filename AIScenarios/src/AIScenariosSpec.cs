using AIScenarios.Context;
using AIScenarios.Entries;
using SessionIntelligence.Core;

namespace AIScenarios;

/// <summary>
/// Own configuration of AI SCENARIOS. It builds the linked Core SessionSpec
/// without changing it: production uses 68 % value area (course standard) and
/// the parity profile uses 70 % (same as the original Session Intelligence).
/// No ATAS types here, so the test project can compile this file alone.
/// </summary>
public sealed class AIScenariosSpec
{
	/// <summary>Course standard used by AI SCENARIOS in production.</summary>
	public const int DefaultValueAreaPercent = 68;

	/// <summary>Value area percent of the original indicator, used only for parity.</summary>
	public const int ParityValueAreaPercent = 70;

	/// <summary>
	/// PROVISIONAL: previous RTH range in points at or below which the P-19
	/// narrow-session exception applies. Reference: the course example of a
	/// 144.75-point session against 250-300 normal points. This is not an official
	/// course figure; calibrate with real NQ data (Issue #1). Lives in the
	/// AI SCENARIOS layer and never changes the linked Core.
	/// </summary>
	public const decimal PreviousRthNarrowThresholdPoints = 150m;

	/// <summary>
	/// PROVISIONAL: tolerances of the OVN combined criterion (docs/05 §2.4).
	/// The course describes the criteria but gives no number for "almost the same
	/// level", "near an extreme" or "D profile". These defaults belong to AI
	/// SCENARIOS, are configurable and are not official course figures.
	/// </summary>
	public const decimal OvnOpenCloseTolerancePoints = OvnClassificationOptions.DefaultOpenCloseTolerancePoints;
	public const decimal OvnCloseExtremeTolerancePoints = OvnClassificationOptions.DefaultCloseExtremeTolerancePoints;
	public const decimal OvnPocMidTolerancePoints = OvnClassificationOptions.DefaultPocMidTolerancePoints;

	/// <summary>
	/// PROVISIONAL: half-width of the projected entry zone in ticks around the
	/// last price. It is an AI SCENARIOS setting, not a course figure (R-10 has
	/// no threshold yet). Configurable and marked as a projection, not a signal.
	/// </summary>
	public const int EntryZoneTicks = EntryOptions.DefaultEntryZoneTicks;

	private static readonly SessionSpec Defaults = SessionSpec.Default;

	public int ValueAreaPercent { get; set; } = DefaultValueAreaPercent;

	public TimeBaseMode TimeBase { get; set; } = Defaults.TimeBase;

	public TimeSpan OvernightStart { get; set; } = Defaults.OvernightStart;
	public TimeSpan OvernightEnd { get; set; } = Defaults.OvernightEnd;
	public TimeSpan RthStart { get; set; } = Defaults.RthStart;
	public TimeSpan RthEnd { get; set; } = Defaults.RthEnd;
	public TimeSpan OpeningRangeEnd { get; set; } = Defaults.OpeningRangeEnd;
	public TimeSpan InitialBalanceEnd { get; set; } = Defaults.InitialBalanceEnd;

	public bool IgnoreHolidaySessions { get; set; } = Defaults.IgnoreHolidaySessions;
	public List<DateOnly> ExtraHolidayDates { get; set; } = new();

	public decimal OvernightNormalMin { get; set; } = Defaults.OvernightNormalMin;
	public decimal OvernightNormalMax { get; set; } = Defaults.OvernightNormalMax;
	public decimal OvernightExceptional { get; set; } = Defaults.OvernightExceptional;
	public decimal InitialBalanceNormalMin { get; set; } = Defaults.InitialBalanceNormalMin;
	public decimal InitialBalanceNormalMax { get; set; } = Defaults.InitialBalanceNormalMax;
	public decimal InitialBalanceLarge { get; set; } = Defaults.InitialBalanceLarge;

	public double BalanceMinValueAreaRatio { get; set; } = Defaults.BalanceMinValueAreaRatio;
	public double BalancePocBand { get; set; } = Defaults.BalancePocBand;

	public double OpenDriveMaxWickRatio { get; set; } = Defaults.OpenDriveMaxWickRatio;
	public double OpenDriveCloseExtremeRatio { get; set; } = Defaults.OpenDriveCloseExtremeRatio;
	public int AuctionReturnCount { get; set; } = Defaults.AuctionReturnCount;
	public decimal AuctionFirstCandleMin { get; set; } = Defaults.AuctionFirstCandleMin;
	public decimal AuctionFirstCandleMax { get; set; } = Defaults.AuctionFirstCandleMax;
	public decimal NormalDayInitialBalance { get; set; } = Defaults.NormalDayInitialBalance;

	/// <summary>
	/// Production profile of AI SCENARIOS: the configured value area (68 % by
	/// default) and every other parameter equal to the original indicator.
	/// </summary>
	public SessionSpec Build() => new()
	{
		TimeBase = TimeBase,
		OvernightStart = OvernightStart,
		OvernightEnd = OvernightEnd,
		RthStart = RthStart,
		RthEnd = RthEnd,
		OpeningRangeEnd = OpeningRangeEnd,
		InitialBalanceEnd = InitialBalanceEnd,
		IgnoreHolidaySessions = IgnoreHolidaySessions,
		ExtraHolidayDates = new List<DateOnly>(ExtraHolidayDates),
		OvernightNormalMin = OvernightNormalMin,
		OvernightNormalMax = OvernightNormalMax,
		OvernightExceptional = OvernightExceptional,
		InitialBalanceNormalMin = InitialBalanceNormalMin,
		InitialBalanceNormalMax = InitialBalanceNormalMax,
		InitialBalanceLarge = InitialBalanceLarge,
		ValueAreaPercent = Math.Clamp(ValueAreaPercent, 1, 100),
		BalanceMinValueAreaRatio = BalanceMinValueAreaRatio,
		BalancePocBand = BalancePocBand,
		OpenDriveMaxWickRatio = OpenDriveMaxWickRatio,
		OpenDriveCloseExtremeRatio = OpenDriveCloseExtremeRatio,
		AuctionReturnCount = AuctionReturnCount,
		AuctionFirstCandleMin = AuctionFirstCandleMin,
		AuctionFirstCandleMax = AuctionFirstCandleMax,
		NormalDayInitialBalance = NormalDayInitialBalance
	};

	/// <summary>
	/// Parity profile: exactly the same settings as <see cref="Build"/> but with
	/// the original 70 % value area. Used only by the parity harness.
	/// </summary>
	public SessionSpec Parity()
	{
		var spec = Build();
		spec.ValueAreaPercent = ParityValueAreaPercent;

		return spec;
	}

	/// <summary>
	/// True when the previous RTH range activates the provisional P-19
	/// narrow-session exception. This is an AI SCENARIOS reading only: the linked
	/// Core does not apply it and keeps its own output.
	/// </summary>
	public bool IsNarrowPreviousSession(decimal previousRthPoints) =>
		previousRthPoints > 0m && previousRthPoints <= PreviousRthNarrowThresholdPoints;

	/// <summary>Provisional OVN classifier tolerances built from this configuration.</summary>
	public OvnClassificationOptions BuildOvnOptions() => new()
	{
		OpenCloseTolerancePoints = OvnOpenCloseTolerancePoints,
		CloseExtremeTolerancePoints = OvnCloseExtremeTolerancePoints,
		PocMidTolerancePoints = OvnPocMidTolerancePoints
	};

	/// <summary>Provisional entry projection settings.</summary>
	public EntryOptions BuildEntryOptions() => new()
	{
		EntryZoneTicks = EntryZoneTicks
	};
}
