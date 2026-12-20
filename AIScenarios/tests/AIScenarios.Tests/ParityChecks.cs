extern alias Original;

using System.Collections;
using System.Globalization;
using System.Reflection;
using AIScenarios.Diagnostics;
using SessionIntelligence.Core;
using OCore = Original::SessionIntelligence.Core;

namespace AIScenarios.Tests;

/// <summary>
/// Hito 3 checks: canonical parity dump, full parity against the original dist
/// DLL (with the Original alias), expanded synthetic fixtures and the 68 % vs
/// 70 % differences report. No ATAS types are used.
/// </summary>
internal static class ParityChecks
{
	private const decimal TickSize = 0.25m;
	private const string Instrument = "NQ";

	public static void Run()
	{
		WriterChecks();
		DumpFileChecks();
		FullOriginalParityChecks();
		RetickChecks();
		CoverageChecks();
		DifferenceReport();
	}

	// ------------------------------------------------------------ writer

	private static void WriterChecks()
	{
		var fixture = RichProfileFixture();
		var snapshot = LastSnapshot(SessionSpec.Default, fixture);
		var spec = new AIScenariosSpec().Parity();
		var text = ParitySnapshotWriter.Write(snapshot, spec, fixture.Bars.Count - 1, TickSize, Instrument);

		Program.Check("parity writer: output is canonical JSON with schema and all blocks",
			text.StartsWith("{\n  \"schemaVersion\": \"ai-scenarios.parity.v1\"", StringComparison.Ordinal)
			&& text.Contains("\"snapshot\":", StringComparison.Ordinal)
			&& text.Contains("\"targets\":", StringComparison.Ordinal)
			&& text.Contains("\"probabilities\":", StringComparison.Ordinal)
			&& text.Contains("\"projections\":", StringComparison.Ordinal)
			&& text.Contains("\"dashboard\":", StringComparison.Ordinal)
			&& text.EndsWith("}", StringComparison.Ordinal));

		Program.Check("parity writer: same state gives the same text",
			ParitySnapshotWriter.Write(snapshot, spec, fixture.Bars.Count - 1, TickSize, Instrument) == text);

		var previousCulture = CultureInfo.CurrentCulture;
		var previousUiCulture = CultureInfo.CurrentUICulture;

		try
		{
			CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-ES");
			CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");

			Program.Check("parity writer: invariant text under a Spanish culture",
				ParitySnapshotWriter.Write(snapshot, spec, fixture.Bars.Count - 1, TickSize, Instrument) == text);
		}
		finally
		{
			CultureInfo.CurrentCulture = previousCulture;
			CultureInfo.CurrentUICulture = previousUiCulture;
		}

		var empty = ParitySnapshotWriter.Write(new SessionSnapshot(), spec, 0, TickSize, Instrument);

		Program.Check("parity writer: empty snapshot writes without error and keeps nulls",
			empty.Contains("\"snapshot\":", StringComparison.Ordinal)
			&& empty.Contains("\"Poc\": null", StringComparison.Ordinal)
			&& empty.Contains("\"schemaVersion\": \"ai-scenarios.parity.v1\"", StringComparison.Ordinal));
	}

	// ------------------------------------------------------ dump file

	private static void DumpFileChecks()
	{
		var fixture = RichProfileFixture();
		var snapshot = LastSnapshot(SessionSpec.Default, fixture);
		var spec = new AIScenariosSpec().Parity();
		var bar = fixture.Bars.Count - 1;
		var json = ParitySnapshotWriter.Write(snapshot, spec, bar, TickSize, Instrument);
		var tempDir = Path.Combine(Path.GetTempPath(), "ai-scenarios-tests-" + Guid.NewGuid().ToString("N"));
		var dumpPath = Path.Combine(tempDir, "nested", "parity.json");

		try
		{
			ParityDumpWriter.Write(dumpPath, json);

			var bytes = File.ReadAllBytes(dumpPath);
			var written = File.ReadAllText(dumpPath);

			Program.Check("parity dump file: creates the folder and writes the JSON with one trailing newline",
				Directory.Exists(Path.GetDirectoryName(dumpPath))
				&& written == json + "\n");
			Program.Check("parity dump file: file is UTF-8 without BOM",
				!(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF));

			var second = ParitySnapshotWriter.Write(snapshot, spec, bar, TickSize, Instrument);
			ParityDumpWriter.Write(dumpPath, second);
			Program.Check("parity dump file: overwrites with the same text for the same state",
				File.ReadAllText(dumpPath) == written);
			Program.Check("parity dump file: empty path resolves to the temp folder",
				ParityDumpWriter.ResolvePath("") == Path.Combine(Path.GetTempPath(), ParityDumpWriter.DefaultFileName)
				&& ParityDumpWriter.ResolvePath("   ") == Path.Combine(Path.GetTempPath(), ParityDumpWriter.DefaultFileName)
				&& ParityDumpWriter.ResolvePath("  C:\\temp\\ai-scenarios-parity.json  ") == "C:\\temp\\ai-scenarios-parity.json");
		}
		finally
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, recursive: true);
		}
	}

	// -------------------------------------------- original dist DLL parity

	private static void FullOriginalParityChecks()
	{
		var fixtures = AllFixtures();
		var failed = 0;

		foreach (var fixture in fixtures)
		{
			var originalSpec = OCore.SessionSpec.Default;
			var currentSpec = SessionSpec.Default;
			var originalEngine = new OCore.SessionEngine(originalSpec);
			var currentEngine = new SessionEngine(currentSpec);
			var diffs = new List<string>();

			for (var bar = 0; bar < fixture.Bars.Count; bar++)
			{
				var candle = fixture.Bars[bar];

				originalEngine.Apply(ToOriginal(candle), bar);
				currentEngine.Apply(candle, bar);

				var expected = OriginalPayload(originalEngine.Snapshot(), originalSpec, bar);
				var actual = ParitySnapshotWriter.Write(currentEngine.Snapshot(), currentSpec, bar, TickSize, Instrument);

				if (expected != actual)
					diffs.Add($"bar {bar} ({candle.Time:O}): {FirstLineDifference(expected, actual)}");
			}

			Program.Check(
				$"original DLL parity (70 %): {fixture.Name} = 0 differences on {fixture.Bars.Count} bars",
				diffs.Count == 0);

			if (diffs.Count > 0)
			{
				failed++;

				foreach (var diff in diffs.Take(3))
					Console.WriteLine($"     DIFF {diff}");
			}
		}

		Console.WriteLine(
			$"     original DLL parity: {fixtures.Count} fixtures, {fixtures.Sum(f => f.Bars.Count)} bar checks, {failed} failed fixtures");
	}

	private static void RetickChecks()
	{
		var fixture = ExpandedFixtures().First(item => item.Name == "OTF-Down");
		var originalSpec = OCore.SessionSpec.Default;
		var currentSpec = SessionSpec.Default;
		var originalEngine = new OCore.SessionEngine(originalSpec);
		var currentEngine = new SessionEngine(currentSpec);
		var diffs = new List<string>();

		for (var bar = 0; bar < fixture.Bars.Count; bar++)
		{
			originalEngine.Apply(ToOriginal(fixture.Bars[bar]), bar);
			currentEngine.Apply(fixture.Bars[bar], bar);
		}

		var last = fixture.Bars[^1];
		var retick = new SessionCandle(
			last.Time,
			last.Open,
			last.High + 5m,
			last.Low - 5m,
			last.Close - 2.5m,
			last.Volume + 25m);

		originalEngine.Apply(ToOriginal(retick), fixture.Bars.Count - 1);
		currentEngine.Apply(retick, fixture.Bars.Count - 1);

		var expected = OriginalPayload(originalEngine.Snapshot(), originalSpec, fixture.Bars.Count - 1);
		var actual = ParitySnapshotWriter.Write(currentEngine.Snapshot(), currentSpec, fixture.Bars.Count - 1, TickSize, Instrument);

		if (expected != actual)
			diffs.Add(FirstLineDifference(expected, actual));

		Program.Check("original DLL parity: retick of the current bar = 0 differences", diffs.Count == 0);

		if (diffs.Count > 0)
			Console.WriteLine($"     DIFF {diffs[0]}");

		// The engine restores the committed state, so a second identical retick
		// keeps the same snapshot (repeatable live updates).
		var firstSnapshot = ParitySnapshotWriter.Write(currentEngine.Snapshot(), currentSpec, fixture.Bars.Count - 1, TickSize, Instrument);

		originalEngine.Apply(ToOriginal(retick), fixture.Bars.Count - 1);
		currentEngine.Apply(retick, fixture.Bars.Count - 1);

		Program.Check("retick repeatability: same bar reticked twice gives the same dump",
			ParitySnapshotWriter.Write(currentEngine.Snapshot(), currentSpec, fixture.Bars.Count - 1, TickSize, Instrument) == firstSnapshot
			&& OriginalPayload(originalEngine.Snapshot(), originalSpec, fixture.Bars.Count - 1)
				== ParitySnapshotWriter.Write(currentEngine.Snapshot(), currentSpec, fixture.Bars.Count - 1, TickSize, Instrument));
	}

	private static string OriginalPayload(OCore.SessionSnapshot snapshot, OCore.SessionSpec spec, int barIndex)
	{
		var targets = OCore.TargetEngine.Build(
			Array.Empty<OCore.ManualTargetSpec>(),
			snapshot.LastClose,
			TickSize,
			snapshot.RthOpen,
			snapshot.Rth.IsFormed ? (decimal?)snapshot.Rth.High : null,
			snapshot.Rth.IsFormed ? (decimal?)snapshot.Rth.Low : null,
			OCore.TargetAnchor.RthOpen);

		targets.AddRange(OCore.TargetEngine.BuildLevels(snapshot, TickSize, targets));
		targets.AddRange(OCore.TargetEngine.BuildExtensions(snapshot, TickSize, OCore.ExtensionAnchor.BrokenExtreme, targets));

		var probabilities = OCore.ProbabilityEngine.Build(snapshot, spec);
		var projections = OCore.ProjectionEngine.Build(snapshot, targets, spec);
		var dashboard = OCore.DashboardBuilder.Build(
			new OCore.DashboardOptions(),
			Instrument,
			snapshot,
			targets,
			probabilities,
			projections);

		return ParitySnapshotWriter.Compose(snapshot, barIndex, Instrument, targets, probabilities, projections, dashboard);
	}

	private static OCore.SessionCandle ToOriginal(SessionCandle candle)
	{
		Func<IReadOnlyList<OCore.PriceLevelVolume>>? levels = null;

		var sourceLevels = candle.GetLevels();

		if (sourceLevels is not null)
		{
			levels = () => sourceLevels
				.Select(level => new OCore.PriceLevelVolume(level.Price, level.Volume))
				.ToList();
		}

		return new OCore.SessionCandle(
			candle.Time,
			candle.Open,
			candle.High,
			candle.Low,
			candle.Close,
			candle.Volume,
			levels);
	}

	// --------------------------------------------------------- coverage

	private static void CoverageChecks()
	{
		var expanded = ExpandedFixtures();
		var names = new HashSet<string>(expanded.Select(item => item.Name), StringComparer.Ordinal);

		foreach (var required in new[]
		{
			"Rollover-OVN-RTH",
			"Opening-Inside",
			"Opening-AboveRange",
			"Opening-BelowRange",
			"Opening-Closed",
			"Gap-Up-Half",
			"Gap-Down",
			"OpenDriveUp",
			"OpenDriveDown",
			"OrrUp",
			"OrrDown",
			"OpenAuction",
			"NormalVariation",
			"Balance",
			"OTF-Down",
			"Holiday",
			"Chart60m",
			"RichProfile"
		})
		{
			Program.Check($"expanded fixture present: {required}", names.Contains(required));
		}

		Program.Check("fixture Opening-Inside opens inside the previous RTH",
			LastSnapshot(SessionSpec.Default, Find(expanded, "Opening-Inside")).Opening == OpeningLocation.Inside);
		Program.Check("fixture Opening-AboveRange opens above the previous RTH",
			LastSnapshot(SessionSpec.Default, Find(expanded, "Opening-AboveRange")).Opening == OpeningLocation.AboveRange);
		Program.Check("fixture Opening-BelowRange opens below the previous RTH",
			LastSnapshot(SessionSpec.Default, Find(expanded, "Opening-BelowRange")).Opening == OpeningLocation.BelowRange);
		Program.Check("fixture Opening-Closed has no opening",
			LastSnapshot(SessionSpec.Default, Find(expanded, "Opening-Closed")).Opening == OpeningLocation.Unknown
			&& LastSnapshot(SessionSpec.Default, Find(expanded, "Opening-Closed")).Phase == SessionPhase.Closed);
		Program.Check("fixture Gap-Up-Half has an up gap and reaches the half gap",
			LastSnapshot(SessionSpec.Default, Find(expanded, "Gap-Up-Half")).Gap.Direction == GapDirection.Up
			&& LastSnapshot(SessionSpec.Default, Find(expanded, "Gap-Up-Half")).Gap.HalfGapReached);
		Program.Check("fixture Gap-Down has a down gap and reaches the half gap",
			LastSnapshot(SessionSpec.Default, Find(expanded, "Gap-Down")).Gap.Direction == GapDirection.Down
			&& LastSnapshot(SessionSpec.Default, Find(expanded, "Gap-Down")).Gap.HalfGapReached);
		Program.Check("fixture OpenDriveUp is classified as OpenDriveUp",
			LastSnapshot(SessionSpec.Default, Find(expanded, "OpenDriveUp")).OpeningType == OpeningType.OpenDriveUp);
		Program.Check("fixture OpenDriveDown is classified as OpenDriveDown",
			LastSnapshot(SessionSpec.Default, Find(expanded, "OpenDriveDown")).OpeningType == OpeningType.OpenDriveDown);
		Program.Check("fixture OrrUp is classified as OrrUp",
			LastSnapshot(SessionSpec.Default, Find(expanded, "OrrUp")).OpeningType == OpeningType.OrrUp);
		Program.Check("fixture OrrDown is classified as OrrDown",
			LastSnapshot(SessionSpec.Default, Find(expanded, "OrrDown")).OpeningType == OpeningType.OrrDown);
		Program.Check("fixture OpenAuction is classified as OpenAuction",
			LastSnapshot(SessionSpec.Default, Find(expanded, "OpenAuction")).OpeningType == OpeningType.OpenAuction);
		Program.Check("fixture NormalVariation gets DayType NormalVariation",
			LastSnapshot(SessionSpec.Default, Find(expanded, "NormalVariation")).NormalVariation);
		Program.Check("fixture Balance enters Balance phase with a two-candle range",
			LastSnapshot(SessionSpec.Default, Find(expanded, "Balance")).MarketPhase == MarketPhase.Balance
			&& LastSnapshot(SessionSpec.Default, Find(expanded, "Balance")).BalanceHigh is not null
			&& LastSnapshot(SessionSpec.Default, Find(expanded, "Balance")).BalanceLow is not null);
		Program.Check("fixture OTF-Down registers OTF Down and TrendDown",
			LastSnapshot(SessionSpec.Default, Find(expanded, "OTF-Down")).OtfDirection == OtfDirection.Down
			&& LastSnapshot(SessionSpec.Default, Find(expanded, "OTF-Down")).OtfCount >= 2
			&& LastSnapshot(SessionSpec.Default, Find(expanded, "OTF-Down")).MarketPhase == MarketPhase.TrendDown);
		Program.Check("fixture Holiday skips the early-close session as previous reference",
			LastSnapshot(SessionSpec.Default, Find(expanded, "Holiday")).PreviousRth.High == 20200m
			&& LastSnapshot(SessionSpec.Default, Find(expanded, "Holiday")).PreviousRth.Low == 20000m);
		Program.Check("fixture Chart60m reports 60-minute bars",
			LastSnapshot(SessionSpec.Default, Find(expanded, "Chart60m")).BarMinutes == 60);
		Program.Check("fixture Rollover-OVN-RTH carries overnight and previous RTH levels",
			LastSnapshot(SessionSpec.Default, Find(expanded, "Rollover-OVN-RTH")).Overnight.IsFormed
			&& LastSnapshot(SessionSpec.Default, Find(expanded, "Rollover-OVN-RTH")).PreviousRth.IsFormed
			&& LastSnapshot(SessionSpec.Default, Find(expanded, "Rollover-OVN-RTH")).Phase == SessionPhase.Rth);

		var profile = LastSnapshot(SessionSpec.Default, Find(expanded, "RichProfile"));
		Program.Check("fixture RichProfile has OVN, RTH and previous value areas",
			profile.Poc is not null && profile.RthPoc is not null && profile.PreviousPoc is not null
			&& profile.PreviousValueAreaLow is not null);
	}

	private static Program.Fixture Find(IReadOnlyList<Program.Fixture> fixtures, string name) =>
		fixtures.First(item => item.Name == name);

	// ------------------------------------------------- 68 % vs 70 % report

	private static void DifferenceReport()
	{
		Console.WriteLine();
		Console.WriteLine("== 68 % vs 70 % differences (expected, documented in docs/11-informe-diferencias-68-70.md) ==");

		var originalSpec = SessionSpec.Default; // 70 %
		var productionSpec = new AIScenariosSpec().Build(); // 68 %
		var totalDiffBars = 0;
		var allChangedFields = new HashSet<string>(StringComparer.Ordinal);
		var changedComponentsOverall = new HashSet<string>(StringComparer.Ordinal);

		foreach (var fixture in AllFixtures())
		{
			var originalEngine = new SessionEngine(originalSpec);
			var productionEngine = new SessionEngine(productionSpec);
			var changedFields = new HashSet<string>(StringComparer.Ordinal);
			var changedComponents = new HashSet<string>(StringComparer.Ordinal);
			var barsChanged = new List<int>();

			for (var bar = 0; bar < fixture.Bars.Count; bar++)
			{
				var candle = fixture.Bars[bar];

				originalEngine.Apply(candle, bar);
				productionEngine.Apply(candle, bar);

				var previous = originalEngine.Snapshot();
				var production = productionEngine.Snapshot();
				var snapshotDiffs = Program.SnapshotDiffs(previous, production);

				if (snapshotDiffs.Count > 0)
				{
					barsChanged.Add(bar);

					foreach (var diff in snapshotDiffs)
						changedFields.Add(diff.Split(':')[0]);
				}

				var componentDiffs = CompareComponents(previous, originalSpec, production, productionSpec, bar);

				foreach (var component in componentDiffs)
				{
					changedComponents.Add(component);
					changedFields.Add(component);
				}
			}

			foreach (var field in changedFields)
			{
				allChangedFields.Add(field);
				changedComponentsOverall.Add(field);
			}

			totalDiffBars += barsChanged.Count;

			if (changedFields.Count == 0)
			{
				Console.WriteLine($"     {fixture.Name}: 0 differences (68 % = 70 % on this fixture)");

				continue;
			}

			Console.WriteLine(
				$"     {fixture.Name}: bars with differences = {string.Join(",", barsChanged)}; "
				+ $"fields = {string.Join(", ", changedFields.OrderBy(name => name, StringComparer.Ordinal))}");
		}

		Console.WriteLine(
			$"     total: bars with differences = {totalDiffBars}; "
			+ $"affected fields/components = {string.Join(", ", allChangedFields.OrderBy(name => name, StringComparer.Ordinal))}");

		Program.Check("68 % vs 70 %: differences are limited to value area, profile-derived levels and projections/dashboard",
			allChangedFields.All(field =>
				field.Contains("ValueArea", StringComparison.Ordinal)
				|| field.Contains("Dashboard", StringComparison.Ordinal)
				|| field.Contains("Projection", StringComparison.Ordinal)
				|| field.Contains("TargetLevel", StringComparison.Ordinal)));

		Program.Check("68 % vs 70 %: rich synthetic profile shows at least one expected difference",
			totalDiffBars > 0);

		Program.Check("68 % vs 70 %: POC and previous close do not change",
			allChangedFields.All(field => !field.Contains("Poc", StringComparison.Ordinal) || field.Contains("ValueArea", StringComparison.Ordinal))
			&& !allChangedFields.Contains("PreviousClose"));
	}

	private static List<string> CompareComponents(
		SessionSnapshot original,
		SessionSpec originalSpec,
		SessionSnapshot production,
		SessionSpec productionSpec,
		int bar)
	{
		var changed = new List<string>();
		var originalTargets = BuildTargets(original);
		var productionTargets = BuildTargets(production);

		if (ParitySnapshotWriter.Serialize(originalTargets) != ParitySnapshotWriter.Serialize(productionTargets))
			changed.Add("TargetLevel");

		var originalStats = ProbabilityEngine.Build(original, originalSpec);
		var productionStats = ProbabilityEngine.Build(production, productionSpec);

		if (ParitySnapshotWriter.Serialize(originalStats) != ParitySnapshotWriter.Serialize(productionStats))
			changed.Add("CourseStat");

		var originalProjections = ProjectionEngine.Build(original, originalTargets, originalSpec);
		var productionProjections = ProjectionEngine.Build(production, productionTargets, productionSpec);

		if (ParitySnapshotWriter.Serialize(originalProjections) != ParitySnapshotWriter.Serialize(productionProjections))
			changed.Add("Projection");

		var originalDashboard = DashboardBuilder.Build(
			new DashboardOptions(), Instrument, original, originalTargets, originalStats, originalProjections);
		var productionDashboard = DashboardBuilder.Build(
			new DashboardOptions(), Instrument, production, productionTargets, productionStats, productionProjections);

		if (ParitySnapshotWriter.Serialize(originalDashboard) != ParitySnapshotWriter.Serialize(productionDashboard))
			changed.Add("Dashboard");

		return changed;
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

	private static string FirstLineDifference(string expected, string actual)
	{
		var expectedLines = expected.Split('\n');
		var actualLines = actual.Split('\n');
		var count = Math.Min(expectedLines.Length, actualLines.Length);

		for (var i = 0; i < count; i++)
		{
			if (expectedLines[i] != actualLines[i])
				return $"line {i + 1}: original={expectedLines[i].Trim()} current={actualLines[i].Trim()}";
		}

		return $"line count original={expectedLines.Length} current={actualLines.Length}";
	}

	// -------------------------------------------------------------- fixtures

	internal static List<Program.Fixture> AllFixtures()
	{
		var fixtures = Program.AllFixtures();
		fixtures.AddRange(ExpandedFixtures());

		return fixtures;
	}

	internal static List<Program.Fixture> ExpandedFixtures() =>
	[
		RolloverFixture(),
		OpeningLocationFixture("Opening-Inside", 20050m, OpeningLocation.Inside),
		OpeningLocationFixture("Opening-AboveRange", 20250m, OpeningLocation.AboveRange),
		OpeningLocationFixture("Opening-BelowRange", 19800m, OpeningLocation.BelowRange),
		OpeningClosedFixture(),
		GapFixture("Gap-Up-Half", 20060m, 20030m, 20090m, GapDirection.Up),
		GapFixture("Gap-Down", 19950m, 19930m, 20000m, GapDirection.Down),
		OpeningTypeFixture("OpenDriveUp", new[]
		{
			Candle30(2026, 3, 11, 9, 30, 20000m, 20155m, 20000m, 20150m),
			Candle30(2026, 3, 11, 10, 0, 20150m, 20250m, 20145m, 20240m),
			Candle30(2026, 3, 11, 10, 30, 20240m, 20260m, 20220m, 20230m)
		}),
		OpeningTypeFixture("OpenDriveDown", new[]
		{
			Candle30(2026, 3, 11, 9, 30, 20155m, 20155m, 20000m, 20005m),
			Candle30(2026, 3, 11, 10, 0, 20005m, 20010m, 19900m, 19910m),
			Candle30(2026, 3, 11, 10, 30, 19910m, 19920m, 19890m, 19900m)
		}),
		OpeningTypeFixture("OpenAuction", new[]
		{
			Candle30(2026, 3, 11, 9, 30, 20000m, 20055m, 19955m, 20020m),
			Candle30(2026, 3, 11, 10, 0, 20020m, 20060m, 19990m, 20000m),
			Candle30(2026, 3, 11, 10, 30, 20000m, 20040m, 19980m, 20010m)
		}),
		OrrFixture("OrrUp", isUp: true),
		OrrFixture("OrrDown", isUp: false),
		NormalVariationFixture(),
		BalanceFixture(),
		OtfDownFixture(),
		HolidayFixture(),
		Chart60mFixture(),
		RichProfileFixture()
	];

	private static Program.Fixture RolloverFixture()
	{
		var bars = new List<SessionCandle>();

		bars.AddRange(PrevRth(
			new DateTime(2026, 3, 10, 0, 0, 0),
			20020m,
			20175m,
			19900m,
			20050m,
			withProfile: true));

		bars.Add(Candle(new DateTime(2026, 3, 10, 19, 0, 0), 20030m, 20090m, 19980m, 20060m, 100m));
		bars.Add(Candle(new DateTime(2026, 3, 10, 20, 0, 0), 20060m, 20100m, 20020m, 20070m, 100m));
		bars.Add(Candle(new DateTime(2026, 3, 10, 21, 0, 0), 20070m, 20080m, 20000m, 20040m, 100m));

		bars.Add(Candle(new DateTime(2026, 3, 11, 9, 30, 0), 20050m, 20100m, 20010m, 20080m, 100m));
		bars.Add(Candle(new DateTime(2026, 3, 11, 10, 0, 0), 20080m, 20120m, 20060m, 20110m, 100m));
		bars.Add(Candle(new DateTime(2026, 3, 11, 10, 30, 0), 20110m, 20130m, 20090m, 20120m, 100m));
		bars.Add(Candle(new DateTime(2026, 3, 11, 11, 0, 0), 20120m, 20150m, 20100m, 20140m, 100m));

		return new Program.Fixture("Rollover-OVN-RTH", bars);
	}

	private static Program.Fixture OpeningLocationFixture(string name, decimal rthOpen, OpeningLocation expected)
	{
		var bars = PrevRth(new DateTime(2026, 3, 10, 0, 0, 0), 20020m, 20175m, 19900m, 20050m, withProfile: false);

		bars.Add(Candle(new DateTime(2026, 3, 11, 9, 30, 0), rthOpen, rthOpen + 40m, rthOpen - 20m, rthOpen + 25m, 100m));
		bars.Add(Candle(new DateTime(2026, 3, 11, 10, 0, 0), rthOpen + 25m, rthOpen + 50m, rthOpen, rthOpen + 30m, 100m));
		bars.Add(Candle(new DateTime(2026, 3, 11, 10, 30, 0), rthOpen + 30m, rthOpen + 45m, rthOpen + 10m, rthOpen + 20m, 100m));

		return new Program.Fixture(name, bars);
	}

	private static Program.Fixture OpeningClosedFixture()
	{
		var bars = PrevRth(new DateTime(2026, 3, 10, 0, 0, 0), 20020m, 20175m, 19900m, 20050m, withProfile: false);

		bars.Add(Candle(new DateTime(2026, 3, 10, 16, 30, 0), 20050m, 20100m, 20000m, 20060m, 100m));

		return new Program.Fixture("Opening-Closed", bars);
	}

	private static Program.Fixture GapFixture(string name, decimal rthOpen, decimal low, decimal high, GapDirection expected)
	{
		var bars = PrevRth(new DateTime(2026, 3, 10, 0, 0, 0), 20020m, 20175m, 19900m, 20009m, withProfile: false);

		if (expected == GapDirection.Up)
		{
			bars.Add(Candle(new DateTime(2026, 3, 11, 9, 30, 0), rthOpen, high, low, rthOpen + 15m, 100m));
			bars.Add(Candle(new DateTime(2026, 3, 11, 10, 0, 0), rthOpen + 15m, rthOpen + 30m, rthOpen + 5m, rthOpen + 20m, 100m));
		}
		else
		{
			bars.Add(Candle(new DateTime(2026, 3, 11, 9, 30, 0), rthOpen, high, low, rthOpen + 20m, 100m));
			bars.Add(Candle(new DateTime(2026, 3, 11, 10, 0, 0), rthOpen + 20m, rthOpen + 30m, rthOpen - 10m, rthOpen + 5m, 100m));
		}

		bars.Add(Candle(new DateTime(2026, 3, 11, 10, 30, 0), rthOpen + 10m, rthOpen + 25m, rthOpen - 5m, rthOpen + 15m, 100m));

		return new Program.Fixture(name, bars);
	}

	private static Program.Fixture OpeningTypeFixture(string name, SessionCandle[] dayBars)
	{
		var bars = PrevRth(new DateTime(2026, 3, 10, 0, 0, 0), 20020m, 20175m, 19900m, 20050m, withProfile: false);
		bars.AddRange(dayBars);

		return new Program.Fixture(name, bars);
	}

	private static Program.Fixture OrrFixture(string name, bool isUp)
	{
		var bars = PrevRth(new DateTime(2026, 3, 10, 0, 0, 0), 20020m, 20175m, 19900m, 20050m, withProfile: false);

		if (isUp)
		{
			bars.Add(Candle(new DateTime(2026, 3, 10, 19, 0, 0), 20030m, 20080m, 20000m, 20050m, 100m));
			bars.Add(Candle30(2026, 3, 11, 9, 30, 20010m, 20060m, 19995m, 20040m));
			bars.Add(Candle30(2026, 3, 11, 10, 0, 20040m, 20090m, 20030m, 20080m));
			bars.Add(Candle30(2026, 3, 11, 10, 30, 20080m, 20100m, 20060m, 20090m));
		}
		else
		{
			bars.Add(Candle(new DateTime(2026, 3, 10, 19, 0, 0), 20050m, 20100m, 20020m, 20040m, 100m));
			bars.Add(Candle30(2026, 3, 11, 9, 30, 20090m, 20105m, 20040m, 20060m));
			bars.Add(Candle30(2026, 3, 11, 10, 0, 20060m, 20070m, 20020m, 20030m));
			bars.Add(Candle30(2026, 3, 11, 10, 30, 20030m, 20050m, 20010m, 20020m));
		}

		return new Program.Fixture(name, bars);
	}

	private static Program.Fixture NormalVariationFixture()
	{
		var bars = PrevRth(new DateTime(2026, 3, 10, 0, 0, 0), 20020m, 20175m, 19900m, 20050m, withProfile: false);
		bars.Add(Candle30(2026, 3, 11, 9, 30, 20000m, 20125m, 20000m, 20120m));
		bars.Add(Candle30(2026, 3, 11, 10, 0, 20132m, 20140m, 20130m, 20138m));
		bars.Add(Candle30(2026, 3, 11, 10, 30, 20138m, 20150m, 20130m, 20145m));
		bars.Add(Candle30(2026, 3, 11, 11, 0, 20145m, 20160m, 20135m, 20150m));

		return new Program.Fixture("NormalVariation", bars);
	}

	private static Program.Fixture BalanceFixture()
	{
		var bars = PrevRth(new DateTime(2026, 3, 10, 0, 0, 0), 20020m, 20175m, 19900m, 20050m, withProfile: false);
		bars.Add(Candle30(2026, 3, 11, 9, 30, 20020m, 20050m, 20000m, 20040m));
		bars.Add(Candle30(2026, 3, 11, 10, 0, 20040m, 20060m, 20010m, 20050m));
		bars.Add(Candle30(2026, 3, 11, 10, 30, 20050m, 20055m, 20020m, 20030m));
		bars.Add(Candle30(2026, 3, 11, 11, 0, 20030m, 20050m, 20025m, 20045m));

		return new Program.Fixture("Balance", bars);
	}

	private static Program.Fixture OtfDownFixture()
	{
		var bars = PrevRth(new DateTime(2026, 3, 10, 0, 0, 0), 20020m, 20175m, 19900m, 20050m, withProfile: false);
		bars.Add(Candle30(2026, 3, 11, 9, 30, 20060m, 20080m, 20030m, 20035m));
		bars.Add(Candle30(2026, 3, 11, 10, 0, 20035m, 20050m, 19990m, 20000m));
		bars.Add(Candle30(2026, 3, 11, 10, 30, 20000m, 20020m, 19950m, 19960m));
		bars.Add(Candle30(2026, 3, 11, 11, 0, 19960m, 19990m, 19940m, 19980m));

		return new Program.Fixture("OTF-Down", bars);
	}

	private static Program.Fixture HolidayFixture()
	{
		var bars = new List<SessionCandle>();

		// 2026-06-30: normal session (2026-07-02 is also an early close in the calendar).
		bars.Add(Candle(new DateTime(2026, 6, 30, 9, 30, 0), 20100m, 20200m, 20000m, 20120m, 100m));
		bars.Add(Candle(new DateTime(2026, 6, 30, 10, 0, 0), 20120m, 20180m, 20060m, 20160m, 100m));
		bars.Add(Candle(new DateTime(2026, 6, 30, 10, 30, 0), 20160m, 20190m, 20100m, 20170m, 100m));
		bars.Add(Candle(new DateTime(2026, 6, 30, 15, 30, 0), 20170m, 20190m, 20110m, 20150m, 100m));

		// 2026-07-03: early close, not a reference day.
		bars.Add(Candle(new DateTime(2026, 7, 3, 9, 30, 0), 20400m, 20500m, 19950m, 20450m, 100m));
		bars.Add(Candle(new DateTime(2026, 7, 3, 10, 0, 0), 20450m, 20480m, 20300m, 20420m, 100m));
		bars.Add(Candle(new DateTime(2026, 7, 3, 10, 30, 0), 20420m, 20460m, 20350m, 20400m, 100m));

		// 2026-07-06: next normal session, previous reference must be 2026-06-30.
		bars.Add(Candle(new DateTime(2026, 7, 6, 9, 30, 0), 20150m, 20220m, 20100m, 20190m, 100m));
		bars.Add(Candle(new DateTime(2026, 7, 6, 10, 0, 0), 20190m, 20230m, 20140m, 20200m, 100m));
		bars.Add(Candle(new DateTime(2026, 7, 6, 10, 30, 0), 20200m, 20225m, 20160m, 20180m, 100m));

		return new Program.Fixture("Holiday", bars);
	}

	private static Program.Fixture Chart60mFixture()
	{
		var bars = new List<SessionCandle>
		{
			Candle(new DateTime(2026, 3, 10, 19, 0, 0), 20000m, 20060m, 19980m, 20030m, 100m)
		};

		bars.Add(Candle(new DateTime(2026, 3, 11, 9, 30, 0), 20030m, 20080m, 20000m, 20070m, 100m));
		bars.Add(Candle(new DateTime(2026, 3, 11, 10, 30, 0), 20070m, 20120m, 20050m, 20100m, 100m));
		bars.Add(Candle(new DateTime(2026, 3, 11, 11, 30, 0), 20100m, 20140m, 20080m, 20130m, 100m));
		bars.Add(Candle(new DateTime(2026, 3, 11, 12, 30, 0), 20130m, 20150m, 20100m, 20120m, 100m));
		bars.Add(Candle(new DateTime(2026, 3, 11, 13, 30, 0), 20120m, 20160m, 20110m, 20150m, 100m));

		return new Program.Fixture("Chart60m", bars);
	}

	private static Program.Fixture RichProfileFixture()
	{
		// POC 20002 (30); 68 % target 69.36 stops at 70 (20004..20002),
		// 70 % target 71.40 adds 20001. Total 102.
		var levels = new List<PriceLevelVolume>
		{
			new(20000m, 22m),
			new(20001m, 10m),
			new(20002m, 30m),
			new(20003m, 20m),
			new(20004m, 20m)
		};

		var total = levels.Sum(level => level.Volume);

		SessionCandle ProfileCandle(DateTime ny, decimal open, decimal close) =>
			new(ToBarTime(ny), open, 20004m, 20000m, close, total, () => levels);

		var bars = new List<SessionCandle>
		{
			// Previous normal RTH day with a rich profile.
			ProfileCandle(new DateTime(2026, 3, 10, 9, 30, 0), 20002m, 20003m),
			Candle(new DateTime(2026, 3, 10, 10, 0, 0), 20003m, 20004m, 20001m, 20002m, 20m),
			Candle(new DateTime(2026, 3, 10, 15, 30, 0), 20002m, 20003m, 20000m, 20003m, 20m),

			// Overnight with the same rich profile.
			ProfileCandle(new DateTime(2026, 3, 10, 19, 0, 0), 20001m, 20002m),
			Candle(new DateTime(2026, 3, 10, 20, 0, 0), 20002m, 20004m, 20000m, 20001m, 20m),

			// Current RTH with the same rich profile.
			ProfileCandle(new DateTime(2026, 3, 11, 9, 30, 0), 20002m, 20003m),
			Candle(new DateTime(2026, 3, 11, 10, 0, 0), 20003m, 20004m, 20001m, 20002m, 20m),
			Candle(new DateTime(2026, 3, 11, 10, 30, 0), 20002m, 20003m, 20000m, 20001m, 20m),
			Candle(new DateTime(2026, 3, 11, 11, 0, 0), 20001m, 20003m, 20000m, 20002m, 20m)
		};

		return new Program.Fixture("RichProfile", bars);
	}

	// --------------------------------------------------------------- helpers

	private static List<SessionCandle> PrevRth(
		DateTime day,
		decimal open,
		decimal high,
		decimal low,
		decimal close,
		bool withProfile)
	{
		var bars = new List<SessionCandle>
		{
			MakeCandle(day.AddHours(9).AddMinutes(30), open, high, low, close, 100m, withProfile),
			MakeCandle(day.AddHours(10), close, high - 10m, low + 20m, (high + low) / 2m, 100m, false),
			MakeCandle(day.AddHours(10).AddMinutes(30), (high + low) / 2m, high - 5m, low + 10m, open, 100m, false),
			MakeCandle(day.AddHours(11), open, high - 15m, low + 5m, close, 100m, false),
			MakeCandle(day.AddHours(15).AddMinutes(30), close, high - 5m, low + 5m, close, 100m, false)
		};

		return bars;
	}

	private static SessionCandle MakeCandle(
		DateTime ny,
		decimal open,
		decimal high,
		decimal low,
		decimal close,
		decimal volume,
		bool withProfile)
	{
		if (!withProfile)
			return new SessionCandle(ToBarTime(ny), open, high, low, close, volume);

		var levels = BuildProfile(low, high);

		return new SessionCandle(ToBarTime(ny), open, high, low, close, volume, () => levels);
	}

	private static IReadOnlyList<PriceLevelVolume> BuildProfile(decimal low, decimal high)
	{
		var levels = new List<PriceLevelVolume>();
		var step = 1m;

		for (var price = low; price <= high; price += step)
			levels.Add(new PriceLevelVolume(price, 5m));

		return levels;
	}

	private static SessionCandle Candle(
		DateTime newYorkTime,
		decimal open,
		decimal high,
		decimal low,
		decimal close,
		decimal volume) =>
		new(ToBarTime(newYorkTime), open, high, low, close, volume);

	private static SessionCandle Candle30(
		int year,
		int month,
		int day,
		int hour,
		int minute,
		decimal open,
		decimal high,
		decimal low,
		decimal close) =>
		Candle(new DateTime(year, month, day, hour, minute, 0), open, high, low, close, 100m);

	private static DateTime ToBarTime(DateTime newYorkTime)
	{
		var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
		var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(newYorkTime, DateTimeKind.Unspecified), zone);

		return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
	}

	private static SessionSnapshot LastSnapshot(SessionSpec spec, Program.Fixture fixture)
	{
		var engine = new SessionEngine(spec);

		for (var bar = 0; bar < fixture.Bars.Count; bar++)
			engine.Apply(fixture.Bars[bar], bar);

		return engine.Snapshot();
	}
}
