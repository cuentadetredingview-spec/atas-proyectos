using System.Globalization;

namespace SessionIntelligence.Core;

/// <summary>
/// A target projected on the chart from an event that already happened. Every
/// projection comes from a rule that exists in the catalog or in T-01; nothing
/// is invented here. The probability is the catalog reference, never a signal.
/// </summary>
public sealed class Projection
{
	public Projection(
		string sourceId,
		string eventName,
		string scenario,
		string target,
		decimal price,
		string probability,
		bool hasProbability,
		ProjectionState state,
		ProjectionTier tier,
		int activationBar,
		bool isUp,
		string note = "",
		bool isOpposite = false)
	{
		SourceId = sourceId;
		Event = eventName;
		Scenario = scenario;
		Target = target;
		Price = price;
		Probability = probability;
		HasProbability = hasProbability;
		State = state;
		Tier = tier;
		ActivationBar = activationBar;
		IsUp = isUp;
		Note = note;
		IsOpposite = isOpposite;
	}

	/// <summary>Rule or catalog id: <c>P-14</c>, <c>P-15</c>, <c>P-16</c>, <c>P-17</c>, <c>P-18</c>, <c>P-19</c>, <c>P-20</c>, <c>P-21</c>, <c>P-22</c> or <c>T-01</c>.</summary>
	public string SourceId { get; }

	/// <summary>Short name of the event that activated the projection.</summary>
	public string Event { get; }

	/// <summary>Short name of the statistical scenario.</summary>
	public string Scenario { get; }

	/// <summary>Name of the target level.</summary>
	public string Target { get; }

	public decimal Price { get; }

	/// <summary>Catalog figure with its unit, for example <c>97 %</c>, or <c>SIN PROBABILIDAD</c> / <c>NO APLICA</c>.</summary>
	public string Probability { get; }

	public bool HasProbability { get; }

	public ProjectionState State { get; }

	public ProjectionTier Tier { get; }

	/// <summary>Bar where the scenario became valid; the line starts there.</summary>
	public int ActivationBar { get; }

	/// <summary>True when the target is at or above the last price.</summary>
	public bool IsUp { get; }

	/// <summary>Why a scenario is discarded or not applicable; empty otherwise.</summary>
	public string Note { get; }

	/// <summary>True for the contrary-extreme scenario (P-15, P-17, P-19).</summary>
	public bool IsOpposite { get; }

	public bool IsReached => State == ProjectionState.Reached;

	public bool IsActive => State == ProjectionState.Active;

	/// <summary>Only a valid scenario is drawn on the chart: active or reached.</summary>
	public bool IsDrawn => State is ProjectionState.Active or ProjectionState.Reached;

	public string StateLabel => State switch
	{
		ProjectionState.Active => "ACTIVO",
		ProjectionState.Reached => "ALCANZADO",
		ProjectionState.Invalidated => "INVALIDADO",
		ProjectionState.Discarded => "DESCARTADO",
		_ => "NO APLICABLE"
	};
}

/// <summary>
/// Builds the projections from the events that are already defined in the
/// indicator. Each pair of extremes follows the documented transition: while
/// neither extreme was reached both show the initial figure (P-14 97 %,
/// P-16 96 %, P-18 76 %); after the first extreme is reached the contrary one
/// switches to the documented exhaustion figure (P-15 28 %, P-17 21 %,
/// P-19 11 %) only when its written conditions are met. Otherwise it is marked
/// DESCARTADO or NO APLICABLE and no initial figure is shown (AMB-21). P-17 is
/// shown as the opposite extreme (21 %) once the first IB extreme is reached.
/// Half GAP (P-22 94 %) applies only when the open is outside the previous range.
/// There is no rule for an ORB break or for invalidation: those projections
/// are not created (AMB-20).
/// </summary>
public static class ProjectionEngine
{
	/// <summary>Shown when the rule has no probability of its own (T-06).</summary>
	public const string NoProbability = "SIN PROBABILIDAD";

	/// <summary>Shown when a scenario is discarded or cannot be evaluated.</summary>
	public const string NotApplicableProbability = "NO APLICA";

	public static List<Projection> Build(
		SessionSnapshot? snapshot,
		IReadOnlyList<TargetLevel>? targets = null,
		SessionSpec? spec = null)
	{
		var projections = new List<Projection>();

		if (snapshot is null || !snapshot.SessionsValid || snapshot.RthOpen is null || !snapshot.Rth.IsFormed)
			return projections;

		var rules = spec ?? SessionSpec.Default;
		var last = snapshot.LastClose;
		var start = Math.Max(0, snapshot.Rth.StartBar);

		AddOvernight(snapshot, rules, projections, start, last);
		AddPrevious(snapshot, projections, start, last);
		AddInitialBalance(snapshot, projections, start, last);
		AddHalfGap(snapshot, projections, start, last);
		AddPreviousCloseOrPoc(snapshot, projections, start, last);
		AddExtensions(snapshot, targets, projections, start, last);

		return projections;
	}

	// ------------------------------------------------------------- overnight

	private static void AddOvernight(
		SessionSnapshot snapshot,
		SessionSpec spec,
		List<Projection> projections,
		int start,
		decimal last)
	{
		if (!snapshot.Overnight.IsFormed || !snapshot.Overnight.IsComplete)
			return;

		var highBar = snapshot.OvernightHighTouchBar;
		var lowBar = snapshot.OvernightLowTouchBar;
		var highTouched = highBar >= 0;
		var lowTouched = lowBar >= 0;

		if (!highTouched && !lowTouched)
		{
			Add(projections, "P-14", "RTH ABIERTO", "EXT. OVN", "ONH", snapshot.Overnight.High,
				"97 %", true, ProjectionState.Active, ProjectionTier.Primary, start, last);
			Add(projections, "P-14", "RTH ABIERTO", "EXT. OVN", "ONL", snapshot.Overnight.Low,
				"97 %", true, ProjectionState.Active, ProjectionTier.Primary, start, last);

			return;
		}

		if (highTouched && lowTouched && highBar == lowBar)
		{
			Add(projections, "P-14", "RTH ABIERTO", "EXT. OVN", "ONH", snapshot.Overnight.High,
				"97 %", true, ProjectionState.Reached, ProjectionTier.Primary, start, last);
			Add(projections, "P-14", "RTH ABIERTO", "EXT. OVN", "ONL", snapshot.Overnight.Low,
				"97 %", true, ProjectionState.Reached, ProjectionTier.Primary, start, last);

			return;
		}

		if (highTouched && (!lowTouched || highBar < lowBar))
		{
			Add(projections, "P-14", "RTH ABIERTO", "EXT. OVN", "ONH", snapshot.Overnight.High,
				"97 %", true, ProjectionState.Reached, ProjectionTier.Primary, start, last);
			AddOvernightOpposite(snapshot, spec, projections, "ALCANCE ONH", "ONL",
				snapshot.Overnight.Low, highBar, lowTouched, last);

			return;
		}

		Add(projections, "P-14", "RTH ABIERTO", "EXT. OVN", "ONL", snapshot.Overnight.Low,
			"97 %", true, ProjectionState.Reached, ProjectionTier.Primary, start, last);
		AddOvernightOpposite(snapshot, spec, projections, "ALCANCE ONL", "ONH",
			snapshot.Overnight.High, lowBar, highTouched, last);
	}

	private static void AddOvernightOpposite(
		SessionSnapshot snapshot,
		SessionSpec spec,
		List<Projection> projections,
		string eventName,
		string target,
		decimal price,
		int activationBar,
		bool reached,
		decimal last)
	{
		if (OvernightOppositeApplies(snapshot, spec, out var state, out var note))
		{
			Add(projections, "P-15", eventName, "OVN OPUESTO", target, price, "28 %", true,
				reached ? ProjectionState.Reached : ProjectionState.Active,
				ProjectionTier.Secondary, activationBar, last, isOpposite: true);

			return;
		}

		Add(projections, "P-15", eventName, "OVN OPUESTO", target, price, NotApplicableProbability, false,
			state, ProjectionTier.Secondary, activationBar, last, note, isOpposite: true);
	}

	/// <summary>
	/// P-15: only with the overnight in balance and a range of 80-120 points
	/// (maximum 130). A range such as 612.50 points discards the scenario.
	/// </summary>
	private static bool OvernightOppositeApplies(
		SessionSnapshot snapshot,
		SessionSpec spec,
		out ProjectionState state,
		out string note)
	{
		state = ProjectionState.Active;
		note = string.Empty;

		if (snapshot.OvernightShape == ProfileShape.Unknown)
		{
			state = ProjectionState.NotApplicable;
			note = "SIN PERFIL OVN PARA EVALUAR BALANCE";

			return false;
		}

		if (snapshot.OvernightShape != ProfileShape.Balance)
		{
			state = ProjectionState.Discarded;
			note = "OVN NO ESTÁ EN BALANCE";

			return false;
		}

		if (snapshot.Overnight.Size < spec.OvernightNormalMin
			|| snapshot.Overnight.Size > spec.OvernightExceptional)
		{
			state = ProjectionState.Discarded;
			note = "OVN " + Size(snapshot.Overnight.Size) + " PTS FUERA DE "
				+ Threshold(spec.OvernightNormalMin) + "–" + Threshold(spec.OvernightExceptional);

			return false;
		}

		return true;
	}

	// -------------------------------------------------------------- previous

	private static void AddPrevious(
		SessionSnapshot snapshot,
		List<Projection> projections,
		int start,
		decimal last)
	{
		if (!snapshot.PreviousRth.IsFormed)
			return;

		var highBar = snapshot.PreviousHighTouchBar;
		var lowBar = snapshot.PreviousLowTouchBar;
		var highTouched = highBar >= 0;
		var lowTouched = lowBar >= 0;

		if (!highTouched && !lowTouched)
		{
			Add(projections, "P-18", "RTH ABIERTO", "PH/PL", "PH", snapshot.PreviousRth.High,
				"76 %", true, ProjectionState.Active, ProjectionTier.Primary, start, last);
			Add(projections, "P-18", "RTH ABIERTO", "PH/PL", "PL", snapshot.PreviousRth.Low,
				"76 %", true, ProjectionState.Active, ProjectionTier.Primary, start, last);

			return;
		}

		if (highTouched && lowTouched && highBar == lowBar)
		{
			Add(projections, "P-18", "RTH ABIERTO", "PH/PL", "PH", snapshot.PreviousRth.High,
				"76 %", true, ProjectionState.Reached, ProjectionTier.Primary, start, last);
			Add(projections, "P-18", "RTH ABIERTO", "PH/PL", "PL", snapshot.PreviousRth.Low,
				"76 %", true, ProjectionState.Reached, ProjectionTier.Primary, start, last);

			return;
		}

		if (highTouched && (!lowTouched || highBar < lowBar))
		{
			Add(projections, "P-18", "RTH ABIERTO", "PH/PL", "PH", snapshot.PreviousRth.High,
				"76 %", true, ProjectionState.Reached, ProjectionTier.Primary, start, last);
			Add(projections, "P-19", "ALCANCE PH", "PH/PL OPUESTO", "PL", snapshot.PreviousRth.Low,
				"11 %", true, lowTouched ? ProjectionState.Reached : ProjectionState.Active,
				ProjectionTier.Secondary, highBar, last, isOpposite: true);

			return;
		}

		Add(projections, "P-18", "RTH ABIERTO", "PH/PL", "PL", snapshot.PreviousRth.Low,
			"76 %", true, ProjectionState.Reached, ProjectionTier.Primary, start, last);
		Add(projections, "P-19", "ALCANCE PL", "PH/PL OPUESTO", "PH", snapshot.PreviousRth.High,
			"11 %", true, highTouched ? ProjectionState.Reached : ProjectionState.Active,
			ProjectionTier.Secondary, lowBar, last, isOpposite: true);
	}

	// -------------------------------------------------------- initial balance

	private static void AddInitialBalance(
		SessionSnapshot snapshot,
		List<Projection> projections,
		int start,
		decimal last)
	{
		if (!snapshot.InitialBalance.IsFormed || !snapshot.InitialBalance.IsComplete)
			return;

		var activation = snapshot.InitialBalance.EndBar >= 0 ? snapshot.InitialBalance.EndBar : start;
		var highBar = snapshot.InitialBalanceHighTestBar;
		var lowBar = snapshot.InitialBalanceLowTestBar;
		var highTouched = highBar >= 0;
		var lowTouched = lowBar >= 0;

		if (!highTouched && !lowTouched)
		{
			Add(projections, "P-16", "IB CERRADO", "EXT. IB", "IBH", snapshot.InitialBalance.High,
				"96 %", true, ProjectionState.Active, ProjectionTier.Primary, activation, last);
			Add(projections, "P-16", "IB CERRADO", "EXT. IB", "IBL", snapshot.InitialBalance.Low,
				"96 %", true, ProjectionState.Active, ProjectionTier.Primary, activation, last);

			return;
		}

		if (highTouched && lowTouched && highBar == lowBar)
		{
			Add(projections, "P-16", "IB CERRADO", "EXT. IB", "IBH", snapshot.InitialBalance.High,
				"96 %", true, ProjectionState.Reached, ProjectionTier.Primary, activation, last);
			Add(projections, "P-16", "IB CERRADO", "EXT. IB", "IBL", snapshot.InitialBalance.Low,
				"96 %", true, ProjectionState.Reached, ProjectionTier.Primary, activation, last);

			return;
		}

		if (highTouched && (!lowTouched || highBar < lowBar))
		{
			Add(projections, "P-16", "IB CERRADO", "EXT. IB", "IBH", snapshot.InitialBalance.High,
				"96 %", true, ProjectionState.Reached, ProjectionTier.Primary, activation, last);
			AddIbOpposite(projections, "ALCANCE IBH", "IBL", snapshot.InitialBalance.Low,
				highBar, lowTouched, last);

			return;
		}

		Add(projections, "P-16", "IB CERRADO", "EXT. IB", "IBL", snapshot.InitialBalance.Low,
			"96 %", true, ProjectionState.Reached, ProjectionTier.Primary, activation, last);
		AddIbOpposite(projections, "ALCANCE IBL", "IBH", snapshot.InitialBalance.High,
			lowBar, highTouched, last);
	}

	/// <summary>
	/// P-17: after the first IB extreme is reached the opposite extreme shows
	/// the documented 21 % as the contrary scenario. It is never left as a plain
	/// line without its figure, and it never keeps the initial 96 %.
	/// </summary>
	private static void AddIbOpposite(
		List<Projection> projections,
		string eventName,
		string target,
		decimal price,
		int activationBar,
		bool reached,
		decimal last)
	{
		Add(projections, "P-17", eventName, "EXTREMO CONTRARIO", target, price, "21 %", true,
			reached ? ProjectionState.Reached : ProjectionState.Active,
			ProjectionTier.Secondary, activationBar, last, isOpposite: true);
	}

	// ---------------------------------------------------------------- gap

	private static void AddHalfGap(
		SessionSnapshot snapshot,
		List<Projection> projections,
		int start,
		decimal last)
	{
		if (!snapshot.Gap.IsValid)
			return;

		// P-22 (94 %) is a statistic «from outside the previous range». With the
		// open inside that range it is not an applicable scenario; the Half GAP
		// level stays as a price reference, without the 94 % figure.
		if (snapshot.Opening is not (OpeningLocation.AboveRange or OpeningLocation.BelowRange))
		{
			var note = snapshot.Opening == OpeningLocation.Inside
				? "SIN CONDICIÓN: REQUIERE APERTURA FUERA DEL RANGO PREVIO"
				: "SIN UBICACIÓN DE APERTURA";

			Add(projections, "P-22", "GAP VIGENTE", "HALF GAP", "HG", snapshot.Gap.HalfGap,
				NotApplicableProbability, false, ProjectionState.NotApplicable, ProjectionTier.Primary,
				start, last, note);

			return;
		}

		Add(projections, "P-22", "GAP VIGENTE", "HALF GAP", "HG", snapshot.Gap.HalfGap, "94 %", true,
			snapshot.Gap.HalfGapReached ? ProjectionState.Reached : ProjectionState.Active,
			ProjectionTier.Primary, start, last);
	}

	// ------------------------------------------------------- previous close

	private static void AddPreviousCloseOrPoc(
		SessionSnapshot snapshot,
		List<Projection> projections,
		int start,
		decimal last)
	{
		if (!snapshot.PreviousRth.IsFormed)
			return;

		var inside = snapshot.Opening == OpeningLocation.Inside;
		var outside = snapshot.Opening is OpeningLocation.AboveRange or OpeningLocation.BelowRange;

		if (!inside && !outside)
			return;

		var id = inside ? "P-20" : "P-21";
		var probability = inside ? "86 %" : "55 %";
		var eventName = inside ? "APERTURA DENTRO" : "APERTURA FUERA";
		var high = snapshot.Rth.High;
		var low = snapshot.Rth.Low;

		if (snapshot.PreviousClose is { } close)
		{
			Add(projections, id, eventName, "CIERRE/POC", "PC", close, probability, true,
				Touched(high, low, close) ? ProjectionState.Reached : ProjectionState.Active,
				ProjectionTier.Secondary, start, last);
		}

		if (snapshot.PreviousPoc is { } poc)
		{
			Add(projections, id, eventName, "CIERRE/POC", "P-POC", poc, probability, true,
				Touched(high, low, poc) ? ProjectionState.Reached : ProjectionState.Active,
				ProjectionTier.Secondary, start, last);
		}
	}

	// ------------------------------------------------------------- extensions

	private static void AddExtensions(
		SessionSnapshot snapshot,
		IReadOnlyList<TargetLevel>? targets,
		List<Projection> projections,
		int start,
		decimal last)
	{
		if (targets is null || !snapshot.InitialBalance.IsFormed || !snapshot.InitialBalance.IsComplete)
			return;

		var rthOpen = snapshot.RthOpen!.Value;

		foreach (var target in targets)
		{
			// Only the operational side of a Normal Variation Day is projected as a
			// continuation target; references stay in the dashboard as secondary.
			if (target.Method != TargetMethod.Extension || target.IsReference)
				continue;

			var up = target.Name.EndsWith(" D", StringComparison.Ordinal)
				? false
				: target.Name.EndsWith(" U", StringComparison.Ordinal)
					? true
					: target.Price >= rthOpen;
			var activation = up
				? snapshot.InitialBalanceBreakUpBar
				: snapshot.InitialBalanceBreakDownBar;

			if (activation < 0)
				activation = start;

			Add(projections, "T-01", up ? "RUPTURA IBH" : "RUPTURA IBL", "EXT. IB", target.Name,
				target.Price, NoProbability, false,
				target.State == TargetState.Reached ? ProjectionState.Reached : ProjectionState.Active,
				ProjectionTier.Secondary, activation, last);
		}
	}

	// ---------------------------------------------------------------- helpers

	/// <summary>
	/// One line per price: a target already projected is not drawn again, so the
	/// same level is never repeated. Primary rules are added before secondary ones.
	/// </summary>
	private static void Add(
		List<Projection> projections,
		string sourceId,
		string eventName,
		string scenario,
		string target,
		decimal price,
		string probability,
		bool hasProbability,
		ProjectionState state,
		ProjectionTier tier,
		int activationBar,
		decimal lastClose,
		string note = "",
		bool isOpposite = false)
	{
		if (price <= 0m)
			return;

		if (projections.Any(existing => existing.Price == price))
			return;

		projections.Add(new Projection(
			sourceId,
			eventName,
			scenario,
			target,
			price,
			probability,
			hasProbability,
			state,
			tier,
			Math.Max(0, activationBar),
			price >= lastClose,
			note,
			isOpposite));
	}

	/// <summary>The RTH range reached the level at some point.</summary>
	private static bool Touched(decimal high, decimal low, decimal level) =>
		level <= high && level >= low;

	private static string Size(decimal value) =>
		value.ToString("0.00", CultureInfo.InvariantCulture);

	private static string Threshold(decimal value) =>
		value.ToString("0.##", CultureInfo.InvariantCulture);
}
