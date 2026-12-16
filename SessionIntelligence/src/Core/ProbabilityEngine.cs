using System.Globalization;

namespace SessionIntelligence.Core;

/// <summary>
/// One figure of the course catalog. The value is a reference from the course,
/// never a measured result and never a chance of winning.
/// </summary>
public sealed class CourseStat
{
	public CourseStat(
		string id,
		string eventName,
		string value,
		string state = "",
		DashboardTone tone = DashboardTone.Normal)
	{
		Id = id;
		Event = eventName;
		Value = value;
		State = state;
		Tone = tone;
	}

	/// <summary>Catalog identifier, for example <c>P-14</c>.</summary>
	public string Id { get; }

	/// <summary>The event the figure talks about, in a few words.</summary>
	public string Event { get; }

	/// <summary>Figure from the course, with its unit, for example <c>76 %</c>.</summary>
	public string Value { get; }

	/// <summary>What the market already did, when it can be measured: DONE / NOT YET.</summary>
	public string State { get; }

	public DashboardTone Tone { get; }

	/// <summary>
	/// Row text of the panel: the catalog id plus a very short event name, so the
	/// block stays narrow on the chart.
	/// </summary>
	public string Label => Id + " " + Event;

	public int Order => int.TryParse(Id.AsSpan(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out var order)
		? order
		: int.MaxValue;
}

/// <summary>
/// Selects the course statistics that apply to the current context and marks
/// whether the event already happened. A statistic whose condition is missing is
/// not shown at all: an unconditional figure would claim a context the market
/// does not have.
/// </summary>
public static class ProbabilityEngine
{
	/// <summary>Fixture text of the unverified marker required by the course rules.</summary>
	public const string NotVerified = "NO VERIFICADO";

	public static List<CourseStat> Build(SessionSnapshot snapshot, SessionSpec? spec = null)
	{
		var stats = new List<CourseStat>();

		// The catalog speaks about the RTH session: nothing to show before it opens.
		if (snapshot is null || !snapshot.SessionsValid || snapshot.RthOpen is null)
			return stats;

		AddOpening(snapshot, stats);
		AddOpeningType(snapshot, stats);
		AddInventory(snapshot, stats, spec ?? SessionSpec.Default);
		AddExtremes(snapshot, stats);
		AddGap(snapshot, stats);

		stats.Sort((left, right) => left.Order.CompareTo(right.Order));

		return stats;
	}

	// ------------------------------------------------------------------ opening

	private static void AddOpening(SessionSnapshot snapshot, List<CourseStat> stats)
	{
		switch (snapshot.Opening)
		{
			case OpeningLocation.Inside:
				Add(stats, "P-01", "DENTRO PREV", "64-70 %");
				AddPreviousLevel(snapshot, stats, "P-20", "86 %");

				break;

			case OpeningLocation.AboveRange:
			case OpeningLocation.BelowRange:
				Add(stats, "P-02", "FUERA PREV", "36 %");
				Add(
					stats,
					"P-03",
					"REINGRESO",
					"76 %",
					Reentered(snapshot) ? "CUMPLIDO" : "PENDIENTE",
					Reentered(snapshot) ? DashboardTone.Bull : DashboardTone.Muted);
				AddPreviousLevel(snapshot, stats, "P-21", "55 %");

				break;
		}
	}

	/// <summary>
	/// P-20 and P-21: the previous close and the previous day POC. When the
	/// profile of the previous day is not available, only the close is checked
	/// and the label says so.
	/// </summary>
	private static void AddPreviousLevel(
		SessionSnapshot snapshot,
		List<CourseStat> stats,
		string id,
		string value)
	{
		if (!snapshot.PreviousRth.IsFormed)
			return;

		var high = snapshot.Rth.High;
		var low = snapshot.Rth.Low;
		var close = snapshot.PreviousClose is { } previousClose && Touched(high, low, previousClose);
		var poc = snapshot.PreviousPoc is { } previousPoc && Touched(high, low, previousPoc);

		var level = (close, poc) switch
		{
			(true, true) => "CUMPL. AMBOS",
			(true, false) => "CUMPL. CIERRE",
			(false, true) => "CUMPL. POC",
			_ => "PENDIENTE"
		};

		Add(stats, id, "CIERRE/POC PREV", value, level, level == "PENDIENTE" ? DashboardTone.Muted : DashboardTone.Bull);
	}

	private static bool Reentered(SessionSnapshot snapshot)
	{
		if (!snapshot.PreviousRth.IsFormed)
			return false;

		return snapshot.Opening switch
		{
			OpeningLocation.AboveRange => snapshot.Rth.Low <= snapshot.PreviousRth.High,
			OpeningLocation.BelowRange => snapshot.Rth.High >= snapshot.PreviousRth.Low,
			_ => false
		};
	}

	// ------------------------------------------------------------- opening type

	/// <summary>
	/// P-07, P-08 and P-09: only when the opening type of the session is known.
	/// P-09 is an estimate (45 % = 100 - 33 - 22) until Session 3 Part 2 arrives.
	/// </summary>
	private static void AddOpeningType(SessionSnapshot snapshot, List<CourseStat> stats)
	{
		switch (snapshot.OpeningType)
		{
			case OpeningType.OpenDriveUp:
				Add(stats, "P-07", "OPEN DRIVE", "33 %", string.Empty, DashboardTone.Bull);

				break;

			case OpeningType.OpenDriveDown:
				Add(stats, "P-07", "OPEN DRIVE", "33 %", string.Empty, DashboardTone.Bear);

				break;

			case OpeningType.OrrUp:
				Add(stats, "P-08", "ORR", "22 %", string.Empty, DashboardTone.Bull);

				break;

			case OpeningType.OrrDown:
				Add(stats, "P-08", "ORR", "22 %", string.Empty, DashboardTone.Bear);

				break;

			case OpeningType.OpenAuction:
				Add(stats, "P-09", "OPEN AUCTION", "45 % EST", string.Empty, DashboardTone.Warn);

				break;
		}
	}

	// ---------------------------------------------------------------- inventory

	private static void AddInventory(SessionSnapshot snapshot, List<CourseStat> stats, SessionSpec spec)
	{
		switch (snapshot.OvernightShape)
		{
			case ProfileShape.Balance:
				Add(stats, "P-04", "OVN BALANCE", "75 %");

				// P-15: balanced overnight and range 80-120 points (maximum 130).
				if (snapshot.Overnight.IsComplete
					&& snapshot.Overnight.Size >= spec.OvernightNormalMin
					&& snapshot.Overnight.Size <= spec.OvernightExceptional)
				{
					var both = BothOvernightExtremesTested(snapshot);

					Add(
						stats,
						"P-15",
						"OVN OPUESTO",
						"28 %",
						both ? "CUMPLIDO" : "PENDIENTE",
						both ? DashboardTone.Bull : DashboardTone.Muted);
				}

				break;

			case ProfileShape.ImbalanceBullish:
			case ProfileShape.ImbalanceBearish:
				Add(stats, "P-05", "OVN DESEQ.", "25 %");
				Add(stats, "P-06", "CORR. INV.", "75 %");

				break;
		}
	}

	// ----------------------------------------------------------------- extremes

	private static void AddExtremes(SessionSnapshot snapshot, List<CourseStat> stats)
	{
		if (snapshot.Overnight.IsFormed && snapshot.Overnight.IsComplete)
		{
			var tested = snapshot.OvernightHighTouchBar >= 0 || snapshot.OvernightLowTouchBar >= 0;

			Add(stats, "P-14", "TEST EXT. OVN", "97 %", tested ? "CUMPLIDO" : "PENDIENTE",
				tested ? DashboardTone.Bull : DashboardTone.Muted);
		}

		if (snapshot.InitialBalance.IsFormed && snapshot.InitialBalance.IsComplete)
		{
			// P-16 speaks about testing an IB extreme after the first hour closed.
			var tested = snapshot.InitialBalanceHighTestBar >= 0 || snapshot.InitialBalanceLowTestBar >= 0;

			Add(stats, "P-16", "TEST EXT. IB", "96 %", tested ? "CUMPLIDO" : "PENDIENTE",
				tested ? DashboardTone.Bull : DashboardTone.Muted);

			// P-17 is the opposite IB extreme once one side was tested after the hour.
			if (tested)
			{
				var both = snapshot.InitialBalanceHighTestBar >= 0 && snapshot.InitialBalanceLowTestBar >= 0;

				Add(stats, "P-17", "IB OPUESTO", "21 %", both ? "CUMPLIDO" : "PENDIENTE",
					both ? DashboardTone.Bull : DashboardTone.Muted);
			}
		}

		if (!snapshot.PreviousRth.IsFormed)
			return;

		var high = snapshot.PreviousHighTouchBar >= 0;
		var low = snapshot.PreviousLowTouchBar >= 0;
		var any = high || low;

		Add(stats, "P-18", "TEST PH/PL", "76 %", any ? "CUMPLIDO" : "PENDIENTE",
			any ? DashboardTone.Bull : DashboardTone.Muted);

		// P-19 is the contrary extreme: it needs one side already tested.
		if (any)
		{
			Add(stats, "P-19", "OPUESTO PH/PL", "11 %", high && low ? "CUMPLIDO" : "PENDIENTE",
				high && low ? DashboardTone.Bull : DashboardTone.Muted);
		}
	}

	// ---------------------------------------------------------------------- gap

	private static void AddGap(SessionSnapshot snapshot, List<CourseStat> stats)
	{
		if (!snapshot.Gap.IsValid)
			return;

		// P-22 speaks about closing the gap «from outside the previous range».
		// With the open inside (or unknown) the 94 % is not an applicable figure.
		if (snapshot.Opening is not (OpeningLocation.AboveRange or OpeningLocation.BelowRange))
			return;

		Add(
			stats,
			"P-22",
			"HALF GAP",
			"94 %",
			snapshot.Gap.HalfGapReached ? "CUMPLIDO" : "PENDIENTE",
			snapshot.Gap.HalfGapReached ? DashboardTone.Bull : DashboardTone.Muted);
	}

	// ------------------------------------------------------------------ helpers

	private static bool BothOvernightExtremesTested(SessionSnapshot snapshot) =>
		snapshot.OvernightHighTouchBar >= 0 && snapshot.OvernightLowTouchBar >= 0;

	/// <summary>The RTH range reached the level at some point.</summary>
	private static bool Touched(decimal high, decimal low, decimal level) =>
		level <= high && level >= low;

	private static void Add(
		List<CourseStat> stats,
		string id,
		string eventName,
		string value,
		string state = "",
		DashboardTone tone = DashboardTone.Normal) =>
		stats.Add(new CourseStat(id, eventName, value, state, tone));
}
