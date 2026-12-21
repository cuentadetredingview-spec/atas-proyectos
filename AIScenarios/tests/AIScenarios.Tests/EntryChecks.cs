using System.Text.Json;
using AIScenarios.Context;
using AIScenarios.Entries;
using AIScenarios.Events;
using AIScenarios.Market;
using AIScenarios.Presentation;
using AIScenarios.Scenarios;
using SessionIntelligence.Core;

namespace AIScenarios.Tests;

/// <summary>
/// Fase 5 checks (chart-first): projected entry zone anchored to the origin
/// level of the projection, next Core target and structural stop for the active
/// scenario. No ATAS types are used.
/// </summary>
internal static class EntryChecks
{
	private static readonly DateTime Nt = new(2026, 3, 11, 10, 0, 0);

	public static void Run()
	{
		ProjectionChecks();
		OptionsChecks();
		MissingLevelChecks();
		PreviewAndTerminalChecks();
		ContractChecks();
		DeterminismChecks();
	}

	// ------------------------------------------------------------- projection

	private static void ProjectionChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var up = RthSnapshot();
		var report = ScenarioEngine.Build(up, spec);
		var plan = report.EntryPlan;
		var primary = plan.Primary;

		Program.Check("entries: every active scenario with a target produces a setup",
			plan.Setups.Count > 0 && primary is not null && primary.IsComplete
			&& plan.Setups.Count == report.Scenarios.Count(scenario => scenario.State == ScenarioState.WaitingConfirmation)
			&& report.EntryPlan.NoSetupReason.Length == 0);

		Program.Check("entries: entry zone is anchored to the origin level +/- provisional ticks",
			primary is not null
			&& primary.SourceRuleId == "P-18"
			&& primary.EntryLevelName == "PH"
			&& primary.Entry == 20100m
			&& primary.EntryZoneLow == 20099m
			&& primary.EntryZoneHigh == 20101m);

		var p14Onh = plan.Setups.FirstOrDefault(setup => setup.SourceRuleId == "P-14" && setup.EntryLevelName == "ONH");

		Program.Check("entries: a scenario with a Core target beyond the anchor uses that target",
			p14Onh is not null
			&& p14Onh.Direction == ScenarioDirection.Long
			&& p14Onh.Entry == 20050m
			&& p14Onh.EntryZoneLow == 20049m
			&& p14Onh.EntryZoneHigh == 20051m
			&& p14Onh.TargetName == "PH"
			&& p14Onh.Target == 20100m && !p14Onh.Note.Contains("Objetivo derivado", StringComparison.Ordinal));

		Program.Check("entries: P-18 PH with no later Core target uses the symmetric range extension",
			primary is not null
			&& primary.Direction == ScenarioDirection.Long
			&& primary.TargetName == "PH + RANGO"
			&& primary.Target == 20300m
			&& primary.Note.Contains("Objetivo derivado", StringComparison.Ordinal)
			&& primary.Note.Contains("no es un nivel del Core", StringComparison.Ordinal));

		Program.Check("entries: stop is the nearest observed structural level against the idea",
			primary is not null
			&& primary.Stop == 20070m
			&& primary.StopLevelName == "RTH-VAH"
			&& primary.StopRuleId == "R-09"
			&& primary.Stop < primary.EntryZoneLow);

		Program.Check("entries: reward and risk are calculated, never forced",
			primary is not null
			&& primary.RiskPoints == 30m
			&& primary.RewardPoints == 200m
			&& primary.RewardRisk == 200m / 30m);

		Program.Check("entries: primary setup is aligned with the 30m bullish regime and keeps PROVISIONAL note",
			primary is not null
			&& primary.AlignedWithRegime
			&& primary.Note.Contains("PROVISIONAL", StringComparison.Ordinal)
			&& primary.Note.Contains("No es una entrada confirmada", StringComparison.Ordinal));

		Program.Check("entries: scenario entry fields are filled only from the complete projection",
			primary is not null
			&& report.Scenarios.Any(scenario => scenario.Id == primary.ScenarioId
				&& scenario.EntryZoneLow == primary.EntryZoneLow
				&& scenario.EntryZoneHigh == primary.EntryZoneHigh
				&& scenario.Entry == primary.Entry
				&& scenario.Stop == primary.Stop
				&& scenario.ProjectedTargetName == primary.TargetName
				&& scenario.ProjectedTarget == primary.Target));

		Program.Check("entries: setup never emits a win probability or confirmed state",
			!string.Join("|", plan.Setups.Select(item => item.Note + "|" + item.Source + "|" + item.StateCode))
				.Contains("probabilidad de ganar", StringComparison.OrdinalIgnoreCase)
			&& plan.Setups.All(setup => setup.StateCode == "WAITING CONFIRMATION"));

		var p18Pl = plan.Setups.FirstOrDefault(setup => setup.SourceRuleId == "P-18" && setup.EntryLevelName == "PL");

		Program.Check("entries: P-18 PL also keeps its setup with the mirrored extension target",
			p18Pl is not null
			&& p18Pl.Direction == ScenarioDirection.Short
			&& p18Pl.Entry == 19900m
			&& p18Pl.EntryZoneLow == 19899m
			&& p18Pl.EntryZoneHigh == 19901m
			&& p18Pl.TargetName == "PL - RANGO"
			&& p18Pl.Target == 19700m
			&& p18Pl.Target < p18Pl.EntryZoneLow
			&& p18Pl.Stop == 19950m
			&& p18Pl.StopLevelName == "ONL"
			&& p18Pl.StopRuleId == "R-01"
			&& p18Pl.Stop > p18Pl.EntryZoneHigh);

		Program.Check("entries: P-18 PH/PL do not disappear from the active setups",
			plan.Setups.Count(setup => setup.SourceRuleId == "P-18") == 2
			&& plan.Setups.Any(setup => setup.SourceRuleId == "P-18" && setup.EntryLevelName == "PH")
			&& plan.Setups.Any(setup => setup.SourceRuleId == "P-18" && setup.EntryLevelName == "PL"));

		// Moving the last close must not move the entry zone.
		var movedSnapshot = RthSnapshot(lastClose: 20045m);
		var freshScenarios = ScenarioEngine.Build(up, spec).Scenarios;
		var reading = ContextInterpreter.Interpret(up, spec);
		var targets = ScenarioEngine.BuildTargets(up, 0.25m);
		var movedPlan = EntryProjector.Build(movedSnapshot, freshScenarios, reading, 0.25m, null, targets);
		var anchored = movedPlan.Setups.FirstOrDefault(setup => setup.ScenarioId == primary?.ScenarioId);

		Program.Check("entries: entry zone does not move with the last close",
			primary is not null && anchored is not null
			&& anchored.EntryZoneLow == primary.EntryZoneLow
			&& anchored.EntryZoneHigh == primary.EntryZoneHigh
			&& anchored.Entry == 20100m
			&& anchored.Entry != movedSnapshot.LastClose);

		// Mirror: bearish regime and short setup.
		var down = RthSnapshot(phase: MarketPhase.TrendDown, immediateDirection: OtfDirection.Down);
		var downReport = ScenarioEngine.Build(down, spec);
		var shortSetup = downReport.EntryPlan.Primary;

		var p14Onl = downReport.EntryPlan.Setups.FirstOrDefault(setup => setup.SourceRuleId == "P-14" && setup.EntryLevelName == "ONL");

		Program.Check("entries: short setup mirrors origin level, target below and stop above",
			shortSetup is not null && p14Onl is not null
			&& shortSetup.Direction == ScenarioDirection.Short
			&& shortSetup.SourceRuleId == "P-18"
			&& shortSetup.EntryLevelName == "PL"
			&& shortSetup.Entry == 19900m
			&& shortSetup.EntryZoneLow == 19899m
			&& shortSetup.EntryZoneHigh == 19901m
			&& shortSetup.TargetName == "PL - RANGO"
			&& shortSetup.Target == 19700m
			&& shortSetup.Stop == 19950m
			&& shortSetup.StopLevelName == "ONL"
			&& shortSetup.StopRuleId == "R-01"
			&& shortSetup.Stop > shortSetup.EntryZoneHigh
			&& shortSetup.Target < shortSetup.EntryZoneLow
			&& shortSetup.AlignedWithRegime
			&& p14Onl.Entry == 19950m
			&& p14Onl.EntryZoneLow == 19949m
			&& p14Onl.EntryZoneHigh == 19951m
			&& p14Onl.TargetName == "PL"
			&& p14Onl.Target == 19900m
			&& p14Onl.Stop == 19970m
			&& p14Onl.StopLevelName == "OVN-VAL"
			&& p14Onl.StopRuleId == "R-08"
			&& p14Onl.AlignedWithRegime);

		// Completed/discarded projections never create a setup.
		var touched = RthSnapshot(overnightHighTouchBar: 2, overnightShape: ProfileShape.ImbalanceBullish, overnightHigh: 20250m);
		var touchedReport = ScenarioEngine.Build(touched, spec);
		var closedIds = touchedReport.Scenarios
			.Where(scenario => scenario.State is ScenarioState.Completed or ScenarioState.Discarded
				or ScenarioState.Undetermined or ScenarioState.Invalidated or ScenarioState.Detected)
			.Select(scenario => scenario.Id)
			.ToHashSet(StringComparer.Ordinal);

		Program.Check("entries: completed, discarded or undetermined scenarios get no setup",
			touchedReport.EntryPlan.Setups.All(setup => !closedIds.Contains(setup.ScenarioId))
			&& touchedReport.EntryPlan.Setups.All(setup => setup.StateCode == "WAITING CONFIRMATION"));
	}

	// ---------------------------------------------------------------- options

	private static void OptionsChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var snapshot = RthSnapshot();
		var scenarios = ScenarioEngine.Build(snapshot, spec).Scenarios;
		var reading = ContextInterpreter.Interpret(snapshot, spec);
		var targets = ScenarioEngine.BuildTargets(snapshot, 0.25m);

		var narrow = EntryProjector.Build(snapshot, scenarios, reading, 0.25m,
			new EntryOptions { EntryZoneTicks = 2 }, targets);
		var wide = EntryProjector.Build(snapshot, scenarios, reading, 0.25m,
			new EntryOptions { EntryZoneTicks = 99 }, targets);

		Program.Check("entries: EntryZoneTicks option changes the entry zone width",
			narrow.Primary is not null && wide.Primary is not null
			&& narrow.Primary.EntryZoneLow == 20099.5m
			&& narrow.Primary.EntryZoneHigh == 20100.5m
			&& narrow.Primary.Entry == 20100m);

		Program.Check("entries: EntryZoneTicks is clamped to the provisional 0-20 range",
			wide.Primary is not null
			&& wide.Primary.EntryZoneLow == 20095m
			&& wide.Primary.EntryZoneHigh == 20105m
			&& AIScenariosSpec.EntryZoneTicks == EntryOptions.DefaultEntryZoneTicks);

		var empty = EntryProjector.Build(new SessionSnapshot(), scenarios, reading, 0.25m);
		Program.Check("entries: empty snapshot returns SIN DATOS and no setup",
			empty.Primary is null && empty.Setups.Count == 0 && empty.NoSetupReason == "SIN DATOS");
	}

	// --------------------------------------------------------- missing levels

	private static void MissingLevelChecks()
	{
		var snapshot = RthSnapshot();
		var scenario = new Scenario
		{
			Id = "scn-test-LONG",
			Direction = ScenarioDirection.Long,
			State = ScenarioState.WaitingConfirmation,
			SourceRuleId = "P-14",
			LevelName = "ONH",
			LevelPrice = 20050m,
			Targets = [new ScenarioTarget { Name = "PH", Price = 20100m, Reached = false, RuleId = "P-18" }]
		};
		var reading = new MarketReading
		{
			Regime = MarketRegime.TrendUp,
			LastClose = snapshot.LastClose,
			Levels = Array.Empty<LevelPosition>()
		};

		var plan = EntryProjector.Build(snapshot, [scenario], reading, 0.25m);

		Program.Check("entries: without an observed level for the stop no setup is projected",
			plan.Primary is null && plan.Setups.Count == 0
			&& plan.NoSetupReason == "SIN NIVEL ESTRUCTURAL PARA EL STOP"
			&& scenario.Entry is null && scenario.Stop is null
			&& scenario.EntryZoneLow is null && scenario.EntryZoneHigh is null);
	}

	// ------------------------------------------------------ previews/terminal

	private static void PreviewAndTerminalChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var preOpen = OvernightOnlySnapshot();
		var report = ScenarioEngine.Build(preOpen, spec);

		Program.Check("entries: pre-RTH previews do not project entries",
			report.Scenarios.Count > 0
			&& report.Scenarios.All(scenario => scenario.State == ScenarioState.Detected)
			&& report.EntryPlan.Primary is null && report.EntryPlan.Setups.Count == 0
			&& report.EntryPlan.NoSetupReason == "SIN PROYECCIÓN ACTIVA"
			&& report.Scenarios.All(scenario => scenario.Entry is null && scenario.Stop is null));
	}

	// --------------------------------------------------------------- contract

	private static void ContractChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var snapshot = RthSnapshot();
		var flow = new OrderFlowBar(snapshot.NewYorkTime, 120m, 150m, -30m);
		var quality = DataQuality.Evaluate(snapshot, flow, snapshot.NewYorkTime);
		var contract = EventContractBuilder.Build(
			snapshot, spec, quality, flow,
			new EventTrigger { Type = EventTriggerTypes.Level, RuleIds = ["P-18"], Summary = "RTH activo" },
			sequence: 7, barIndex: 42);
		var json = EventContractJson.WriteEvent(contract);

		using var document = JsonDocument.Parse(json);
		var root = document.RootElement;
		var entries = root.GetProperty("entries");
		var levelA = entries.GetProperty("levelA").EnumerateArray().ToList();

		Program.Check("entries contract: levelA carries projected zones and levelB stays null",
			levelA.Count > 0
			&& entries.GetProperty("levelB").ValueKind == JsonValueKind.Null
			&& entries.GetProperty("noTradeReason").GetString() == EventContractText.NoTradeReason);

		var expectedPrimary = ScenarioEngine.Build(snapshot, spec).EntryPlan.Primary;
		var first = levelA.First(item => item.GetProperty("scenarioId").GetString() == expectedPrimary!.ScenarioId);
		var zone = first.GetProperty("entryZone");

		Program.Check("entries contract: levelA fields are exact and traceable",
			Keys(first).SequenceEqual(new[]
			{
				"scenarioId", "direction", "sourceRuleId", "level", "entryZone", "entry", "target", "stop",
				"stopLevel", "stopRuleId", "riskPoints", "rewardPoints", "rewardRisk", "status", "confirmed",
				"source", "note"
			})
			&& Keys(zone).SequenceEqual(new[] { "low", "high" })
			&& first.GetProperty("level").GetString() == "PH"
			&& first.GetProperty("status").GetString() == "PROJECTED"
			&& !first.GetProperty("confirmed").GetBoolean()
			&& first.GetProperty("source").GetString() == EntryProjector.Source);

		Program.Check("entries contract: projected prices are invariant text and match the primary setup",
			ParseDecimal(first.GetProperty("entry")) == 20100m
			&& ParseDecimal(zone.GetProperty("low")) == 20099m
			&& ParseDecimal(zone.GetProperty("high")) == 20101m
			&& ParseDecimal(first.GetProperty("target")) == 20300m
			&& ParseDecimal(first.GetProperty("stop")) == 20070m
			&& first.GetProperty("stopLevel").GetString() == "RTH-VAH"
			&& first.GetProperty("stopRuleId").GetString() == "R-09"
			&& ParseDecimal(first.GetProperty("rewardRisk")) == 200m / 30m);

		var activeScenario = root.GetProperty("scenarios").EnumerateArray()
			.First(item => item.GetProperty("id").GetString() == expectedPrimary!.ScenarioId);
		var scenarioZone = activeScenario.GetProperty("entryZone");

		Program.Check("entries contract: active scenario JSON includes entryZone, entry and stop",
			activeScenario.GetProperty("entryZone").ValueKind == JsonValueKind.Object
			&& Keys(scenarioZone).SequenceEqual(new[] { "low", "high" })
			&& ParseDecimal(scenarioZone.GetProperty("low")) == 20099m
			&& ParseDecimal(scenarioZone.GetProperty("high")) == 20101m
			&& ParseDecimal(activeScenario.GetProperty("entry")) == 20100m
			&& ParseDecimal(activeScenario.GetProperty("stop")) == 20070m
			&& activeScenario.GetProperty("state").GetString() is not ("CONFIRMED" or "ENTRY ACTIVE")
			&& activeScenario.GetProperty("invalidation").GetProperty("status").GetString() == "SIN REGLA"
			&& activeScenario.GetProperty("invalidation").GetProperty("level").ValueKind == JsonValueKind.Null);

		var scenarioTargets = activeScenario.GetProperty("targets");

		Program.Check("entries contract: scenario targets match the projected target",
			scenarioTargets.GetArrayLength() == 1
			&& scenarioTargets[0].GetProperty("name").GetString() == expectedPrimary!.TargetName
			&& ParseDecimal(scenarioTargets[0].GetProperty("price")) == ParseDecimal(first.GetProperty("target"))
			&& ParseDecimal(scenarioTargets[0].GetProperty("price")) == 20300m
			&& !scenarioTargets[0].GetProperty("reached").GetBoolean()
			&& scenarioTargets[0].GetProperty("ruleId").GetString() == "P-18");

		// Every active scenario of the contract, not only the primary one, must
		// carry the same target as its projected levelA setup and scenario fields.
		var upReport = ScenarioEngine.Build(snapshot, spec);
		var downSnapshot = RthSnapshot(phase: MarketPhase.TrendDown, immediateDirection: OtfDirection.Down);
		var touchedSnapshot = RthSnapshot(overnightHighTouchBar: 2, overnightShape: ProfileShape.ImbalanceBullish, overnightHigh: 20250m);
		var allSnapshots = new[] { ("up", snapshot, upReport), ("down", downSnapshot, ScenarioEngine.Build(downSnapshot, spec)), ("touched", touchedSnapshot, ScenarioEngine.Build(touchedSnapshot, spec)) };

		Program.Check("entries contract: every active scenario target matches its projected target in all fixtures",
			allSnapshots.All(item =>
			{
				var (_, itemSnapshot, itemReport) = item;
				var itemContract = EventContractBuilder.Build(
					itemSnapshot, spec, DataQuality.Evaluate(itemSnapshot, flow, itemSnapshot.NewYorkTime), flow,
					new EventTrigger { Type = EventTriggerTypes.Level, RuleIds = ["P-18"], Summary = "RTH activo" },
					sequence: 7, barIndex: 42);
				var itemJson = EventContractJson.WriteEvent(itemContract);
				using var itemDocument = JsonDocument.Parse(itemJson);
				var itemRoot = itemDocument.RootElement;
				var itemActive = itemReport.Scenarios
					.Where(scenario => scenario.State is ScenarioState.WaitingConfirmation or ScenarioState.Confirmed or ScenarioState.EntryActive)
					.ToDictionary(scenario => scenario.Id, StringComparer.Ordinal);
				var itemLevelA = itemRoot.GetProperty("entries").GetProperty("levelA").EnumerateArray()
					.ToDictionary(entry => entry.GetProperty("scenarioId").GetString()!, StringComparer.Ordinal);
				var itemScenarios = itemRoot.GetProperty("scenarios").EnumerateArray()
					.Where(scenario => scenario.GetProperty("state").GetString() is "WAITING CONFIRMATION" or "CONFIRMED" or "ENTRY ACTIVE")
					.ToList();

				return itemActive.Count > 0
					&& itemActive.Count == itemScenarios.Count
					&& itemLevelA.Count == itemActive.Values.Count(scenario => scenario.HasProjectedTarget)
					&& itemLevelA.Keys.All(itemActive.ContainsKey)
					&& itemScenarios.All(scenario =>
					{
						var id = scenario.GetProperty("id").GetString()!;
						if (!itemActive.TryGetValue(id, out var expected))
							return false;
						var targets = scenario.GetProperty("targets");
						if (!expected.HasProjectedTarget)
							return targets.GetArrayLength() == 0 && !itemLevelA.ContainsKey(id);
						if (!itemLevelA.TryGetValue(id, out var setup))
							return false;
						return targets.GetArrayLength() == 1
							&& targets[0].GetProperty("name").GetString() == expected.ProjectedTargetName
							&& ParseDecimal(targets[0].GetProperty("price")) == expected.ProjectedTarget!.Value
							&& ParseDecimal(setup.GetProperty("target")) == expected.ProjectedTarget!.Value
							&& targets[0].GetProperty("ruleId").GetString() == expected.SourceRuleId
							&& !targets[0].GetProperty("reached").GetBoolean();
					});
			}));

		var sources = root.GetProperty("traceability").GetProperty("fieldSources");

		Program.Check("entries contract: traceability names EntryProjector for projected fields",
			sources.GetProperty("entries.levelA").GetString() == EntryProjector.Source
			&& sources.GetProperty("scenarios.entryZone").GetString() == EntryProjector.Source
			&& sources.GetProperty("scenarios.entry").GetString() == EntryProjector.Source
			&& sources.GetProperty("scenarios.projectedTarget").GetString() == EntryProjector.Source
			&& sources.GetProperty("scenarios.stop").GetString() == EntryProjector.Source);

		Program.Check("entries contract: JSON never presents the projection as a win probability",
			!json.Contains("probabilidad de ganar", StringComparison.OrdinalIgnoreCase)
			&& !json.Contains("win probability", StringComparison.OrdinalIgnoreCase));
	}

	// ------------------------------------------------------------ determinism

	private static void DeterminismChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var snapshot = RthSnapshot();
		var first = ScenarioEngine.Build(snapshot, spec).EntryPlan;
		var second = ScenarioEngine.Build(snapshot, spec).EntryPlan;

		Program.Check("entries: same state gives the same primary setup and setups",
			first.Primary is not null && second.Primary is not null
			&& first.Primary.ScenarioId == second.Primary.ScenarioId
			&& first.Primary.EntryZoneLow == second.Primary.EntryZoneLow
			&& first.Primary.EntryZoneHigh == second.Primary.EntryZoneHigh
			&& first.Primary.Target == second.Primary.Target
			&& first.Primary.Stop == second.Primary.Stop
			&& first.Setups.Select(item => item.ScenarioId).SequenceEqual(second.Setups.Select(item => item.ScenarioId)));
	}

	// -------------------------------------------------------------- fixtures

	private static SessionRange Range(string name, decimal low, decimal high, DateTime time)
	{
		var range = SessionRange.Create(name);
		range.Add(new SessionCandle(time, low, high, low, high, 100m), 0, time);
		return range;
	}

	private static SessionSnapshot RthSnapshot(
		OtfDirection immediateDirection = OtfDirection.Up,
		MarketPhase phase = MarketPhase.TrendUp,
		int overnightHighTouchBar = -1,
		ProfileShape overnightShape = ProfileShape.Unknown,
		decimal overnightHigh = 20050m,
		decimal lastClose = 20040m)
	{
		var overnight = Range("OVN", 19950m, overnightHigh, Nt.AddHours(-2));
		overnight.IsComplete = true;
		var previous = Range("PREV", 19900m, 20100m, Nt.AddDays(-1));
		previous.IsComplete = true;
		var rth = Range("RTH", 20000m, 20080m, Nt);

		return new SessionSnapshot
		{
			Phase = SessionPhase.Rth,
			RthDate = new DateOnly(2026, 3, 11),
			NewYorkTime = Nt,
			LastClose = lastClose,
			SessionsValid = true,
			RthOpen = 20010m,
			Opening = OpeningLocation.Inside,
			OpeningType = OpeningType.OpenDriveUp,
			Overnight = overnight,
			PreviousRth = previous,
			Rth = rth,
			RthPoc = 20040m,
			RthValueAreaHigh = 20070m,
			RthValueAreaLow = 20020m,
			OvernightShape = overnightShape,
			Poc = 20000m,
			ValueAreaHigh = 20030m,
			ValueAreaLow = 19970m,
			OvernightHighTouchBar = overnightHighTouchBar,
			OpeningContextReliable = true,
			ImmediateReliable = true,
			ImmediateDirection = immediateDirection,
			ImmediateImpulse = immediateDirection,
			ImmediateImpulseCount = 2,
			ImmediateCandles = 4,
			OtfDirection = immediateDirection,
			OtfCount = 2,
			MarketPhase = phase,
			DayType = DayType.Unknown
		};
	}

	private static SessionSnapshot OvernightOnlySnapshot()
	{
		var overnight = Range("OVN", 28120m, 28220m, Nt);
		overnight.IsComplete = true;
		var previous = Range("PREV", 27520m, 28150m, Nt.AddDays(-1));
		previous.IsComplete = true;

		return new SessionSnapshot
		{
			Phase = SessionPhase.Overnight,
			RthDate = new DateOnly(2026, 3, 12),
			NewYorkTime = new DateTime(2026, 3, 12, 8, 0, 0),
			LastClose = 28150m,
			SessionsValid = true,
			Overnight = overnight,
			PreviousRth = previous,
			PreviousClose = 28126m
		};
	}

	private static decimal ParseDecimal(JsonElement element) =>
		decimal.Parse(element.GetString()!, System.Globalization.CultureInfo.InvariantCulture);

	private static string[] Keys(JsonElement element) =>
		element.EnumerateObject().Select(property => property.Name).ToArray();
}
