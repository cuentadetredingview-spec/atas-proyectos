using System.Text.Json;
using AIScenarios.Context;
using AIScenarios.Events;
using AIScenarios.Market;
using AIScenarios.Method;
using AIScenarios.Presentation;
using AIScenarios.Scenarios;
using SessionIntelligence.Core;

namespace AIScenarios.Tests;

/// <summary>
/// Informative Method rules of docs/05 §2.3 and §2.5: opening excess, Poor
/// High/Low, Weak High/Low and the rule of 50 % (intravela with closed-candle
/// fallback). Synthetic snapshots and 30m candles; no ATAS types.
/// </summary>
internal static class MethodChecks
{
	private const decimal Tick = 0.25m;
	private static readonly DateTime Nt = new(2026, 3, 11, 10, 0, 0);

	public static void Run()
	{
		OptionsChecks();
		ExcessChecks();
		PoorChecks();
		WeakChecks();
		ReturnsHalfChecks();
		TrackerChecks();
		MethodEngineChecks();
		IntegrationChecks();
		DeterminismChecks();
	}

	// ------------------------------------------------------------- options

	private static void OptionsChecks()
	{
		var options = new MethodOptions
		{
			ExcessMinTicks = -3,
			PoorToleranceTicks = 9,
			WeakTouchToleranceTicks = -1,
			WeakStagnationDistancePoints = 5m,
			WeakStagnationMinHours = 8,
			WeakStagnationAttempts = 1,
			ReturnsHalfRun = 9
		}.Normalized();

		Program.Check("method options: defaults stay inside the documented ranges",
			new MethodOptions().Normalized().PoorToleranceTicks == 0
			&& new MethodOptions().Normalized().WeakStagnationDistancePoints == 2m
			&& new MethodOptions().Normalized().WeakStagnationMinHours == 1
			&& new MethodOptions().Normalized().WeakStagnationAttempts == 2
			&& new MethodOptions().Normalized().ReturnsHalfRun == 3);

		Program.Check("method options: out-of-range values are clamped to docs/05 ranges",
			options.ExcessMinTicks == 0
			&& options.PoorToleranceTicks == 2
			&& options.WeakTouchToleranceTicks == 0
			&& options.WeakStagnationDistancePoints == 2m
			&& options.WeakStagnationMinHours == 3
			&& options.WeakStagnationAttempts == 2
			&& options.ReturnsHalfRun == 3);
	}

	// -------------------------------------------------------------- excess

	private static void ExcessChecks()
	{
		var bullish = ExcessAnalyzer.Analyze(
			[C(0, 100m, 100m, 99m, 99.5m), C(1, 101m, 104m, 102m, 103m)],
			OpeningType.OpenDriveUp, Tick, null);

		Program.Check("excess: bullish space between first high and second low is detected in ticks",
			bullish.Status == MethodStatus.Detected
			&& bullish.Direction == ExcessDirection.Bullish
			&& bullish.Label == "ALCISTA"
			&& bullish.SpacePoints == 2m
			&& bullish.SpaceTicks == 8m
			&& bullish.Note.Contains("EXCESO ALCISTA", StringComparison.Ordinal)
			&& bullish.IsInformative);

		var bearish = ExcessAnalyzer.Analyze(
			[C(0, 101m, 102m, 100m, 101m), C(1, 98m, 98m, 96m, 97m)],
			OpeningType.OpenDriveDown, Tick, null);

		Program.Check("excess: bearish space between first low and second high is detected",
			bearish.Status == MethodStatus.Detected
			&& bearish.Direction == ExcessDirection.Bearish
			&& bearish.Label == "BAJISTA"
			&& bearish.SpacePoints == 2m
			&& bearish.SpaceTicks == 8m);

		// Same extremes: zero ticks is Poor, never excess.
		var zero = ExcessAnalyzer.Analyze(
			[C(0, 100m, 102m, 99m, 101m), C(1, 101m, 102m, 101m, 101.5m)],
			OpeningType.OpenDriveUp, Tick, null);
		var zeroPoor = PoorHighLowAnalyzer.Analyze(
			[C(0, 100m, 102m, 99m, 101m), C(1, 101m, 102m, 101m, 101.5m)],
			Tick, null);

		Program.Check("excess: zero ticks is NOT excess and is mutually exclusive with Poor",
			zero.Status == MethodStatus.NotDetected
			&& zero.SpaceTicks == 0m
			&& zero.Note.Contains("POOR HIGH/LOW", StringComparison.Ordinal)
			&& zeroPoor.High.Detected
			&& zeroPoor.High.Price == 102m);

		var toleranceOptions = new MethodOptions { PoorToleranceTicks = 2 };
		var withinPoor = ExcessAnalyzer.Analyze(
			[C(0, 100m, 102m, 99m, 101m), C(1, 102.2m, 102.5m, 102.25m, 102.4m)],
			OpeningType.OpenDriveUp, Tick, toleranceOptions);
		var poorWithTolerance = PoorHighLowAnalyzer.Analyze(
			[C(0, 100m, 102m, 99m, 101m), C(1, 102.2m, 102.5m, 102.25m, 102.4m)],
			Tick, toleranceOptions);

		Program.Check("excess: space inside Poor tolerance is not excess and still Poor",
			withinPoor.Status == MethodStatus.NotDetected
			&& withinPoor.SpaceTicks == 1m
			&& withinPoor.Note.Contains("TOLERANCIA POOR", StringComparison.Ordinal)
			&& poorWithTolerance.High.Detected);

		var minTicks = ExcessAnalyzer.Analyze(
			[C(0, 100m, 100m, 99m, 99.5m), C(1, 101m, 103m, 100.5m, 102m)],
			OpeningType.OpenDriveUp, Tick, new MethodOptions { ExcessMinTicks = 4 });

		Program.Check("excess: configured minimum ticks is respected",
			minTicks.Status == MethodStatus.NotDetected
			&& minTicks.SpaceTicks == 2m
			&& minTicks.Note.Contains("EXCESS MIN TICKS", StringComparison.Ordinal));

		var auction = ExcessAnalyzer.Analyze(
			[C(0, 100m, 100m, 99m, 99.5m), C(1, 101m, 104m, 102m, 103m)],
			OpeningType.OpenAuction, Tick, null);
		var missing = ExcessAnalyzer.Analyze(Array.Empty<Candle30>(), OpeningType.OpenDriveUp, Tick, null);
		var noTick = ExcessAnalyzer.Analyze(
			[C(0, 100m, 100m, 99m, 99.5m), C(1, 101m, 104m, 102m, 103m)],
			OpeningType.OpenDriveUp, 0m, null);

		Program.Check("excess: missing direction, candles or tick size is UNDETERMINED",
			auction.Status == MethodStatus.Undetermined
			&& auction.Label == "INDETERMINADO"
			&& auction.Note.Contains("C-03", StringComparison.Ordinal)
			&& missing.Status == MethodStatus.Undetermined
			&& noTick.Status == MethodStatus.Undetermined);
	}

	// --------------------------------------------------------------- Poor

	private static void PoorChecks()
	{
		var equalHighs = PoorHighLowAnalyzer.Analyze(
			[C(0, 100m, 102m, 99m, 101m), C(1, 101m, 102m, 100m, 101.5m)],
			Tick, null);

		Program.Check("poor: two consecutive equal highs give POOR HIGH, not POOR LOW",
			equalHighs.Status == MethodStatus.Detected
			&& equalHighs.Label == "POOR HIGH"
			&& equalHighs.High.Detected
			&& equalHighs.High.Price == 102m
			&& equalHighs.High.CandleCount == 2
			&& equalHighs.High.StartIndex == 0
			&& equalHighs.High.EndIndex == 1
			&& !equalHighs.Low.Detected);

		var nearHighs = new[]
		{
			C(0, 100m, 102m, 99m, 101m),
			C(1, 101m, 102.25m, 100m, 101.5m)
		};
		var strict = PoorHighLowAnalyzer.Analyze(nearHighs, Tick, new MethodOptions { PoorToleranceTicks = 0 });
		var tolerant = PoorHighLowAnalyzer.Analyze(nearHighs, Tick, new MethodOptions { PoorToleranceTicks = 1 });

		Program.Check("poor: tolerance 0 rejects 1-tick difference and tolerance 1 tick accepts it",
			!strict.High.Detected && tolerant.High.Detected && tolerant.High.ToleranceTicks == 1);

		var flatLows = PoorHighLowAnalyzer.Analyze(
			[
				C(0, 100m, 102m, 99m, 101m),
				C(1, 101m, 103m, 99m, 102m),
				C(2, 102m, 104m, 99m, 103m)
			],
			Tick, null);

		Program.Check("poor: three consecutive flat lows give POOR LOW with count 3",
			flatLows.Low.Detected
			&& flatLows.Low.Price == 99m
			&& flatLows.Low.CandleCount == 3
			&& flatLows.Label == "POOR LOW");

		var nonConsecutive = PoorHighLowAnalyzer.Analyze(
			[C(0, 100m, 102m, 99m, 101m), C(1, 101m, 105m, 100m, 104m), C(2, 104m, 102m, 101m, 101.5m)],
			Tick, null);

		Program.Check("poor: equal highs separated by a different candle are not Poor",
			!nonConsecutive.High.Detected && nonConsecutive.Status == MethodStatus.NotDetected);

		var empty = PoorHighLowAnalyzer.Analyze(Array.Empty<Candle30>(), Tick, null);

		Program.Check("poor: no candles is UNDETERMINED",
			empty.Status == MethodStatus.Undetermined && empty.Label == "INDETERMINADO");
	}

	// --------------------------------------------------------------- Weak

	private static void WeakChecks()
	{
		var references = new[]
		{
			new MethodReferenceLevel { Name = "ONH", RuleId = "R-01", Price = 100m },
			new MethodReferenceLevel { Name = "ONL", RuleId = "R-01", Price = 90m }
		};

		var weakHigh = WeakHighLowAnalyzer.Analyze(
			[C(0, 99m, 100m, 98m, 98.5m)], references, Tick, null);

		Program.Check("weak: exact reaction at ONH gives WEAK HIGH",
			weakHigh.Status == MethodStatus.Detected
			&& weakHigh.Label == "WEAK HIGH"
			&& weakHigh.High.Detected
			&& weakHigh.High.Mode == WeakExtremeMode.ReferenceReaction
			&& weakHigh.High.LevelName == "ONH"
			&& weakHigh.High.LevelPrice == 100m
			&& weakHigh.High.CandleIndex == 0
			&& weakHigh.High.Note.Contains("REACCIÓN EN ONH", StringComparison.Ordinal)
			&& weakHigh.IsInformative);

		var weakLow = WeakHighLowAnalyzer.Analyze(
			[C(0, 91m, 92m, 90m, 91.5m)], references, Tick, null);

		Program.Check("weak: exact reaction at ONL gives WEAK LOW",
			weakLow.Status == MethodStatus.Detected
			&& weakLow.Label == "WEAK LOW"
			&& weakLow.Low.Detected
			&& weakLow.Low.Mode == WeakExtremeMode.ReferenceReaction
			&& weakLow.Low.LevelName == "ONL"
			&& weakLow.Low.LevelPrice == 90m);

		var near = new[] { C(0, 99m, 100.25m, 98m, 98.5m) };
		var strict = WeakHighLowAnalyzer.Analyze(near, references, Tick, new MethodOptions { WeakTouchToleranceTicks = 0 });
		var tolerant = WeakHighLowAnalyzer.Analyze(near, references, Tick, new MethodOptions { WeakTouchToleranceTicks = 1 });

		Program.Check("weak: touch tolerance 0 rejects a 1-tick distance and 1 tick accepts it",
			strict.Status == MethodStatus.NotDetected && tolerant.High.Detected);

		var noRejection = WeakHighLowAnalyzer.Analyze(
			[C(0, 99m, 100m, 98m, 100.5m)], references, Tick, null);

		Program.Check("weak: touching ONH but closing above it is not a Weak High",
			noRejection.Status == MethodStatus.NotDetected);

		var ph = new[] { new MethodReferenceLevel { Name = "PH", RuleId = "R-04", Price = 100m } };
		var twoCandles = new[]
		{
			C(0, 99.8m, 100.2m, 99.6m, 99.9m),
			C(1, 99.9m, 100.4m, 99.5m, 100.1m)
		};
		var stagnation = WeakHighLowAnalyzer.Analyze(twoCandles, ph, Tick, null);

		Program.Check("weak: stagnation 1 hour / 2 attempts within 2 points of PH gives WEAK HIGH",
			stagnation.Status == MethodStatus.Detected
			&& stagnation.High.Detected
			&& stagnation.High.Mode == WeakExtremeMode.Stagnation
			&& stagnation.High.LevelName == "PH"
			&& stagnation.High.Note.Contains("ESTANCAMIENTO", StringComparison.Ordinal)
			&& stagnation.High.Note.Contains("2 VELAS / 1 H / 2 INTENTOS", StringComparison.Ordinal));

		var strictStagnation = new MethodOptions
		{
			WeakStagnationMinHours = 3,
			WeakStagnationAttempts = 4
		};
		var notEnough = WeakHighLowAnalyzer.Analyze(twoCandles, ph, Tick, strictStagnation);
		var fourCandles = twoCandles.Concat(new[]
		{
			C(2, 100m, 100.3m, 99.6m, 100m),
			C(3, 99.9m, 100.2m, 99.7m, 99.9m)
		}).ToArray();
		var enoughAttempts = WeakHighLowAnalyzer.Analyze(fourCandles, ph, Tick, strictStagnation);

		Program.Check("weak: stagnation parameters are configurable (2 candles rejected, 4 attempts accepted)",
			notEnough.Status == MethodStatus.NotDetected
			&& enoughAttempts.High.Detected
			&& enoughAttempts.High.Mode == WeakExtremeMode.Stagnation
			&& enoughAttempts.High.Note.Contains("4 INTENTOS", StringComparison.Ordinal));

		var noReferences = WeakHighLowAnalyzer.Analyze(twoCandles, Array.Empty<MethodReferenceLevel>(), Tick, null);
		var noCandles = WeakHighLowAnalyzer.Analyze(Array.Empty<Candle30>(), ph, Tick, null);

		Program.Check("weak: without references or candles it is UNDETERMINED",
			noReferences.Status == MethodStatus.Undetermined
			&& noReferences.Note == "SIN REFERENCIAS"
			&& noCandles.Status == MethodStatus.Undetermined);
	}

	// ---------------------------------------------------------- rule of 50 %

	private static void ReturnsHalfChecks()
	{
		Program.Check("50 %: formula matches the Core (bullish, bearish and zero range)",
			ReturnsHalfAnalyzer.ReturnsHalf(C(0, 100m, 110m, 100m, 103m))
			&& !ReturnsHalfAnalyzer.ReturnsHalf(C(0, 100m, 110m, 100m, 108m))
			&& ReturnsHalfAnalyzer.ReturnsHalf(C(0, 110m, 110m, 100m, 107m))
			&& !ReturnsHalfAnalyzer.ReturnsHalf(C(0, 105m, 105m, 105m, 105m)));

		var firstCandle = ReturnsHalfAnalyzer.Analyze(
			Array.Empty<Candle30>(),
			HalfBull(0),
			hasIntradayBars: true,
			options: null);

		Program.Check("50 %: during the first 30m candle it is evaluated intravela (1 of 3, not detected)",
			firstCandle.Status == MethodStatus.NotDetected
			&& firstCandle.RunCount == 1
			&& firstCandle.Criterion == ReturnsHalfReading.IntradayCriterion
			&& firstCandle.Note.Contains("INTRAVELA", StringComparison.Ordinal));

		var intraday = ReturnsHalfAnalyzer.Analyze(
			[HalfBull(0), HalfBull(1)],
			HalfBull(2),
			hasIntradayBars: true,
			options: null);

		Program.Check("50 %: intravela watches the forming candle and detects before its close",
			intraday.Status == MethodStatus.Detected
			&& intraday.Detected
			&& intraday.RunCount == 3
			&& intraday.RequiredRun == 3
			&& intraday.Criterion == ReturnsHalfReading.IntradayCriterion
			&& intraday.Note.Contains("INTRAVELA", StringComparison.Ordinal)
			&& intraday.IsInformative);

		var fallbackNotDetected = ReturnsHalfAnalyzer.Analyze(
			[HalfBull(0), HalfBull(1)],
			null,
			hasIntradayBars: false,
			options: null);

		Program.Check("50 %: without intraday data it falls back to closed candles and says so",
			fallbackNotDetected.Status == MethodStatus.NotDetected
			&& fallbackNotDetected.RunCount == 2
			&& fallbackNotDetected.Criterion == ReturnsHalfReading.ClosedFallbackCriterion
			&& fallbackNotDetected.CriterionLabel == "FALLBACK"
			&& fallbackNotDetected.Note.Contains("VELAS_CERRADAS_FALLBACK", StringComparison.Ordinal));

		var fallbackDetected = ReturnsHalfAnalyzer.Analyze(
			[HalfBull(0), HalfBull(1), HalfBull(2)],
			HalfBull(3),
			hasIntradayBars: false,
			options: null);

		Program.Check("50 %: fallback with three closed candles detects the rule",
			fallbackDetected.Status == MethodStatus.Detected
			&& fallbackDetected.RunCount == 3
			&& fallbackDetected.Criterion == ReturnsHalfReading.ClosedFallbackCriterion);

		var broken = ReturnsHalfAnalyzer.Analyze(
			[HalfBull(0), HalfBull(1), FullBull(2)],
			HalfBull(3),
			hasIntradayBars: true,
			options: null);

		Program.Check("50 %: a candle that does not return half breaks the run",
			broken.Status == MethodStatus.NotDetected && broken.RunCount == 1);

		var requiredTwo = ReturnsHalfAnalyzer.Analyze(
			[HalfBull(0)],
			HalfBull(1),
			hasIntradayBars: true,
			options: new MethodOptions { ReturnsHalfRun = 2 });

		Program.Check("50 %: configured run of 2 is respected",
			requiredTwo.Status == MethodStatus.Detected
			&& requiredTwo.RunCount == 2
			&& requiredTwo.RequiredRun == 2);

		var empty = ReturnsHalfAnalyzer.Analyze(Array.Empty<Candle30>(), null, hasIntradayBars: true, options: null);

		Program.Check("50 %: no candles is UNDETERMINED",
			empty.Status == MethodStatus.Undetermined && empty.Label == "INDETERMINADO");
	}

	// ------------------------------------------------------------- tracker

	private static void TrackerChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var tracker = new RthCandleTracker(spec);

		tracker.Apply(0, RawBarAt(new DateTime(2026, 3, 11, 9, 30, 0), 100m, 101m, 99m, 100.5m));
		tracker.Apply(1, RawBarAt(new DateTime(2026, 3, 11, 9, 31, 0), 100.5m, 102m, 100m, 101m));

		var first = tracker.Snapshot();

		Program.Check("tracker: 1m bars build a forming 30m candle with aggregated OHLC",
			first.HasIntradayBars
			&& first.BarInterval == TimeSpan.FromMinutes(1)
			&& first.Completed.Count == 0
			&& first.Forming is { Index: 0, Open: 100m, High: 102m, Low: 99m, Close: 101m, Complete: false });

		tracker.Apply(2, RawBarAt(new DateTime(2026, 3, 11, 10, 0, 0), 101m, 103m, 100.5m, 102m));
		var second = tracker.Snapshot();

		Program.Check("tracker: at the next 30m window the first candle closes and the second starts",
			second.Completed.Count == 1
			&& second.Completed[0].Index == 0
			&& second.Completed[0].Complete
			&& second.Completed[0].Close == 101m
			&& second.Forming is { Index: 1, Open: 101m, High: 103m, Low: 100.5m, Close: 102m });

		tracker.Apply(2, RawBarAt(new DateTime(2026, 3, 11, 10, 0, 0), 101m, 104m, 100.5m, 102.5m));
		var retick = tracker.Snapshot();

		Program.Check("tracker: retick of the same bar replaces it without duplicating candles",
			retick.Completed.Count == 1
			&& retick.Forming is { High: 104m, Close: 102.5m }
			&& retick.Forming?.Index == 1);

		tracker.Apply(3, RawBarAt(new DateTime(2026, 3, 12, 9, 30, 0), 110m, 112m, 109m, 111m));
		var newDay = tracker.Snapshot();

		Program.Check("tracker: a new RTH day resets the completed candles and starts at index 0",
			newDay.Completed.Count == 0
			&& newDay.Forming is { Index: 0, Open: 110m, High: 112m, Low: 109m, Close: 111m });

		var overnightOnly = new RthCandleTracker(spec);
		overnightOnly.Apply(0, RawBarAt(new DateTime(2026, 3, 11, 9, 0, 0), 100m, 101m, 99m, 100m));
		var overnightSnapshot = overnightOnly.Snapshot();

		Program.Check("tracker: OVN bars are ignored and do not invent RTH candles",
			!overnightSnapshot.HasRthData
			&& !overnightSnapshot.IsInRth
			&& overnightSnapshot.UnavailableReason == "OVN EN CURSO: ESPERANDO APERTURA RTH");

		// 30m chart: 13 RTH candles from 09:30 to 15:30; at 16:00 RTH is closed.
		var closing = new RthCandleTracker(spec);

		for (var i = 0; i < 13; i++)
		{
			var time = new DateTime(2026, 3, 11, 9, 30, 0).AddMinutes(30 * i);
			closing.Apply(i, RawBarAt(time, 100m + i, 101m + i, 99m + i, 100.5m + i));
		}

		var beforeClose = closing.Snapshot();

		Program.Check("tracker: before 16:00 the last 30m candle is still forming and RTH is active",
			beforeClose.IsInRth
			&& beforeClose.HasRthData
			&& beforeClose.Completed.Count == 12
			&& beforeClose.Forming is { Index: 12, Complete: false, Close: 112.5m });

		closing.Apply(13, RawBarAt(new DateTime(2026, 3, 11, 16, 0, 0), 113m, 113.5m, 112.5m, 113m));
		var afterClose = closing.Snapshot();

		Program.Check("tracker: at RTH close the last 30m candle is marked complete",
			!afterClose.IsInRth
			&& !afterClose.HasRthData
			&& afterClose.Forming is null
			&& afterClose.Completed.Count == 13
			&& afterClose.Completed[^1] is { Index: 12, Complete: true, Close: 112.5m }
			&& afterClose.UnavailableReason == "RTH CERRADA: ESPERANDO APERTURA");

		closing.Apply(14, RawBarAt(new DateTime(2026, 3, 11, 18, 0, 0), 113m, 114m, 112m, 113.5m));
		var afterOvn = closing.Snapshot();

		Program.Check("tracker: during the OVN before the next open it stays outside RTH with an explicit reason",
			!afterOvn.IsInRth
			&& !afterOvn.HasRthData
			&& afterOvn.Forming is null
			&& afterOvn.Completed.Count == 13
			&& afterOvn.Completed[^1].Complete
			&& afterOvn.UnavailableReason == "OVN EN CURSO: ESPERANDO APERTURA RTH");

		var concurrent = new RthCandleTracker(spec);
		var snapshotErrors = 0;
		var applyTask = Task.Run(() =>
		{
			for (var i = 0; i < 300; i++)
				concurrent.Apply(i, RawBarAt(new DateTime(2026, 3, 11, 9, 30, 0).AddMinutes(i), 100m, 101m, 99m, 100.5m));
		});
		var snapshotTask = Task.Run(() =>
		{
			for (var i = 0; i < 300; i++)
			{
				try
				{
					_ = concurrent.Snapshot();
				}
				catch (InvalidOperationException)
				{
					Interlocked.Increment(ref snapshotErrors);
				}
			}
		});
		Task.WaitAll(applyTask, snapshotTask);

		Program.Check("tracker: Snapshot is safe while bars are applied on another thread",
			snapshotErrors == 0
			&& concurrent.Snapshot().HasRthData
			&& concurrent.Snapshot().Completed.Count == 9);

		var thirtyMinute = new RthCandleTracker(spec);
		thirtyMinute.Apply(0, RawBarAt(new DateTime(2026, 3, 11, 9, 30, 0), 100m, 101m, 99m, 100.5m));
		thirtyMinute.Apply(1, RawBarAt(new DateTime(2026, 3, 11, 10, 0, 0), 100.5m, 102m, 100m, 101m));
		var thirty = thirtyMinute.Snapshot();

		Program.Check("tracker: a 30m chart is closed-candle data (no intravela)",
			!thirty.HasIntradayBars
			&& thirty.BarInterval == TimeSpan.FromMinutes(30)
			&& thirty.Completed.Count == 1
			&& thirty.Forming?.Index == 1);
	}

	// -------------------------------------------------------- MethodEngine

	private static void MethodEngineChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var snapshot = MethodSnapshot();
		var candles = BuildMethodCandleSet();
		var reading = MethodEngine.Build(snapshot, spec, candles, Tick);

		Program.Check("method engine: opening excess is detected from the first two 30m candles",
			reading.Excess.Status == MethodStatus.Detected
			&& reading.Excess.Direction == ExcessDirection.Bullish
			&& reading.Excess.SpacePoints == 1m
			&& reading.Excess.SpaceTicks == 4m);

		Program.Check("method engine: Poor High/Low leaves 4-tick-different highs as NOT DETECTED",
			reading.PoorHighLow.Status == MethodStatus.NotDetected
			&& reading.PoorHighLow.Label == "NO");

		Program.Check("method engine: Weak High is detected at PH with real snapshot references",
			reading.WeakHighLow.Status == MethodStatus.Detected
			&& reading.WeakHighLow.High.Detected
			&& reading.WeakHighLow.High.LevelName == "PH"
			&& reading.WeakHighLow.High.LevelPrice == 20045m
			&& reading.WeakHighLow.High.Mode == WeakExtremeMode.ReferenceReaction);

		Program.Check("method engine: rule of 50 % is detected intravela with the forming candle",
			reading.ReturnsHalf.Status == MethodStatus.Detected
			&& reading.ReturnsHalf.RunCount == 3
			&& reading.ReturnsHalf.Criterion == ReturnsHalfReading.IntradayCriterion);

		Program.Check("method engine: reading is informative and cites R-12 and C-06",
			reading.IsInformative
			&& reading.Source == MethodEngine.Source
			&& reading.RuleIds.Contains("R-12")
			&& reading.RuleIds.Contains("C-06"));

		var empty = MethodEngine.Build(snapshot, spec, MethodCandleSet.Empty, Tick);

		Program.Check("method engine: without 30m RTH candles every rule is UNDETERMINED",
			empty.Excess.Status == MethodStatus.Undetermined
			&& empty.PoorHighLow.Status == MethodStatus.Undetermined
			&& empty.WeakHighLow.Status == MethodStatus.Undetermined
			&& empty.ReturnsHalf.Status == MethodStatus.Undetermined
			&& empty.Excess.Note == "SIN VELAS 30M RTH");

		var outside = MethodEngine.Build(snapshot, spec, new MethodCandleSet
		{
			IsInRth = false,
			Completed = BuildMethodCandleSet().Completed,
			UnavailableReason = "OVN EN CURSO: ESPERANDO APERTURA RTH"
		}, Tick);

		Program.Check("method engine: outside RTH every rule is UNDETERMINED with the session reason",
			outside.Excess.Status == MethodStatus.Undetermined
			&& outside.PoorHighLow.Status == MethodStatus.Undetermined
			&& outside.WeakHighLow.Status == MethodStatus.Undetermined
			&& outside.ReturnsHalf.Status == MethodStatus.Undetermined
			&& outside.Excess.Label == "INDETERMINADO"
			&& outside.Excess.Note == "OVN EN CURSO: ESPERANDO APERTURA RTH"
			&& outside.PoorHighLow.Note == "OVN EN CURSO: ESPERANDO APERTURA RTH"
			&& outside.WeakHighLow.Note == "OVN EN CURSO: ESPERANDO APERTURA RTH"
			&& outside.ReturnsHalf.Note == "OVN EN CURSO: ESPERANDO APERTURA RTH");

		var references = MethodEngine.BuildReferences(snapshot);

		Program.Check("method engine: references include ONH/ONL, PH/PL and profile levels with prices",
			references.Any(level => level.Name == "ONH" && level.Price == 20250m)
			&& references.Any(level => level.Name == "ONL" && level.Price == 19950m)
			&& references.Any(level => level.Name == "PH" && level.Price == 20045m)
			&& references.Any(level => level.Name == "PL" && level.Price == 19900m)
			&& references.Any(level => level.Name == "POC" && level.Price == 20000m)
			&& references.Any(level => level.Name == "RTH-VAH" && level.Price == 20070m)
			&& references.All(level => level.Price > 0m));
	}

	// ---------------------------------------------------------- integration

	private static void IntegrationChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var snapshot = MethodSnapshot();
		var reading = MethodEngine.Build(snapshot, spec, BuildMethodCandleSet(), Tick);
		var withoutMethod = ScenarioEngine.Build(snapshot, spec);
		var withMethod = ScenarioEngine.Build(snapshot, spec, method: reading);

		Program.Check("integration: scenarios exist for this snapshot",
			withMethod.Scenarios.Count > 0 && withMethod.Scenarios.Count == withoutMethod.Scenarios.Count);

		Program.Check("integration: informative Method rules never change scenario ids or states",
			withMethod.Scenarios.Select(scenario => scenario.Id + "|" + scenario.StateCode)
				.SequenceEqual(withoutMethod.Scenarios.Select(scenario => scenario.Id + "|" + scenario.StateCode))
			&& withMethod.Scenarios.All(scenario => scenario.State is not (ScenarioState.Confirmed or ScenarioState.EntryActive)));

		var outsideReading = MethodEngine.Build(snapshot, spec, new MethodCandleSet
		{
			IsInRth = false,
			Completed = BuildMethodCandleSet().Completed,
			UnavailableReason = "RTH CERRADA: ESPERANDO APERTURA"
		}, Tick);
		var outsideReport = ScenarioEngine.Build(snapshot, spec, method: outsideReading);
		var outsideContent = PanelModel.BuildContent(
			snapshot, spec, Tick, "MNQ",
			quality: null, ovnInput: null, ovnOptions: null, method: outsideReading);
		var outsideSection = outsideContent.Sections.First(item => item.Title == "ESCENARIOS");

		Program.Check("integration: outside RTH informative conditions are UNKNOWN with the reason and panel says INDETERMINADO",
			outsideReport.Scenarios.Count == withMethod.Scenarios.Count
			&& outsideReport.Scenarios.Select(scenario => scenario.Id + "|" + scenario.StateCode)
				.SequenceEqual(withMethod.Scenarios.Select(scenario => scenario.Id + "|" + scenario.StateCode))
			&& outsideReport.Scenarios.All(scenario => scenario.InformativeConditions.Count == 4
				&& scenario.InformativeConditions.All(condition => condition.Status == ScenarioConditionStatus.Unknown
					&& condition.Note == "RTH CERRADA: ESPERANDO APERTURA"))
			&& outsideSection.Rows.Where(row => row.Label is "EXCESO" or "POOR HIGH/LOW" or "WEAK HIGH/LOW" or "REGLA 50 %")
				.All(row => row.Value == "INDETERMINADO" && row.BadgeText == "INFO"
					&& row.Note == "RTH CERRADA: ESPERANDO APERTURA"));

		var conditions = withMethod.Scenarios[0].InformativeConditions;

		Program.Check("integration: each scenario carries four INFORMATIVE conditions",
			conditions.Count == 4
			&& conditions.All(condition => condition.Kind == ScenarioConditionKind.Informative
				&& condition.IsInformative
				&& !condition.AffectsState)
			&& conditions.Select(condition => condition.Code).SequenceEqual(new[]
			{
				"EXCESO_APERTURA", "POOR_HIGH_LOW", "WEAK_HIGH_LOW", "REGLA_50"
			}));

		Program.Check("integration: informative conditions show the real readings, never confirm",
			conditions[0].Status == ScenarioConditionStatus.Met
			&& conditions[0].Observed.Contains("ALCISTA", StringComparison.Ordinal)
			&& conditions[1].Status == ScenarioConditionStatus.NotMet
			&& conditions[2].Status == ScenarioConditionStatus.Met
			&& conditions[2].Observed.StartsWith("WEAK HIGH", StringComparison.Ordinal)
			&& conditions[3].Status == ScenarioConditionStatus.Met
			&& conditions[3].Observed.Contains("3 VELAS (INTRAVELA)", StringComparison.Ordinal)
			&& withMethod.Scenarios[0].RuleIds.Contains("R-12")
			&& withMethod.Scenarios[0].RuleIds.Contains("C-06")
			&& withMethod.Method.IsInformative);

		var content = PanelModel.BuildContent(
			snapshot, spec, Tick, "MNQ",
			quality: null, ovnInput: null, ovnOptions: null, method: reading);
		var section = content.Sections.First(item => item.Title == "ESCENARIOS");
		var excessRow = section.Rows.FirstOrDefault(row => row.Label == "EXCESO");
		var poorRow = section.Rows.FirstOrDefault(row => row.Label == "POOR HIGH/LOW");
		var weakRow = section.Rows.FirstOrDefault(row => row.Label == "WEAK HIGH/LOW");
		var halfRow = section.Rows.FirstOrDefault(row => row.Label == "REGLA 50 %");

		Program.Check("panel: ESCENARIOS shows the four Method rows marked INFO",
			excessRow is not null && excessRow.Value == "ALCISTA" && excessRow.BadgeText == "INFO"
			&& poorRow is not null && poorRow.Value == "NO" && poorRow.BadgeText == "INFO"
			&& weakRow is not null && weakRow.Value.StartsWith("WEAK HIGH", StringComparison.Ordinal) && weakRow.BadgeText == "INFO"
			&& halfRow is not null && halfRow.Value == "SÍ" && halfRow.Extra == "INTRAVELA"
				&& halfRow.BadgeText == "INFO"
			&& content.Method.Source == MethodEngine.Source);

		var flow = new OrderFlowBar(snapshot.NewYorkTime, 120m, 150m, -30m);
		var quality = DataQuality.Evaluate(snapshot, flow, snapshot.NewYorkTime);
		var contract = EventContractBuilder.Build(
			snapshot, spec, quality, flow,
			new EventTrigger { Type = EventTriggerTypes.Level, RuleIds = ["C-01"], Summary = "test" },
			sequence: 1, barIndex: 10, method: reading);
		var json = EventContractJson.WriteEvent(contract);

		using var document = JsonDocument.Parse(json);
		var root = document.RootElement;
		var scenarios = root.GetProperty("scenarios");

		Program.Check("contract: scenario JSON carries informativeConditions with kind INFORMATIVE",
			scenarios.GetArrayLength() > 0
			&& scenarios[0].GetProperty("informativeConditions").GetArrayLength() == 4
			&& scenarios[0].GetProperty("informativeConditions").EnumerateArray().All(item =>
				item.GetProperty("kind").GetString() == "INFORMATIVE")
			&& scenarios[0].GetProperty("informativeConditions")[3].GetProperty("ruleId").GetString() == "C-06"
			&& scenarios[0].GetProperty("state").GetString() is not ("CONFIRMED" or "ENTRY ACTIVE"));

		Program.Check("contract: traceability names the Method source for informative conditions",
			root.GetProperty("traceability").GetProperty("fieldSources")
				.GetProperty("scenarios.informativeConditions").GetString() == MethodEngine.Source
			&& !json.Contains("probabilidad de ganar", StringComparison.OrdinalIgnoreCase)
			&& !json.Contains("win probability", StringComparison.OrdinalIgnoreCase));
	}

	// ---------------------------------------------------------- determinism

	private static void DeterminismChecks()
	{
		var spec = new AIScenariosSpec().Build();
		var snapshot = MethodSnapshot();
		var first = MethodEngine.Build(snapshot, spec, BuildMethodCandleSet(), Tick);
		var second = MethodEngine.Build(snapshot, spec, BuildMethodCandleSet(), Tick);

		Program.Check("method: same inputs give the same reading and notes",
			first.Excess.Note == second.Excess.Note
			&& first.PoorHighLow.Note == second.PoorHighLow.Note
			&& first.WeakHighLow.Note == second.WeakHighLow.Note
			&& first.ReturnsHalf.Note == second.ReturnsHalf.Note
			&& first.Excess.Status == second.Excess.Status
			&& first.ReturnsHalf.RunCount == second.ReturnsHalf.RunCount);
	}

	// -------------------------------------------------------------- helpers

	private static Candle30 C(int index, decimal open, decimal high, decimal low, decimal close) =>
		new(index, open, high, low, close, true);

	private static Candle30 HalfBull(int index) =>
		new(index, 100m, 110m, 100m, 103m, true);

	private static Candle30 FullBull(int index) =>
		new(index, 100m, 110m, 100m, 108m, true);

	private static RawBar RawBarAt(DateTime newYork, decimal open, decimal high, decimal low, decimal close) => new()
	{
		Time = ToBarTime(newYork),
		Open = open,
		High = high,
		Low = low,
		Close = close,
		Volume = 100m
	};

	private static DateTime ToBarTime(DateTime newYorkTime)
	{
		var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
		var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(newYorkTime, DateTimeKind.Unspecified), zone);

		return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
	}

	private static SessionRange Range(string name, decimal low, decimal high, DateTime time)
	{
		var range = SessionRange.Create(name);
		range.Add(new SessionCandle(time, low, high, low, high, 100m), 0, time);
		return range;
	}

	private static SessionSnapshot MethodSnapshot()
	{
		var overnight = Range("OVN", 19950m, 20250m, Nt.AddHours(-2));
		overnight.IsComplete = true;
		var previous = Range("PREV", 19900m, 20045m, Nt.AddDays(-1));
		previous.IsComplete = true;
		var rth = Range("RTH", 20000m, 20080m, Nt);

		return new SessionSnapshot
		{
			Phase = SessionPhase.Rth,
			RthDate = new DateOnly(2026, 3, 11),
			NewYorkTime = Nt,
			LastClose = 20035m,
			SessionsValid = true,
			RthOpen = 20010m,
			Opening = OpeningLocation.Inside,
			OpeningType = OpeningType.OpenDriveUp,
			Overnight = overnight,
			PreviousRth = previous,
			Rth = rth,
			RthPoc = 20030m,
			RthValueAreaHigh = 20070m,
			RthValueAreaLow = 20020m,
			Poc = 20000m,
			ValueAreaHigh = 20030m,
			ValueAreaLow = 19970m,
			PreviousPoc = 19980m,
			PreviousValueAreaHigh = 20010m,
			PreviousValueAreaLow = 19940m,
			Gap = new GapInfo(GapDirection.Up, 19990m, 20000m, 20010m, 19990m, 20m, 0d),
			OpeningContextReliable = true,
			ImmediateReliable = true,
			ImmediateDirection = OtfDirection.Up
		};
	}

	private static MethodCandleSet BuildMethodCandleSet() => new()
	{
		IsInRth = true,
		Completed =
		[
			C(0, 20010m, 20020m, 20000m, 20015m),
			C(1, 20025m, 20044m, 20021m, 20028m),
			C(2, 20028m, 20045m, 20025m, 20030m)
		],
		Forming = new Candle30(3, 20030m, 20045m, 20025m, 20035m, false),
		HasIntradayBars = true,
		BarInterval = TimeSpan.FromMinutes(1)
	};
}
