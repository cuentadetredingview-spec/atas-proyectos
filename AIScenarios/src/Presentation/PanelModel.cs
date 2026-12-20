using System.Globalization;
using SessionIntelligence.Core;

namespace AIScenarios.Presentation;

/// <summary>
/// Panel content of AI SCENARIOS (Fase 7, first step). It turns the linked Core
/// state into dashboard sections with the same builders the parity dump uses, so
/// the panel and the JSON show the same data. No ATAS types here: the text is
/// testable in the console harness.
/// </summary>
public static class PanelModel
{
	public const string DefaultTitle = "AI SCENARIOS";

	/// <summary>Which blocks the panel shows. All on by default.</summary>
	public sealed class PanelOptions
	{
		public bool ShowStatus { get; set; } = true;
		public bool ShowRanges { get; set; } = true;
		public bool ShowContext { get; set; } = true;
		public bool ShowProbabilities { get; set; } = true;
		public bool ShowTargets { get; set; } = true;
		public bool ShowProjections { get; set; } = true;

		public DashboardOptions ToDashboardOptions() => new()
		{
			ShowStatus = ShowStatus,
			ShowRanges = ShowRanges,
			ShowContext = ShowContext,
			ShowProbabilities = ShowProbabilities,
			ShowTargets = ShowTargets,
			ShowProjections = ShowProjections
		};
	}

	/// <summary>Everything the panel and the chart layer need for one snapshot.</summary>
	public sealed class PanelContent
	{
		public List<DashboardSection> Sections { get; } = new();
		public List<TargetLevel> Targets { get; } = new();
		public List<CourseStat> Probabilities { get; } = new();
		public List<Projection> Projections { get; } = new();
	}

	/// <summary>
	/// Builds the panel sections for one snapshot: status, ranges, context,
	/// probabilities, targets and projections of the linked Core.
	/// </summary>
	public static List<DashboardSection> Build(
		SessionSnapshot snapshot,
		SessionSpec spec,
		decimal tickSize,
		string instrument,
		PanelOptions? options = null) =>
		BuildContent(snapshot, spec, tickSize, instrument, options).Sections;

	/// <summary>
	/// Builds the panel sections plus the raw projections used by the chart
	/// layer, so both show the same active targets.
	/// </summary>
	public static PanelContent BuildContent(
		SessionSnapshot snapshot,
		SessionSpec spec,
		decimal tickSize,
		string instrument,
		PanelOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(snapshot);
		ArgumentNullException.ThrowIfNull(spec);

		var content = new PanelContent();

		if (!snapshot.HasData)
			return content;

		var chosen = options ?? new PanelOptions();
		var dashboardOptions = chosen.ToDashboardOptions();

		var targets = TargetEngine.Build(
			Array.Empty<ManualTargetSpec>(),
			snapshot.LastClose,
			tickSize,
			snapshot.RthOpen,
			snapshot.Rth.IsFormed ? snapshot.Rth.High : null,
			snapshot.Rth.IsFormed ? snapshot.Rth.Low : null,
			TargetAnchor.RthOpen);

		targets.AddRange(TargetEngine.BuildLevels(snapshot, tickSize, targets));
		targets.AddRange(TargetEngine.BuildExtensions(snapshot, tickSize, ExtensionAnchor.BrokenExtreme, targets));

		var probabilities = ProbabilityEngine.Build(snapshot, spec);
		var projections = ProjectionEngine.Build(snapshot, targets, spec);

		content.Targets.AddRange(targets);
		content.Probabilities.AddRange(probabilities);
		content.Projections.AddRange(projections);

		// The projection overview always goes first: it is the short answer to
		// "what is the system projecting right now, and if nothing, why?".
		if (chosen.ShowProjections)
			content.Sections.Add(BuildProjectionOverview(snapshot, projections));

		content.Sections.AddRange(DashboardBuilder.Build(
			dashboardOptions,
			instrument ?? string.Empty,
			snapshot,
			targets,
			probabilities,
			projections));

		// The Core omits the probabilities block when no catalog condition applies.
		// The panel still says why, instead of leaving an unexplained gap.
		if (chosen.ShowProbabilities && probabilities.Count == 0
			&& !content.Sections.Exists(section => section.Title == "PROBABILIDADES"))
		{
			content.Sections.Add(BuildProbabilitiesWaiting(snapshot));
		}

		return content;
	}

	/// <summary>Panel shown while the chart has no bars or no snapshot yet.</summary>
	public static List<DashboardSection> WaitingSections(string instrument)
	{
		var section = new DashboardSection("ESTADO DEL MERCADO");

		section.Add("INSTRUMENTO", string.IsNullOrWhiteSpace(instrument) ? "-" : instrument);

		section.Add(
			"SIN DATOS",
			"ESPERANDO",
			string.Empty,
			DashboardTone.Muted,
			badge: true,
			badgeText: "SIN DATOS",
			badgeTone: DashboardTone.Muted,
			note: "El gráfico aún no tiene barras para calcular la sesión.");

		return new List<DashboardSection> { section };
	}

	// ------------------------------------------------------- projection overview

	/// <summary>
	/// Short projection block at the top of the panel. When the RTH session has
	/// not opened yet it lists the projections that will activate at 09:30 NY
	/// from the levels already available, and it says clearly that no entry rule
	/// exists yet. No price, level or figure is invented here.
	/// </summary>
	private static DashboardSection BuildProjectionOverview(
		SessionSnapshot snapshot,
		IReadOnlyList<Projection> projections)
	{
		var section = new DashboardSection("PROYECCIÓN ACTUAL");
		var rthStarted = snapshot.RthOpen is not null && snapshot.Rth.IsFormed;

		if (!rthStarted)
		{
			section.Add(
				"SIN PROYECCIÓN AÚN",
				"ESPERANDO RTH",
				string.Empty,
				DashboardTone.Warn,
				note: "Se activan al abrir RTH (09:30 NY).");

			AddOpeningPreview(section, snapshot);
			AddEntriesRow(section, snapshot, "Sin sesión RTH no hay entrada posible.");

			return section;
		}

		var active = projections
			.Where(projection => projection.IsActive)
			.OrderBy(projection => projection.Tier == ProjectionTier.Primary ? 0 : 1)
			.ThenBy(projection => Math.Abs(projection.Price - snapshot.LastClose))
			.ToList();
		var reached = projections.Count(projection => projection.IsReached);

		if (active.Count == 0)
		{
			section.Add(
				"SIN PROYECCIONES ACTIVAS",
				reached > 0
					? reached.ToString(CultureInfo.InvariantCulture) + " ALCANZADAS"
					: string.Empty,
				string.Empty,
				DashboardTone.Muted,
				note: "Los eventos del catálogo aún no activan una proyección.");

			AddEntriesRow(section, snapshot, "Sin proyección activa no hay entrada posible.");

			return section;
		}

		section.Add(
			"EVENTO → OBJETIVO",
			"PRECIO",
			"PROB.",
			DashboardTone.Muted,
			header: true,
			target: "NIVEL");

		foreach (var projection in active)
		{
			var tone = projection.Tier == ProjectionTier.Secondary
				? DashboardTone.Info
				: projection.IsUp ? DashboardTone.Bull : DashboardTone.Bear;

			section.Add(
				projection.SourceId + " " + projection.Event + " → " + projection.Scenario,
				DashboardBuilder.Price(projection.Price),
				projection.HasProbability ? projection.Probability : "SIN PROB.",
				tone,
				target: projection.Target,
				badgeText: projection.IsUp ? "▲" : "▼",
				badgeTone: tone);
		}

		AddEntriesRow(section, snapshot, "Sin setup confirmado: el motor de entradas (Fase 5) aún no existe.");

		return section;
	}

	/// <summary>
	/// Projections the linked Core will create at the RTH open with the levels
	/// already known (P-14 for a complete overnight, P-18 for a previous RTH).
	/// They are marked as preview, not as active projections.
	/// </summary>
	private static void AddOpeningPreview(DashboardSection section, SessionSnapshot snapshot)
	{
		var last = snapshot.LastClose;

		var hasOvernight = snapshot.Overnight.IsFormed && snapshot.Overnight.IsComplete;
		var hasPrevious = snapshot.PreviousRth.IsFormed;

		if ((hasOvernight || hasPrevious) && last > 0m)
			section.Add("AL ABRIR RTH · 09:30 NY", string.Empty, string.Empty, DashboardTone.Muted, header: true);

		if (hasOvernight && last > 0m)
		{
			AddPreviewRow(section, "P-14 ONH", "ONH", snapshot.Overnight.High, "97 %", last);
			AddPreviewRow(section, "P-14 ONL", "ONL", snapshot.Overnight.Low, "97 %", last);
		}

		if (hasPrevious && last > 0m)
		{
			AddPreviewRow(section, "P-18 PH", "PH", snapshot.PreviousRth.High, "76 %", last);
			AddPreviewRow(section, "P-18 PL", "PL", snapshot.PreviousRth.Low, "76 %", last);
		}
	}

	private static void AddEntriesRow(DashboardSection section, SessionSnapshot snapshot, string note)
	{
		section.Add(
			"ENTRADAS",
			"WAIT / NO TRADE",
			string.Empty,
			DashboardTone.Muted,
			badgeText: "SIN REGLA",
			badgeTone: DashboardTone.Muted,
			note: note);
	}

	private static DashboardSection BuildProbabilitiesWaiting(SessionSnapshot snapshot)
	{
		var section = new DashboardSection("PROBABILIDADES");
		var waitingRth = snapshot.RthOpen is null;

		section.Add(
			waitingRth ? "SIN PROBABILIDADES AÚN" : "SIN PROBABILIDADES APLICABLES",
			waitingRth ? "ESPERANDO RTH" : "-",
			string.Empty,
			DashboardTone.Muted,
			note: waitingRth
				? "Se activan con la apertura RTH (09:30 NY)."
				: "Ninguna condición del catálogo se cumple con los datos actuales.");

		return section;
	}

	private static void AddPreviewRow(
		DashboardSection section,
		string label,
		string target,
		decimal price,
		string probability,
		decimal last)
	{
		var tone = DirectionTone(price, last);

		section.Add(label, DashboardBuilder.Price(price), probability, tone,
			target: target, badgeText: Arrow(price, last), badgeTone: tone);
	}

	private static DashboardTone DirectionTone(decimal price, decimal reference) =>
		price >= reference ? DashboardTone.Bull : DashboardTone.Bear;

	private static string Arrow(decimal price, decimal reference) =>
		price >= reference ? "▲" : "▼";
}
