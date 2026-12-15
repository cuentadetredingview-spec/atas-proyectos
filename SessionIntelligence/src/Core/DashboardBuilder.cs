using System.Globalization;

namespace SessionIntelligence.Core;

/// <summary>
/// Turns a session snapshot into the text of the dashboard. No drawing here:
/// the renderer only places these rows on the chart, so the content is testable.
/// </summary>
public static class DashboardBuilder
{
	public static List<DashboardSection> Build(
		DashboardOptions options,
		string instrument,
		SessionSnapshot snapshot,
		IReadOnlyList<TargetLevel>? targets = null,
		IReadOnlyList<CourseStat>? stats = null)
	{
		var sections = new List<DashboardSection>();

		if (options.ShowStatus)
			sections.Add(BuildStatus(instrument, snapshot));

		if (options.ShowRanges)
			sections.Add(BuildRanges(snapshot));

		if (options.ShowContext)
			sections.Add(BuildContext(snapshot));

		if (options.ShowProbabilities && stats is { Count: > 0 } course)
			sections.Add(BuildProbabilities(course));

		if (options.ShowTargets && targets is { Count: > 0 } defined)
			sections.Add(BuildTargets(defined));

		return sections;
	}

	/// <summary>
	/// Course figures, always under the not-verified marker. Each row is the event
	/// plus its number, never "chance to win".
	/// </summary>
	private static DashboardSection BuildProbabilities(IReadOnlyList<CourseStat> stats)
	{
		var section = new DashboardSection("PROBABILITIES");

		section.Add("COURSE REFERENCE", string.Empty, ProbabilityEngine.NotVerified, DashboardTone.Warn);

		foreach (var stat in stats)
			section.Add(stat.Label, stat.Value, stat.State, stat.Tone);

		return section;
	}

	private static DashboardSection BuildTargets(IReadOnlyList<TargetLevel> targets)
	{
		var section = new DashboardSection("TARGETS");

		foreach (var target in targets)
		{
			section.Add(
				target.Name,
				Price(target.Price),
				Ticks(target.DistanceTicks) + "T " + (target.State == TargetState.Reached ? "REACHED" : "WAIT"),
				target.State == TargetState.Reached ? DashboardTone.Bull : DashboardTone.Normal);
		}

		return section;
	}

	private static DashboardSection BuildStatus(string instrument, SessionSnapshot snapshot)
	{
		var section = new DashboardSection("MARKET STATUS");

		section.Add("INSTRUMENT", string.IsNullOrWhiteSpace(instrument) ? "-" : instrument);
		section.Add("PRICE", Price(snapshot.LastClose));
		section.Add("NEW YORK", snapshot.NewYorkTime == default ? "-" : snapshot.NewYorkTime.ToString("HH:mm", CultureInfo.InvariantCulture));
		section.Add("SESSION", snapshot.PhaseLabel, string.Empty, PhaseTone(snapshot.Phase));

		section.Add("PHASE", MarketPhaseLabel(snapshot.MarketPhase), string.Empty, MarketPhaseTone(snapshot.MarketPhase));

		return section;
	}

	private static DashboardSection BuildRanges(SessionSnapshot snapshot)
	{
		var section = new DashboardSection("SESSION RANGES");

		section.Add(string.Empty, "HIGH        LOW", "SIZE", DashboardTone.Muted);

		AddRange(section, "OVN", snapshot.Overnight);
		AddRange(section, "IB", snapshot.InitialBalance);
		AddRange(section, "ORB", snapshot.OpeningRange);

		if (snapshot.PreviousRth.IsFormed)
		{
			AddRange(section, "PREV", snapshot.PreviousRth);

			if (snapshot.PreviousClose is { } close)
				section.Add("PREV CLOSE", Price(close));
		}

		if (snapshot.Poc is { } poc)
			section.Add("OVN POC", Price(poc));

		if (snapshot.RthValueAreaAvailable)
		{
			section.Add("RTH POC", Price(snapshot.RthPoc!.Value));
			section.Add("RTH VAH", Price(snapshot.RthValueAreaHigh!.Value));
			section.Add("RTH VAL", Price(snapshot.RthValueAreaLow!.Value));
		}

		if (snapshot.LastClose > 0m)
		{
			section.Add("PX vs OVN", Location(snapshot.LastClose, snapshot.Overnight));
			section.Add("PX vs IB", Location(snapshot.LastClose, snapshot.InitialBalance));
			section.Add("PX vs ORB", Location(snapshot.LastClose, snapshot.OpeningRange));
		}

		return section;
	}

	private static DashboardSection BuildContext(SessionSnapshot snapshot)
	{
		var section = new DashboardSection("MARKET CONTEXT");

		section.Add("OPEN LOCATION", OpeningLabel(snapshot.Opening), string.Empty, OpeningTone(snapshot.Opening));
		section.Add("OPEN TYPE", OpeningTypeLabel(snapshot.OpeningType), string.Empty, OpeningTypeTone(snapshot.OpeningType));
		section.Add("OVN INVENTORY", ShapeLabel(snapshot.OvernightShape), string.Empty, ShapeTone(snapshot.OvernightShape));

		if (snapshot.OtfDirection != OtfDirection.None)
		{
			section.Add(
				"OTF",
				(snapshot.OtfDirection == OtfDirection.Up ? "UP" : "DOWN")
					+ " x" + snapshot.OtfCount.ToString(CultureInfo.InvariantCulture),
				string.Empty,
				snapshot.OtfDirection == OtfDirection.Up ? DashboardTone.Bull : DashboardTone.Bear);
		}

		if (snapshot.BalanceHigh is { } balanceHigh && snapshot.BalanceLow is { } balanceLow)
		{
			section.Add(
				"BALANCE",
				Price(balanceHigh) + "  " + Price(balanceLow),
				string.Empty,
				DashboardTone.Normal);
		}

		if (snapshot.Overnight.IsFormed && snapshot.Overnight.IsComplete)
		{
			section.Add("OVN BREAK", BreakLabel(snapshot), string.Empty, BreakTone(snapshot));

			if (snapshot.ReenteredOvernight)
				section.Add("OVN REENTRY", "YES", string.Empty, DashboardTone.Warn);
		}

		if (snapshot.OvernightSizeClass != RangeSizeClass.Unknown)
			section.Add("OVN RANGE", RangeSizeClassifier.ToLabel(snapshot.OvernightSizeClass));

		if (snapshot.InitialBalanceSizeClass != RangeSizeClass.Unknown)
			section.Add("IB RANGE", RangeSizeClassifier.ToLabel(snapshot.InitialBalanceSizeClass));

		if (snapshot.InitialBalance.IsFormed && snapshot.InitialBalance.IsComplete)
		{
			section.Add(
				"NORMAL DAY",
				snapshot.NormalDay ? "YES" : "NO",
				string.Empty,
				snapshot.NormalDay ? DashboardTone.Warn : DashboardTone.Muted);
		}

		if (snapshot.Gap.IsValid)
		{
			var sign = snapshot.Gap.Direction == GapDirection.Up ? "+" : "-";

			section.Add(
				"GAP",
				sign + Size(snapshot.Gap.Size),
				"FILL " + Percent(snapshot.Gap.FilledFraction),
				snapshot.Gap.Filled ? DashboardTone.Muted : DashboardTone.Normal);

			// Half GAP is its own event, not a percentage of the fill.
			section.Add(
				"HALF GAP",
				snapshot.Gap.HalfGapReached ? "REACHED" : "WAITING",
				Price(snapshot.Gap.HalfGap),
				snapshot.Gap.HalfGapReached ? DashboardTone.Bull : DashboardTone.Warn);
		}

		section.Add("BAR SIZE", snapshot.BarMinutes > 0 ? snapshot.BarMinutes + " MIN" : "-");

		if (!snapshot.OpeningRangeReliable || !snapshot.InitialBalanceReliable)
			section.Add("WARNING", "TF TOO LARGE", "RANGES", DashboardTone.Warn);

		if (!snapshot.SessionsValid)
			section.Add("WARNING", "CHECK SESSION HOURS", string.Empty, DashboardTone.Warn);

		return section;
	}

	private static void AddRange(DashboardSection section, string label, SessionRange range)
	{
		if (!range.IsFormed)
		{
			section.Add(label, "-", string.Empty, DashboardTone.Muted);

			return;
		}

		section.Add(
			label,
			Price(range.High) + "  " + Price(range.Low),
			Size(range.Size),
			range.IsComplete ? DashboardTone.Normal : DashboardTone.Muted);
	}

	private static string OpeningLabel(OpeningLocation location) => location switch
	{
		OpeningLocation.Inside => "INSIDE PREV",
		OpeningLocation.AboveRange => "ABOVE PREV",
		OpeningLocation.BelowRange => "BELOW PREV",
		_ => "-"
	};

	private static string BreakLabel(SessionSnapshot snapshot) => (snapshot.BrokeAboveOvernight, snapshot.BrokeBelowOvernight) switch
	{
		(true, true) => "BOTH SIDES",
		(true, false) => "ABOVE ONH",
		(false, true) => "BELOW ONL",
		_ => "NONE"
	};

	private static DashboardTone BreakTone(SessionSnapshot snapshot) => (snapshot.BrokeAboveOvernight, snapshot.BrokeBelowOvernight) switch
	{
		(true, true) => DashboardTone.Normal,
		(true, false) => DashboardTone.Bull,
		(false, true) => DashboardTone.Bear,
		_ => DashboardTone.Muted
	};

	private static string ShapeLabel(ProfileShape shape) => shape switch
	{
		ProfileShape.Balance => "BALANCED",
		ProfileShape.ImbalanceBullish => "IMBALANCE UP",
		ProfileShape.ImbalanceBearish => "IMBALANCE DOWN",
		_ => "-"
	};

	private static DashboardTone PhaseTone(SessionPhase phase) => phase switch
	{
		SessionPhase.Rth => DashboardTone.Normal,
		SessionPhase.Overnight => DashboardTone.Muted,
		_ => DashboardTone.Muted
	};

	private static DashboardTone OpeningTone(OpeningLocation location) => location switch
	{
		OpeningLocation.Inside => DashboardTone.Muted,
		OpeningLocation.AboveRange => DashboardTone.Bull,
		OpeningLocation.BelowRange => DashboardTone.Bear,
		_ => DashboardTone.Muted
	};

	private static DashboardTone ShapeTone(ProfileShape shape) => shape switch
	{
		ProfileShape.Balance => DashboardTone.Muted,
		ProfileShape.ImbalanceBullish => DashboardTone.Bull,
		ProfileShape.ImbalanceBearish => DashboardTone.Bear,
		_ => DashboardTone.Muted
	};

	private static string Location(decimal price, SessionRange range) => !range.IsFormed
		? "-"
		: price > range.High
			? "ABOVE"
			: price < range.Low
				? "BELOW"
				: "INSIDE";

	private static string OpeningTypeLabel(OpeningType type) => type switch
	{
		OpeningType.OpenDriveUp => "OPEN DRIVE UP",
		OpeningType.OpenDriveDown => "OPEN DRIVE DN",
		OpeningType.OrrUp => "ORR UP",
		OpeningType.OrrDown => "ORR DN",
		OpeningType.OpenAuction => "OPEN AUCTION",
		_ => "-"
	};

	private static DashboardTone OpeningTypeTone(OpeningType type) => type switch
	{
		OpeningType.OpenDriveUp or OpeningType.OrrUp => DashboardTone.Bull,
		OpeningType.OpenDriveDown or OpeningType.OrrDown => DashboardTone.Bear,
		OpeningType.OpenAuction => DashboardTone.Warn,
		_ => DashboardTone.Muted
	};

	private static string MarketPhaseLabel(MarketPhase phase) => phase switch
	{
		MarketPhase.TrendUp => "TREND UP",
		MarketPhase.TrendDown => "TREND DOWN",
		MarketPhase.Balance => "BALANCE",
		_ => "UNDETERMINED"
	};

	private static DashboardTone MarketPhaseTone(MarketPhase phase) => phase switch
	{
		MarketPhase.TrendUp => DashboardTone.Bull,
		MarketPhase.TrendDown => DashboardTone.Bear,
		MarketPhase.Balance => DashboardTone.Normal,
		_ => DashboardTone.Muted
	};

	public static string Price(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

	public static string Ticks(decimal value) => value.ToString("0", CultureInfo.InvariantCulture);

	public static string Size(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

	public static string Percent(double fraction) =>
		(fraction * 100d).ToString("0", CultureInfo.InvariantCulture) + "%";
}
