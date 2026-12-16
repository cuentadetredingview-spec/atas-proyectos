namespace SessionIntelligence.Core;

/// <summary>Window the last processed bar belongs to.</summary>
public enum SessionPhase
{
	Closed,
	Overnight,
	Rth
}

/// <summary>Session type used to decide whether IB continuation extensions are operational.</summary>
public enum DayType
{
	Unknown,
	Normal,
	NormalVariation,
	NormalDay
}

/// <summary>Size class of a session range, from the course reference metrics.</summary>
public enum RangeSizeClass
{
	Unknown,
	BelowNormal,
	Normal,
	AboveNormal,
	Large
}

/// <summary>Shape of the overnight profile. Balance looks like a D.</summary>
public enum ProfileShape
{
	Unknown,
	Balance,
	ImbalanceBullish,
	ImbalanceBearish
}

/// <summary>Where the RTH open printed compared with the previous RTH range.</summary>
public enum OpeningLocation
{
	Unknown,
	Inside,
	AboveRange,
	BelowRange
}

public enum GapDirection
{
	None,
	Up,
	Down
}

/// <summary>Time base of <c>IndicatorCandle.Time</c>, used to get New York time.</summary>
public enum TimeBaseMode
{
	/// <summary>Bar time is UTC, the usual case for CME futures (NQ, MNQ).</summary>
	Utc,

	/// <summary>Bar time is already New York wall clock (instrument time zone set to New York).</summary>
	MarketTimeZoneIsNewYork
}

/// <summary>How far horizontal levels extend to the right.</summary>
public enum LevelExtension
{
	SessionEnd,
	CurrentBar,
	LastVisibleBar
}

/// <summary>Where a manual target measured in points starts from.</summary>
public enum TargetAnchor
{
	RthOpen,
	CurrentPrice
}

public enum TargetMethod
{
	ManualPrice,
	ManualDistance,
	Level,
	Extension
}

/// <summary>Where the initial balance extensions start from (AMB-08).</summary>
public enum ExtensionAnchor
{
	BrokenExtreme,
	Midpoint,
	RthOpen
}

public enum TargetState
{
	Pending,
	Reached
}

/// <summary>
/// State of a projected target. <c>Invalidated</c> exists in the model but no
/// written rule assigns it yet (M-02 pending). <c>Discarded</c> means the
/// documented filter failed; <c>NotApplicable</c> means a condition cannot be
/// evaluated with the data available (AMB-21).
/// </summary>
public enum ProjectionState
{
	Active,
	Reached,
	Invalidated,
	Discarded,
	NotApplicable
}

/// <summary>Main projection: solid line; secondary reference: dashed blue line.</summary>
public enum ProjectionTier
{
	Primary,
	Secondary
}

public enum DashboardCorner
{
	TopRight,
	TopLeft,
	BottomRight,
	BottomLeft
}

/// <summary>Visual meaning of a dashboard value.</summary>
public enum DashboardTone
{
	Normal,
	Muted,
	Bull,
	Bear,
	Warn,
	Info
}

/// <summary>Opening type of the RTH session (C-03), from the 30-minute candles.</summary>
public enum OpeningType
{
	Unknown,
	OpenDriveUp,
	OpenDriveDown,
	OrrUp,
	OrrDown,
	OpenAuction
}

/// <summary>Direction of the One Time Framing sequence (C-07).</summary>
public enum OtfDirection
{
	None,
	Up,
	Down
}

/// <summary>Market phase of the session (C-04).</summary>
public enum MarketPhase
{
	Undetermined,
	TrendUp,
	TrendDown,
	Balance
}
