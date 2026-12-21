using System.Text.Json;
using AIScenarios.Context;
using AIScenarios.Market;
using AIScenarios.Scenarios;
using SessionIntelligence.Core;

namespace AIScenarios.Tests;

/// <summary>
/// Fase 3 checks: OVN inventory classifier, deterministic market reading and
/// the first scenario engine. Inputs are synthetic snapshots built by hand and
/// the linked Core; no ATAS or OFT types are used.
/// </summary>
internal static class ScenarioChecks
{
	private static readonly DateTime Nt = new(2026, 3, 11, 10, 0, 0);

	public static void Run()
	{
		OvnInventoryChecks();
		MarketReadingChecks();
		ScenarioEngineChecks();
		MissingDataChecks();
		DeterminismChecks();
	}

	// ------------------------------------------------------------- OVN

	private static void OvnInventoryChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var options = new AIScenariosSpec().BuildOvnOptions();

		var empty = OvnInventoryClassifier.Classify(new SessionSnapshot(), spec, null, options);
		Program.Check("ovn: empty snapshot is UNDETERMINED with SIN DATOS",
			empty.Inventory == OvnInventory.Undetermined && empty.Note == "SIN DATOS"
			&& empty.Code == "UNDETERMINED");

		var balanced = BalanceSnapshot();
		var withInput = OvnInventoryClassifier.Classify(
			balanced, spec, new OvnInventoryInput { OvernightOpen = 20020m, OvernightClose = 20030m }, options);

		Program.Check("ovn: balance needs open/close near, D profile and range 80-130",
			withInput.Inventory == OvnInventory.Balance
			&& withInput.IsDetermined
			&& withInput.Note.Contains("BALANCE", StringComparison.Ordinal)
			&& withInput.Note.Contains("PROVISIONAL", StringComparison.Ordinal)
			&& withInput.Source == OvnInventoryClassifier.Source);

		var withoutInput = OvnInventoryClassifier.Classify(balanced, spec, null, options);
		Program.Check("ovn: without overnight open/close it is UNDETERMINED, never guessed",
			withoutInput.Inventory == OvnInventory.Undetermined
			&& withoutInput.Note == "SIN APERTURA/CIERRE DEL OVN");

		var incomplete = CopyBalance(balanced, isComplete: false);
		var incompleteReading = OvnInventoryClassifier.Classify(
			incomplete, spec, new OvnInventoryInput { OvernightOpen = 20020m, OvernightClose = 20030m }, options);
		Program.Check("ovn: an overnight still open is UNDETERMINED",
			incompleteReading.Inventory == OvnInventory.Undetermined
			&& incompleteReading.Note == "OVN EN CURSO");

		var farOpenClose = OvnInventoryClassifier.Classify(
			balanced, spec, new OvnInventoryInput { OvernightOpen = 20000m, OvernightClose = 20030m }, options);
		Program.Check("ovn: balanced profile but open and close far apart does not confirm balance",
			farOpenClose.Inventory == OvnInventory.Undetermined);

		var wide = CopyBalance(balanced, high: 20160m);
		var wideReading = OvnInventoryClassifier.Classify(
			wide, spec, new OvnInventoryInput { OvernightOpen = 20020m, OvernightClose = 20030m }, options);
		Program.Check("ovn: range outside 80-130 points is UNDETERMINED with its reason",
			wideReading.Inventory == OvnInventory.Undetermined
			&& wideReading.Note.Contains("FUERA DE 80–130", StringComparison.Ordinal));

		var bull = ImbalanceSnapshot(bullish: true);
		var bullReading = OvnInventoryClassifier.Classify(
			bull, spec, new OvnInventoryInput { OvernightOpen = 20020m, OvernightClose = 20145m }, options);
		Program.Check("ovn: close near ONH and non-D profile gives IMBALANCE_BULLISH",
			bullReading.Inventory == OvnInventory.ImbalanceBullish
			&& bullReading.Code == "IMBALANCE_BULLISH"
			&& bullReading.Label == "DESEQUILIBRIO ALCISTA"
			&& bullReading.Note.Contains("NO D", StringComparison.Ordinal));

		var bear = ImbalanceSnapshot(bullish: false);
		var bearReading = OvnInventoryClassifier.Classify(
			bear, spec, new OvnInventoryInput { OvernightOpen = 20130m, OvernightClose = 20005m }, options);
		Program.Check("ovn: close near ONL and non-D profile gives IMBALANCE_BEARISH",
			bearReading.Inventory == OvnInventory.ImbalanceBearish
			&& bearReading.Code == "IMBALANCE_BEARISH"
			&& bearReading.Label == "DESEQUILIBRIO BAJISTA");

		var nearLowButD = OvnInventoryClassifier.Classify(
			balanced, spec, new OvnInventoryInput { OvernightOpen = 20020m, OvernightClose = 20002m }, options);
		Program.Check("ovn: D profile with close near an extreme does not confirm imbalance",
			nearLowButD.Inventory == OvnInventory.Undetermined);

		Program.Check("ovn: classifier never changes the Core OvernightShape",
			balanced.OvernightShape == ProfileShape.Balance
			&& bull.OvernightShape == ProfileShape.Unknown
			&& bullReading.Inventory == OvnInventory.ImbalanceBullish);
	}

	// ------------------------------------------------------------- reading

	private static void MarketReadingChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var rth = RthSnapshot();

		var reading = ContextInterpreter.Interpret(rth, spec);

		Program.Check("reading: RTH snapshot is ready with the 30-minute regime",
			reading.Status == MarketReadingStatus.Ready
			&& reading.WaitReason.Length == 0
			&& reading.Regime == MarketRegime.TrendUp
			&& reading.RegimeLabel == "TENDENCIA ALCISTA"
			&& reading.StructureReliable);

		Program.Check("reading: opening, gap and day type come from the Core snapshot",
			reading.OpeningType == "OPEN_DRIVE_UP"
			&& reading.OpeningLocation == "INSIDE_PREV"
			&& reading.GapDirection == "NONE"
			&& reading.DayType == "Unknown");

		Program.Check("reading: 30m trend and 5m direction up are aligned",
			reading.Alignment == TemporalAlignment.Aligned
			&& reading.AlignmentLabel == "ALINEADO"
			&& reading.AlignmentReason == "30M ALCISTA + 5M ALCISTA");

		var against = ContextInterpreter.Interpret(RthSnapshot(immediateDirection: OtfDirection.Down), spec);
		Program.Check("reading: 5m down against a 30m up trend is a contradiction, not a cancellation",
			against.Alignment == TemporalAlignment.Contradiction
			&& against.AlignmentLabel == "CONTRADICCIÓN"
			&& against.Regime == MarketRegime.TrendUp);

		var balance = ContextInterpreter.Interpret(RthSnapshot(phase: MarketPhase.Balance), spec);
		Program.Check("reading: balance regime leaves alignment UNDETERMINED",
			balance.Regime == MarketRegime.Balance
			&& balance.Alignment == TemporalAlignment.Undetermined);

		var no5m = ContextInterpreter.Interpret(RthSnapshot(immediateReliable: false), spec);
		Program.Check("reading: 5m not reliable leaves alignment UNDETERMINED and adds the flag",
			no5m.Alignment == TemporalAlignment.Undetermined
			&& no5m.Missing.Contains("5M_NO_FIABLE")
			&& no5m.AlignmentReason == "5M NO FIABLE");

		var unreliable = ContextInterpreter.Interpret(RthSnapshot(openingReliable: false), spec);
		Program.Check("reading: unreliable structure leaves the regime UNDETERMINED",
			unreliable.Regime == MarketRegime.Undetermined
			&& unreliable.Missing.Contains("ESTRUCTURA_NO_FIABLE")
			&& unreliable.RegimeReason == "ESTRUCTURA NO FIABLE");

		Program.Check("reading: value area location uses the RTH value area with its source",
			reading.ValueLocation == ValueAreaLocation.InsideValue
			&& reading.ValueLocationSource == "RTH"
			&& reading.ValueAreaHigh == 20070m && reading.ValueAreaLow == 20020m);

		var above = ContextInterpreter.Interpret(RthSnapshot(lastClose: 20090m), spec);
		Program.Check("reading: price above RTH VAH is ABOVE value",
			above.ValueLocation == ValueAreaLocation.AboveValue);

		var below = ContextInterpreter.Interpret(
			RthSnapshot(lastClose: 20010m, rthVal: 20015m, rthVah: 20070m, rthLow: 20000m), spec);
		Program.Check("reading: price below RTH VAL is BELOW value",
			below.ValueLocation == ValueAreaLocation.BelowValue);

		var levelPh = reading.Levels.FirstOrDefault(level => level.Name == "PH");
		var levelPl = reading.Levels.FirstOrDefault(level => level.Name == "PL");

		Program.Check("reading: levels list the real snapshot levels with price relation",
			levelPh is not null && levelPh.Price == 20100m && levelPh.PriceRelation == PriceRelation.Below
			&& levelPl is not null && levelPl.Price == 19900m && levelPl.PriceRelation == PriceRelation.Above
			&& reading.Levels.Any(level => level.Name == "ONH")
			&& reading.Levels.Any(level => level.Name == "RTH-VAH")
			&& reading.Levels.All(level => level.Price > 0m));

		Program.Check("reading: levels never include a range that was not formed",
			reading.Levels.All(level => level.Name is not ("IBH" or "IBL" or "ORBH" or "ORBL"))
			&& !reading.Levels.Any(level => level.Name is "PC" or "P-POC" or "P-VAH" or "P-VAL"));

		var facts = reading.Facts.ToDictionary(fact => fact.RuleId + ":" + fact.Code, fact => fact.Value);

		Program.Check("reading: facts carry rule IDs and observed values",
			facts.TryGetValue("C-03:TIPO_APERTURA", out var openingFact) && (string?)openingFact == "OPEN_DRIVE_UP"
			&& facts.TryGetValue("C-04:FASE", out var phaseFact) && (string?)phaseFact == "TrendUp"
			&& facts.TryGetValue("C-07:OTF", out var otfFact) && (string?)otfFact == "Up x2"
			&& reading.RuleIds.Contains("C-04") && reading.RuleIds.Contains("R-09"));

		var withInventory = ContextInterpreter.Interpret(
			rth, spec, null, new OvnInventoryInput { OvernightOpen = 20020m, OvernightClose = 20030m });
		Program.Check("reading: OVN inventory is included when overnight open/close exist",
			withInventory.OvernightInventory.Inventory == OvnInventory.Balance);

		var empty = ContextInterpreter.Interpret(new SessionSnapshot(), spec);
		Program.Check("reading: empty snapshot is insufficient data and invents nothing",
			empty.Status == MarketReadingStatus.InsufficientData
			&& empty.WaitReason == "SIN DATOS"
			&& empty.Regime == MarketRegime.Undetermined
			&& empty.ValueLocation == ValueAreaLocation.Undetermined
			&& empty.Levels.Count == 0
			&& empty.Missing.Contains("NO_DATA"));
	}

	// ------------------------------------------------------------- scenarios

	private static void ScenarioEngineChecks()
	{
		var spec = new AIScenariosSpec().Build();

		// Before the RTH open: previews from complete OVN and previous RTH.
		var preOpen = OvernightOnlySnapshot();
		var preview = ScenarioEngine.Build(preOpen, spec);

		Program.Check("scenarios: before RTH it builds P-14 and P-18 previews as DETECTED",
			preview.Scenarios.Count == 4
			&& preview.Scenarios.All(scenario => scenario.State == ScenarioState.Detected)
			&& preview.Scenarios.Count(scenario => scenario.SourceRuleId == "P-14") == 2
			&& preview.Scenarios.Count(scenario => scenario.SourceRuleId == "P-18") == 2
			&& preview.WaitReason.Length == 0);

		var onh = preview.Scenarios.First(scenario => scenario.SourceRuleId == "P-14" && scenario.LevelName == "ONH");
		var onl = preview.Scenarios.First(scenario => scenario.SourceRuleId == "P-14" && scenario.LevelName == "ONL");

		Program.Check("scenarios: direction follows target versus last price",
			onh.Direction == ScenarioDirection.Long && onh.DirectionCode == "LONG"
			&& onl.Direction == ScenarioDirection.Short && onl.DirectionCode == "SHORT");

		Program.Check("scenarios: preview needs S-05 (not met) and the catalog event (not met)",
			onh.NeededConditions.Any(condition => condition.RuleId == "S-05"
				&& condition.Status == ScenarioConditionStatus.NotMet
				&& condition.Observed.Contains("ESPERANDO RTH", StringComparison.Ordinal))
			&& onh.NeededConditions.Any(condition => condition.RuleId == "P-14"
				&& condition.Status == ScenarioConditionStatus.NotMet));

		Program.Check("scenarios: preview keeps course figures as reference text",
			onh.ProbabilityText == "97 %" && onh.ProbabilityIsReference
			&& onh.ProbabilitySource == ScenarioEngine.CourseReferenceSource
			&& onh.Targets.Count == 1 && onh.Targets[0].Price == 28220m && !onh.Targets[0].Reached);

		Program.Check("scenarios: entry confirmation R-10 is unknown (SIN REGLA) in every scenario",
			preview.Scenarios.All(scenario => scenario.Confirmations.Count == 1
				&& scenario.Confirmations[0].RuleId == "R-10"
				&& scenario.Confirmations[0].Status == ScenarioConditionStatus.Unknown
				&& scenario.Confirmations[0].Observed == "SIN REGLA"));

		Program.Check("scenarios: structural invalidation M-02 is SIN REGLA and has no level",
			preview.Scenarios.All(scenario => scenario.Invalidation.RuleId == "M-02"
				&& !scenario.Invalidation.IsDefined
				&& scenario.Invalidation.Status == "SIN REGLA"
				&& scenario.Invalidation.Level is null));

		Program.Check("scenarios: previews never emit ENTRY ACTIVE, CONFIRMED or projected entry fields",
			preview.Scenarios.All(scenario => scenario.State == ScenarioState.Detected
				&& scenario.Entry is null && scenario.Stop is null
				&& scenario.EntryZoneLow is null && scenario.EntryZoneHigh is null));

		Program.Check("scenarios: preview explanation names the pending rules",
			onh.LastReason.Contains("P-14 DETECTADO", StringComparison.Ordinal)
			&& onh.LastReason.Contains("S-05", StringComparison.Ordinal)
			&& onh.LastReason.Contains("R-10", StringComparison.Ordinal)
			&& onh.LastReason.Contains("M-02", StringComparison.Ordinal)
			&& onh.LastReason.Contains("97 %", StringComparison.Ordinal));

		// Without a complete overnight only P-18 previews exist.
		var incomplete = CopyBalance(OvernightOnlySnapshot(), isComplete: false);
		var onlyPrevious = ScenarioEngine.Build(incomplete, spec);
		Program.Check("scenarios: incomplete OVN leaves only the P-18 previews",
			onlyPrevious.Scenarios.Count == 2
			&& onlyPrevious.Scenarios.All(scenario => scenario.SourceRuleId == "P-18"));

		// Active RTH: one scenario per Core projection.
		var rth = RthSnapshot();
		var coreProjections = ProjectionEngine.Build(rth, ScenarioEngine.BuildTargets(rth, 0.25m), spec);
		var report = ScenarioEngine.Build(rth, spec);

		Program.Check("scenarios: RTH creates one scenario per Core projection",
			report.Scenarios.Count == coreProjections.Count
			&& coreProjections.Count > 0
			&& report.Scenarios.Select(scenario => scenario.Id).Distinct().Count() == report.Scenarios.Count);

		Program.Check("scenarios: every target price comes from a Core projection",
			report.Scenarios.All(scenario => coreProjections.Any(projection =>
				projection.Price == scenario.LevelPrice
				&& projection.SourceId == scenario.SourceRuleId
				&& projection.Target == scenario.LevelName)));

		Program.Check("scenarios: active Core projections are WAITING CONFIRMATION, never CONFIRMED",
			report.Scenarios.Count(scenario => scenario.State == ScenarioState.WaitingConfirmation) == 4
			&& report.Scenarios.All(scenario => scenario.State is ScenarioState.WaitingConfirmation or ScenarioState.Completed)
			&& report.ActiveCount == report.Scenarios.Count);

		var ph = report.Scenarios.First(scenario => scenario.LevelName == "PH");

		Program.Check("scenarios: active scenario lists the event as met and target pending",
			ph.State == ScenarioState.WaitingConfirmation
			&& ph.StateCode == "WAITING CONFIRMATION"
			&& ph.NeededConditions.Any(condition => condition.RuleId == "S-05" && condition.Status == ScenarioConditionStatus.Met)
			&& ph.NeededConditions.Any(condition => condition.RuleId == "P-18" && condition.Status == ScenarioConditionStatus.Met)
			&& ph.Targets.Count == 1 && ph.Targets[0].Price == 20100m && !ph.Targets[0].Reached
			&& ph.LastReason.Contains("S-05 CUMPLE", StringComparison.Ordinal)
			&& ph.LastReason.Contains("P-18 CUMPLE", StringComparison.Ordinal)
			&& ph.LastReason.Contains("SIN REGLA (R-10)", StringComparison.Ordinal)
			&& ph.LastReason.Contains("SIN REGLA (M-02)", StringComparison.Ordinal));

		Program.Check("scenarios: active scenario keeps probability as catalog reference",
			ph.ProbabilityText == "76 %" && ph.ProbabilityIsReference
			&& ph.ProbabilitySource == ScenarioEngine.CourseReferenceSource);

		Program.Check("scenarios: ids are stable and include session, source, level and direction",
			ph.Id == "scn-20260311-P-18-PH-LONG"
			&& report.Scenarios.All(scenario => scenario.Id.StartsWith("scn-20260311-", StringComparison.Ordinal)));

		// Reached projection becomes COMPLETED and Discarded stays discarded with reason.
		var touched = RthSnapshot(overnightHighTouchBar: 2, overnightShape: ProfileShape.ImbalanceBullish, overnightHigh: 20250m);
		var touchedReport = ScenarioEngine.Build(touched, spec);

		var completed = touchedReport.Scenarios.First(scenario => scenario.SourceRuleId == "P-14" && scenario.State == ScenarioState.Completed);
		var discarded = touchedReport.Scenarios.First(scenario => scenario.State == ScenarioState.Discarded);

		Program.Check("scenarios: reached Core projection becomes COMPLETED with its target reached",
			completed.Targets[0].Reached
			&& completed.LastReason.Contains("COMPLETADO", StringComparison.Ordinal)
			&& touchedReport.CompletedCount >= 1);

		Program.Check("scenarios: discarded Core projection is DISCARDED with the Core reason",
			discarded.SourceRuleId == "P-15"
			&& discarded.StateCode == "DISCARDED"
			&& discarded.LastReason.Contains("DESCARTADO POR EL CORE", StringComparison.Ordinal)
			&& discarded.LastReason.Contains("OVN NO ESTÁ EN BALANCE", StringComparison.Ordinal)
			&& touchedReport.DiscardedCount >= 1
			&& touchedReport.Summary.Contains("descartados", StringComparison.Ordinal));

		// Not applicable projection (P-22 with the open inside the previous range).
		var gap = RthSnapshot(includeGap: true);
		var gapReport = ScenarioEngine.Build(gap, spec);
		var p22 = gapReport.Scenarios.First(scenario => scenario.SourceRuleId == "P-22");

		Program.Check("scenarios: Core NO APLICABLE projection is UNDETERMINED and has no probability text",
			p22.State == ScenarioState.Undetermined
			&& p22.StateCode == "UNDETERMINED"
			&& p22.ProbabilityText is null
			&& !p22.ProbabilityIsReference
			&& p22.ProbabilitySource == ScenarioEngine.NoProbabilitySource
			&& p22.LastReason.Contains("INDETERMINADO", StringComparison.Ordinal)
			&& p22.LastReason.Contains("REQUIERE APERTURA FUERA DEL RANGO PREVIO", StringComparison.Ordinal));

		Program.Check("scenarios: no scenario is ever CONFIRMED, ENTRY ACTIVE or INVALIDATED without a rule",
			report.Scenarios.Concat(touchedReport.Scenarios).Concat(gapReport.Scenarios).All(scenario =>
				scenario.State is not (ScenarioState.Confirmed or ScenarioState.EntryActive or ScenarioState.Invalidated)
				&& scenario.Invalidation.Level is null));

		Program.Check("scenarios: rule IDs include source, S-05, R-10 and M-02",
			ph.RuleIds.Contains("P-18") && ph.RuleIds.Contains("S-05")
			&& ph.RuleIds.Contains("R-10") && ph.RuleIds.Contains("M-02"));
	}

	// --------------------------------------------------------- missing data

	private static void MissingDataChecks()
	{
		var spec = new AIScenariosSpec().Build();

		var empty = ScenarioEngine.Build(new SessionSnapshot(), spec);
		Program.Check("scenarios: empty snapshot gives SIN DATOS and no scenarios",
			empty.Scenarios.Count == 0
			&& empty.WaitReason == "SIN DATOS"
			&& empty.Summary.Contains("SIN DATOS", StringComparison.Ordinal));

		var invalid = ScenarioEngine.Build(RthSnapshot(sessionsValid: false), spec);
		Program.Check("scenarios: invalid sessions give SESIONES INVÁLIDAS and no scenarios",
			invalid.Scenarios.Count == 0
			&& invalid.WaitReason == "SESIONES INVÁLIDAS"
			&& invalid.Summary.Contains("INDETERMINADO", StringComparison.Ordinal));

		var overnightWaiting = new SessionSnapshot
		{
			Phase = SessionPhase.Overnight,
			NewYorkTime = Nt,
			LastClose = 20030m,
			SessionsValid = true,
			Overnight = SessionRange.Create("OVN")
		};
		var waiting = ScenarioEngine.Build(overnightWaiting, spec);
		Program.Check("scenarios: OVN in progress without levels says ESPERANDO RTH and invents nothing",
			waiting.Scenarios.Count == 0
			&& waiting.WaitReason == "ESPERANDO RTH"
			&& waiting.Summary.Contains("ESPERANDO RTH", StringComparison.Ordinal));

		var reading = ContextInterpreter.Interpret(overnightWaiting, spec);
		Program.Check("reading: before RTH the status is WaitingRth with missing flags",
			reading.Status == MarketReadingStatus.WaitingRth
			&& reading.WaitReason == "ESPERANDO RTH"
			&& reading.Missing.Contains("RTH_NO_INICIADA")
			&& reading.Missing.Contains("SIN_OVN"));
	}

	// ----------------------------------------------------------- determinism

	private static void DeterminismChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var snapshot = RthSnapshot();

		Program.Check("scenarios: building twice with the same state gives the same summary and reasons",
			ScenarioEngine.Build(snapshot, spec).Summary == ScenarioEngine.Build(snapshot, spec).Summary
			&& ScenarioEngine.Build(snapshot, spec).Scenarios.Select(scenario => scenario.Id + "|" + scenario.LastReason + "|" + scenario.StateCode)
				.SequenceEqual(ScenarioEngine.Build(snapshot, spec).Scenarios.Select(scenario => scenario.Id + "|" + scenario.LastReason + "|" + scenario.StateCode)));

		// The JSON of the contract must not contain win-probability language.
		var json = JsonSerializer.Serialize(ScenarioEngine.Build(snapshot, spec));
		Program.Check("scenarios: serialized report never says win probability",
			!json.Contains("win probability", StringComparison.OrdinalIgnoreCase)
			&& !json.Contains("probabilidad de ganar", StringComparison.OrdinalIgnoreCase)
			&& json.Contains("WAITING CONFIRMATION", StringComparison.Ordinal));
	}

	// -------------------------------------------------------------- fixtures

	private static SessionRange Range(string name, decimal low, decimal high, DateTime time)
	{
		var range = SessionRange.Create(name);
		range.Add(new SessionCandle(time, low, high, low, high, 100m), 0, time);
		return range;
	}

	private static SessionSnapshot BalanceSnapshot()
	{
		var overnight = Range("OVN", 20000m, 20100m, Nt);
		overnight.IsComplete = true;

		return new SessionSnapshot
		{
			Phase = SessionPhase.Overnight,
			RthDate = new DateOnly(2026, 3, 11),
			NewYorkTime = Nt,
			LastClose = 20030m,
			SessionsValid = true,
			Overnight = overnight,
			OvernightShape = ProfileShape.Balance,
			Poc = 20050m,
			ValueAreaHigh = 20075m,
			ValueAreaLow = 20025m
		};
	}

	private static SessionSnapshot CopyBalance(SessionSnapshot source, bool? isComplete = null, decimal? high = null)
	{
		var overnight = source.Overnight.Copy();

		if (isComplete is { } complete)
			overnight.IsComplete = complete;

		if (high is { } newHigh)
			overnight.High = newHigh;

		return new SessionSnapshot
		{
			Phase = source.Phase,
			RthDate = source.RthDate,
			NewYorkTime = source.NewYorkTime,
			LastClose = source.LastClose,
			SessionsValid = source.SessionsValid,
			Overnight = overnight,
			PreviousRth = source.PreviousRth,
			PreviousClose = source.PreviousClose,
			OvernightShape = source.OvernightShape,
			Poc = source.Poc,
			ValueAreaHigh = source.ValueAreaHigh,
			ValueAreaLow = source.ValueAreaLow
		};
	}

	private static SessionSnapshot ImbalanceSnapshot(bool bullish)
	{
		var overnight = Range("OVN", 20000m, 20150m, Nt);
		overnight.IsComplete = true;

		return new SessionSnapshot
		{
			Phase = SessionPhase.Overnight,
			RthDate = new DateOnly(2026, 3, 11),
			NewYorkTime = Nt,
			LastClose = bullish ? 20145m : 20005m,
			SessionsValid = true,
			Overnight = overnight,
			OvernightShape = ProfileShape.Unknown,
			// Not a D profile: value area is at the top and the POC far from the midpoint.
			Poc = bullish ? 20125m : 20025m,
			ValueAreaHigh = bullish ? 20140m : 20040m,
			ValueAreaLow = bullish ? 20080m : 20010m
		};
	}

	/// <summary>Overnight closed and previous RTH available, RTH not opened yet.</summary>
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

	private static SessionSnapshot RthSnapshot(
		OtfDirection immediateDirection = OtfDirection.Up,
		MarketPhase phase = MarketPhase.TrendUp,
		bool immediateReliable = true,
		bool openingReliable = true,
		bool sessionsValid = true,
		decimal lastClose = 20040m,
		decimal? rthVal = 20020m,
		decimal? rthVah = 20070m,
		decimal? rthLow = 20000m,
		int overnightHighTouchBar = -1,
		ProfileShape overnightShape = ProfileShape.Unknown,
		decimal overnightHigh = 20050m,
		bool includeGap = false)
	{
		var overnight = Range("OVN", 19950m, overnightHigh, Nt.AddHours(-2));
		overnight.IsComplete = true;
		var previous = Range("PREV", 19900m, 20100m, Nt.AddDays(-1));
		previous.IsComplete = true;
		var rth = Range("RTH", rthLow ?? 20000m, 20080m, Nt);
		var gap = includeGap
			? new GapInfo(GapDirection.Up, 20000m, 20010m, 20020m, 20000m, 20m, 0d)
			: GapInfo.Empty;

		return new SessionSnapshot
		{
			Phase = SessionPhase.Rth,
			RthDate = new DateOnly(2026, 3, 11),
			NewYorkTime = Nt,
			LastClose = lastClose,
			SessionsValid = sessionsValid,
			RthOpen = 20010m,
			Opening = OpeningLocation.Inside,
			OpeningType = OpeningType.OpenDriveUp,
			Overnight = overnight,
			PreviousRth = previous,
			Rth = rth,
			RthPoc = 20040m,
			RthValueAreaHigh = rthVah,
			RthValueAreaLow = rthVal,
			OvernightShape = overnightShape,
			Poc = 20000m,
			ValueAreaHigh = 20030m,
			ValueAreaLow = 19970m,
			OvernightHighTouchBar = overnightHighTouchBar,
			Gap = gap,
			OpeningContextReliable = openingReliable,
			ImmediateReliable = immediateReliable,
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
}
