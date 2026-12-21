using System.Collections;
using System.Globalization;
using System.Reflection;
using AIScenarios.Diagnostics;
using SessionIntelligence.Core;

namespace AIScenarios.Tests;

/// <summary>
/// Initial harness of Hito 1 for AI SCENARIOS. Run with
/// `dotnet run --project AIScenarios/tests/AIScenarios.Tests`.
/// Exit code 1 = a check failed.
/// </summary>
internal static class Program
{
	private const decimal TickSize = 0.25m;

	private static int _passed;
	private static int _failed;

	private static int Main()
	{
		Console.WriteLine("== AIScenariosSpec: 68 % production / 70 % parity ==");
		SpecChecks();

		Console.WriteLine();
		Console.WriteLine("== Parity harness: original vs AI SCENARIOS (70 % profile), bar by bar ==");
		foreach (var fixture in AllFixtures())
			CheckParity(fixture);

		Console.WriteLine();
		Console.WriteLine("== Diagnostic P-18 / P-19 (PH / PL touches, wide and narrow previous RTH) ==");
		P18AndP19Diagnostics();

		Console.WriteLine();
		Console.WriteLine("== Diagnostic OTF and Market Phase inside the IB ==");
		OtfAndPhaseInsideIbDiagnostics();

		Console.WriteLine();
		Console.WriteLine("== Diagnostic mode (one line per bar for the ATAS dump) ==");
		DiagnosticModeChecks();

		Console.WriteLine();
		Console.WriteLine("== Market data layer: reader, candle factory, order flow and quality ==");
		MarketDataChecks.Run();

		Console.WriteLine();
		Console.WriteLine("== Hito 3: canonical parity dump, original DLL and 68 % vs 70 % report ==");
		ParityChecks.Run();

		Console.WriteLine();
		Console.WriteLine("== Hito 4: event contract for the AI (no HTTP, no AI calls) ==");
		EventContractChecks.Run();

		Console.WriteLine();
		Console.WriteLine("== Fase 7: panel text (first step) ==");
		PanelChecks.Run();

		Console.WriteLine();
		Console.WriteLine("== Fase 3: OVN inventory, market reading and scenario engine ==");
		ScenarioChecks.Run();

		Console.WriteLine();
		Console.WriteLine("== Fase 3: informative Method rules (excess, Poor/Weak, rule of 50 %) ==");
		MethodChecks.Run();

		Console.WriteLine();
		Console.WriteLine("== Entradas proyectadas: zona de entrada, objetivo y stop ==");
		EntryChecks.Run();
		Console.WriteLine();
		ParityChecks.Run();
		Console.WriteLine();
		Console.WriteLine("== Fase 5: entry projection (zone, target, stop) ==");
		EntryChecks.Run();
		Console.WriteLine($"passed: {_passed}, failed: {_failed}");

		return _failed == 0 ? 0 : 1;
	}

	// ------------------------------------------------------------------- spec

	private static void SpecChecks()
	{
		var spec = new AIScenariosSpec();
		var production = spec.Build();
		var parity = spec.Parity();

		Check("production value area is 68 %", production.ValueAreaPercent == 68);
		Check("parity value area is 70 %", parity.ValueAreaPercent == 70);
		Check("original Core default stays at 70 %", SessionSpec.Default.ValueAreaPercent == 70);
		Check("production and original differ in value area percent",
			production.ValueAreaPercent != SessionSpec.Default.ValueAreaPercent);

		var parityDiff = SpecDiffs(SessionSpec.Default, parity);

		Check("parity profile matches the original spec in every field", parityDiff.Count == 0);

		if (parityDiff.Count > 0)
			PrintDiffs(parityDiff);

		var productionDiff = SpecDiffs(SessionSpec.Default, production);

		Check("production profile differs only in ValueAreaPercent",
			productionDiff.Count == 1
			&& productionDiff[0].StartsWith("ValueAreaPercent:", StringComparison.Ordinal));

		if (productionDiff.Count > 0)
			PrintDiffs(productionDiff);

		Check("P-19 narrow threshold is the provisional 150 points",
			AIScenariosSpec.PreviousRthNarrowThresholdPoints == 150m);
		Check("narrow exception: course example 144.75 points is narrow", spec.IsNarrowPreviousSession(144.75m));
		Check("narrow exception: 150 points is narrow (limit included)", spec.IsNarrowPreviousSession(150m));
		Check("narrow exception: 150.25 points is not narrow", !spec.IsNarrowPreviousSession(150.25m));
		Check("narrow exception: 275 points is not narrow", !spec.IsNarrowPreviousSession(275m));
		Check("narrow exception: 0 points (not formed) is not narrow", !spec.IsNarrowPreviousSession(0m));
	}

	private static List<string> SpecDiffs(SessionSpec original, SessionSpec current)
	{
		var diffs = new List<string>();

		foreach (var property in typeof(SessionSpec).GetProperties(BindingFlags.Public | BindingFlags.Instance))
		{
			if (property.GetIndexParameters().Length > 0)
				continue;

			var a = SpecValueText(property.GetValue(original));
			var b = SpecValueText(property.GetValue(current));

			if (a != b)
				diffs.Add($"{property.Name}: original={a} current={b}");
		}

		return diffs;
	}

	private static string SpecValueText(object? value) => value switch
	{
		null => "<null>",
		IEnumerable sequence and not string => string.Join(",", sequence.Cast<object?>().Select(SpecValueText)),
		IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
		_ => value.ToString() ?? string.Empty
	};

	// ---------------------------------------------------------------- parity

	internal static List<Fixture> AllFixtures()
	{
		var fixtures = new List<Fixture>();

		foreach (var narrow in new[] { false, true })
		{
			foreach (var touch in new[] { TouchMode.None, TouchMode.Ph, TouchMode.Pl, TouchMode.Both })
				fixtures.Add(P18Fixture(narrow, touch));
		}

		fixtures.Add(InsideIbOtfFixture());
		fixtures.Add(FailedBreakoutInsideIbFixture());
		fixtures.Add(ProfileFixture());

		return fixtures;
	}

	private static void CheckParity(Fixture fixture)
	{
		var paritySpec = new AIScenariosSpec().Parity();
		var productionSpec = new AIScenariosSpec().Build();

		var original = new SessionEngine(SessionSpec.Default);
		var parity = new SessionEngine(paritySpec);
		var original68 = new SessionEngine(SessionSpec.Default);
		var production = new SessionEngine(productionSpec);

		var parityDiffs = new List<string>();
		var productionDiffs = new List<string>();

		for (var bar = 0; bar < fixture.Bars.Count; bar++)
		{
			var candle = fixture.Bars[bar];

			parityDiffs.AddRange(ApplyAndDiff(original, parity, SessionSpec.Default, paritySpec, candle, bar));
			productionDiffs.AddRange(ApplyAndDiff(original68, production, SessionSpec.Default, productionSpec, candle, bar));
		}

		Check($"{fixture.Name}: parity (70 %) = 0 differences on {fixture.Bars.Count} bars", parityDiffs.Count == 0);

		if (parityDiffs.Count > 0)
			PrintDiffs(parityDiffs);

		Console.WriteLine(
			$"     {fixture.Name}: 68 % vs 70 % differences observed (expected, not a parity failure) = {productionDiffs.Count}");
	}

	private static List<string> ApplyAndDiff(
		SessionEngine original,
		SessionEngine current,
		SessionSpec originalSpec,
		SessionSpec currentSpec,
		SessionCandle candle,
		int bar)
	{
		original.Apply(candle, bar);
		current.Apply(candle, bar);

		return DiffState(original.Snapshot(), originalSpec, current.Snapshot(), currentSpec);
	}

	private static List<string> DiffState(
		SessionSnapshot original,
		SessionSpec originalSpec,
		SessionSnapshot current,
		SessionSpec currentSpec)
	{
		var diffs = SnapshotDiffs(original, current);

		var originalTargets = BuildTargets(original);
		var currentTargets = BuildTargets(current);

		CompareLines(diffs, "TargetLevel", TargetLines(originalTargets), TargetLines(currentTargets));

		var originalStats = ProbabilityEngine.Build(original, originalSpec);
		var currentStats = ProbabilityEngine.Build(current, currentSpec);

		CompareLines(diffs, "CourseStat", StatLines(originalStats), StatLines(currentStats));

		var originalProjections = ProjectionEngine.Build(original, originalTargets, originalSpec);
		var currentProjections = ProjectionEngine.Build(current, currentTargets, currentSpec);

		CompareLines(diffs, "Projection", ProjectionLines(originalProjections), ProjectionLines(currentProjections));

		var originalDashboard = DashboardBuilder.Build(
			new DashboardOptions(), "NQ", original, originalTargets, originalStats, originalProjections);
		var currentDashboard = DashboardBuilder.Build(
			new DashboardOptions(), "NQ", current, currentTargets, currentStats, currentProjections);

		CompareLines(diffs, "Dashboard", DashboardLines(originalDashboard), DashboardLines(currentDashboard));

		return diffs;
	}

	private static List<TargetLevel> BuildTargets(SessionSnapshot snapshot)
	{
		var targets = TargetEngine.Build(
			Array.Empty<ManualTargetSpec>(),
			snapshot.LastClose,
			TickSize,
			snapshot.RthOpen,
			snapshot.Rth.IsFormed ? snapshot.Rth.High : null,
			snapshot.Rth.IsFormed ? snapshot.Rth.Low : null,
			TargetAnchor.RthOpen);

		targets.AddRange(TargetEngine.BuildLevels(snapshot, TickSize, targets));
		targets.AddRange(TargetEngine.BuildExtensions(snapshot, TickSize, ExtensionAnchor.BrokenExtreme, targets));

		return targets;
	}

	internal static List<string> SnapshotDiffs(SessionSnapshot original, SessionSnapshot current)
	{
		var diffs = new List<string>();

		foreach (var property in typeof(SessionSnapshot).GetProperties(BindingFlags.Public | BindingFlags.Instance))
		{
			if (property.GetIndexParameters().Length > 0)
				continue;

			var a = ObjectText(property.GetValue(original));
			var b = ObjectText(property.GetValue(current));

			if (a != b)
				diffs.Add($"SessionSnapshot.{property.Name}: original={a} current={b}");
		}

		return diffs;
	}

	private static string ObjectText(object? value) => value switch
	{
		null => "<null>",
		SessionRange range => string.Join(
			"|",
			range.Name,
			N(range.High),
			N(range.Low),
			range.StartTime.ToString("O", CultureInfo.InvariantCulture),
			range.EndTime.ToString("O", CultureInfo.InvariantCulture),
			range.StartBar.ToString(CultureInfo.InvariantCulture),
			range.EndBar.ToString(CultureInfo.InvariantCulture),
			range.IsFormed.ToString(CultureInfo.InvariantCulture),
			range.IsComplete.ToString(CultureInfo.InvariantCulture),
			N(range.Size),
			N(range.Midpoint)),
		GapInfo gap => string.Join(
			"|",
			gap.Direction.ToString(),
			N(gap.PreviousClose),
			N(gap.Open),
			N(gap.High),
			N(gap.Low),
			N(gap.Size),
			N(gap.HalfGap),
			gap.FilledFraction.ToString("G17", CultureInfo.InvariantCulture),
			gap.IsValid.ToString(CultureInfo.InvariantCulture),
			gap.HalfGapReached.ToString(CultureInfo.InvariantCulture),
			gap.Filled.ToString(CultureInfo.InvariantCulture)),
		DateTime time => time.ToString("O", CultureInfo.InvariantCulture),
		DateOnly date => date.ToString("O", CultureInfo.InvariantCulture),
		IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
		_ => value.ToString() ?? string.Empty
	};

	private static List<string> TargetLines(IReadOnlyList<TargetLevel> targets) =>
		targets.Select(target => string.Join(
			"|",
			target.Name,
			N(target.Price),
			N(target.SignedDistance),
			N(target.DistanceTicks),
			target.Method.ToString(),
			target.State.ToString(),
			target.IsReference.ToString(CultureInfo.InvariantCulture),
			target.ContextNote)).ToList();

	private static List<string> StatLines(IReadOnlyList<CourseStat> stats) =>
		stats.Select(stat => string.Join(
			"|",
			stat.Id,
			stat.Event,
			stat.Value,
			stat.State,
			stat.Tone.ToString(),
			stat.Label,
			stat.Order.ToString(CultureInfo.InvariantCulture))).ToList();

	private static List<string> ProjectionLines(IReadOnlyList<Projection> projections) =>
		projections.Select(projection => string.Join(
			"|",
			projection.SourceId,
			projection.Event,
			projection.Scenario,
			projection.Target,
			N(projection.Price),
			projection.Probability,
			projection.HasProbability.ToString(CultureInfo.InvariantCulture),
			projection.State.ToString(),
			projection.Tier.ToString(),
			projection.ActivationBar.ToString(CultureInfo.InvariantCulture),
			projection.IsUp.ToString(CultureInfo.InvariantCulture),
			projection.Note,
			projection.IsOpposite.ToString(CultureInfo.InvariantCulture))).ToList();

	private static List<string> DashboardLines(IReadOnlyList<DashboardSection> sections)
	{
		var lines = new List<string>();

		foreach (var section in sections)
		{
			lines.Add($"SECTION|{section.Title}");

			foreach (var row in section.Rows)
			{
				lines.Add(string.Join(
					"|",
					"ROW",
					row.Label,
					row.Value,
					row.Extra,
					row.Target,
					row.Note,
					row.Tone.ToString(),
					row.IsHeader.ToString(CultureInfo.InvariantCulture),
					row.ValueIsBadge.ToString(CultureInfo.InvariantCulture),
					row.BadgeText,
					row.BadgeTone.ToString(),
					row.BarFrom?.ToString("G17", CultureInfo.InvariantCulture) ?? string.Empty,
					row.BarTo?.ToString("G17", CultureInfo.InvariantCulture) ?? string.Empty));
			}
		}

		return lines;
	}

	private static void CompareLines(List<string> diffs, string kind, IReadOnlyList<string> original, IReadOnlyList<string> current)
	{
		if (original.Count != current.Count)
			diffs.Add($"{kind}: count original={original.Count} current={current.Count}");

		var count = Math.Min(original.Count, current.Count);

		for (var i = 0; i < count; i++)
		{
			if (original[i] != current[i])
				diffs.Add($"{kind}[{i}]: original={original[i]} current={current[i]}");
		}
	}

	// ------------------------------------------------- diagnostic P-18 / P-19

	private static void P18AndP19Diagnostics()
	{
		var aiSpec = new AIScenariosSpec();
		var paritySpec = aiSpec.Parity();
		var productionSpec = aiSpec.Build();

		foreach (var narrow in new[] { false, true })
		{
			foreach (var touch in new[] { TouchMode.None, TouchMode.Ph, TouchMode.Pl, TouchMode.Both })
			{
				var fixture = P18Fixture(narrow, touch);
				var originalSnapshot = LastSnapshot(SessionSpec.Default, fixture);
				var paritySnapshot = LastSnapshot(paritySpec, fixture);
				var productionSnapshot = LastSnapshot(productionSpec, fixture);

				var originalStats = ProbabilityEngine.Build(originalSnapshot, SessionSpec.Default);
				var parityStats = ProbabilityEngine.Build(paritySnapshot, paritySpec);
				var productionStats = ProbabilityEngine.Build(productionSnapshot, productionSpec);

				var p18Original = StatOrNull(originalStats, "P-18");
				var p18Parity = StatOrNull(parityStats, "P-18");
				var p18Production = StatOrNull(productionStats, "P-18");
				var expectedP18 = touch == TouchMode.None ? "PENDIENTE" : "CUMPLIDO";

				Check($"{fixture.Name}: P-18 present with state {expectedP18}",
					p18Original is not null && p18Original.State == expectedP18);
				Check($"{fixture.Name}: P-18 matches between original and parity",
					p18Original is not null && p18Parity is not null
					&& p18Original.Value == p18Parity.Value && p18Original.State == p18Parity.State);
				Check($"{fixture.Name}: P-18 matches between original and 68 % profile",
					p18Original is not null && p18Production is not null
					&& p18Original.Value == p18Production.Value && p18Original.State == p18Production.State);

				var p19Original = StatOrNull(originalStats, "P-19");
				var p19Parity = StatOrNull(parityStats, "P-19");
				var shouldHaveP19 = touch != TouchMode.None;

				Check($"{fixture.Name}: P-19 appears only after one side is tested",
					(p19Original is not null) == shouldHaveP19);

				if (p19Original is not null)
				{
					var expectedP19 = touch == TouchMode.Both ? "CUMPLIDO" : "PENDIENTE";

					Check($"{fixture.Name}: P-19 state is {expectedP19}", p19Original.State == expectedP19);
					Check($"{fixture.Name}: P-19 matches between original and parity",
						p19Parity is not null && p19Original.Value == p19Parity.Value
						&& p19Original.State == p19Parity.State);
				}

				var previousSize = originalSnapshot.PreviousRth.Size;
				var narrowActive = aiSpec.IsNarrowPreviousSession(previousSize);

				Check($"{fixture.Name}: previous RTH {N(previousSize)} pts narrow exception={narrowActive}",
					previousSize > 0m && narrowActive == narrow);

				var originalProjections = ProjectionEngine.Build(originalSnapshot, BuildTargets(originalSnapshot), SessionSpec.Default);
				var aiProjections = ProjectionEngine.Build(paritySnapshot, BuildTargets(paritySnapshot), paritySpec);

				Check($"{fixture.Name}: projections match between original and parity",
					ProjectionLines(originalProjections).SequenceEqual(ProjectionLines(aiProjections)));

				Console.WriteLine(
					$"     [P-18 diag] session={(narrow ? "narrow" : "wide")} touch={touch} prevRTH={N(previousSize)} pts"
					+ $" P-18={p18Original?.State ?? "-"} P-19={p19Original?.State ?? "-"} narrowException={narrowActive}");
			}
		}
	}

	private static CourseStat? StatOrNull(IReadOnlyList<CourseStat> stats, string id) =>
		stats.FirstOrDefault(stat => stat.Id == id);

	// ------------------------------------------ diagnostic OTF / phase in IB

	private static void OtfAndPhaseInsideIbDiagnostics()
	{
		var aiSpec = new AIScenariosSpec();
		var paritySpec = aiSpec.Parity();
		var productionSpec = aiSpec.Build();

		// 1) Consolidation inside the IB, pullback, then OTF up inside the IB, then inside bar.
		var otf = InsideIbOtfFixture();
		var step = SnapshotAt(SessionSpec.Default, otf, 5);
		var final = LastSnapshot(SessionSpec.Default, otf);
		var parityFinal = LastSnapshot(paritySpec, otf);
		var productionFinal = LastSnapshot(productionSpec, otf);

		Check("OTF inside IB: opening type is OpenDriveUp", step.OpeningType == OpeningType.OpenDriveUp);
		Check("OTF inside IB: Core marks TrendUp and OTF Up x2 while the range stays inside the IB",
			step.MarketPhase == MarketPhase.TrendUp
			&& step.OtfDirection == OtfDirection.Up
			&& step.OtfCount == 2
			&& step.Rth.High <= step.InitialBalance.High
			&& step.Rth.Low >= step.InitialBalance.Low);
		Check("OTF inside IB: final inside bar starts Balance with the two-candle range",
			final.MarketPhase == MarketPhase.Balance
			&& final.OtfDirection == OtfDirection.None
			&& final.BalanceHigh == 20199m
			&& final.BalanceLow == 20110m);
		Check("OTF inside IB: final snapshot matches parity", SnapshotDiffs(final, parityFinal).Count == 0);
		Check("OTF inside IB: final snapshot matches 68 % profile", SnapshotDiffs(final, productionFinal).Count == 0);

		Console.WriteLine(
			$"     [OTF-IB diag] step: OpeningType={step.OpeningType} OTF={step.OtfDirection}x{step.OtfCount}"
			+ $" Phase={step.MarketPhase} RTH=[{N(step.Rth.Low)},{N(step.Rth.High)}]"
			+ $" IB=[{N(step.InitialBalance.Low)},{N(step.InitialBalance.High)}]"
			+ $" NormalVariation={step.NormalVariation} DayType={step.DayType}");
		Console.WriteLine(
			$"     [OTF-IB diag] final: OpeningType={final.OpeningType} OTF={final.OtfDirection}x{final.OtfCount}"
			+ $" Phase={final.MarketPhase} Balance=[{N(final.BalanceLow ?? 0m)},{N(final.BalanceHigh ?? 0m)}]"
			+ $" NormalVariation={final.NormalVariation} DayType={final.DayType}");

		// 2) Failed breakout above the IB that closes back inside the IB.
		var failed = FailedBreakoutInsideIbFixture();
		var failedOriginal = LastSnapshot(SessionSpec.Default, failed);
		var failedParity = LastSnapshot(paritySpec, failed);
		var failedProduction = LastSnapshot(productionSpec, failed);

		Check("Failed breakout inside IB: opening type is OpenDriveUp",
			failedOriginal.OpeningType == OpeningType.OpenDriveUp);
		Check("Failed breakout inside IB: Core marks TrendDown and OTF Down x3 after the failed breakout",
			failedOriginal.MarketPhase == MarketPhase.TrendDown
			&& failedOriginal.OtfDirection == OtfDirection.Down
			&& failedOriginal.OtfCount == 3
			&& failedOriginal.Rth.High > failedOriginal.InitialBalance.High);
		Check("Failed breakout inside IB: every close stays inside the IB",
			failed.Bars.All(candle => candle.Close <= 20200m && candle.Close >= 20060m));
		Check("Failed breakout inside IB: final snapshot matches parity",
			SnapshotDiffs(failedOriginal, failedParity).Count == 0);
		Check("Failed breakout inside IB: final snapshot matches 68 % profile",
			SnapshotDiffs(failedOriginal, failedProduction).Count == 0);

		Console.WriteLine(
			$"     [OTF-IB diag] failed breakout: OpeningType={failedOriginal.OpeningType}"
			+ $" OTF={failedOriginal.OtfDirection}x{failedOriginal.OtfCount} Phase={failedOriginal.MarketPhase}"
			+ $" RTH.High={N(failedOriginal.Rth.High)} IB.High={N(failedOriginal.InitialBalance.High)}"
			+ $" NormalVariation={failedOriginal.NormalVariation} DayType={failedOriginal.DayType}");
	}

	// -------------------------------------------------------- diagnostic dump

	private static void DiagnosticModeChecks()
	{
		var fixture = P18Fixture(false, TouchMode.Both);
		var snapshot = LastSnapshot(SessionSpec.Default, fixture);
		var bar = fixture.Bars.Count - 1;
		var line = DiagnosticDump.Describe(snapshot, bar);

		Console.WriteLine($"     [diagnostic dump] {line}");

		Check("diagnostic dump: one single line", line.Length > 0 && !line.Contains('\n') && !line.Contains('\r'));
		Check("diagnostic dump: starts with bar and NY time",
			line.StartsWith(
				$"bar {bar} | NY {snapshot.NewYorkTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} | ",
				StringComparison.Ordinal));
		Check("diagnostic dump: repeats the same snapshot with the same text",
			DiagnosticDump.Describe(snapshot, bar) == line);
		Check("diagnostic dump: includes bar size, session and close",
			HasField(line, $"bar size {snapshot.BarMinutes} min")
			&& HasField(line, $"session {snapshot.PhaseLabel}")
			&& HasField(line, $"close {Px(snapshot.LastClose)}"));
		Check("diagnostic dump: includes previous range levels",
			HasField(line, $"PH {Px(snapshot.PreviousRth.IsFormed ? snapshot.PreviousRth.High : (decimal?)null)}")
			&& HasField(line, $"PL {Px(snapshot.PreviousRth.IsFormed ? snapshot.PreviousRth.Low : (decimal?)null)}")
			&& HasField(line, $"PC {Px(snapshot.PreviousClose)}"));
		Check("diagnostic dump: includes overnight and IB levels",
			HasField(line, $"ONH {Px(snapshot.Overnight.IsFormed ? snapshot.Overnight.High : (decimal?)null)}")
			&& HasField(line, $"ONL {Px(snapshot.Overnight.IsFormed ? snapshot.Overnight.Low : (decimal?)null)}")
			&& HasField(line, $"IBH {Px(snapshot.InitialBalance.IsFormed ? snapshot.InitialBalance.High : (decimal?)null)}")
			&& HasField(line, $"IBL {Px(snapshot.InitialBalance.IsFormed ? snapshot.InitialBalance.Low : (decimal?)null)}")
			&& HasField(line, $"ORBH {Px(snapshot.OpeningRange.IsFormed ? snapshot.OpeningRange.High : (decimal?)null)}")
			&& HasField(line, $"ORBL {Px(snapshot.OpeningRange.IsFormed ? snapshot.OpeningRange.Low : (decimal?)null)}"));
		Check("diagnostic dump: includes profile, RTH profile and gap levels",
			HasField(line, $"POC {Px(snapshot.Poc)}")
			&& HasField(line, $"VAH {Px(snapshot.ValueAreaHigh)}")
			&& HasField(line, $"VAL {Px(snapshot.ValueAreaLow)}")
			&& HasField(line, $"RTHPOC {Px(snapshot.RthPoc)}")
			&& HasField(line, $"RTHVAH {Px(snapshot.RthValueAreaHigh)}")
			&& HasField(line, $"RTHVAL {Px(snapshot.RthValueAreaLow)}")
			&& HasField(line, $"half gap {Px(snapshot.Gap.IsValid ? snapshot.Gap.HalfGap : (decimal?)null)}"));
		Check("diagnostic dump: includes context, OTF, phase and day type",
			HasField(line, $"opening location {snapshot.Opening}")
			&& HasField(line, $"opening type {snapshot.OpeningType}")
			&& HasField(line, $"OTF {snapshot.OtfDirection} x{snapshot.OtfCount}")
			&& HasField(line, $"market phase {snapshot.MarketPhase}")
			&& HasField(line, $"day type {snapshot.DayType}")
			&& HasField(line, $"normal variation {(snapshot.NormalVariation ? "yes" : "no")}")
			&& HasField(line, $"context reliable {(snapshot.OpeningContextReliable ? "yes" : "no")}")
			&& HasField(line, $"sessions valid {(snapshot.SessionsValid ? "yes" : "no")}"));

		var otfFixture = InsideIbOtfFixture();
		var otfStep = SnapshotAt(SessionSpec.Default, otfFixture, 5);
		var otfLine = DiagnosticDump.Describe(otfStep, 4);
		Check("diagnostic dump: OTF inside IB shows TrendUp and OTF Up x2",
			HasField(otfLine, "opening type OpenDriveUp")
			&& HasField(otfLine, "market phase TrendUp")
			&& HasField(otfLine, "OTF Up x2"));

		var emptyLine = DiagnosticDump.Describe(new SessionSnapshot(), 0);
		Check("diagnostic dump: missing data prints '-' and never invents levels",
			HasField(emptyLine, "ONH -") && HasField(emptyLine, "ONL -")
			&& HasField(emptyLine, "IBH -") && HasField(emptyLine, "IBL -")
			&& HasField(emptyLine, "PH -") && HasField(emptyLine, "PL -") && HasField(emptyLine, "PC -")
			&& HasField(emptyLine, "POC -") && HasField(emptyLine, "VAH -") && HasField(emptyLine, "VAL -")
			&& HasField(emptyLine, "gap -") && HasField(emptyLine, "half gap -")
			&& HasField(emptyLine, "balance -"));

		var tempDir = Path.Combine(Path.GetTempPath(), "ai-scenarios-tests-" + Guid.NewGuid().ToString("N"));
		var dumpPath = Path.Combine(tempDir, "nested", "dump.log");

		try
		{
			DiagnosticDumpWriter.Append(dumpPath, "first line");
			DiagnosticDumpWriter.Append(dumpPath, line);

			var bytes = File.ReadAllBytes(dumpPath);
			var written = File.ReadAllLines(dumpPath);

			Check("diagnostic writer: appends one line per bar and creates the folder",
				Directory.Exists(Path.GetDirectoryName(dumpPath))
				&& written.Length == 2
				&& written[0] == "first line"
				&& written[1] == line);
			Check("diagnostic writer: file is UTF-8 without BOM",
				!(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF));
			Check("diagnostic writer: empty path resolves to the temp folder",
				DiagnosticDumpWriter.ResolvePath("") == Path.Combine(Path.GetTempPath(), DiagnosticDumpWriter.DefaultFileName)
				&& DiagnosticDumpWriter.ResolvePath("   ") == Path.Combine(Path.GetTempPath(), DiagnosticDumpWriter.DefaultFileName));
			Check("diagnostic writer: configured path is trimmed and kept",
				DiagnosticDumpWriter.ResolvePath("  C:\\temp\\ai-scenarios.log  ") == "C:\\temp\\ai-scenarios.log");
		}
		finally
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, recursive: true);
		}
	}

	private static bool HasField(string line, string field) =>
		line.Split(new[] { " | " }, StringSplitOptions.None).Contains(field, StringComparer.Ordinal);

	private static string Px(decimal? value) =>
		value.HasValue ? value.Value.ToString("0.00", CultureInfo.InvariantCulture) : "-";

	private static string Px(decimal value) =>
		value.ToString("0.00", CultureInfo.InvariantCulture);

	// ---------------------------------------------------------------- fixtures

	private enum TouchMode
	{
		None,
		Ph,
		Pl,
		Both
	}

	private static Fixture P18Fixture(bool narrow, TouchMode touch)
	{
		var previousLow = narrow ? 20000m : 19900m;
		var previousHigh = narrow ? 20144.75m : 20175m;
		var mid = (previousHigh + previousLow) / 2m;

		var bars = new List<SessionCandle>
		{
			Candle(new DateTime(2026, 3, 10, 9, 30, 0), mid, previousHigh, previousLow, mid, 1_000m),
			Candle(new DateTime(2026, 3, 10, 15, 30, 0), mid, previousHigh, previousLow, mid, 1_000m),
			Candle(new DateTime(2026, 3, 10, 19, 0, 0), mid, mid + 2m, mid - 2m, mid, 100m),
			Candle(new DateTime(2026, 3, 11, 9, 30, 0), 20050m, 20060m, 20040m, 20050m, 100m)
		};

		if (touch is TouchMode.Ph or TouchMode.Both)
		{
			bars.Add(Candle(
				new DateTime(2026, 3, 11, 10, 0, 0),
				20100m,
				previousHigh + 1.25m,
				20080m,
				20100m,
				100m));
		}

		if (touch is TouchMode.Pl or TouchMode.Both)
		{
			var touchHour = 10;
			var touchMinute = touch == TouchMode.Both ? 30 : 0;

			bars.Add(Candle(
				new DateTime(2026, 3, 11, touchHour, touchMinute, 0),
				20020m,
				20030m,
				previousLow - 1.25m,
				20020m,
				100m));
		}

		return new Fixture($"P18-{(narrow ? "narrow" : "wide")}-{touch}", bars);
	}

	private static Fixture InsideIbOtfFixture()
	{
		var bars = new List<SessionCandle>
		{
			Candle30(9, 30, 20060m, 20140m, 20060m, 20135m),
			Candle30(10, 0, 20135m, 20200m, 20130m, 20185m),
			Candle30(10, 30, 20150m, 20180m, 20100m, 20120m),
			Candle30(11, 0, 20120m, 20195m, 20105m, 20190m),
			Candle30(11, 30, 20190m, 20199m, 20110m, 20150m),
			Candle30(12, 0, 20150m, 20190m, 20120m, 20140m),
			Candle30(12, 30, 20140m, 20150m, 20130m, 20145m)
		};

		return new Fixture("OTF-inside-IB", bars);
	}

	private static Fixture FailedBreakoutInsideIbFixture()
	{
		var bars = new List<SessionCandle>
		{
			Candle30(9, 30, 20060m, 20140m, 20060m, 20135m),
			Candle30(10, 0, 20135m, 20200m, 20130m, 20185m),
			Candle30(10, 30, 20180m, 20215m, 20175m, 20190m),
			Candle30(11, 0, 20190m, 20198m, 20170m, 20180m),
			Candle30(11, 30, 20180m, 20185m, 20150m, 20155m),
			Candle30(12, 0, 20155m, 20160m, 20150m, 20155m)
		};

		return new Fixture("IB-failed-breakout", bars);
	}

	private static Fixture ProfileFixture()
	{
		decimal[] volumes = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1];
		var levels = new List<PriceLevelVolume>(volumes.Length);

		for (var i = 0; i < volumes.Length; i++)
			levels.Add(new PriceLevelVolume(20000m + i, volumes[i]));

		var profile = new SessionCandle(
			ToBarTime(new DateTime(2026, 3, 10, 19, 0, 0)),
			20000m,
			20019m,
			20000m,
			20009m,
			volumes.Sum(),
			() => levels);

		var bars = new List<SessionCandle>
		{
			profile,
			Candle(new DateTime(2026, 3, 11, 9, 30, 0), 20010m, 20025m, 20005m, 20015m, 100m),
			Candle(new DateTime(2026, 3, 11, 10, 0, 0), 20015m, 20030m, 20010m, 20028m, 100m),
			Candle(new DateTime(2026, 3, 11, 10, 30, 0), 20028m, 20032m, 20000m, 20005m, 100m),
			Candle(new DateTime(2026, 3, 11, 11, 0, 0), 20005m, 20020m, 20000m, 20015m, 100m)
		};

		return new Fixture("Profile-OVN", bars);
	}

	internal sealed class Fixture
	{
		public Fixture(string name, List<SessionCandle> bars)
		{
			Name = name;
			Bars = bars;
		}

		public string Name { get; }
		public List<SessionCandle> Bars { get; }
	}

	// ----------------------------------------------------------------- helpers

	private static SessionSnapshot SnapshotAt(SessionSpec spec, Fixture fixture, int barCount)
	{
		var engine = new SessionEngine(spec);
		var count = Math.Min(barCount, fixture.Bars.Count);

		for (var bar = 0; bar < count; bar++)
			engine.Apply(fixture.Bars[bar], bar);

		return engine.Snapshot();
	}

	private static SessionSnapshot LastSnapshot(SessionSpec spec, Fixture fixture) =>
		SnapshotAt(spec, fixture, fixture.Bars.Count);

	private static SessionCandle Candle(
		DateTime newYorkTime,
		decimal open,
		decimal high,
		decimal low,
		decimal close,
		decimal volume) =>
		new(ToBarTime(newYorkTime), open, high, low, close, volume);

	private static SessionCandle Candle30(
		int hour,
		int minute,
		decimal open,
		decimal high,
		decimal low,
		decimal close) =>
		Candle(new DateTime(2026, 3, 11, hour, minute, 0), open, high, low, close, 100m);

	private static DateTime ToBarTime(DateTime newYorkTime)
	{
		var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
		var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(newYorkTime, DateTimeKind.Unspecified), zone);

		return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
	}

	private static string N(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);

	private static void PrintDiffs(IReadOnlyList<string> diffs)
	{
		foreach (var diff in diffs.Take(10))
			Console.WriteLine($"     DIFF {diff}");

		if (diffs.Count > 10)
			Console.WriteLine($"     ... {diffs.Count - 10} more differences");
	}

	internal static void Check(string name, bool condition)
	{
		if (condition)
		{
			_passed++;
			Console.WriteLine($"ok   {name}");

			return;
		}

		_failed++;
		Console.WriteLine($"FAIL {name}");
	}
}
