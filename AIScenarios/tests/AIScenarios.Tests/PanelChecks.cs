using AIScenarios.Diagnostics;
using AIScenarios.Presentation;
using AIScenarios.Scenarios;
using SessionIntelligence.Core;

namespace AIScenarios.Tests;

/// <summary>
/// Fase 7 checks (first step): the panel text of AI SCENARIOS is built from the
/// linked Core with the same data as the parity dump. No ATAS or OFT types are
/// used, so the harness runs in the console.
/// </summary>
internal static class PanelChecks
{
	public static void Run()
	{
		var spec = new AIScenariosSpec().Build();
		var empty = PanelModel.Build(new SessionSnapshot(), spec, 0.25m, "NQ");

		Program.Check("panel: empty snapshot gives no sections",
			empty.Count == 0);
		Program.Check("panel: default title is AI SCENARIOS",
			PanelModel.DefaultTitle == "AI SCENARIOS");

		// The indicator stores the spec it built; use the same target and
		// projection inputs as ParitySnapshotWriter so both show the same data.
		var fixture = PanelFixture();
		var snapshot = LastSnapshot(spec, fixture);
		var content = PanelModel.BuildContent(snapshot, spec, 0.25m, "NQ");
		var sections = content.Sections;

		Program.Check("panel: snapshot with data gives the overview, scenarios plus the six blocks",
			sections.Count == 8);

		var titles = string.Join("|", sections.ConvertAll(section => section.Title));

		Program.Check("panel: blocks are in the documented order",
			titles == string.Join("|",
				"PROYECCIÓN ACTUAL",
				"ESCENARIOS",
				"ESTADO DEL MERCADO",
				"RANGOS DE SESIÓN",
				"CONTEXTO DE MERCADO",
				"PROBABILIDADES",
				"OBJETIVOS",
				"PROBABILIDADES Y PROYECCIONES ACTIVAS"));

		Program.Check("panel: every block has rows",
			sections.TrueForAll(section => section.Rows.Count > 0));

		Program.Check("panel: overview lists the active projections and the projected setup",
			content.Projections.Exists(projection => projection.IsActive)
			&& sections[0].Rows.Exists(row => row.BadgeText == "▲" || row.BadgeText == "▼")
			&& sections[0].Rows.Exists(row => row.Label == "ENTRADAS"
				&& row.Value.StartsWith("LONG ", StringComparison.Ordinal)
				&& row.BadgeText == "SIN CONFIRMAR"
				&& row.Note.Contains("STOP ", StringComparison.Ordinal)));

		var scenarios = sections.Find(section => section.Title == "ESCENARIOS");

		Program.Check("panel: scenarios block shows regime, OVN and long/short scenarios",
			scenarios is not null
			&& content.ScenarioReport.Scenarios.Count > 0
			&& scenarios.Rows.Exists(row => row.Label == "RÉGIMEN")
			&& scenarios.Rows.Exists(row => row.Label == "OVN" && row.BadgeText == "PROVISIONAL")
			&& scenarios.Rows.Exists(row => row.Label.Contains("LONG", StringComparison.Ordinal))
			&& scenarios.Rows.Exists(row => row.Label.Contains("SHORT", StringComparison.Ordinal)));

		Program.Check("panel: scenario rows show state, price, reference figure and pending rules",
			scenarios is not null
			&& content.ScenarioReport.Scenarios.Count(scenario => scenario.State == ScenarioState.WaitingConfirmation) > 0
			&& scenarios.Rows.Count(row => row.BadgeText == "WAIT CONF.")
				== content.ScenarioReport.Scenarios.Count(scenario => scenario.State == ScenarioState.WaitingConfirmation)
			&& scenarios.Rows.Any(row => row.BadgeText == "WAIT CONF."
				&& row.Extra.EndsWith(" %", StringComparison.Ordinal)
				&& row.Note.Contains("S-05 CUMPLE", StringComparison.Ordinal)
				&& row.Note.Contains("R-10 SIN REGLA", StringComparison.Ordinal)
				&& row.Note.Contains("M-02 SIN REGLA", StringComparison.Ordinal)));

		Program.Check("panel: active scenarios carry the projected entry and stop without CONFIRMED state",
			content.EntryPlan.Primary is not null
			&& content.ScenarioReport.Scenarios.Any(scenario => scenario.Entry is not null && scenario.Stop is not null)
			&& content.ScenarioReport.Scenarios.All(scenario =>
				scenario.State is not (ScenarioState.Confirmed or ScenarioState.EntryActive)));

		var status = sections.Find(section => section.Title == "ESTADO DEL MERCADO");

		Program.Check("panel: status shows the instrument and the New York hour",
			status is not null
			&& status.Rows.Exists(row => row.Label == "INSTRUMENTO" && row.Value == "NQ")
			&& status.Rows.Exists(row => row.Label == "HORA NUEVA YORK" && row.Value.Length == 5));

		var onlyStatus = PanelModel.Build(snapshot, spec, 0.25m, "NQ", new PanelModel.PanelOptions
		{
			ShowRanges = false,
			ShowContext = false,
			ShowProbabilities = false,
			ShowTargets = false,
			ShowProjections = false,
			ShowScenarios = false
		});

		Program.Check("panel: block switches hide their section",
			onlyStatus.Count == 1 && onlyStatus[0].Title == "ESTADO DEL MERCADO");

		// Panel and parity dump must show the same text: compare the status block
		// with the dashboard serialized by the parity writer for the same state.
		var parity = ParitySnapshotWriter.Write(snapshot, spec, fixture.Count - 1, 0.25m, "NQ");

		Program.Check("panel: the status section text also appears in the parity JSON",
			parity.Contains("\"ESTADO DEL MERCADO\"", StringComparison.Ordinal)
			&& status!.Rows.TrueForAll(row =>
				string.IsNullOrEmpty(row.Label)
				|| parity.Contains(System.Text.Json.JsonEncodedText.Encode(row.Label).ToString(), StringComparison.Ordinal)));

		// RTH not opened yet: no projections exist, but the panel must say why
		// and preview what activates at the open, without inventing any figure.
		var overnightOnly = OvernightOnlySnapshot();
		var waiting = PanelModel.BuildContent(overnightOnly, spec, 0.25m, "MNQ");

		Program.Check("panel: before RTH the overview says it is waiting for the RTH open",
			waiting.Sections.Count > 0
			&& waiting.Sections[0].Title == "PROYECCIÓN ACTUAL"
			&& waiting.Sections[0].Rows.Exists(row =>
				row.Label == "SIN PROYECCIÓN AÚN" && row.Value == "ESPERANDO RTH"
				&& row.Note.Contains("09:30 NY", StringComparison.Ordinal)));

		Program.Check("panel: before RTH it previews the P-14 and P-18 projections at the open",
			waiting.Sections[0].Rows.Exists(row =>
				row.IsHeader && row.Label == "AL ABRIR RTH · 09:30 NY")
			&& waiting.Sections[0].Rows.Count(row =>
				row.Label.StartsWith("P-14 ", StringComparison.Ordinal) && row.Extra == "97 %") == 2
			&& waiting.Sections[0].Rows.Count(row =>
				row.Label.StartsWith("P-18 ", StringComparison.Ordinal) && row.Extra == "76 %") == 2
			&& waiting.Projections.Count == 0);

		Program.Check("panel: before RTH the probabilities block explains why it is empty",
			waiting.Sections.Exists(section =>
				section.Title == "PROBABILIDADES"
				&& section.Rows.Exists(row => row.Label == "SIN PROBABILIDADES AÚN")));

		Program.Check("panel: before RTH entries stay WAIT / NO TRADE",
			waiting.Sections[0].Rows.Exists(row =>
				row.Label == "ENTRADAS" && row.Value == "WAIT / NO TRADE" && row.BadgeText == "SIN REGLA"));

		var waitingScenarios = waiting.Sections.Find(section => section.Title == "ESCENARIOS");

		Program.Check("panel: before RTH the scenarios block shows P-14/P-18 previews as DETECTADO",
			waitingScenarios is not null
			&& waiting.ScenarioReport.Scenarios.Count == 4
			&& waiting.ScenarioReport.Scenarios.All(scenario => scenario.State == ScenarioState.Detected)
			&& waitingScenarios.Rows.Count(row => row.BadgeText == "DETECTADO") == 4
			&& waitingScenarios.Rows.Exists(row => row.Note.Contains("S-05 NO CUMPLE", StringComparison.Ordinal)
				&& row.Note.Contains("R-10 SIN REGLA", StringComparison.Ordinal)
				&& row.Note.Contains("M-02 SIN REGLA", StringComparison.Ordinal)));

		Program.Check("panel: before RTH the OVN inventory is shown as UNDETERMINED when open/close are missing",
			waiting.Sections[1].Rows.Exists(row => row.Label == "OVN" && row.Value == "INDETERMINADO"
				&& row.Note == "SIN APERTURA/CIERRE DEL OVN"));

		var noData = PanelModel.WaitingSections("MNQ");

		Program.Check("panel: waiting sections show SIN DATOS with the instrument",
			noData.Count == 1
			&& noData[0].Rows.Exists(row => row.Label == "INSTRUMENTO" && row.Value == "MNQ")
			&& noData[0].Rows.Exists(row => row.Label == "SIN DATOS"));
	}

	// ------------------------------------------------------------ fixtures

	/// <summary>Deterministic synthetic days, the same shape the other checks use.</summary>
	private static List<PanelCandle> PanelFixture()
	{
		var bars = new List<PanelCandle>();
		var time = new DateTime(2026, 3, 2, 0, 0, 0, DateTimeKind.Utc);

		void AddDay(DateTime startUtc, decimal basePrice, int count, decimal step)
		{
			var price = basePrice;

			for (var i = 0; i < count; i++)
			{
				var open = price;
				var close = open + step;
				var high = Math.Max(open, close) + 0.75m;
				var low = Math.Min(open, close) - 0.75m;

				bars.Add(new PanelCandle(startUtc.AddMinutes(5 * i), open, high, low, close, 100));

				price = close;
			}
		}

		// 2026-03-02 (Monday): RTH 14:30-21:00 UTC. Overnight 2026-03-01 23:00 UTC.
		AddDay(new DateTime(2026, 3, 1, 23, 0, 0, DateTimeKind.Utc), 20000m, 108, -0.25m);
		AddDay(new DateTime(2026, 3, 2, 13, 30, 0, DateTimeKind.Utc), 19970m, 90, 0.5m);

		// 2026-03-03
		AddDay(new DateTime(2026, 3, 2, 23, 0, 0, DateTimeKind.Utc), 21000m, 108, 0.25m);
		AddDay(new DateTime(2026, 3, 3, 13, 30, 0, DateTimeKind.Utc), 21030m, 90, -0.25m);

		// 2026-03-04
		AddDay(new DateTime(2026, 3, 3, 23, 0, 0, DateTimeKind.Utc), 20900m, 108, 0.25m);
		AddDay(new DateTime(2026, 3, 4, 13, 30, 0, DateTimeKind.Utc), 20930m, 90, 0.5m);

		return bars;
	}

	private static SessionSnapshot OvernightOnlySnapshot()
	{
		var overnight = SessionRange.Create("OVN");
		var previous = SessionRange.Create("PREV");
		var time = new DateTime(2026, 12, 21, 8, 0, 0, DateTimeKind.Utc);

		overnight.Add(new SessionCandle(time, 28200m, 28220m, 28120m, 28150m, 100m), 0, time);
		overnight.IsComplete = true;
		previous.Add(new SessionCandle(time.AddDays(-3), 28130m, 28150m, 27520m, 28126m, 100m), 0, time.AddDays(-3));
		previous.IsComplete = true;

		return new SessionSnapshot
		{
			Phase = SessionPhase.Overnight,
			NewYorkTime = time,
			Overnight = overnight,
			PreviousRth = previous,
			PreviousClose = 28126m,
			LastClose = 28150m,
			SessionsValid = true
		};
	}

	private sealed record PanelCandle(DateTime Time, decimal Open, decimal High, decimal Low, decimal Close, decimal Volume);

	private static SessionSnapshot LastSnapshot(SessionSpec spec, List<PanelCandle> bars)
	{
		var engine = new SessionEngine(spec);

		for (var i = 0; i < bars.Count; i++)
		{
			var bar = bars[i];
			var candle = new SessionCandle(bar.Time, bar.Open, bar.High, bar.Low, bar.Close, bar.Volume, null);
			engine.Apply(candle, i);
		}

		return engine.Snapshot();
	}
}
