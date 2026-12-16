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
		string target,
		decimal price,
		string probability,
		bool hasProbability,
		ProjectionState state,
		ProjectionTier tier,
		int activationBar,
		bool isUp)
	{
		SourceId = sourceId;
		Event = eventName;
		Target = target;
		Price = price;
		Probability = probability;
		HasProbability = hasProbability;
		State = state;
		Tier = tier;
		ActivationBar = activationBar;
		IsUp = isUp;
	}

	/// <summary>Rule or catalog id: <c>P-14</c>, <c>P-16</c>, <c>P-18</c>, <c>P-20</c>, <c>P-21</c>, <c>P-22</c> or <c>T-01</c>.</summary>
	public string SourceId { get; }

	/// <summary>Short name of the event that activated the projection.</summary>
	public string Event { get; }

	/// <summary>Name of the target level.</summary>
	public string Target { get; }

	public decimal Price { get; }

	/// <summary>Catalog figure with its unit, for example <c>97 %</c>, or <c>SIN PROBABILIDAD</c>.</summary>
	public string Probability { get; }

	public bool HasProbability { get; }

	public ProjectionState State { get; }

	public ProjectionTier Tier { get; }

	/// <summary>Bar where the scenario became valid; the line starts there.</summary>
	public int ActivationBar { get; }

	/// <summary>True when the target is at or above the last price.</summary>
	public bool IsUp { get; }

	public bool IsReached => State == ProjectionState.Reached;

	public string StateLabel => State switch
	{
		ProjectionState.Active => "ACTIVO",
		ProjectionState.Reached => "ALCANZADO",
		_ => "INVALIDADO"
	};
}

/// <summary>
/// Builds the projections from the events that are already defined in the
/// indicator: overnight extremes tested (P-14), previous extremes tested
/// (P-18), IB extremes tested (P-16), Half GAP (P-22), previous close or POC
/// tested (P-20 / P-21) and the IB extensions after the IB break (T-01, without
/// a probability: T-06). There is no rule for an ORB break or for invalidation:
/// those projections are not created (see AMB-20).
/// </summary>
public static class ProjectionEngine
{
	/// <summary>Shown when the rule has no probability of its own (T-06).</summary>
	public const string NoProbability = "SIN PROBABILIDAD";

	public static List<Projection> Build(
		SessionSnapshot? snapshot,
		IReadOnlyList<TargetLevel>? targets = null)
	{
		var projections = new List<Projection>();

		if (snapshot is null || !snapshot.SessionsValid || snapshot.RthOpen is null || !snapshot.Rth.IsFormed)
			return projections;

		var last = snapshot.LastClose;
		var start = Math.Max(0, snapshot.Rth.StartBar);
		var high = snapshot.Rth.High;
		var low = snapshot.Rth.Low;

		// P-14: at least one overnight extreme tested during the RTH session (97 %).
		if (snapshot.Overnight.IsFormed && snapshot.Overnight.IsComplete)
		{
			Add(projections, "P-14", "TEST EXT. OVN", "ONH", snapshot.Overnight.High, "97 %", true,
				Touched(high, low, snapshot.Overnight.High), ProjectionTier.Primary, start, last);
			Add(projections, "P-14", "TEST EXT. OVN", "ONL", snapshot.Overnight.Low, "97 %", true,
				Touched(high, low, snapshot.Overnight.Low), ProjectionTier.Primary, start, last);
		}

		// P-18: at least one previous RTH extreme tested (76 %).
		if (snapshot.PreviousRth.IsFormed)
		{
			Add(projections, "P-18", "TEST PH/PL", "PH", snapshot.PreviousRth.High, "76 %", true,
				Touched(high, low, snapshot.PreviousRth.High), ProjectionTier.Primary, start, last);
			Add(projections, "P-18", "TEST PH/PL", "PL", snapshot.PreviousRth.Low, "76 %", true,
				Touched(high, low, snapshot.PreviousRth.Low), ProjectionTier.Primary, start, last);
		}

		// P-16: at least one IB extreme tested after the first hour (96 %).
		if (snapshot.InitialBalance.IsFormed && snapshot.InitialBalance.IsComplete)
		{
			var activation = snapshot.InitialBalance.EndBar >= 0 ? snapshot.InitialBalance.EndBar : start;

			Add(projections, "P-16", "TEST EXT. IB", "IBH", snapshot.InitialBalance.High, "96 %", true,
				Touched(high, low, snapshot.InitialBalance.High), ProjectionTier.Primary, activation, last);
			Add(projections, "P-16", "TEST EXT. IB", "IBL", snapshot.InitialBalance.Low, "96 %", true,
				Touched(high, low, snapshot.InitialBalance.Low), ProjectionTier.Primary, activation, last);
		}

		// P-22: Half GAP reached while the market tries to close the gap (94 %).
		if (snapshot.Gap.IsValid)
		{
			Add(projections, "P-22", "HALF GAP", "HG", snapshot.Gap.HalfGap, "94 %", true,
				snapshot.Gap.HalfGapReached, ProjectionTier.Primary, start, last);
		}

		// P-20 / P-21: previous close or POC tested, inside or outside the previous range.
		if (snapshot.PreviousRth.IsFormed)
		{
			var probability = snapshot.Opening switch
			{
				OpeningLocation.Inside => "86 %",
				OpeningLocation.AboveRange or OpeningLocation.BelowRange => "55 %",
				_ => null
			};

			if (probability is not null)
			{
				if (snapshot.PreviousClose is { } close)
				{
					Add(projections, snapshot.Opening == OpeningLocation.Inside ? "P-20" : "P-21",
						"CIERRE/POC PREV", "PC", close, probability, true,
						Touched(high, low, close), ProjectionTier.Secondary, start, last);
				}

				if (snapshot.PreviousPoc is { } poc)
				{
					Add(projections, snapshot.Opening == OpeningLocation.Inside ? "P-20" : "P-21",
						"CIERRE/POC PREV", "P-POC", poc, probability, true,
						Touched(high, low, poc), ProjectionTier.Secondary, start, last);
				}
			}
		}

		// T-01: IB extensions after the break. No probability of its own (T-06).
		if (targets is not null && snapshot.InitialBalance.IsFormed && snapshot.InitialBalance.IsComplete)
		{
			var rthOpen = snapshot.RthOpen.Value;

			foreach (var target in targets)
			{
				if (target.Method != TargetMethod.Extension)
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

				Add(projections, "T-01", "EXTENSIÓN IB", target.Name, target.Price,
					NoProbability, false,
					target.State == TargetState.Reached,
					ProjectionTier.Secondary, activation, last);
			}
		}

		return projections;
	}

	/// <summary>
	/// One line per price: a target already projected is not drawn again, so the
	/// same level is never repeated. Primary rules are added before secondary ones.
	/// </summary>
	private static void Add(
		List<Projection> projections,
		string sourceId,
		string eventName,
		string target,
		decimal price,
		string probability,
		bool hasProbability,
		bool reached,
		ProjectionTier tier,
		int activationBar,
		decimal lastClose)
	{
		if (price <= 0m)
			return;

		if (projections.Any(existing => existing.Price == price))
			return;

		projections.Add(new Projection(
			sourceId,
			eventName,
			target,
			price,
			probability,
			hasProbability,
			reached ? ProjectionState.Reached : ProjectionState.Active,
			tier,
			Math.Max(0, activationBar),
			price >= lastClose));
	}

	/// <summary>The RTH range reached the level at some point.</summary>
	private static bool Touched(decimal high, decimal low, decimal level) =>
		level <= high && level >= low;
}
