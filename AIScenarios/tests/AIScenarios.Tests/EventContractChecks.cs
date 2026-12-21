using System.Globalization;
using System.Text.Json;
using AIScenarios.Context;
using AIScenarios.Entries;
using AIScenarios.Events;
using AIScenarios.Market;
using AIScenarios.Scenarios;
using SessionIntelligence.Core;

namespace AIScenarios.Tests;

/// <summary>
/// Hito 4 checks: read-only event contract for the AI. No HTTP and no AI calls.
/// Inputs are synthetic snapshots from the existing fixtures.
/// </summary>
internal static class EventContractChecks
{
	private static readonly EventTrigger SampleTrigger = new()
	{
		Type = EventTriggerTypes.Level,
		RuleIds = ["C-01", "P-16"],
		Summary = "Toque de IBH (09:30-10:30 NY)"
	};

	public static void Run()
	{
		HealthyEventChecks();
		ProbabilityChecks();
		OrderFlowChecks();
		MissingDataChecks();
		FactsAndTraceabilityChecks();
		ReasoningChecks();
		GuardChecks();
	}

	// ------------------------------------------------------------- healthy

	private static void HealthyEventChecks()
	{
		var (snapshot, spec, flow) = SnapshotFor("RichProfile");
		var quality = DataQuality.Evaluate(snapshot, flow, snapshot.NewYorkTime);
		var contract = EventContractBuilder.Build(
			snapshot, spec, quality, flow, SampleTrigger, sequence: 7, barIndex: 42,
			cumulativeDelta: 8420m);

		var json = EventContractJson.WriteEvent(contract);
		var secondJson = EventContractJson.WriteEvent(EventContractBuilder.Build(
			snapshot, spec, quality, flow, SampleTrigger, sequence: 7, barIndex: 42,
			cumulativeDelta: 8420m));

		Program.Check("event contract: same state and sequence give the same JSON", json == secondJson);
		Program.Check("event contract: eventId is deterministic from NY time and sequence",
			contract.EventId == "evt-20260311-110000-0007"
			&& EventContractBuilder.BuildEventId(snapshot.NewYorkTime, 7) == contract.EventId);
		Program.Check("event contract: JSON has no BOM and uses LF newlines",
			!json.StartsWith('\uFEFF') && !json.Contains('\r'));
		Program.Check("event contract: JSON is UTF-8 text with schema",
			json.StartsWith("{", StringComparison.Ordinal)
			&& json.Contains("\"schemaVersion\": \"ai-scenarios.event.v1\"", StringComparison.Ordinal));

		using var document = JsonDocument.Parse(json);
		var root = document.RootElement;

		Program.Check("event contract: top-level and nested field names and order follow plan 5.2",
			Keys(root).SequenceEqual(new[]
			{
				"schemaVersion", "eventId", "sequence", "occurredAtUtc", "newYorkTime", "instrument", "timeframes",
				"barIndex", "trigger", "dataQuality", "context", "probabilities", "scenarios", "entries",
				"orderFlowMetrics", "traceability"
			})
			&& Keys(root.GetProperty("timeframes")).SequenceEqual(new[] { "structure", "movement", "execution" })
			&& Keys(root.GetProperty("trigger")).SequenceEqual(new[] { "type", "ruleIds", "summary" })
			&& Keys(root.GetProperty("dataQuality")).SequenceEqual(new[]
			{
				"status", "flags", "sessionsValid", "structureReliable", "hasVolumeProfile", "orderFlowAvailable"
			})
			&& Keys(root.GetProperty("context")).SequenceEqual(new[]
			{
				"phase", "opening", "overnight", "ranges", "gap", "valueArea", "facts"
			})
			&& Keys(root.GetProperty("context").GetProperty("opening")).SequenceEqual(new[] { "type", "location" })
			&& Keys(root.GetProperty("context").GetProperty("overnight")).SequenceEqual(new[]
			{
				"high", "low", "poc", "vah", "val", "sizePoints", "inventory", "inventorySource"
			})
			&& Keys(root.GetProperty("context").GetProperty("ranges")).SequenceEqual(new[] { "ib", "orb", "previousRth", "rth" })
			&& Keys(root.GetProperty("context").GetProperty("ranges").GetProperty("ib")).SequenceEqual(new[] { "high", "low", "sizePoints" })
			&& Keys(root.GetProperty("context").GetProperty("ranges").GetProperty("orb")).SequenceEqual(new[] { "high", "low", "sizePoints" })
			&& Keys(root.GetProperty("context").GetProperty("ranges").GetProperty("previousRth")).SequenceEqual(new[] { "high", "low", "close" })
			&& Keys(root.GetProperty("context").GetProperty("ranges").GetProperty("rth")).SequenceEqual(new[] { "high", "low" })
			&& Keys(root.GetProperty("context").GetProperty("gap")).SequenceEqual(new[] { "direction", "sizePoints", "halfGap", "filledFraction" })
			&& Keys(root.GetProperty("context").GetProperty("valueArea")).SequenceEqual(new[] { "percent", "source" })
			&& Keys(root.GetProperty("entries")).SequenceEqual(new[] { "levelA", "levelB", "noTradeReason" })
			&& Keys(root.GetProperty("orderFlowMetrics")).SequenceEqual(new[]
			{
				"informativeOnly", "barDelta", "cumulativeDelta", "bidVolume", "askVolume", "note"
			})
			&& Keys(root.GetProperty("traceability")).SequenceEqual(new[] { "snapshotBar", "ruleIds", "fieldSources" }));

		Program.Check("event contract: header fields match the plan",
			root.GetProperty("sequence").GetInt32() == 7
			&& root.GetProperty("instrument").GetString() == "NQ"
			&& root.GetProperty("barIndex").GetInt32() == 42
			&& root.GetProperty("timeframes").GetProperty("structure").GetString() == "30m"
			&& root.GetProperty("timeframes").GetProperty("movement").GetString() == "5m"
			&& root.GetProperty("timeframes").GetProperty("execution").GetString() == "1m");

		Program.Check("event contract: NY time carries the DST offset and UTC matches",
			root.GetProperty("newYorkTime").GetString() == "2026-03-11T11:00:00-04:00"
			&& root.GetProperty("occurredAtUtc").GetString() == "2026-03-11T15:00:00Z");

		Program.Check("event contract: trigger is copied with its rule IDs and summary",
			root.GetProperty("trigger").GetProperty("type").GetString() == "LEVEL_EVENT"
			&& root.GetProperty("trigger").GetProperty("ruleIds").EnumerateArray().Select(item => item.GetString()).SequenceEqual(new[] { "C-01", "P-16" })
			&& root.GetProperty("trigger").GetProperty("summary").GetString() == "Toque de IBH (09:30-10:30 NY)");

		var qualityJson = root.GetProperty("dataQuality");

		Program.Check("event contract: healthy data quality is OK with no flags",
			qualityJson.GetProperty("status").GetString() == "OK"
			&& qualityJson.GetProperty("flags").GetArrayLength() == 0
			&& qualityJson.GetProperty("sessionsValid").GetBoolean()
			&& qualityJson.GetProperty("structureReliable").GetBoolean()
			&& qualityJson.GetProperty("hasVolumeProfile").GetBoolean()
			&& qualityJson.GetProperty("orderFlowAvailable").GetBoolean());

		var context = root.GetProperty("context");
		var ranges = context.GetProperty("ranges");

		Program.Check("event contract: value area comes from AI SCENARIOS at 68 %",
			context.GetProperty("valueArea").GetProperty("percent").GetInt32() == 68
			&& context.GetProperty("valueArea").GetProperty("source").GetString() == "AIScenariosSpec");

		Program.Check("event contract: decimal levels are JSON text and keep the snapshot value",
			ranges.GetProperty("ib").GetProperty("high").ValueKind == JsonValueKind.String
			&& ranges.GetProperty("ib").GetProperty("low").ValueKind == JsonValueKind.String
			&& ParseDecimal(ranges.GetProperty("ib").GetProperty("high")) == snapshot.InitialBalance.High
			&& ParseDecimal(ranges.GetProperty("ib").GetProperty("low")) == snapshot.InitialBalance.Low
			&& ParseDecimal(ranges.GetProperty("orb").GetProperty("high")) == snapshot.OpeningRange.High
			&& ParseDecimal(ranges.GetProperty("previousRth").GetProperty("high")) == snapshot.PreviousRth.High
			&& ParseDecimal(ranges.GetProperty("previousRth").GetProperty("close")) == snapshot.PreviousClose!.Value
			&& ParseDecimal(ranges.GetProperty("rth").GetProperty("high")) == snapshot.Rth.High
			&& ParseDecimal(ranges.GetProperty("rth").GetProperty("low")) == snapshot.Rth.Low);

		var overnight = context.GetProperty("overnight");

		Program.Check("event contract: overnight levels and size match the snapshot",
			overnight.GetProperty("high").ValueKind == JsonValueKind.String
			&& ParseDecimal(overnight.GetProperty("high")) == snapshot.Overnight.High
			&& ParseDecimal(overnight.GetProperty("low")) == snapshot.Overnight.Low
			&& ParseDecimal(overnight.GetProperty("poc")) == snapshot.Poc!.Value
			&& ParseDecimal(overnight.GetProperty("vah")) == snapshot.ValueAreaHigh!.Value
			&& ParseDecimal(overnight.GetProperty("val")) == snapshot.ValueAreaLow!.Value
			&& ParseDecimal(overnight.GetProperty("sizePoints")) == snapshot.Overnight.Size);

		Program.Check("event contract: OVN inventory carries the Fase 3 classifier code and source",
			snapshot.Overnight.IsFormed
			&& overnight.GetProperty("inventory").ValueKind == JsonValueKind.String
			&& overnight.GetProperty("inventory").GetString() is "BALANCE" or "IMBALANCE_BULLISH" or "IMBALANCE_BEARISH" or "UNDETERMINED"
			&& overnight.GetProperty("inventorySource").GetString() == OvnInventoryClassifier.Source);

		var gap = context.GetProperty("gap");

		Program.Check("event contract: gap fields match the snapshot",
			gap.GetProperty("direction").GetString() == "DOWN"
			&& ParseDecimal(gap.GetProperty("sizePoints")) == snapshot.Gap.Size
			&& ParseDecimal(gap.GetProperty("halfGap")) == snapshot.Gap.HalfGap
			&& gap.GetProperty("filledFraction").ValueKind == JsonValueKind.String);

		Program.Check("event contract: opening and phase use contract names",
			context.GetProperty("phase").GetString() == "TREND_DOWN"
			&& context.GetProperty("opening").GetProperty("type").GetString() == "UNKNOWN"
			&& context.GetProperty("opening").GetProperty("location").GetString() == "INSIDE_PREV"
			&& root.GetProperty("entries").GetProperty("levelA").ValueKind == JsonValueKind.Array
			&& root.GetProperty("entries").GetProperty("levelB").ValueKind == JsonValueKind.Null
			&& root.GetProperty("entries").GetProperty("noTradeReason").GetString()
				== "WAIT / NO TRADE: sin setup confirmado");

		var expectedScenarios = ScenarioEngine.Build(snapshot, spec).Scenarios;
		var scenarios = root.GetProperty("scenarios");

		Program.Check("event contract: scenarios come from the deterministic scenario engine",
			scenarios.GetArrayLength() > 0
			&& scenarios.GetArrayLength() == expectedScenarios.Count
			&& scenarios.EnumerateArray().Select(item => item.GetProperty("id").GetString())
				.SequenceEqual(expectedScenarios.Select(scenario => scenario.Id)));

		var firstScenario = scenarios[0];
		var expectedFirst = expectedScenarios[0];
		var expectedTargetName = expectedFirst.HasProjectedTarget
			? expectedFirst.ProjectedTargetName
			: expectedFirst.Targets[0].Name;
		var expectedTargetPrice = expectedFirst.HasProjectedTarget
			? expectedFirst.ProjectedTarget!.Value
			: expectedFirst.Targets[0].Price;

		Program.Check("event contract: scenario JSON carries level, targets, conditions and traceability",
			firstScenario.GetProperty("family").GetString() == ScenarioEngine.FamilyStatistical
			&& firstScenario.GetProperty("direction").GetString() is "LONG" or "SHORT" or "NEUTRAL"
			&& ParseDecimal(firstScenario.GetProperty("level").GetProperty("price")) == expectedScenarios[0].LevelPrice
			&& firstScenario.GetProperty("targets").GetArrayLength() == 1
			&& firstScenario.GetProperty("targets")[0].GetProperty("name").GetString() == expectedTargetName
			&& ParseDecimal(firstScenario.GetProperty("targets")[0].GetProperty("price")) == expectedTargetPrice
			&& firstScenario.GetProperty("neededConditions").GetArrayLength() >= 2
			&& firstScenario.GetProperty("neededConditions").EnumerateArray().All(condition =>
				condition.GetProperty("status").GetString() is "MET" or "NOT_MET" or "UNKNOWN")
			&& firstScenario.GetProperty("confirmations").GetArrayLength() == 1
			&& firstScenario.GetProperty("confirmations")[0].GetProperty("ruleId").GetString() == "R-10"
			&& firstScenario.GetProperty("confirmations")[0].GetProperty("status").GetString() == "UNKNOWN"
			&& firstScenario.GetProperty("invalidation").GetProperty("ruleId").GetString() == "M-02"
			&& !firstScenario.GetProperty("invalidation").GetProperty("defined").GetBoolean()
			&& firstScenario.GetProperty("invalidation").GetProperty("status").GetString() == "SIN REGLA"
			&& firstScenario.GetProperty("invalidation").GetProperty("level").ValueKind == JsonValueKind.Null
			&& firstScenario.GetProperty("traceability").GetProperty("source").GetString() == ScenarioContractJson.Source
			&& firstScenario.GetProperty("traceability").GetProperty("ruleIds").GetArrayLength() >= 4);

		// Check every active scenario of every expanded fixture, not only the first
		// scenario of this fixture: contract targets must match the projected target
		// and the levelA target of the same scenario.
		var fixtureMismatches = new List<string>();
		foreach (var fixture in ParityChecks.ExpandedFixtures())
		{
			var (fixtureSnapshot, fixtureSpec, fixtureFlow) = SnapshotFor(fixture.Name);
			var fixtureQuality = DataQuality.Evaluate(fixtureSnapshot, fixtureFlow, fixtureSnapshot.NewYorkTime);
			var fixtureContract = EventContractBuilder.Build(
				fixtureSnapshot, fixtureSpec, fixtureQuality, fixtureFlow, SampleTrigger, sequence: 7, barIndex: 42);
			var fixtureJson = EventContractJson.WriteEvent(fixtureContract);
			var fixtureReport = ScenarioEngine.Build(fixtureSnapshot, fixtureSpec);
			using var fixtureDocument = JsonDocument.Parse(fixtureJson);
			var fixtureRoot = fixtureDocument.RootElement;
			var active = fixtureReport.Scenarios
				.Where(scenario => scenario.State is ScenarioState.WaitingConfirmation or ScenarioState.Confirmed or ScenarioState.EntryActive)
				.ToDictionary(scenario => scenario.Id, StringComparer.Ordinal);
			var levelA = fixtureRoot.GetProperty("entries").GetProperty("levelA").EnumerateArray()
				.ToDictionary(entry => entry.GetProperty("scenarioId").GetString()!, StringComparer.Ordinal);
			var contractScenarios = fixtureRoot.GetProperty("scenarios").EnumerateArray()
				.Where(scenario => scenario.GetProperty("state").GetString() is "WAITING CONFIRMATION" or "CONFIRMED" or "ENTRY ACTIVE")
				.ToList();

			if (active.Count != contractScenarios.Count || levelA.Count != active.Values.Count(scenario => scenario.HasProjectedTarget))
			{
				fixtureMismatches.Add($"{fixture.Name}: active={active.Count}, contract={contractScenarios.Count}, levelA={levelA.Count}");
				continue;
			}

			if (levelA.Keys.Any(key => !active.ContainsKey(key)))
			{
				fixtureMismatches.Add($"{fixture.Name}: levelA has a scenario that is not active");
				continue;
			}

			foreach (var scenario in contractScenarios)
			{
				var id = scenario.GetProperty("id").GetString()!;
				if (!active.TryGetValue(id, out var expected))
				{
					fixtureMismatches.Add($"{fixture.Name}: {id} missing scenario");
					continue;
				}

				var targets = scenario.GetProperty("targets");

				if (!expected.HasProjectedTarget)
				{
					if (targets.GetArrayLength() != 0 || levelA.ContainsKey(id))
						fixtureMismatches.Add($"{fixture.Name}: {id} has no projection but emits targets or levelA");

					continue;
				}

				if (!levelA.TryGetValue(id, out var setup))
				{
					fixtureMismatches.Add($"{fixture.Name}: {id} projected target has no levelA setup");
					continue;
				}

				var ok = targets.GetArrayLength() == 1
					&& targets[0].GetProperty("name").GetString() == expected.ProjectedTargetName
					&& ParseDecimal(targets[0].GetProperty("price")) == expected.ProjectedTarget!.Value
					&& ParseDecimal(setup.GetProperty("target")) == expected.ProjectedTarget!.Value
					&& targets[0].GetProperty("ruleId").GetString() == expected.SourceRuleId
					&& !targets[0].GetProperty("reached").GetBoolean();

				if (!ok)
					fixtureMismatches.Add($"{fixture.Name}: {id} targets do not match projected target");
			}
		}

		if (fixtureMismatches.Count > 0)
			foreach (var mismatch in fixtureMismatches)
				Console.WriteLine("     " + mismatch);

		Program.Check("event contract: every active scenario target matches its projected target in all fixtures",
			fixtureMismatches.Count == 0);

		Program.Check("event contract: scenario probability keeps its reference and active scenarios carry projected entry fields",
			scenarios.EnumerateArray().All(item =>
			{
				var state = item.GetProperty("state").GetString();
				var zone = item.GetProperty("entryZone");
				var projected = state == "WAITING CONFIRMATION";
				var fieldsOk = projected
					? zone.ValueKind == JsonValueKind.Object
						&& Keys(zone).SequenceEqual(new[] { "low", "high" })
						&& item.GetProperty("entry").ValueKind == JsonValueKind.String
						&& item.GetProperty("stop").ValueKind == JsonValueKind.String
					: zone.ValueKind == JsonValueKind.Null
						&& item.GetProperty("entry").ValueKind == JsonValueKind.Null
						&& item.GetProperty("stop").ValueKind == JsonValueKind.Null;

				return fieldsOk
					&& state is not ("CONFIRMED" or "ENTRY ACTIVE")
					&& (item.GetProperty("probability").GetProperty("text").ValueKind == JsonValueKind.Null
						|| item.GetProperty("probability").GetProperty("isReference").GetBoolean());
			})
			&& !json.Contains("probabilidad de ganar", StringComparison.OrdinalIgnoreCase));

		// With overnight open/close the classifier gives a real code, never a guess.
		var ovnInput = new OvnInventoryInput
		{
			OvernightOpen = snapshot.Overnight.Low,
			OvernightClose = snapshot.Overnight.High
		};
		var withOvn = EventContractBuilder.Build(
			snapshot, spec, quality, flow, SampleTrigger, sequence: 7, barIndex: 42,
			ovnInput: ovnInput);

		using var ovnDocument = JsonDocument.Parse(EventContractJson.WriteEvent(withOvn));
		var ovnInventory = ovnDocument.RootElement.GetProperty("context").GetProperty("overnight").GetProperty("inventory").GetString();

		Program.Check("event contract: OVN inventory with bars uses the classifier result",
			ovnInventory is "BALANCE" or "IMBALANCE_BULLISH" or "IMBALANCE_BEARISH" or "UNDETERMINED");
	}

	// --------------------------------------------------------- probabilities

	private static void ProbabilityChecks()
	{
		var (snapshot, spec, flow) = SnapshotFor("OpenAuction");
		var quality = DataQuality.Evaluate(snapshot, flow, snapshot.NewYorkTime);
		var contract = EventContractBuilder.Build(
			snapshot, spec, quality, flow, SampleTrigger, sequence: 1, barIndex: 7);
		var json = EventContractJson.WriteEvent(contract);

		using var document = JsonDocument.Parse(json);
		var probabilities = document.RootElement.GetProperty("probabilities").EnumerateArray().ToList();
		var p09 = probabilities.FirstOrDefault(item => item.GetProperty("id").GetString() == "P-09");

		Program.Check("event contract: probability field names and order follow plan 5.2",
			p09.ValueKind == JsonValueKind.Object
			&& Keys(p09).SequenceEqual(new[] { "id", "event", "text", "official", "condition", "state", "source", "ruleIds" }));

		Program.Check("event contract: P-09 keeps its original text and is marked not official",
			p09.ValueKind == JsonValueKind.Object
			&& p09.GetProperty("text").GetString() == "45 % EST"
			&& p09.GetProperty("official").ValueKind == JsonValueKind.False
			&& p09.GetProperty("condition").ValueKind == JsonValueKind.Null
			&& p09.GetProperty("source").GetString() == "estimado / pendiente de Sesión 3 Parte 2"
			&& p09.GetProperty("ruleIds").EnumerateArray().Select(item => item.GetString()).SequenceEqual(new[] { "P-09", "AMB-05" }));

		Program.Check("event contract: P-09 text is never converted into a win probability",
			!json.Contains("win probability", StringComparison.OrdinalIgnoreCase)
			&& !json.Contains("probabilidad de ganar", StringComparison.OrdinalIgnoreCase));

		Program.Check("event contract: other course figures keep engine text and leave official null when unknown",
			probabilities.All(item =>
				item.GetProperty("id").GetString() == "P-09"
				|| (item.GetProperty("official").ValueKind == JsonValueKind.Null
					&& item.GetProperty("source").GetString() == "SessionIntelligence.Core.ProbabilityEngine"
					&& item.GetProperty("condition").ValueKind == JsonValueKind.Null
					&& item.GetProperty("text").ValueKind == JsonValueKind.String)));
	}

	// ------------------------------------------------------------- order flow

	private static void OrderFlowChecks()
	{
		var (snapshot, spec, flow) = SnapshotFor("RichProfile");
		var quality = DataQuality.Evaluate(snapshot, flow, snapshot.NewYorkTime);
		var contract = EventContractBuilder.Build(
			snapshot, spec, quality, flow, SampleTrigger, sequence: 2, barIndex: 10,
			cumulativeDelta: 8420m);
		var json = EventContractJson.WriteEvent(contract);

		using var document = JsonDocument.Parse(json);
		var metrics = document.RootElement.GetProperty("orderFlowMetrics");

		Program.Check("event contract: order flow is informative only with bar values and cumulative delta",
			metrics.GetProperty("informativeOnly").GetBoolean()
			&& ParseDecimal(metrics.GetProperty("barDelta")) == -30m
			&& ParseDecimal(metrics.GetProperty("bidVolume")) == 120m
			&& ParseDecimal(metrics.GetProperty("askVolume")) == 150m
			&& ParseDecimal(metrics.GetProperty("cumulativeDelta")) == 8420m
			&& metrics.GetProperty("note").GetString() == "Sin umbrales del curso; no confirma escenarios");

		var noFlowQuality = DataQuality.Evaluate(snapshot, null, snapshot.NewYorkTime);
		var noFlowContract = EventContractBuilder.Build(
			snapshot, spec, noFlowQuality, null, SampleTrigger, sequence: 2, barIndex: 10,
			cumulativeDelta: 8420m);

		using var noFlowDocument = JsonDocument.Parse(EventContractJson.WriteEvent(noFlowContract));
		var noFlowMetrics = noFlowDocument.RootElement.GetProperty("orderFlowMetrics");
		var noFlowQualityJson = noFlowDocument.RootElement.GetProperty("dataQuality");

		Program.Check("event contract: without order flow the metrics are null, not zero",
			noFlowMetrics.GetProperty("informativeOnly").GetBoolean()
			&& noFlowMetrics.GetProperty("barDelta").ValueKind == JsonValueKind.Null
			&& noFlowMetrics.GetProperty("cumulativeDelta").ValueKind == JsonValueKind.Null
			&& noFlowMetrics.GetProperty("bidVolume").ValueKind == JsonValueKind.Null
			&& noFlowMetrics.GetProperty("askVolume").ValueKind == JsonValueKind.Null);
		Program.Check("event contract: without order flow data quality carries the flag",
			noFlowQualityJson.GetProperty("status").GetString() == "WARNING"
			&& !noFlowQualityJson.GetProperty("orderFlowAvailable").GetBoolean()
			&& noFlowQualityJson.GetProperty("flags").EnumerateArray().Select(item => item.GetString())
				.Contains(DataQualityFlags.NoOrderFlow));

		var levelOnly = new OrderFlowBar(
			snapshot.NewYorkTime, 0m, 0m, 0m,
			new[] { new OrderFlowLevel(20000m, 3m, 2m) });
		var levelOnlyQuality = DataQuality.Evaluate(snapshot, levelOnly, snapshot.NewYorkTime);
		var levelOnlyContract = EventContractBuilder.Build(
			snapshot, spec, levelOnlyQuality, levelOnly, SampleTrigger, sequence: 2, barIndex: 10);

		using var levelOnlyDocument = JsonDocument.Parse(EventContractJson.WriteEvent(levelOnlyContract));
		var levelOnlyMetrics = levelOnlyDocument.RootElement.GetProperty("orderFlowMetrics");

		Program.Check("event contract: level-only order flow is available but leaves bar metrics null",
			levelOnlyQuality.OrderFlowAvailable
			&& levelOnlyMetrics.GetProperty("barDelta").ValueKind == JsonValueKind.Null
			&& levelOnlyMetrics.GetProperty("bidVolume").ValueKind == JsonValueKind.Null
			&& levelOnlyMetrics.GetProperty("askVolume").ValueKind == JsonValueKind.Null);
	}

	// ----------------------------------------------------------- missing data

	private static void MissingDataChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var quality = DataQuality.Evaluate(null);
		var contract = EventContractBuilder.Build(
			new SessionSnapshot(), spec, quality, null, SampleTrigger, sequence: 1, barIndex: 0);
		var json = EventContractJson.WriteEvent(contract);

		using var document = JsonDocument.Parse(json);
		var root = document.RootElement;
		var context = root.GetProperty("context");
		var ranges = context.GetProperty("ranges");

		Program.Check("event contract: empty snapshot gets a deterministic placeholder eventId",
			root.GetProperty("eventId").GetString() == "evt-00000000-000000-0001"
			&& root.GetProperty("occurredAtUtc").ValueKind == JsonValueKind.Null
			&& root.GetProperty("newYorkTime").ValueKind == JsonValueKind.Null);

		Program.Check("event contract: empty snapshot keeps levels null and invents nothing",
			ranges.GetProperty("ib").GetProperty("high").ValueKind == JsonValueKind.Null
			&& ranges.GetProperty("previousRth").GetProperty("close").ValueKind == JsonValueKind.Null
			&& context.GetProperty("overnight").GetProperty("high").ValueKind == JsonValueKind.Null
			&& context.GetProperty("overnight").GetProperty("inventory").ValueKind == JsonValueKind.Null
			&& context.GetProperty("overnight").GetProperty("inventorySource").ValueKind == JsonValueKind.Null
			&& context.GetProperty("gap").GetProperty("sizePoints").ValueKind == JsonValueKind.Null
			&& context.GetProperty("gap").GetProperty("direction").GetString() == "NONE"
			&& root.GetProperty("probabilities").GetArrayLength() == 0
			&& root.GetProperty("scenarios").GetArrayLength() == 0);

		Program.Check("event contract: empty snapshot is UNAVAILABLE with NO_DATA",
			root.GetProperty("dataQuality").GetProperty("status").GetString() == "UNAVAILABLE"
			&& root.GetProperty("dataQuality").GetProperty("flags").EnumerateArray().Select(item => item.GetString())
				.SequenceEqual(new[] { DataQualityFlags.NoData }));

		Program.Check("event contract: empty snapshot keeps value area and no-trade reason",
			context.GetProperty("valueArea").GetProperty("percent").GetInt32() == 68
			&& root.GetProperty("entries").GetProperty("noTradeReason").GetString() == "WAIT / NO TRADE: sin setup confirmado");
	}

	// ------------------------------------------------------- facts/traceability

	private static void FactsAndTraceabilityChecks()
	{
		var (snapshot, spec, flow) = SnapshotFor("RichProfile");
		var quality = DataQuality.Evaluate(snapshot, flow, snapshot.NewYorkTime);
		var facts = new[]
		{
			new EventFact { RuleId = "C-01", Value = "INSIDE_PREV" },
			new EventFact { RuleId = "C-09", Value = false },
			new EventFact { RuleId = "C-08", Value = 3.5m }
		};
		var contract = EventContractBuilder.Build(
			snapshot, spec, quality, flow, SampleTrigger, sequence: 3, barIndex: 11, facts: facts);
		var json = EventContractJson.WriteEvent(contract);

		using var document = JsonDocument.Parse(json);
		var root = document.RootElement;
		var factArray = root.GetProperty("context").GetProperty("facts").EnumerateArray().ToList();
		var trace = root.GetProperty("traceability");

		Program.Check("event contract: facts keep string, bool and decimal values",
			factArray.Count == 3
			&& factArray[0].GetProperty("ruleId").GetString() == "C-01"
			&& factArray[0].GetProperty("value").GetString() == "INSIDE_PREV"
			&& factArray[1].GetProperty("value").ValueKind == JsonValueKind.False
			&& factArray[2].GetProperty("value").GetString() == "3.5");

		Program.Check("event contract: traceability joins trigger, fact and snapshot bar without duplicates",
			trace.GetProperty("snapshotBar").GetInt32() == 11
			&& trace.GetProperty("ruleIds").EnumerateArray().Select(item => item.GetString())
				.SequenceEqual(new[] { "C-01", "P-16", "C-09", "C-08" }));

		var sources = trace.GetProperty("fieldSources");

		Program.Check("event contract: traceability maps fields to their real source",
			sources.GetProperty("context.opening.type").GetString() == "SessionSnapshot.OpeningType"
			&& sources.GetProperty("context.overnight.high").GetString() == "SessionSnapshot.Overnight.High"
			&& sources.GetProperty("context.ranges.ib.high").GetString() == "SessionSnapshot.InitialBalance.High"
			&& sources.GetProperty("context.valueArea.percent").GetString() == "SessionSpec.ValueAreaPercent"
			&& sources.GetProperty("probabilities").GetString() == "SessionIntelligence.Core.ProbabilityEngine.Build"
			&& sources.GetProperty("orderFlowMetrics").GetString() == "AIScenarios.Market.OrderFlowBar"
			&& sources.GetProperty("context.overnight.inventory").GetString() == OvnInventoryClassifier.Source
			&& sources.GetProperty("scenarios").GetString() == ScenarioContractJson.Source
			&& sources.GetProperty("entries.levelA").GetString() == EntryProjector.Source
			&& sources.GetProperty("scenarios.projectedTarget").GetString() == EntryProjector.Source
			&& sources.GetProperty("scenarios.stop").GetString() == EntryProjector.Source);
	}

	// ------------------------------------------------------------- reasoning

	private static void ReasoningChecks()
	{
		var response = new ReasoningResponse
		{
			EventId = "evt-20261219-103000-0007",
			Summary = "Cerró el IB; no hay setup confirmado.",
			PrimaryScenarioId = null,
			AlternativeScenarioId = null,
			MissingConfirmations = ["aceptación"],
			Invalidation = null,
			WhatChanged = "Cerró el IB; no hay regla de invalidación definida.",
			Citations = new ReasoningCitations
			{
				RuleIds = ["S-02", "P-16"],
				ScenarioIds = [],
				Fields = ["context.ranges.ib.high", "probabilities[0].text"]
			},
			RejectedReason = null
		};

		var json = EventContractJson.WriteReasoning(response);
		var repeated = EventContractJson.WriteReasoning(response);

		Program.Check("reasoning contract: serialization is deterministic", json == repeated);

		using var document = JsonDocument.Parse(json);
		var root = document.RootElement;

		Program.Check("reasoning contract: field names and order follow plan 5.3",
			Keys(root).SequenceEqual(new[]
			{
				"schemaVersion", "eventId", "summary", "primaryScenarioId", "alternativeScenarioId",
				"missingConfirmations", "invalidation", "whatChanged", "citations", "rejectedReason"
			})
			&& Keys(root.GetProperty("citations")).SequenceEqual(new[] { "ruleIds", "scenarioIds", "fields" }));

		Program.Check("reasoning contract: schema and event id match the response",
			root.GetProperty("schemaVersion").GetString() == "ai-scenarios.reasoning.v1"
			&& root.GetProperty("eventId").GetString() == "evt-20261219-103000-0007"
			&& root.GetProperty("summary").GetString() == "Cerró el IB; no hay setup confirmado."
			&& root.GetProperty("primaryScenarioId").ValueKind == JsonValueKind.Null
			&& root.GetProperty("rejectedReason").ValueKind == JsonValueKind.Null);

		Program.Check("reasoning contract: citations keep rule IDs and cited fields",
			root.GetProperty("citations").GetProperty("ruleIds").EnumerateArray().Select(item => item.GetString())
				.SequenceEqual(new[] { "S-02", "P-16" })
			&& root.GetProperty("citations").GetProperty("fields").EnumerateArray().Select(item => item.GetString())
				.SequenceEqual(new[] { "context.ranges.ib.high", "probabilities[0].text" })
			&& root.GetProperty("citations").GetProperty("scenarioIds").GetArrayLength() == 0
			&& root.GetProperty("missingConfirmations").GetArrayLength() == 1);
	}

	// --------------------------------------------------------------- guards

	private static void GuardChecks()
	{
		Program.Check("event trigger: all six draft types are known",
			EventTriggerTypes.All.All(EventTriggerTypes.IsKnown)
			&& EventTriggerTypes.All.Count == 6
			&& !EventTriggerTypes.IsKnown("UNKNOWN_TYPE"));

		var (snapshot, spec, flow) = SnapshotFor("RichProfile");
		var quality = DataQuality.Evaluate(snapshot, flow, snapshot.NewYorkTime);
		var threw = false;

		try
		{
			EventContractBuilder.Build(
				snapshot, spec, quality, flow,
				new EventTrigger { Type = "NOT_A_TRIGGER" }, sequence: 1, barIndex: 0);
		}
		catch (ArgumentException)
		{
			threw = true;
		}

		Program.Check("event contract: an unknown trigger type is rejected", threw);
	}

	// -------------------------------------------------------------- helpers

	private static (SessionSnapshot Snapshot, SessionSpec Spec, OrderFlowBar Flow) SnapshotFor(string fixtureName)
	{
		var fixture = ParityChecks.ExpandedFixtures().First(item => item.Name == fixtureName);
		var spec = new AIScenariosSpec().Build();
		var engine = new SessionEngine(spec);

		for (var bar = 0; bar < fixture.Bars.Count; bar++)
			engine.Apply(fixture.Bars[bar], bar);

		var snapshot = engine.Snapshot();
		var flow = new OrderFlowBar(snapshot.NewYorkTime, 120m, 150m, -30m);

		return (snapshot, spec, flow);
	}

	private static decimal ParseDecimal(JsonElement element) =>
		decimal.Parse(element.GetString()!, CultureInfo.InvariantCulture);

	private static string[] Keys(JsonElement element) =>
		element.EnumerateObject().Select(property => property.Name).ToArray();
}
