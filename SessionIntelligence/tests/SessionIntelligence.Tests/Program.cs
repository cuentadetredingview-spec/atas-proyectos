using SessionIntelligence.Core;

namespace SessionIntelligence.Tests;

/// <summary>
/// Headless checks for the session logic. Run with
/// `dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests`.
/// Exit code 1 = a check failed.
/// </summary>
internal static class Program
{
	private static int _failed;
	private static int _passed;

	private static int Main()
	{
		OvernightRangeCrossesMidnight();
		OvernightIgnoresRthBars();
		InitialBalanceUsesFirstHourOnly();
		OpeningRangeUsesFirstThirtyMinutes();
		PreviousRthComesFromTheDayBefore();
		GapAndHalfGap();
		OpeningLocationIsClassified();
		ClosedWindowIsIgnored();
		DaylightSavingChangesTheUtcOffset();
		RecalculatingTheSameBarDoesNotDoubleCount();
		StaleBarRestartsTheDay();
		ProfileBalanceAndImbalance();
		DashboardShowsRangesAndContext();
		TimeframeWarning();
		OvernightCompletesAtRthStart();
		OvernightBreakAndReentry();
		InvalidSessionsDoNotBuildRanges();
		FiveDaySimulationIsStable();
		LiveRetickOfTheLastBarIsStable();
		FillFromBarZeroMatchesContinuousPass();
		RthValueArea();
		RthValueAreaIsNotTheOvernightProfile();
		ManualTargets();
		AutomaticLevelTargets();
		InitialBalanceExtensions();
		HalfGapEvent();
		DashboardShowsV2Blocks();
		ProbabilityStatistics();
		OpeningTypesAndContext();
		RetickInsideTheThirtyMinuteCandle();
		HolidaySessionsAreIgnored();
		MarketContextDirectRules();
		TargetProjections();
		ConditionalScenarioEngine();
		StructureIsIndependentOfChartTimeframe();
		ImmediateMovementIsSeparateFromStructure();
		ContextualIbExtensions();
		ProbabilityBarsAndSpanishDashboard();
		LabelLayoutAvoidsOverlap();
		LongHistoryPerformance();

		Console.WriteLine();
		Console.WriteLine($"passed: {_passed}, failed: {_failed}");

		return _failed == 0 ? 0 : 1;
	}

	// ------------------------------------------------------------------ checks

	private static void OvernightRangeCrossesMidnight()
	{
		var engine = Engine();
		var bar = 0;

		// 18:00 to 18:14 New York: the overnight has already started.
		foreach (var ny in Minutes(new DateTime(2026, 3, 10, 18, 0, 0), 15))
			Feed(engine, bar++, ny, 20_000m, 20_001m, 19_999m);

		Feed(engine, bar++, new DateTime(2026, 3, 11, 2, 0, 0), 20_010m, 20_060m, 20_005m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 8, 0, 0), 19_990m, 19_995m, 19_940m);

		var snapshot = engine.Snapshot();

		Check("overnight high", snapshot.Overnight.High == 20_060m);
		Check("overnight low", snapshot.Overnight.Low == 19_940m);
		Check("overnight size", snapshot.Overnight.Size == 120m);
		Check("overnight phase", snapshot.Phase == SessionPhase.Overnight);
		Check("overnight not complete before 09:30", !snapshot.Overnight.IsComplete);
		Check("overnight size class normal", snapshot.OvernightSizeClass == RangeSizeClass.Normal);
	}

	private static void OvernightIgnoresRthBars()
	{
		var engine = Engine();
		var bar = 0;

		Feed(engine, bar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_000m, 20_010m, 19_990m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 45, 0), 20_000m, 20_100m, 19_900m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 10, 45, 0), 20_000m, 20_200m, 19_800m);

		var snapshot = engine.Snapshot();

		Check("rth bars do not change the overnight", snapshot.Overnight.High == 20_010m);
		Check("rth high", snapshot.Rth.High == 20_200m);
	}

	private static void InitialBalanceUsesFirstHourOnly()
	{
		var engine = Engine();
		var bar = 0;

		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_050m, 19_960m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 10, 15, 0), 20_000m, 20_120m, 19_950m);

		var before = engine.Snapshot();

		Check("ib not complete before 10:30", !before.InitialBalance.IsComplete);
		Check("ib high in window", before.InitialBalance.High == 20_120m);

		Feed(engine, bar++, new DateTime(2026, 3, 11, 11, 0, 0), 20_000m, 20_300m, 19_700m);

		var after = engine.Snapshot();

		Check("ib complete after 10:30", after.InitialBalance.IsComplete);
		Check("ib ignores bars after the first hour", after.InitialBalance.High == 20_120m);
		Check("ib low", after.InitialBalance.Low == 19_950m);
		Check("rth keeps the late high", after.Rth.High == 20_300m);
	}

	private static void OpeningRangeUsesFirstThirtyMinutes()
	{
		var engine = Engine();
		var bar = 0;

		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_020m, 19_980m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 50, 0), 20_000m, 20_040m, 19_960m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 10, 10, 0), 20_000m, 20_080m, 19_900m);

		var snapshot = engine.Snapshot();

		Check("orb high stops at 10:00", snapshot.OpeningRange.High == 20_040m);
		Check("orb low stops at 10:00", snapshot.OpeningRange.Low == 19_960m);
		Check("orb is complete", snapshot.OpeningRange.IsComplete);
		Check("orb stays separate from the ib", snapshot.InitialBalance.High == 20_080m);
	}

	private static void PreviousRthComesFromTheDayBefore()
	{
		var engine = Engine();
		var bar = 0;

		Feed(engine, bar++, new DateTime(2026, 3, 10, 18, 0, 0), 19_900m, 19_950m, 19_890m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 31, 0), 19_950m, 20_000m, 19_900m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 15, 59, 0), 20_050m, 20_150m, 20_050m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 18, 5, 0), 20_100m, 20_110m, 20_090m);

		var snapshot = engine.Snapshot();

		Check("previous rth high", snapshot.PreviousRth.High == 20_150m);
		Check("previous rth low", snapshot.PreviousRth.Low == 19_900m);
		Check("previous close is the last rth close", snapshot.PreviousClose == 20_050m);
	}

	private static void GapAndHalfGap()
	{
		var engine = Engine();
		var bar = 0;

		// Previous RTH: closes at 20,000.
		Feed(engine, bar++, new DateTime(2026, 3, 10, 9, 31, 0), 20_000m, 20_050m, 19_950m);
		// New RTH opens 60 points above that close.
		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_060m, 20_062m, 20_059m);

		var gap = engine.Snapshot().Gap;

		Check("gap direction up", gap.Direction == GapDirection.Up);
		Check("gap size", gap.Size == 60m);
		Check("gap high is the open", gap.High == 20_060m);
		Check("gap low is the previous close", gap.Low == 20_000m);
		Check("half gap", gap.HalfGap == 20_030m);
		Check("gap barely filled", gap.FilledFraction < 0.05);

		Feed(engine, bar++, new DateTime(2026, 3, 11, 11, 0, 0), 20_045m, 20_046m, 20_030m);

		var filled = engine.Snapshot().Gap;

		Check("gap half filled after reaching half gap", Math.Abs(filled.FilledFraction - 0.5) < 0.02);
	}

	private static void OpeningLocationIsClassified()
	{
		Check("open inside previous range", FeedTwoDays(20_000m).Opening == OpeningLocation.Inside);
		Check("open above previous range", FeedTwoDays(20_400m).Opening == OpeningLocation.AboveRange);
		Check("open below previous range", FeedTwoDays(19_600m).Opening == OpeningLocation.BelowRange);
	}

	private static void ClosedWindowIsIgnored()
	{
		var engine = Engine();
		var bar = 0;

		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 45, 0), 20_000m, 20_050m, 19_950m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 16, 30, 0), 20_000m, 21_000m, 19_000m);

		var snapshot = engine.Snapshot();

		Check("closed window phase", snapshot.Phase == SessionPhase.Closed);
		Check("closed window does not change the rth high", snapshot.Rth.High == 20_050m);
	}

	private static void DaylightSavingChangesTheUtcOffset()
	{
		// January: New York is UTC-5, so 09:31 NY = 14:31 UTC.
		var winter = Engine();
		winter.Apply(Bar(Utc(2026, 1, 15, 14, 31), 20_000m, 20_010m, 19_990m), 0);

		var winterSnapshot = winter.Snapshot();

		Check("winter bar is rth", winterSnapshot.Phase == SessionPhase.Rth);
		Check("winter rth date", winterSnapshot.RthDate == new DateOnly(2026, 1, 15));

		// July: New York is UTC-4, so 09:31 NY = 13:31 UTC.
		var summer = Engine();
		summer.Apply(Bar(Utc(2026, 7, 15, 13, 31), 20_000m, 20_010m, 19_990m), 0);

		var summerSnapshot = summer.Snapshot();

		Check("summer bar is rth", summerSnapshot.Phase == SessionPhase.Rth);
		Check("summer rth date", summerSnapshot.RthDate == new DateOnly(2026, 7, 15));

		// 13:31 UTC in winter is 08:31 New York: still overnight.
		var control = Engine();
		control.Apply(Bar(Utc(2026, 1, 15, 13, 31), 20_000m, 20_010m, 19_990m), 0);

		Check("winter utc 13:31 is still overnight", control.Snapshot().Phase == SessionPhase.Overnight);
	}

	private static void RecalculatingTheSameBarDoesNotDoubleCount()
	{
		var engine = Engine();
		var candle = Bar(ToBarTime(new DateTime(2026, 3, 11, 9, 31, 0)), 20_000m, 20_050m, 19_950m);

		engine.Apply(candle, 0);
		var once = engine.Snapshot();

		engine.Apply(candle, 0);
		engine.Apply(candle, 0);
		var many = engine.Snapshot();

		Check("same bar recalculated keeps the session", once.Phase == SessionPhase.Rth);

		Check("same bar recalculated keeps the high", once.Rth.High == many.Rth.High);
		Check("same bar recalculated keeps the low", once.Rth.Low == many.Rth.Low);
		Check("same bar recalculated keeps the size", once.Rth.Size == many.Rth.Size);
	}

	private static void StaleBarRestartsTheDay()
	{
		var engine = Engine();

		Feed(engine, 10, new DateTime(2026, 3, 11, 10, 0, 0), 20_000m, 20_100m, 19_900m);
		Check("day has data", engine.Snapshot().Rth.IsFormed);

		// A recalculation starts at bar 0 again.
		Feed(engine, 0, new DateTime(2026, 3, 11, 9, 31, 0), 20_000m, 20_010m, 19_990m);

		Check("restart clears the old high", engine.Snapshot().Rth.High == 20_010m);
	}

	private static void ProfileBalanceAndImbalance()
	{
		// D profile: volume spread over the whole range, a little heavier in the middle.
		var balanced = Engine();

		balanced.Apply(OvernightProfile(20_000m, 10m, 100m, 110m, 120m, 130m, 140m, 140m, 130m, 120m, 110m, 100m), 0);
		Feed(balanced, 1, new DateTime(2026, 3, 11, 9, 31, 0), 20_050m, 20_060m, 20_040m);

		var balanceSnapshot = balanced.Snapshot();

		Check("D profile is balance", balanceSnapshot.OvernightShape == ProfileShape.Balance);
		Check("poc is inside the overnight range",
			balanceSnapshot.Poc is > 20_000m and < 20_090m);

		// P profile: nearly all the volume in the top of the range.
		var bullish = Engine();

		bullish.Apply(OvernightProfile(20_000m, 10m, 20m, 20m, 20m, 20m, 20m, 20m, 20m, 800m, 800m, 800m), 0);
		Feed(bullish, 1, new DateTime(2026, 3, 11, 9, 31, 0), 20_090m, 20_100m, 20_080m);

		Check("P profile is bullish imbalance",
			bullish.Snapshot().OvernightShape == ProfileShape.ImbalanceBullish);

		// b profile: the volume sits in the bottom of the range.
		var bearish = Engine();

		bearish.Apply(OvernightProfile(20_000m, 10m, 800m, 800m, 800m, 20m, 20m, 20m, 20m, 20m, 20m, 20m), 0);
		Feed(bearish, 1, new DateTime(2026, 3, 11, 9, 31, 0), 20_010m, 20_020m, 20_000m);

		Check("b profile is bearish imbalance",
			bearish.Snapshot().OvernightShape == ProfileShape.ImbalanceBearish);
	}

	private static void DashboardShowsRangesAndContext()
	{
		var engine = Engine();
		var bar = 0;

		Feed(engine, bar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_000m, 20_010m, 19_990m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_005m, 20_015m, 19_995m);

		var sections = DashboardBuilder.Build(new DashboardOptions(), "NQ", engine.Snapshot());
		var labels = sections.SelectMany(s => s.Rows).Select(r => r.Label).ToList();
		var values = sections.SelectMany(s => s.Rows).Select(r => r.Value).ToList();

		var titles = sections.Select(section => section.Title).ToList();

		Check(
			"dashboard has the three v1 blocks",
			titles.Contains("ESTADO DEL MERCADO") && titles.Contains("RANGOS DE SESIÓN") && titles.Contains("CONTEXTO DE MERCADO"));
		Check("dashboard shows the overnight row", labels.Contains("ONH / ONL"));
		Check("dashboard shows the instrument", values.Contains("NQ"));
		Check("dashboard shows the opening location", labels.Contains("UBICACIÓN APERTURA"));
		Check("dashboard does not invent a phase", values.Contains("INDETERMINADO"));
		Check("dashboard does not show the current price", !labels.Contains("PRECIO") && !labels.Contains("PRICE"));

		var hidden = DashboardBuilder.Build(
			new DashboardOptions { ShowStatus = false, ShowRanges = true, ShowContext = false },
			"MNQ",
			engine.Snapshot());

		Check("dashboard blocks can be hidden", hidden.Count == 1);
	}

	private static void TimeframeWarning()
	{
		var engine = Engine();
		var bar = 0;

		for (var i = 0; i < 40; i++)
			Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 30, 0).AddHours(i), 20_000m, 20_010m, 19_990m);

		var snapshot = engine.Snapshot();

		Check("hourly bars are reported", snapshot.BarMinutes == 60);
		Check("orb is flagged unreliable on hourly bars", !snapshot.OpeningRangeReliable);
	}

	private static void OvernightCompletesAtRthStart()
	{
		var engine = Engine();
		var bar = 0;

		Feed(engine, bar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_000m, 20_010m, 19_990m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 8, 0, 0), 20_000m, 20_020m, 19_980m);

		Check("overnight not complete while RTH has not started", !engine.Snapshot().Overnight.IsComplete);

		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_000m, 20_015m, 19_995m);

		Check("overnight complete when RTH starts", engine.Snapshot().Overnight.IsComplete);
	}

	private static void InvalidSessionsDoNotBuildRanges()
	{
		var spec = SessionSpec.Default;
		spec.RthStart = new TimeSpan(10, 0, 0);
		spec.RthEnd = new TimeSpan(9, 0, 0);

		Check("invalid sessions are detected", !spec.HasValidSessions);

		var engine = new SessionEngine(spec);
		var threw = false;

		try
		{
			Feed(engine, 0, new DateTime(2026, 3, 11, 9, 31, 0), 20_000m, 20_010m, 19_990m);
		}
		catch (Exception)
		{
			threw = true;
		}

		Check("invalid sessions do not throw", !threw);
		Check("invalid sessions build no range", !engine.Snapshot().Rth.IsFormed);
		Check("invalid sessions are reported to the snapshot", !engine.Snapshot().SessionsValid);

		var warnings = DashboardBuilder.Build(new DashboardOptions(), "NQ", engine.Snapshot())
			.SelectMany(section => section.Rows)
			.Any(row => row.Value == "REVISAR HORARIO DE SESIÓN");

		Check("invalid sessions warn on the dashboard", warnings);
	}

	private static void OvernightBreakAndReentry()
	{
		var engine = Engine();
		var bar = 0;

		Feed(engine, bar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_000m, 20_010m, 19_990m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 8, 0, 0), 20_000m, 20_005m, 19_995m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_000m, 20_005m, 19_995m);

		var inside = engine.Snapshot();

		Check("no break while price stays inside", !inside.BrokeAboveOvernight && !inside.BrokeBelowOvernight);

		// Close above the overnight high.
		Feed(engine, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_040m, 20_045m, 20_035m);

		var broken = engine.Snapshot();

		Check("break above the overnight high", broken.BrokeAboveOvernight);
		Check("break has no re-entry yet", !broken.ReenteredOvernight);
		Check("no break below the overnight low", !broken.BrokeBelowOvernight);

		// Close back inside the range.
		Feed(engine, bar++, new DateTime(2026, 3, 11, 10, 5, 0), 19_998m, 20_002m, 19_994m);

		var reentered = engine.Snapshot();

		Check("re-entry after the break", reentered.ReenteredOvernight);
		Check("the break stays recorded", reentered.BrokeAboveOvernight);

		var rows = DashboardBuilder.Build(new DashboardOptions(), "NQ", reentered)
			.SelectMany(section => section.Rows)
			.Select(row => row.Label)
			.ToList();

		Check("dashboard shows the overnight break", rows.Contains("RUPTURA OVN"));
		Check("dashboard shows the overnight re-entry", rows.Contains("REINGRESO OVN"));
	}

	/// <summary>
	/// Five full session days of one-minute bars. Checks the invariants that a
	/// wrong state reset would break: previous day, gap, ranges and phase.
	/// </summary>
	private static void FiveDaySimulationIsStable()
	{
		var engine = Engine();
		var bar = 0;
		var price = 20_000m;
		var previousHigh = 0m;
		var previousLow = 0m;

		for (var day = 9; day <= 13; day++)
		{
			var date = new DateTime(2026, 3, day, 0, 0, 0);
			var overnightHigh = decimal.MinValue;
			var overnightLow = decimal.MaxValue;
			var firstOvernight = true;

			foreach (var time in SessionMinutes(date, overnight: true))
			{
				price = NextPrice(price, bar);
				var high = price + 5m;
				var low = price - 5m;

				overnightHigh = Math.Max(overnightHigh, high);
				overnightLow = Math.Min(overnightLow, low);
				Feed(engine, bar++, time, price, high, low);

				if (firstOvernight && day > 9)
				{
					var flipped = engine.Snapshot();

					Check($"day {day}: previous day closed its rth", flipped.PreviousRth.IsComplete);
					Check($"day {day}: previous close is set", flipped.PreviousClose > 0m);
				}

				firstOvernight = false;
			}

			var firstRth = true;

			foreach (var time in SessionMinutes(date, overnight: false))
			{
				price = NextPrice(price, bar);
				Feed(engine, bar++, time, price, price + 5m, price - 5m);

				if (!firstRth)
					continue;

				firstRth = false;
				var start = engine.Snapshot();

				Check($"day {day}: overnight high from the bars",
					Math.Abs(start.Overnight.High - overnightHigh) < 0.0001m);
				Check($"day {day}: overnight low from the bars",
					Math.Abs(start.Overnight.Low - overnightLow) < 0.0001m);
				Check($"day {day}: overnight complete at the open", start.Overnight.IsComplete);

				if (day > 9)
				{
					Check($"day {day}: previous high is yesterday's high",
						Math.Abs(start.PreviousRth.High - previousHigh) < 0.0001m);
					Check($"day {day}: previous low is yesterday's low",
						Math.Abs(start.PreviousRth.Low - previousLow) < 0.0001m);
					Check($"day {day}: gap points to the open side",
						start.Gap.Direction == (start.RthOpen > start.PreviousClose
							? GapDirection.Up
							: start.RthOpen < start.PreviousClose ? GapDirection.Down : GapDirection.None));
				}
			}

			var end = engine.Snapshot();

			previousHigh = end.Rth.High;
			previousLow = end.Rth.Low;

			Check($"day {day}: ib is complete at the close", end.InitialBalance.IsComplete);
			Check($"day {day}: overnight has breaks tracked", end.Overnight.IsComplete);
			Check($"day {day}: phase at 15:59 is rth", end.Phase == SessionPhase.Rth);
			Check($"day {day}: rth high is above the low", end.Rth.High >= end.Rth.Low);
		}
	}

	/// <summary>A live chart recalculates the unfinished bar many times.</summary>
	private static void LiveRetickOfTheLastBarIsStable()
	{
		var engine = Engine();
		var bar = 0;

		foreach (var time in SessionMinutes(new DateTime(2026, 3, 11, 0, 0, 0), overnight: true))
			Feed(engine, bar++, time, 20_000m, 20_005m, 19_995m);

		Feed(engine, bar, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_040m, 19_960m);
		var first = engine.Snapshot();

		// Same bar, growing high and low, like a live tick stream.
		engine.Apply(Bar(ToBarTime(new DateTime(2026, 3, 11, 9, 30, 0)), 20_000m, 20_050m, 19_950m), bar);
		var second = engine.Snapshot();

		Check("live retick grows the high", second.Rth.High == 20_050m);
		Check("live retick keeps the ib open", !second.InitialBalance.IsComplete);
		Check("live retick does not change the opening bar", second.Rth.StartBar == first.Rth.StartBar);
		Check("live retick keeps the overnight high", second.Overnight.High == first.Overnight.High);
	}

	/// <summary>
	/// The OnCalculate fix rebuilds the engine from bar 0 when a bar cannot be
	/// read. A new engine fed from bar 0 must reach the same snapshot as one
	/// continuous pass over the same bars. Two full session days, checked at
	/// several points, plus a pass with unreadable bars and a live retick.
	/// </summary>
	private static void FillFromBarZeroMatchesContinuousPass()
	{
		var bars = new List<SessionCandle>();
		var price = 20_000m;

		for (var day = 10; day <= 11; day++)
		{
			var date = new DateTime(2026, 3, day, 0, 0, 0);

			foreach (var overnight in new[] { true, false })
			{
				foreach (var time in SessionMinutes(date, overnight))
				{
					price = NextPrice(price, bars.Count);
					bars.Add(Bar(ToBarTime(time), price, price + 5m, price - 5m));
				}
			}
		}

		var step = Math.Max(1, bars.Count / 32);
		var points = new List<int>();

		for (var point = step - 1; point < bars.Count; point += step)
			points.Add(point);

		// Continuous pass: one engine, bars 0..N in order.
		var continuous = Engine();
		var expected = new Dictionary<int, SessionSnapshot>();
		var targets = new HashSet<int>(points);

		for (var index = 0; index < bars.Count; index++)
		{
			continuous.Apply(bars[index], index);

			if (targets.Contains(index))
				expected[index] = continuous.Snapshot();
		}

		// Fill pass: a new engine fed from bar 0 up to each point, the same way
		// Rebuild(bar) feeds bars 0..bar-1 and then the bar in progress.
		var mismatches = 0;

		foreach (var point in points)
		{
			var filled = Engine();

			for (var index = 0; index <= point; index++)
				filled.Apply(bars[index], index);

			if (!SameSnapshot(expected[point], filled.Snapshot()))
				mismatches++;
		}

		Check($"fill from bar 0 matches the continuous pass at {points.Count} points", mismatches == 0);

		// Live retick of the last bar after a fill.
		var lastPoint = bars.Count - 1;

		continuous.Apply(bars[lastPoint], lastPoint);

		var retick = Engine();

		for (var index = 0; index <= lastPoint; index++)
			retick.Apply(bars[index], index);

		retick.Apply(bars[lastPoint], lastPoint);

		Check("fill keeps a live retick of the last bar equal to the continuous pass",
			SameSnapshot(continuous.Snapshot(), retick.Snapshot()));

		// A bar that cannot be read is skipped in the fill, as Rebuild does.
		// The same skipped bars in both passes must still give equal snapshots.
		static bool Readable(int index) => index % 37 != 5;

		var openBars = new List<int>();

		for (var index = 0; index < bars.Count; index++)
		{
			if (Readable(index))
				openBars.Add(index);
		}

		var skippedPoints = new List<int>();

		for (var i = step - 1; i < openBars.Count; i += step)
			skippedPoints.Add(openBars[i]);

		var skippedTargets = new HashSet<int>(skippedPoints);
		var skippedContinuous = Engine();
		var skippedExpected = new Dictionary<int, SessionSnapshot>();

		foreach (var index in openBars)
		{
			skippedContinuous.Apply(bars[index], index);

			if (skippedTargets.Contains(index))
				skippedExpected[index] = skippedContinuous.Snapshot();
		}

		var skippedMismatches = 0;
		var threw = false;

		foreach (var point in skippedPoints)
		{
			var filled = Engine();

			try
			{
				foreach (var index in openBars)
				{
					if (index > point)
						break;

					filled.Apply(bars[index], index);
				}
			}
			catch (Exception)
			{
				threw = true;
				continue;
			}

			if (!SameSnapshot(skippedExpected[point], filled.Snapshot()))
				skippedMismatches++;
		}

		Check("fill skips unreadable bars without throwing", !threw);
		Check("fill with unreadable bars matches the same skipped continuous pass",
			skippedMismatches == 0);
	}

	private static bool SameSnapshot(SessionSnapshot a, SessionSnapshot b) =>
		a.RthDate == b.RthDate
		&& a.Phase == b.Phase
		&& a.Overnight.High == b.Overnight.High
		&& a.Overnight.Low == b.Overnight.Low
		&& a.Overnight.IsFormed == b.Overnight.IsFormed
		&& a.Overnight.IsComplete == b.Overnight.IsComplete
		&& a.OpeningRange.High == b.OpeningRange.High
		&& a.OpeningRange.Low == b.OpeningRange.Low
		&& a.OpeningRange.IsFormed == b.OpeningRange.IsFormed
		&& a.OpeningRange.IsComplete == b.OpeningRange.IsComplete
		&& a.InitialBalance.High == b.InitialBalance.High
		&& a.InitialBalance.Low == b.InitialBalance.Low
		&& a.InitialBalance.IsFormed == b.InitialBalance.IsFormed
		&& a.InitialBalance.IsComplete == b.InitialBalance.IsComplete
		&& a.Rth.High == b.Rth.High
		&& a.Rth.Low == b.Rth.Low
		&& a.Rth.IsFormed == b.Rth.IsFormed
		&& a.Rth.IsComplete == b.Rth.IsComplete
		&& a.PreviousRth.High == b.PreviousRth.High
		&& a.PreviousRth.Low == b.PreviousRth.Low
		&& a.PreviousRth.IsComplete == b.PreviousRth.IsComplete
		&& a.PreviousClose == b.PreviousClose
		&& a.PreviousPoc == b.PreviousPoc
		&& a.PreviousValueAreaHigh == b.PreviousValueAreaHigh
		&& a.PreviousValueAreaLow == b.PreviousValueAreaLow
		&& a.LastClose == b.LastClose
		&& a.Opening == b.Opening
		&& a.RthOpen == b.RthOpen
		&& a.BrokeAboveOvernight == b.BrokeAboveOvernight
		&& a.BrokeBelowOvernight == b.BrokeBelowOvernight
		&& a.ReenteredOvernight == b.ReenteredOvernight
		&& a.OvernightShape == b.OvernightShape
		&& a.Poc == b.Poc
		&& a.ValueAreaHigh == b.ValueAreaHigh
		&& a.ValueAreaLow == b.ValueAreaLow
		&& a.RthPoc == b.RthPoc
		&& a.RthValueAreaHigh == b.RthValueAreaHigh
		&& a.RthValueAreaLow == b.RthValueAreaLow
		&& a.Gap.Direction == b.Gap.Direction
		&& a.Gap.Size == b.Gap.Size
		&& a.Gap.FilledFraction == b.Gap.FilledFraction
		&& a.OvernightSizeClass == b.OvernightSizeClass
		&& a.InitialBalanceSizeClass == b.InitialBalanceSizeClass
		&& a.OvernightFirstTouchBar == b.OvernightFirstTouchBar
		&& a.OvernightHighTouchBar == b.OvernightHighTouchBar
		&& a.OvernightLowTouchBar == b.OvernightLowTouchBar
		&& a.PreviousFirstTouchBar == b.PreviousFirstTouchBar
		&& a.PreviousHighTouchBar == b.PreviousHighTouchBar
		&& a.PreviousLowTouchBar == b.PreviousLowTouchBar
		&& a.InitialBalanceBreakUpBar == b.InitialBalanceBreakUpBar
		&& a.InitialBalanceBreakDownBar == b.InitialBalanceBreakDownBar
		&& a.InitialBalanceHighTestBar == b.InitialBalanceHighTestBar
		&& a.InitialBalanceLowTestBar == b.InitialBalanceLowTestBar
		&& a.DayType == b.DayType
		&& a.ImmediateReliable == b.ImmediateReliable
		&& a.ImmediateDirection == b.ImmediateDirection
		&& a.ImmediateImpulse == b.ImmediateImpulse
		&& a.ImmediateImpulseCount == b.ImmediateImpulseCount
		&& a.ImmediateCandles == b.ImmediateCandles
		&& a.BarMinutes == b.BarMinutes;

	private static void RthValueArea()
	{
		var engine = Engine();

		engine.Apply(ProfileBar(new DateTime(2026, 3, 11, 9, 31, 0), 20_000m, 10m,
			100m, 110m, 120m, 130m, 140m, 140m, 130m, 120m, 110m, 100m), 0);

		var snapshot = engine.Snapshot();

		Check("rth value area is available", snapshot.RthValueAreaAvailable);
		Check("rth poc is inside the rth range",
			snapshot.RthPoc is > 20_000m and < 20_090m);
		Check("vah is at or above the poc", snapshot.RthValueAreaHigh >= snapshot.RthPoc);
		Check("val is at or below the poc", snapshot.RthValueAreaLow <= snapshot.RthPoc);
		Check("value area stays inside the rth range",
			snapshot.RthValueAreaHigh <= snapshot.Rth.High && snapshot.RthValueAreaLow >= snapshot.Rth.Low);

		var sections = DashboardBuilder.Build(new DashboardOptions(), "NQ", snapshot);
		var labels = sections.SelectMany(section => section.Rows).Select(row => row.Label).ToList();

		Check("dashboard shows the rth poc", labels.Contains("POC RTH"));
		Check("dashboard shows vah and val", labels.Contains("VAH RTH") && labels.Contains("VAL RTH"));
	}

	private static void RthValueAreaIsNotTheOvernightProfile()
	{
		var engine = Engine();

		// Overnight volume sits at 21 000, RTH volume sits at 20 000.
		engine.Apply(ProfileBar(new DateTime(2026, 3, 10, 19, 0, 0), 20_990m, 10m, 500m, 500m, 500m), 0);
		engine.Apply(ProfileBar(new DateTime(2026, 3, 11, 9, 31, 0), 20_000m, 10m, 500m, 500m, 500m), 1);

		var snapshot = engine.Snapshot();

		Check("overnight poc stays in the overnight", snapshot.Poc is > 20_980m);
		Check("rth poc stays in the rth", snapshot.RthPoc is < 20_030m);
	}

	private static void ManualTargets()
	{
		var engine = Engine();

		Feed(engine, 0, new DateTime(2026, 3, 11, 9, 31, 0), 20_000m, 20_100m, 19_900m);
		Feed(engine, 1, new DateTime(2026, 3, 11, 9, 32, 0), 20_080m, 20_090m, 20_070m);

		var snapshot = engine.Snapshot();
		var targets = TargetEngine.Build(
			[
				new ManualTargetSpec("T1", 20_150m, 0m),
				new ManualTargetSpec("T2", 0m, 120m),
				new ManualTargetSpec("T3", 19_950m, 0m),
				new ManualTargetSpec("T4", 0m, 0m)
			],
			snapshot.LastClose,
			0.25m,
			snapshot.RthOpen,
			snapshot.Rth.High,
			snapshot.Rth.Low,
			TargetAnchor.RthOpen);

		Check("a target with no price and no distance is ignored", targets.Count == 3);
		Check("target by price keeps the price", targets[0].Price == 20_150m);
		Check("target above the price is pending", targets[0].State == TargetState.Pending);
		Check("target distance in ticks", targets[0].DistanceTicks == 280m);
		Check("target by distance uses the rth open", targets[1].Price == 20_120m);
		Check("target by distance reports its method", targets[1].Method == TargetMethod.ManualDistance);
		Check("target below the price is reached when the range touched it",
			targets[2].State == TargetState.Reached);
		Check("target distance is signed from the current price",
			targets[2].SignedDistance == -130m);

		var anchoredToPrice = TargetEngine.Build(
			[new ManualTargetSpec("T1", 0m, 60m)],
			snapshot.LastClose,
			0.25m,
			snapshot.RthOpen,
			snapshot.Rth.High,
			snapshot.Rth.Low,
			TargetAnchor.CurrentPrice);

		Check("distance anchor can be the current price", anchoredToPrice[0].Price == 20_140m);
	}

	/// <summary>
	/// Automatic targets come from the levels already in the snapshot: PH, PL,
	/// PC, previous POC/VAH/VAL and Half GAP. No level is invented and a price
	/// already used by a manual target is not repeated.
	/// </summary>
	private static void AutomaticLevelTargets()
	{
		var engine = Engine();

		// Day 1: RTH profile, so the previous value area exists.
		engine.Apply(
			ProfileBar(
				new DateTime(2026, 3, 10, 9, 31, 0),
				20_000m,
				10m,
				100m, 110m, 120m, 130m, 140m, 140m, 130m, 120m, 110m, 100m),
			0);
		// Close above the profile POC (20 040), so the close and the POC are two levels.
		Feed(engine, 1, new DateTime(2026, 3, 10, 15, 59, 0), 20_060m, 20_070m, 20_050m);

		// Day 2: overnight, then RTH opens with a gap down and stays inside PH/PL.
		Feed(engine, 2, new DateTime(2026, 3, 10, 19, 0, 0), 20_020m, 20_030m, 20_010m);
		Feed(engine, 3, new DateTime(2026, 3, 11, 9, 31, 0), 20_030m, 20_065m, 20_025m);

		var snapshot = engine.Snapshot();
		var levels = TargetEngine.BuildLevels(snapshot, 0.25m);
		var names = levels.Select(level => level.Name).ToList();

		Check("level targets include PH and PL", names.Contains("PH") && names.Contains("PL"));
		Check("level targets include the previous close", names.Contains("PC"));
		Check("level targets include the previous value area",
			names.Contains("P-POC") && names.Contains("P-VAH") && names.Contains("P-VAL"));
		Check("level targets include the half gap", names.Contains("HG"));
		Check("level targets say they come from a level",
			levels.All(level => level.Method == TargetMethod.Level));
		Check("previous poc target uses the previous poc",
			levels.First(level => level.Name == "P-POC").Price == snapshot.PreviousPoc);
		Check("the close and the poc stay separate targets",
			levels.First(level => level.Name == "PC").Price != levels.First(level => level.Name == "P-POC").Price);
		Check("previous vah target uses the previous vah",
			levels.First(level => level.Name == "P-VAH").Price == snapshot.PreviousValueAreaHigh);
		Check("previous val target uses the previous val",
			levels.First(level => level.Name == "P-VAL").Price == snapshot.PreviousValueAreaLow);
		Check("half gap target uses the half gap price",
			Math.Abs(levels.First(level => level.Name == "HG").Price - snapshot.Gap.HalfGap) < 0.0001m);
		Check("level inside the rth range is reached",
			levels.First(level => level.Name == "PC").State == TargetState.Reached);
		Check("level outside the rth range is pending",
			levels.First(level => level.Name == "PH").State == TargetState.Pending);

		// Same price as a manual target: the level is not added twice.
		var manual = new List<TargetLevel>
		{
			new("T1", snapshot.PreviousRth.High, 0m, 0m, TargetMethod.ManualPrice, TargetState.Pending)
		};
		var withoutDuplicate = TargetEngine.BuildLevels(snapshot, 0.25m, manual);

		Check("a manual target hides the level with the same price",
			withoutDuplicate.All(level => level.Price != snapshot.PreviousRth.High));
		Check("a manual target does not hide other levels",
			withoutDuplicate.Any(level => level.Name == "PL"));

		// First day: no previous levels, no gap, no level targets.
		var firstDay = Engine();

		Feed(firstDay, 0, new DateTime(2026, 3, 11, 9, 31, 0), 20_000m, 20_010m, 19_990m);

		Check("no level targets without a previous day or gap",
			TargetEngine.BuildLevels(firstDay.Snapshot(), 0.25m).Count == 0);
	}

	/// <summary>
	/// IB extensions (T-01): 50, 100, 150 and 200 % of the IB range after the price
	/// breaks the IB, with the anchor of AMB-08. No extension before the IB closes
	/// or while the price stays inside the IB.
	/// </summary>
	private static void InitialBalanceExtensions()
	{
		// IB 19 990 - 20 100 (110 points, no extension target exists on this day yet).
		SessionEngine IbEngine()
		{
			var engine = Engine();
			var bar = 0;

			FeedCandle(engine, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_060m, 19_990m, 20_050m);
			FeedCandle(engine, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_050m, 20_100m, 20_040m, 20_060m);
			FeedCandle(engine, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_060m, 20_090m, 20_020m, 20_070m);

			return engine;
		}

		var early = Engine();
		var earlyBar = 0;
		FeedCandle(early, earlyBar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_060m, 19_990m, 20_050m);
		FeedCandle(early, earlyBar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_050m, 20_100m, 20_040m, 20_060m);

		Check("no IB extensions before the IB closes",
			TargetEngine.BuildExtensions(early.Snapshot(), 0.25m, ExtensionAnchor.BrokenExtreme).Count == 0);

		var engine = IbEngine();
		var inside = engine.Snapshot();
		var bar = 3;

		Check("IB is complete after 10:30", inside.InitialBalance.IsComplete && inside.InitialBalance.Size == 110m);
		Check("no IB extensions while the price stays inside the IB",
			TargetEngine.BuildExtensions(inside, 0.25m, ExtensionAnchor.BrokenExtreme).Count == 0);

		// Break above the IB high: only the up side is projected from the broken extreme.
		FeedCandle(engine, bar++, new DateTime(2026, 3, 11, 11, 0, 0), 20_070m, 20_160m, 20_060m, 20_150m);

		var up = engine.Snapshot();
		var broken = TargetEngine.BuildExtensions(up, 0.25m, ExtensionAnchor.BrokenExtreme);
		var names = broken.Select(level => level.Name).ToList();
		var upLevels = broken.Where(level => level.Name.EndsWith(" U", StringComparison.Ordinal)).ToList();
		var downLevels = broken.Where(level => level.Name.EndsWith(" D", StringComparison.Ordinal)).ToList();

		Check("IB break gives four extensions on each side", broken.Count == 8);
		Check("IB extensions are named by percent and side",
			upLevels.Select(level => level.Name).SequenceEqual(new[] { "IB 50% U", "IB 100% U", "IB 150% U", "IB 200% U" })
			&& downLevels.Select(level => level.Name).SequenceEqual(new[] { "IB 50% D", "IB 100% D", "IB 150% D", "IB 200% D" }));
		Check("broken extreme is the default anchor", upLevels[0].Price == 20_155m);
		Check("IB 100% is one IB range above the high", upLevels[1].Price == 20_210m);
		Check("IB 150% is 1.5 IB ranges above the high", upLevels[2].Price == 20_265m);
		Check("IB 200% is two IB ranges above the high", upLevels[3].Price == 20_320m);
		Check("a touched extension is reached and a far one is pending",
			upLevels[0].State == TargetState.Reached && upLevels[1].State == TargetState.Pending);
		Check("IB extensions say they come from an extension",
			broken.All(level => level.Method == TargetMethod.Extension));
		Check("outside Normal Variation every extension is a reference",
			up.DayType != DayType.NormalVariation && broken.All(level => level.IsReference));

		var midpoint = TargetEngine.BuildExtensions(up, 0.25m, ExtensionAnchor.Midpoint);
		Check("midpoint anchor measures from the IB midpoint",
			midpoint.First(level => level.Name == "IB 50% U").Price == 20_045m + 55m
			&& midpoint.First(level => level.Name == "IB 200% U").Price == 20_045m + 220m);

		var fromOpen = TargetEngine.BuildExtensions(up, 0.25m, ExtensionAnchor.RthOpen);
		Check("open anchor measures from the RTH open",
			fromOpen.First(level => level.Name == "IB 50% U").Price == 20_000m + 55m
			&& fromOpen.First(level => level.Name == "IB 200% U").Price == 20_000m + 220m);

		var manual = new List<TargetLevel>
		{
			new("T1", 20_210m, 0m, 0m, TargetMethod.ManualPrice, TargetState.Pending)
		};
		var withoutDuplicate = TargetEngine.BuildExtensions(up, 0.25m, ExtensionAnchor.BrokenExtreme, manual);
		Check("a manual target hides the extension with the same price",
			withoutDuplicate.Count == 7 && withoutDuplicate.All(level => level.Price != 20_210m));

		// Break below the IB low: the down side uses the low as anchor.
		var down = IbEngine();
		FeedCandle(down, 3, new DateTime(2026, 3, 11, 11, 0, 0), 20_060m, 20_070m, 19_950m, 19_960m);

		var below = TargetEngine.BuildExtensions(down.Snapshot(), 0.25m, ExtensionAnchor.BrokenExtreme);
		var belowDown = below.Where(level => level.Name.EndsWith(" D", StringComparison.Ordinal)).ToList();
		Check("a break below projects the down side from the IB low",
			below.Count == 8 && belowDown[0].Price == 19_935m && belowDown[3].Price == 19_770m);
		Check("a down extension not touched yet is pending", belowDown[0].State == TargetState.Pending);

		// Both sides broken: both sides exist and the names tell the direction.
		var both = IbEngine();
		FeedCandle(both, 3, new DateTime(2026, 3, 11, 11, 0, 0), 20_060m, 20_150m, 19_950m, 19_960m);

		var twoSides = TargetEngine.BuildExtensions(both.Snapshot(), 0.25m, ExtensionAnchor.BrokenExtreme);
		var bothNames = twoSides.Select(level => level.Name).ToList();
		Check("both sides broken give eight extensions", twoSides.Count == 8);
		Check("with both sides the name tells the direction",
			bothNames.Contains("IB 50% U") && bothNames.Contains("IB 50% D"));
		Check("with both sides each anchor stays on its own extreme",
			twoSides.First(level => level.Name == "IB 50% U").Price == 20_155m
			&& twoSides.First(level => level.Name == "IB 50% D").Price == 19_935m);
	}

	private static void HalfGapEvent()
	{
		var engine = Engine();
		var bar = 0;

		Feed(engine, bar++, new DateTime(2026, 3, 10, 9, 31, 0), 20_000m, 20_050m, 19_950m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_060m, 20_062m, 20_059m);

		var open = engine.Snapshot().Gap;

		Check("gap exists at the open", open.IsValid);
		Check("half gap not reached at the open", !open.HalfGapReached);
		Check("gap not filled at the open", !open.Filled);

		// Down to the half gap: 20 030 for a gap from 20 000 to 20 060.
		Feed(engine, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_045m, 20_046m, 20_030m);

		var half = engine.Snapshot().Gap;

		Check("half gap reached", half.HalfGapReached);
		Check("half gap is not a full fill", !half.Filled);
		Check("half gap price", half.HalfGap == 20_030m);

		Feed(engine, bar++, new DateTime(2026, 3, 11, 11, 0, 0), 20_020m, 20_025m, 20_000m);

		var filled = engine.Snapshot().Gap;

		Check("gap filled after the previous close", filled.Filled);
		Check("filled gap still records the half gap", filled.HalfGapReached);

		var sections = DashboardBuilder.Build(new DashboardOptions(), "NQ", engine.Snapshot());
		var halfRow = sections.SelectMany(section => section.Rows).First(row => row.Label == "HALF GAP");

		Check("dashboard shows half gap as its own event", halfRow.Value == "ALCANZADO");
	}

	private static void DashboardShowsV2Blocks()
	{
		var engine = Engine();

		Feed(engine, 0, new DateTime(2026, 3, 11, 9, 31, 0), 20_000m, 20_100m, 19_900m);

		var snapshot = engine.Snapshot();
		var targets = TargetEngine.Build(
			[new ManualTargetSpec("T1", 20_150m, 0m)],
			snapshot.LastClose,
			0.25m,
			snapshot.RthOpen,
			snapshot.Rth.High,
			snapshot.Rth.Low,
			TargetAnchor.RthOpen);

		var shown = DashboardBuilder.Build(new DashboardOptions(), "NQ", snapshot, targets);
		var hidden = DashboardBuilder.Build(new DashboardOptions { ShowTargets = false }, "NQ", snapshot, targets);

		Check("dashboard shows the targets block", shown.Any(section => section.Title == "OBJETIVOS"));
		Check("targets block can be hidden", hidden.All(section => section.Title != "OBJETIVOS"));
		Check("no targets block without targets",
			DashboardBuilder.Build(new DashboardOptions(), "NQ", snapshot, []).All(section => section.Title != "OBJETIVOS"));
	}

	/// <summary>
	/// V3: the course catalog. Only the figures whose context exists are shown,
	/// and each one says whether the event already happened.
	/// </summary>
	private static void ProbabilityStatistics()
	{
		// Before the RTH opens there is no context to talk about.
		var preOpen = Engine();
		preOpen.Apply(OvernightProfile(20_000m, 10m, 100m, 110m, 120m, 130m), 0);

		Check("no course figures before the rth opens", ProbabilityEngine.Build(preOpen.Snapshot()).Count == 0);

		// --- opening location
		var inside = ProbabilityEngine.Build(FeedTwoDays(20_000m));

		Check("inside open shows P-01", Has(inside, "P-01"));
		Check("inside open hides P-02", !Has(inside, "P-02"));
		Check("inside open shows P-20", Has(inside, "P-20"));
		Check("inside open hides P-21", !Has(inside, "P-21"));
		Check("previous close counts as tested", Stat(inside, "P-20").State == "CUMPL. CIERRE");

		var outside = ProbabilityEngine.Build(FeedTwoDays(20_150m));

		Check("outside open shows P-02", Has(outside, "P-02"));
		Check("outside open hides P-01", !Has(outside, "P-01"));
		Check("outside open shows the re-entry figure", Has(outside, "P-03"));
		Check("re-entry is not done while the price stays outside", Stat(outside, "P-03").State == "PENDIENTE");
		Check("outside open shows P-21", Has(outside, "P-21"));
		Check("outside open hides P-20", !Has(outside, "P-20"));

		// --- overnight inventory
		var balanced = Engine();
		balanced.Apply(
			OvernightProfile(20_000m, 10m, 100m, 110m, 120m, 130m, 140m, 140m, 130m, 120m, 110m, 100m),
			0);
		Feed(balanced, 1, new DateTime(2026, 3, 11, 9, 31, 0), 20_050m, 20_060m, 20_040m);

		var balanceStats = ProbabilityEngine.Build(balanced.Snapshot());

		Check("balanced overnight shows P-04", Has(balanceStats, "P-04"));
		Check("balanced overnight hides P-05", !Has(balanceStats, "P-05"));
		Check("balanced overnight of a normal size shows P-15", Has(balanceStats, "P-15"));

		var bullish = Engine();
		bullish.Apply(
			OvernightProfile(20_000m, 10m, 20m, 20m, 20m, 20m, 20m, 20m, 20m, 800m, 800m, 800m),
			0);
		Feed(bullish, 1, new DateTime(2026, 3, 11, 9, 31, 0), 20_090m, 20_100m, 20_080m);

		var bullStats = ProbabilityEngine.Build(bullish.Snapshot());

		Check("imbalanced overnight shows P-05", Has(bullStats, "P-05"));
		Check("imbalanced overnight shows the correction figure", Has(bullStats, "P-06"));
		Check("imbalanced overnight hides P-04", !Has(bullStats, "P-04"));
		Check("P-15 stays hidden without a balanced overnight", !Has(bullStats, "P-15"));

		// --- events that already happened
		var engine = Engine();
		var bar = 0;

		Feed(engine, bar++, new DateTime(2026, 3, 10, 9, 31, 0), 20_000m, 20_100m, 19_900m);
		Feed(engine, bar++, new DateTime(2026, 3, 10, 15, 59, 0), 20_000m, 20_050m, 19_950m);
		Feed(engine, bar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_000m, 20_010m, 19_990m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_000m, 20_050m, 19_950m);

		var openStats = ProbabilityEngine.Build(engine.Snapshot());

		Check("overnight extreme already tested", Stat(openStats, "P-14").State == "CUMPLIDO");
		Check("ib figure waits for the end of the first hour", !Has(openStats, "P-16"));

		Feed(engine, bar++, new DateTime(2026, 3, 11, 10, 35, 0), 20_000m, 20_060m, 19_940m);

		var afterIb = ProbabilityEngine.Build(engine.Snapshot());

		Check("ib extreme already tested", Stat(afterIb, "P-16").State == "CUMPLIDO");
		Check("ph figure is waiting", Stat(afterIb, "P-18").State == "PENDIENTE");
		Check("contrary ph/pl needs one side first", !Has(afterIb, "P-19"));
		Check("no gap, no half gap figure", !Has(afterIb, "P-22"));

		Feed(engine, bar++, new DateTime(2026, 3, 11, 12, 0, 0), 20_000m, 20_105m, 19_995m);

		var afterPh = ProbabilityEngine.Build(engine.Snapshot());

		Check("ph tested", Stat(afterPh, "P-18").State == "CUMPLIDO");
		Check("contrary ph/pl appears after one side", Stat(afterPh, "P-19").State == "PENDIENTE");

		Feed(engine, bar++, new DateTime(2026, 3, 11, 13, 0, 0), 19_950m, 19_960m, 19_895m);

		Check("both previous extremes tested", Stat(ProbabilityEngine.Build(engine.Snapshot()), "P-19").State == "CUMPLIDO");

		// --- half gap figure
		var gapEngine = Engine();
		var gapBar = 0;

		Feed(gapEngine, gapBar++, new DateTime(2026, 3, 10, 9, 31, 0), 20_000m, 20_050m, 19_950m);
		Feed(gapEngine, gapBar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_060m, 20_062m, 20_059m);

		Check("half gap figure waits at the open",
			Stat(ProbabilityEngine.Build(gapEngine.Snapshot()), "P-22").State == "PENDIENTE");

		Feed(gapEngine, gapBar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_045m, 20_046m, 20_030m);

		Check("half gap figure records the event",
			Stat(ProbabilityEngine.Build(gapEngine.Snapshot()), "P-22").State == "CUMPLIDO");

		// --- the whole catalog is not usable yet: those rows wait for V4 / V5
		var shown = ProbabilityEngine.Build(engine.Snapshot());
		var waiting = new[] { "P-10", "P-11", "P-12", "P-13", "P-23" };

		Check("figures that need a day type stay hidden", waiting.All(id => !Has(shown, id)));
		Check("every figure shows a percent value", shown.All(stat => stat.Value.Contains('%')));
		Check("every figure names its catalog id", shown.All(stat => stat.Label.StartsWith("P-")));
		Check("every label stays short for the panel", shown.All(stat => stat.Label.Length <= 20));
		Check("figures come out in catalog order",
			shown.Select(stat => stat.Order).SequenceEqual(shown.Select(stat => stat.Order).OrderBy(order => order)));

		// --- dashboard block
		var sections = DashboardBuilder.Build(new DashboardOptions(), "NQ", engine.Snapshot(), null, shown);
		var block = sections.FirstOrDefault(section => section.Title == "PROBABILIDADES");

		Check("dashboard shows the probabilities block", block is not null);
		Check("the block carries the not-verified marker",
			block!.Rows.Any(row => row.BadgeText == ProbabilityEngine.NotVerified));
		Check("the block lists the shown figures",
			block.Rows.Count(row => row.Label.StartsWith("P-")) == shown.Count);
		Check("probabilities block can be hidden",
			DashboardBuilder.Build(new DashboardOptions { ShowProbabilities = false }, "NQ", engine.Snapshot(), null, shown)
				.All(section => section.Title != "PROBABILIDADES"));

		// --- previous day POC (R-09b) feeds P-20
		var pocEngine = Engine();
		var pocBar = 0;

		pocEngine.Apply(
			ProfileBar(
				new DateTime(2026, 3, 10, 9, 31, 0),
				20_000m,
				10m,
				100m, 110m, 120m, 130m, 140m, 140m, 130m, 120m, 110m, 100m),
			pocBar++);
		Feed(pocEngine, pocBar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_040m, 20_045m, 20_035m);
		Feed(pocEngine, pocBar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_030m, 20_040m, 20_020m);

		var pocSnapshot = pocEngine.Snapshot();
		var pocStats = ProbabilityEngine.Build(pocSnapshot);

		Check("previous value area is available", pocSnapshot.PreviousValueAreaAvailable);
		Check("previous poc comes from the previous day", pocSnapshot.PreviousPoc == 20_040m);
		Check("the previous poc counts as tested", Stat(pocStats, "P-20").State == "CUMPL. POC");
	}

	private static bool Has(IReadOnlyList<CourseStat> stats, string id) =>
		stats.Any(stat => stat.Id == id);

	private static CourseStat Stat(IReadOnlyList<CourseStat> stats, string id) =>
		stats.First(stat => stat.Id == id);

	/// <summary>
	/// V4: opening type (C-03), One Time Framing (C-07), inside bar / balance
	/// phase (C-04) and Normal Day (C-09), from the 30-minute candles.
	/// </summary>
	private static void OpeningTypesAndContext()
	{
		var spec = SessionSpec.Default;

		Check("opening candle is 30 minutes", MarketContextEngine.CandleMinutes == 30);
		Check("normal day threshold is 230 points", spec.NormalDayInitialBalance == 230m);
		Check("auction first candle range is 90-120 points",
			spec.AuctionFirstCandleMin == 90m && spec.AuctionFirstCandleMax == 120m);
		Check("auction needs three returns in a row", spec.AuctionReturnCount == 3);

		// --- Open Drive up: small first wick, close at the high, second candle extends
		var up = Engine();
		var bar = 0;

		FeedCandle(up, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_120m, 19_995m, 20_115m);
		var firstOnly = up.Snapshot();

		Check("opening type waits for two 30m candles", firstOnly.OpeningType == OpeningType.Unknown);
		Check("opening figures stay hidden before the first hour",
			ProbabilityEngine.Build(firstOnly).All(stat => stat.Id != "P-07" && stat.Id != "P-08" && stat.Id != "P-09"));

		FeedCandle(up, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_115m, 20_180m, 20_110m, 20_175m);
		FeedCandle(up, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_175m, 20_260m, 20_170m, 20_250m);

		var drive = up.Snapshot();
		var driveStats = ProbabilityEngine.Build(drive);
		var driveRows = DashboardBuilder.Build(new DashboardOptions(), "NQ", drive)
			.SelectMany(section => section.Rows)
			.ToList();

		Check("open drive up is classified", drive.OpeningType == OpeningType.OpenDriveUp);
		Check("open drive shows P-07", Has(driveStats, "P-07"));
		Check("open drive hides P-08 and P-09", !Has(driveStats, "P-08") && !Has(driveStats, "P-09"));
		Check("dashboard shows open drive up",
			driveRows.Any(row => row.Label == "TIPO DE APERTURA" && row.Value == "OPEN DRIVE ALCISTA"));
		Check("dashboard shows the trend phase",
			driveRows.Any(row => row.Label == "FASE DE MERCADO" && row.Value == "TENDENCIA ALCISTA"));
		Check("one time framing counts two completed candles",
			drive.OtfDirection == OtfDirection.Up && drive.OtfCount == 2);
		Check("dashboard shows the one time framing count",
			driveRows.Any(row => row.Label == "OTF" && row.Value == "ALCISTA x2"));

		// --- Open Drive down
		var down = Engine();
		bar = 0;
		FeedCandle(down, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_100m, 20_105m, 20_025m, 20_030m);
		FeedCandle(down, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_030m, 20_035m, 19_950m, 19_960m);
		FeedCandle(down, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 19_960m, 19_965m, 19_880m, 19_890m);

		Check("open drive down is classified", down.Snapshot().OpeningType == OpeningType.OpenDriveDown);

		// --- Inside bar after the trend: balance phase and end of One Time Framing
		FeedCandle(up, bar, new DateTime(2026, 3, 11, 11, 0, 0), 20_230m, 20_250m, 20_190m, 20_210m);
		bar++;

		var extended = up.Snapshot();

		Check("one time framing counts three candles after the third closes",
			extended.OtfDirection == OtfDirection.Up && extended.OtfCount == 3);

		FeedCandle(up, bar, new DateTime(2026, 3, 11, 11, 30, 0), 20_210m, 20_220m, 20_180m, 20_190m);
		bar++;

		var balance = up.Snapshot();
		var balanceRows = DashboardBuilder.Build(new DashboardOptions(), "NQ", balance)
			.SelectMany(section => section.Rows)
			.ToList();

		Check("inside bar starts the balance phase", balance.MarketPhase == MarketPhase.Balance);
		Check("balance range is the range of the two candles",
			balance.BalanceHigh == 20_260m && balance.BalanceLow == 20_170m);
		Check("inside bar ends the one time framing", balance.OtfDirection == OtfDirection.None);
		Check("dashboard shows the balance phase",
			balanceRows.Any(row => row.Label == "FASE DE MERCADO" && row.Value == "BALANCE"));
		Check("dashboard shows the balance range",
			balanceRows.Any(row => row.Label == "BALANCE" && row.Value == "20260.00  20170.00"));

		// --- Open Auction by the range of the first 30m candle (90-120 points)
		var auction = Engine();
		bar = 0;
		FeedCandle(auction, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_060m, 19_960m, 20_020m);
		FeedCandle(auction, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_020m, 20_040m, 19_980m, 20_000m);
		FeedCandle(auction, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_000m, 20_020m, 19_980m, 20_010m);

		var auctionSnapshot = auction.Snapshot();
		var auctionStats = ProbabilityEngine.Build(auctionSnapshot);

		Check("wide first candle is open auction", auctionSnapshot.OpeningType == OpeningType.OpenAuction);
		Check("open auction shows the estimated P-09",
			Has(auctionStats, "P-09") && Stat(auctionStats, "P-09").Value == "45 % EST");
		Check("open auction hides P-07 and P-08", !Has(auctionStats, "P-07") && !Has(auctionStats, "P-08"));

		// --- Open Auction by three returns of 50 % or more in a row
		var returns = Engine();
		bar = 0;
		FeedCandle(returns, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_070m, 19_990m, 20_005m);
		FeedCandle(returns, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_005m, 20_075m, 19_995m, 20_010m);
		FeedCandle(returns, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_010m, 20_080m, 20_000m, 20_015m);

		Check("two returns in a row are not enough", returns.Snapshot().OpeningType == OpeningType.Unknown);

		FeedCandle(returns, bar++, new DateTime(2026, 3, 11, 11, 0, 0), 20_015m, 20_040m, 20_010m, 20_035m);

		Check("three returns in a row are open auction",
			returns.Snapshot().OpeningType == OpeningType.OpenAuction);

		var twoSpec = SessionSpec.Default;
		twoSpec.AuctionReturnCount = 2;
		var twoEngine = new SessionEngine(twoSpec);
		bar = 0;
		FeedCandle(twoEngine, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_070m, 19_990m, 20_005m);
		FeedCandle(twoEngine, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_005m, 20_075m, 19_995m, 20_010m);
		FeedCandle(twoEngine, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_010m, 20_030m, 20_000m, 20_025m);

		Check("the return count is configurable",
			twoEngine.Snapshot().OpeningType == OpeningType.OpenAuction);

		// --- Open Drive invalidated later by three returns; it does not go back
		var invalidated = Engine();
		bar = 0;
		FeedCandle(invalidated, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_120m, 19_995m, 20_115m);
		FeedCandle(invalidated, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_115m, 20_180m, 20_110m, 20_175m);
		FeedCandle(invalidated, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_175m, 20_260m, 20_170m, 20_250m);
		FeedCandle(invalidated, bar++, new DateTime(2026, 3, 11, 11, 0, 0), 20_250m, 20_320m, 20_240m, 20_255m);
		FeedCandle(invalidated, bar++, new DateTime(2026, 3, 11, 11, 30, 0), 20_255m, 20_325m, 20_245m, 20_260m);
		FeedCandle(invalidated, bar++, new DateTime(2026, 3, 11, 12, 0, 0), 20_260m, 20_330m, 20_250m, 20_265m);

		Check("open drive holds before the third return closes",
			invalidated.Snapshot().OpeningType == OpeningType.OpenDriveUp);

		FeedCandle(invalidated, bar++, new DateTime(2026, 3, 11, 12, 30, 0), 20_265m, 20_360m, 20_260m, 20_350m);

		Check("three returns later turn open drive into open auction",
			invalidated.Snapshot().OpeningType == OpeningType.OpenAuction);

		FeedCandle(invalidated, bar++, new DateTime(2026, 3, 11, 13, 0, 0), 20_350m, 20_355m, 20_300m, 20_310m);

		var afterInvalidation = invalidated.Snapshot();
		var afterInvalidationStats = ProbabilityEngine.Build(afterInvalidation);

		Check("open auction stays after the returns end",
			afterInvalidation.OpeningType == OpeningType.OpenAuction
			&& Has(afterInvalidationStats, "P-09")
			&& !Has(afterInvalidationStats, "P-07"));

		// --- ORR down: rejects the overnight high and closes below the open
		var orr = Engine();
		bar = 0;
		FeedCandle(orr, bar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_000m, 20_050m, 19_950m, 20_000m);
		FeedCandle(orr, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_060m, 19_995m, 20_020m);
		FeedCandle(orr, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_020m, 20_030m, 19_900m, 19_910m);
		FeedCandle(orr, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 19_910m, 19_920m, 19_880m, 19_890m);

		var orrSnapshot = orr.Snapshot();

		Check("orr down is classified", orrSnapshot.OpeningType == OpeningType.OrrDown);
		Check("orr shows P-08", Has(ProbabilityEngine.Build(orrSnapshot), "P-08"));
		Check("orr hides P-07 and P-09",
			!Has(ProbabilityEngine.Build(orrSnapshot), "P-07") && !Has(ProbabilityEngine.Build(orrSnapshot), "P-09"));

		// --- ORR works with the open above ONH or below ONL (level on either side of the open)
		var above = Engine();
		bar = 0;
		FeedCandle(above, bar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_000m, 20_050m, 19_950m, 20_000m);
		FeedCandle(above, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_100m, 20_110m, 20_040m, 20_050m);
		FeedCandle(above, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_050m, 20_120m, 19_960m, 19_970m);
		FeedCandle(above, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 19_970m, 19_980m, 19_950m, 19_960m);

		Check("orr down works when the open is above the overnight high",
			above.Snapshot().OpeningType == OpeningType.OrrDown);

		var below = Engine();
		bar = 0;
		FeedCandle(below, bar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_000m, 20_050m, 19_950m, 20_000m);
		FeedCandle(below, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 19_900m, 19_960m, 19_890m, 19_950m);
		FeedCandle(below, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 19_950m, 20_040m, 19_880m, 20_030m);
		FeedCandle(below, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_030m, 20_040m, 20_020m, 20_035m);

		Check("orr up works when the open is below the overnight low",
			below.Snapshot().OpeningType == OpeningType.OrrUp);

		// --- Normal Day: initial balance above 230 points, only after the first hour
		var normal = Engine();
		bar = 0;
		FeedCandle(normal, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_150m, 19_900m, 20_140m);
		FeedCandle(normal, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_140m, 20_145m, 19_910m, 20_130m);

		Check("normal day waits for the end of the first hour", !normal.Snapshot().NormalDay);

		FeedCandle(normal, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_130m, 20_140m, 19_920m, 20_135m);

		var normalSnapshot = normal.Snapshot();
		var normalRows = DashboardBuilder.Build(new DashboardOptions(), "NQ", normalSnapshot)
			.SelectMany(section => section.Rows)
			.ToList();

		Check("normal day needs more than 230 points", normalSnapshot.NormalDay);
		Check("dashboard shows the normal day flag",
			normalRows.Any(row => row.Label == "DÍA NORMAL" && row.Value == "SÍ"));

		var exact = Engine();
		bar = 0;
		FeedCandle(exact, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_130m, 19_900m, 20_120m);
		FeedCandle(exact, bar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_120m, 20_125m, 19_910m, 20_118m);
		FeedCandle(exact, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_118m, 20_120m, 19_920m, 20_110m);

		Check("an initial balance of exactly 230 points is not a normal day",
			!exact.Snapshot().NormalDay && exact.Snapshot().InitialBalance.Size == 230m);

		var exactRows = DashboardBuilder.Build(new DashboardOptions(), "NQ", exact.Snapshot())
			.SelectMany(section => section.Rows)
			.ToList();

		Check("dashboard hides normal day when it is not YES",
			exactRows.All(row => row.Label != "DÍA NORMAL"));

		// --- A time frame larger than 30 minutes cannot build the 30m context
		var hourly = Engine();
		bar = 0;
		FeedCandle(hourly, bar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_100m, 19_900m, 20_090m);
		FeedCandle(hourly, bar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_090m, 20_200m, 20_000m, 20_190m);
		FeedCandle(hourly, bar++, new DateTime(2026, 3, 11, 11, 30, 0), 20_190m, 20_300m, 20_100m, 20_290m);

		var hourlySnapshot = hourly.Snapshot();

		Check("hourly bars do not classify the opening", hourlySnapshot.OpeningType == OpeningType.Unknown);
		Check("hourly bars do not invent a phase", hourlySnapshot.MarketPhase == MarketPhase.Undetermined);
		Check("hourly bars hide the opening figures",
			ProbabilityEngine.Build(hourlySnapshot).All(stat => stat.Id != "P-07" && stat.Id != "P-08" && stat.Id != "P-09"));

		// --- diagnostic line for the ATAS log (Debug mode)
		var line = SessionDiagnostics.Describe(drive, 3);

		Check("diagnostic line carries the New York time", line.Contains("NY 2026-03-11 10:30"));
		Check("diagnostic line carries the opening and phase",
			line.Contains("opening OpenDriveUp") && line.Contains("phase TrendUp") && line.Contains("context reliable yes"));
		Check("diagnostic line marks an unreliable context",
			SessionDiagnostics.Describe(hourlySnapshot, 3).Contains("context reliable no"));
	}

	/// <summary>
	/// Direct checks of the 30-minute context rules: down framing, inside bar,
	/// previous value area levels for ORR and the 50 % return of a candle.
	/// </summary>
	private static void MarketContextDirectRules()
	{
		var spec = SessionSpec.Default;

		var downCandles = new[]
		{
			CompletedCandle(0, 20_200m, 20_210m, 20_100m, 20_110m),
			CompletedCandle(1, 20_110m, 20_120m, 20_000m, 20_010m),
			CompletedCandle(2, 20_010m, 20_020m, 19_900m, 19_910m)
		};

		var down = MarketContextEngine.Evaluate(downCandles, 20_200m, null, null, null, null, spec);

		Check("one time framing down counts three candles",
			down.OtfDirection == OtfDirection.Down && down.OtfCount == 3);
		Check("lower highs and lower lows show a down trend phase", down.Phase == MarketPhase.TrendDown);

		var insideCandles = new[]
		{
			downCandles[0],
			downCandles[1],
			CompletedCandle(2, 20_010m, 20_115m, 20_005m, 20_050m)
		};

		var inside = MarketContextEngine.Evaluate(insideCandles, 20_200m, null, null, null, null, spec);

		Check("inside bar starts balance with the previous range",
			inside.Phase == MarketPhase.Balance && inside.BalanceHigh == 20_120m && inside.BalanceLow == 20_000m);
		Check("inside bar ends the one time framing", inside.OtfDirection == OtfDirection.None);

		var vahCandles = new[]
		{
			CompletedCandle(0, 20_000m, 20_060m, 19_990m, 20_020m),
			CompletedCandle(1, 20_020m, 20_030m, 19_950m, 19_960m)
		};

		Check("orr down reads the previous value area high",
			MarketContextEngine.Evaluate(vahCandles, 20_000m, null, null, 20_050m, 19_950m, spec).OpeningType == OpeningType.OrrDown);

		var valCandles = new[]
		{
			CompletedCandle(0, 20_000m, 20_010m, 19_940m, 19_980m),
			CompletedCandle(1, 19_980m, 20_050m, 19_970m, 20_040m)
		};

		Check("orr up reads the previous value area low",
			MarketContextEngine.Evaluate(valCandles, 20_000m, null, null, 20_050m, 19_950m, spec).OpeningType == OpeningType.OrrUp);

		Check("returns half counts a wick of exactly 50 % and rejects less",
			MarketContextEngine.ReturnsHalf(CompletedCandle(0, 100m, 110m, 90m, 100m))
			&& !MarketContextEngine.ReturnsHalf(CompletedCandle(0, 100m, 110m, 90m, 101m)));
	}

	private static Candle30 CompletedCandle(
		int index,
		decimal open,
		decimal high,
		decimal low,
		decimal close) =>
		new(index, open, high, low, close, true);

	/// <summary>
	/// A live retick of the bar in progress must not merge the same bar twice into
	/// the 30-minute candle: the opening type, OTF count, phase and range have to
	/// match a pass that only saw the final value of each bar.
	/// </summary>
	private static void RetickInsideTheThirtyMinuteCandle()
	{
		var live = Engine();
		var clean = Engine();
		var bar = 0;
		var day = new DateTime(2026, 3, 11, 9, 30, 0);

		// Three 30-minute candles of 1-minute bars: Open Drive up, then OTF up.
		for (var m = 0; m < 90; m++)
		{
			var basePrice = m < 30
				? 20_000m + m * 4m
				: m < 60
					? 20_119m + (m - 30) * 2m
					: 20_180m + (m - 60) * 2m;

			var open = basePrice;
			var high = basePrice + 5m;
			var low = m == 0 ? 19_999m : basePrice - 1m;
			var close = basePrice + 3m;

			FeedCandle(clean, bar, day.AddMinutes(m), open, high, low, close);
			FeedCandle(live, bar, day.AddMinutes(m), open, high, low, close);

			// Live reticks on the bar in progress: a smaller first value that grows.
			if (m == 5 || m == 59 || m == 60)
			{
				FeedCandle(live, bar, day.AddMinutes(m), open, high - 3m, low + 1m, close - 1m);
				FeedCandle(live, bar, day.AddMinutes(m), open, high, low, close);
			}

			bar++;
		}

		var a = live.Snapshot();
		var b = clean.Snapshot();
		var rows = DashboardBuilder.Build(new DashboardOptions(), "NQ", a)
			.SelectMany(section => section.Rows)
			.ToList();

		Check("retick keeps the opening type",
			a.OpeningType == OpeningType.OpenDriveUp && a.OpeningType == b.OpeningType);
		Check("retick does not count the 30m candle twice",
			a.OtfDirection == b.OtfDirection && a.OtfCount == b.OtfCount && a.OtfCount == 2);
		Check("retick keeps the market phase",
			a.MarketPhase == b.MarketPhase && a.MarketPhase == MarketPhase.TrendUp);
		Check("retick keeps the balance range empty", a.BalanceHigh == b.BalanceHigh && a.BalanceLow == b.BalanceLow);
		Check("retick keeps the RTH range",
			a.Rth.High == b.Rth.High && a.Rth.Low == b.Rth.Low && a.Rth.High == b.Rth.High);
		Check("dashboard shows the retick context",
			rows.Any(row => row.Label == "TIPO DE APERTURA" && row.Value == "OPEN DRIVE ALCISTA")
			&& rows.Any(row => row.Label == "FASE DE MERCADO" && row.Value == "TENDENCIA ALCISTA")
			&& rows.Any(row => row.Label == "OTF" && row.Value == "ALCISTA x2"));
	}

	/// <summary>
	/// S-09: holiday and early-close sessions are not used as the previous day.
	/// </summary>
	private static void HolidaySessionsAreIgnored()
	{
		Check("thanksgiving 2026 is a holiday", HolidayCalendar.IsNonReference(new DateOnly(2026, 11, 26)));
		Check("observance of independence day 2026 is a holiday", HolidayCalendar.IsNonReference(new DateOnly(2026, 7, 3)));
		Check("day after thanksgiving 2026 is an early close", HolidayCalendar.IsNonReference(new DateOnly(2026, 11, 27)));
		Check("christmas eve 2026 is an early close", HolidayCalendar.IsNonReference(new DateOnly(2026, 12, 24)));
		Check("a normal wednesday is a reference day", !HolidayCalendar.IsNonReference(new DateOnly(2026, 3, 11)));
		Check("day after thanksgiving 2027 is an early close", HolidayCalendar.IsNonReference(new DateOnly(2027, 11, 26)));
		Check("july 2 2027 is a normal trading day", !HolidayCalendar.IsNonReference(new DateOnly(2027, 7, 2)));
		Check("december 23 2027 is a normal trading day", !HolidayCalendar.IsNonReference(new DateOnly(2027, 12, 23)));

		var engine = Engine();
		FeedHolidayWeek(engine);

		var snapshot = engine.Snapshot();

		Check("previous high skips the holiday and the early close", snapshot.PreviousRth.High == 20_300m);
		Check("previous low skips the holiday and the early close", snapshot.PreviousRth.Low == 19_900m);
		Check("previous close skips the holiday and the early close", snapshot.PreviousClose == 20_280m);
		Check("gap uses the previous normal close",
			snapshot.Gap.Direction == GapDirection.Up && snapshot.Gap.Size == 20m);

		var noFilterSpec = SessionSpec.Default;
		noFilterSpec.IgnoreHolidaySessions = false;
		var noFilter = new SessionEngine(noFilterSpec);
		FeedHolidayWeek(noFilter);

		Check("the holiday filter can be turned off", noFilter.Snapshot().PreviousClose == 20_800m);

		var extraSpec = SessionSpec.Default;
		extraSpec.ExtraHolidayDates.Add(new DateOnly(2026, 3, 11));
		var extra = new SessionEngine(extraSpec);
		var bar = 0;
		FeedCandle(extra, bar++, new DateTime(2026, 3, 10, 9, 31, 0), 20_000m, 20_200m, 19_900m, 20_100m);
		FeedCandle(extra, bar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_300m, 20_500m, 20_250m, 20_400m);
		FeedCandle(extra, bar++, new DateTime(2026, 3, 12, 9, 31, 0), 20_100m, 20_150m, 20_050m, 20_120m);

		Check("an extra holiday date is skipped as reference",
			extra.Snapshot().PreviousRth.High == 20_200m && extra.Snapshot().PreviousClose == 20_100m);
	}

	private static void FeedHolidayWeek(SessionEngine engine)
	{
		var bar = 0;

		// Wed Nov 25 2026: normal reference session.
		FeedCandle(engine, bar++, new DateTime(2026, 11, 25, 9, 31, 0), 20_000m, 20_300m, 19_900m, 20_250m);
		FeedCandle(engine, bar++, new DateTime(2026, 11, 25, 15, 59, 0), 20_250m, 20_290m, 20_200m, 20_280m);
		// Thu Nov 26 2026: Thanksgiving.
		FeedCandle(engine, bar++, new DateTime(2026, 11, 26, 9, 31, 0), 20_400m, 20_600m, 20_350m, 20_550m);
		FeedCandle(engine, bar++, new DateTime(2026, 11, 26, 15, 59, 0), 20_550m, 20_650m, 20_500m, 20_600m);
		// Fri Nov 27 2026: early close.
		FeedCandle(engine, bar++, new DateTime(2026, 11, 27, 9, 31, 0), 20_700m, 20_800m, 20_650m, 20_750m);
		FeedCandle(engine, bar++, new DateTime(2026, 11, 27, 12, 59, 0), 20_750m, 20_820m, 20_700m, 20_800m);
		// Mon Nov 30 2026: next normal session.
		FeedCandle(engine, bar++, new DateTime(2026, 11, 30, 9, 31, 0), 20_300m, 20_320m, 20_280m, 20_310m);
	}

	/// <summary>
	/// Projections: only the associations that exist in the catalog or in T-01.
	/// Events, prices, probability text and states match the existing rules.
	/// </summary>
	private static void TargetProjections()
	{
		Check("no projections before the rth opens", ProjectionEngine.Build(Engine().Snapshot()).Count == 0);

		var engine = Engine();
		var bar = 0;

		// Day 1 RTH: 19 900 -20 100, close 20 000.
		FeedCandle(engine, bar++, new DateTime(2026, 3, 10, 9, 31, 0), 20_000m, 20_100m, 19_900m, 20_000m);
		FeedCandle(engine, bar++, new DateTime(2026, 3, 10, 15, 59, 0), 20_000m, 20_050m, 19_950m, 20_000m);

		// Overnight before day 2: 19 990 - 20 020.
		FeedCandle(engine, bar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_005m, 20_020m, 19_990m, 20_005m);

		// Day 2 opens with a gap and stays between ONL and PH.
		FeedCandle(engine, bar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_030m, 20_060m, 20_020m, 20_050m);
		FeedCandle(engine, bar++, new DateTime(2026, 3, 11, 10, 29, 0), 20_050m, 20_055m, 20_005m, 20_010m);

		// 10:31: IB closed (20 005 - 20 060), range breaks the IB high.
		FeedCandle(engine, bar++, new DateTime(2026, 3, 11, 10, 31, 0), 20_010m, 20_070m, 20_010m, 20_060m);

		var snapshot = engine.Snapshot();
		var targets = TargetEngine.BuildExtensions(snapshot, 0.25m, ExtensionAnchor.BrokenExtreme);
		var projections = ProjectionEngine.Build(snapshot, targets);
		var stats = ProbabilityEngine.Build(snapshot);

		Check("ib break bar is tracked", snapshot.InitialBalanceBreakUpBar == 5 && snapshot.InitialBalanceBreakDownBar == -1);
		Check("overnight touch bar is tracked", snapshot.OvernightFirstTouchBar == 3);
		Check("projection engine builds projections", projections.Count > 0);
		Check("no projection is invalidated without a rule",
			projections.All(item => item.State != ProjectionState.Invalidated));
		Check("projections never repeat a price",
			projections.Select(item => item.Price).Distinct().Count() == projections.Count);
		Check("no orb projection is invented",
			projections.All(item => item.Target != "ORBH" && item.Target != "ORBL" && !item.Event.Contains("ORB")));

		var onh = projections.First(item => item.Target == "ONH");
		Check("overnight high projection uses the catalog figure",
			onh.SourceId == "P-14" && onh.Probability == "97 %" && onh.Price == 20_020m);
		Check("overnight high was reached", onh.IsReached);
		Check("overnight low switches to the contrary scenario",
			projections.Any(item => item.Target == "ONL" && item.Price == 19_990m && item.SourceId == "P-15"
				&& item.State == ProjectionState.NotApplicable && !item.HasProbability));
		Check("overnight low no longer shows the initial figure",
			projections.All(item => !(item.Target == "ONL" && item.Probability == "97 %")));
		Check("primary projection starts at the rth open", onh.ActivationBar == snapshot.Rth.StartBar);

		Check("ib high is reached with the catalog figure",
			projections.Any(item => item.Target == "IBH" && item.SourceId == "P-16" && item.Probability == "96 %" && item.IsReached));
		Check("ib low switches to the contrary 21 % scenario without the initial figure",
			projections.Any(item => item.Target == "IBL" && item.SourceId == "P-17" && item.HasProbability
				&& item.Probability == "21 %" && item.Scenario == "EXTREMO CONTRARIO"
				&& item.State == ProjectionState.Active && item.IsDrawn)
			&& projections.All(item => !(item.Target == "IBL" && item.Probability == "96 %")));
		Check("ib projections start after the ib closes",
			projections.First(item => item.Target == "IBH").ActivationBar == snapshot.InitialBalance.EndBar);

		var ph = projections.First(item => item.Target == "PH");
		Check("previous high is projected pending",
			ph.SourceId == "P-18" && ph.Probability == "76 %" && !ph.IsReached && ph.Price == 20_100m);
		Check("previous low is projected pending",
			projections.Any(item => item.Target == "PL" && item.Price == 19_900m && !item.IsReached));

		var hg = projections.First(item => item.Target == "HG");
		Check("half gap with the open inside prev is not applicable and keeps no 94 %",
			hg.Price == 20_015m && hg.SourceId == "P-22" && hg.State == ProjectionState.NotApplicable
			&& !hg.HasProbability && hg.Probability == ProjectionEngine.NotApplicableProbability
			&& hg.Note.Contains("FUERA DEL RANGO PREVIO") && !hg.IsDrawn && !Has(stats, "P-22"));
		Check("half gap level stays as a price reference",
			TargetEngine.BuildLevels(snapshot, 0.25m).Any(level => level.Name == "HG"
				&& Math.Abs(level.Price - snapshot.Gap.HalfGap) < 0.0001m));

		var pc = projections.First(item => item.Target == "PC");
		Check("previous close projection uses P-20 inside the range",
			pc.SourceId == "P-20" && pc.Probability == "86 %" && pc.Price == 20_000m && !pc.IsReached);
		Check("previous close projection is secondary", pc.Tier == ProjectionTier.Secondary);

		var extensions = projections.Where(item => item.SourceId == "T-01").ToList();
		Check("extensions are not operational outside Normal Variation",
			snapshot.DayType != DayType.NormalVariation && extensions.Count == 0);
		Check("context extensions stay as secondary references in the targets",
			targets.Count(item => item.Method == TargetMethod.Extension) == 8
			&& targets.Where(item => item.Method == TargetMethod.Extension).All(item => item.IsReference));

		var projectedIds = projections.Where(item => item.HasProbability).Select(item => item.SourceId).Distinct().ToList();
		Check("every projected probability is the same catalog figure",
			projectedIds.All(id => Has(stats, id)
				&& projections.First(item => item.SourceId == id).Probability == Stat(stats, id).Value));

		// Price reaches the 50 % extension: the record stays and changes state.
		FeedCandle(engine, bar++, new DateTime(2026, 3, 11, 11, 0, 0), 20_060m, 20_090m, 20_050m, 20_085m);

		var later = engine.Snapshot();
		var laterTargets = TargetEngine.BuildExtensions(later, 0.25m, ExtensionAnchor.BrokenExtreme);
		var laterProjections = ProjectionEngine.Build(later, laterTargets);

		Check("a context reference extension changes target state when reached",
			laterTargets.Any(item => item.Name == "IB 50% U" && item.IsReference && item.State == TargetState.Reached)
			&& laterProjections.All(item => item.SourceId != "T-01"));

		// Chart and dashboard share the same projections and states.
		var sections = DashboardBuilder.Build(new DashboardOptions(), "NQ", snapshot, targets, stats, projections);
		var block = sections.FirstOrDefault(section => section.Title == "PROBABILIDADES Y PROYECCIONES ACTIVAS");

		Check("dashboard shows the active projections block", block is not null);
		Check("the block warns that the figure is not a signal",
			block!.Rows.Any(row => row.BadgeText == "NO ES SEÑAL"));

		var projectionRows = block.Rows.Where(row => row.Target.Length > 0).ToList();

		Check("dashboard and chart share the same projections", projectionRows.Count == projections.Count);
		Check("projection rows carry event, scenario, target, price, probability and state",
			projections.All(item => projectionRows.Any(row =>
				row.Label == item.Event + " → " + item.Scenario
				&& row.Target == item.Target
				&& row.Value == DashboardBuilder.Price(item.Price)
				&& row.Extra == item.Probability
				&& row.BadgeText == item.StateLabel)));

		var withoutBlock = DashboardBuilder.Build(
			new DashboardOptions { ShowProjections = false }, "NQ", snapshot, targets, stats, projections);

		Check("projections block can be hidden without removing targets",
			withoutBlock.All(section => section.Title != "PROBABILIDADES Y PROYECCIONES ACTIVAS")
			&& withoutBlock.Any(section => section.Title == "OBJETIVOS"));

		var objectives = sections.First(section => section.Title == "OBJETIVOS");

		Check("all original targets stay in the dashboard",
			objectives.Rows.Count(row => !row.IsHeader && row.Label.Length > 0) == targets.Count);
	}

	/// <summary>
	/// Conditional scenario engine (V4.4): after the first extreme is reached the
	/// contrary one switches to the documented exhaustion figure (ONH/ONL 28 %,
	/// IBH/IBL 21 % as the opposite extreme, PH/PL 11 %). Filters, states, event
	/// bars and the shared dashboard block are checked here.
	/// </summary>
	private static void ConditionalScenarioEngine()
	{
		// --- ONH reached first: ONL switches from 97 % to the contrary 28 %.
		var overnight = Engine();
		overnight.Apply(OvernightProfile(20_000m, 10m, 100m, 110m, 120m, 130m, 140m, 140m, 140m, 130m, 120m, 110m, 100m), 0);
		FeedCandle(overnight, 1, new DateTime(2026, 3, 11, 9, 31, 0), 20_050m, 20_110m, 20_040m, 20_100m);

		var onhFirst = overnight.Snapshot();
		var onhProjections = ProjectionEngine.Build(onhFirst);
		var onhStats = ProbabilityEngine.Build(onhFirst);

		Check("balanced overnight of 100 points is normal", onhFirst.OvernightShape == ProfileShape.Balance && onhFirst.Overnight.Size == 100m);
		Check("ONH touch bar is tracked", onhFirst.OvernightHighTouchBar == 1 && onhFirst.OvernightLowTouchBar == -1);
		Check("ONH keeps the initial 97 % and is reached",
			onhProjections.Any(item => item.Target == "ONH" && item.SourceId == "P-14" && item.Probability == "97 %" && item.IsReached));
		Check("ONL switches to the contrary 28 % scenario",
			onhProjections.Any(item => item.Target == "ONL" && item.SourceId == "P-15" && item.Probability == "28 %"
				&& item.State == ProjectionState.Active && item.IsOpposite && item.Tier == ProjectionTier.Secondary));
		Check("ONL no longer shows the initial 97 %",
			onhProjections.All(item => !(item.Target == "ONL" && item.Probability == "97 %")));
		Check("contrary scenario starts at the first extreme bar",
			onhProjections.First(item => item.Target == "ONL").ActivationBar == onhFirst.OvernightHighTouchBar);
		Check("P-15 is shown in the catalog with the same 28 %",
			Has(onhStats, "P-15") && Stat(onhStats, "P-15").Value == "28 %");

		// The dashboard block uses the same list and shows the bar.
		var onhSections = DashboardBuilder.Build(new DashboardOptions(), "NQ", onhFirst, null, onhStats, onhProjections);
		var onhBlock = onhSections.First(section => section.Title == "PROBABILIDADES Y PROYECCIONES ACTIVAS");
		var onlRow = onhBlock.Rows.First(row => row.Target == "ONL");

		Check("projection block title is the new one", onhBlock.Title == "PROBABILIDADES Y PROYECCIONES ACTIVAS");
		Check("projection block shares every projection", onhBlock.Rows.Count(row => row.Target.Length > 0) == onhProjections.Count);
		Check("contrary row carries event, scenario, target, price, probability and state",
			onlRow.Label == "ALCANCE ONH → OVN OPUESTO" && onlRow.Target == "ONL"
			&& onlRow.Value == DashboardBuilder.Price(onhFirst.Overnight.Low)
			&& onlRow.Extra == "28 %" && onlRow.BadgeText == "ACTIVO");
		Check("contrary row has a bar with 28 %", onlRow.HasBar && Math.Abs((onlRow.BarTo ?? 0) - 0.28) < 1e-9);

		// ONL reached later: the contrary scenario becomes reached and keeps 28 %.
		FeedCandle(overnight, 2, new DateTime(2026, 3, 11, 9, 32, 0), 20_050m, 20_060m, 19_990m, 20_000m);

		var bothOvernight = ProjectionEngine.Build(overnight.Snapshot());

		Check("ONL reached keeps the contrary 28 % and changes state",
			bothOvernight.Any(item => item.Target == "ONL" && item.SourceId == "P-15" && item.Probability == "28 %" && item.IsReached));
		Check("ONH stays reached with 97 %",
			bothOvernight.Any(item => item.Target == "ONH" && item.SourceId == "P-14" && item.Probability == "97 %" && item.IsReached));
		Check("both overnight extremes tested marks P-15 done",
			Stat(ProbabilityEngine.Build(overnight.Snapshot()), "P-15").State == "CUMPLIDO");

		// --- ONL reached first: ONH switches to the contrary 28 %.
		var lowFirst = Engine();
		lowFirst.Apply(OvernightProfile(20_000m, 10m, 100m, 110m, 120m, 130m, 140m, 140m, 140m, 130m, 120m, 110m, 100m), 0);
		FeedCandle(lowFirst, 1, new DateTime(2026, 3, 11, 9, 31, 0), 20_050m, 20_060m, 19_990m, 20_000m);

		var lowProjections = ProjectionEngine.Build(lowFirst.Snapshot());

		Check("ONL reached first keeps 97 %",
			lowProjections.Any(item => item.Target == "ONL" && item.SourceId == "P-14" && item.Probability == "97 %" && item.IsReached));
		Check("ONH switches to the contrary 28 % scenario",
			lowProjections.Any(item => item.Target == "ONH" && item.SourceId == "P-15" && item.Probability == "28 %" && item.State == ProjectionState.Active));
		Check("ONH no longer shows the initial 97 %",
			lowProjections.All(item => !(item.Target == "ONH" && item.Probability == "97 %")));

		// --- OVN range filter: 612.50 points discards P-15; 125 points is accepted.
		var huge = Engine();
		huge.Apply(OvernightProfile(20_000m, 61.25m, 100m, 110m, 120m, 130m, 140m, 140m, 140m, 130m, 120m, 110m, 100m), 0);
		FeedCandle(huge, 1, new DateTime(2026, 3, 11, 9, 31, 0), 20_300m, 20_700m, 20_100m, 20_650m);

		var hugeSnapshot = huge.Snapshot();
		var hugeProjections = ProjectionEngine.Build(hugeSnapshot);
		var hugeStats = ProbabilityEngine.Build(hugeSnapshot);
		var hugeOpposite = hugeProjections.First(item => item.Target == "ONL");

		Check("612.50 point overnight is balanced but large",
			hugeSnapshot.OvernightShape == ProfileShape.Balance && hugeSnapshot.Overnight.Size == 612.5m);
		Check("612.50 point overnight discards the contrary scenario",
			hugeOpposite.SourceId == "P-15" && hugeOpposite.State == ProjectionState.Discarded && !hugeOpposite.HasProbability);
		Check("discarded scenario shows no initial or exhaustion figure",
			hugeOpposite.Probability == ProjectionEngine.NotApplicableProbability && hugeOpposite.Probability != "97 %" && hugeOpposite.Probability != "28 %");
		Check("discard note names the range and the filter",
			hugeOpposite.Note.Contains("612.50") && hugeOpposite.Note.Contains("80–130"));
		Check("discarded scenario is not drawn on the chart", !hugeOpposite.IsDrawn);
		Check("P-15 is hidden from the catalog when the range filter fails", !Has(hugeStats, "P-15"));

		var hugeSections = DashboardBuilder.Build(new DashboardOptions(), "NQ", hugeSnapshot, null, hugeStats, hugeProjections);
		var hugeRow = hugeSections.First(section => section.Title == "PROBABILIDADES Y PROYECCIONES ACTIVAS")
			.Rows.First(row => row.Target == "ONL");

		Check("discarded row is marked DESCARTADO without a bar",
			hugeRow.BadgeText == "DESCARTADO" && hugeRow.Extra == "NO APLICA" && !hugeRow.HasBar);
		Check("discarded row carries the reason", hugeRow.Note.Contains("612.50"));

		var accepted = Engine();
		accepted.Apply(OvernightProfile(20_000m, 12.5m, 100m, 110m, 120m, 130m, 140m, 140m, 140m, 130m, 120m, 110m, 100m), 0);
		FeedCandle(accepted, 1, new DateTime(2026, 3, 11, 9, 31, 0), 20_060m, 20_130m, 20_050m, 20_120m);

		var acceptedSnapshot = accepted.Snapshot();
		var acceptedProjections = ProjectionEngine.Build(acceptedSnapshot);

		Check("125 point overnight is above normal but inside the 80-130 filter",
			acceptedSnapshot.OvernightSizeClass == RangeSizeClass.AboveNormal && acceptedSnapshot.Overnight.Size == 125m);
		Check("125 point overnight keeps the contrary 28 % scenario",
			acceptedProjections.Any(item => item.Target == "ONL" && item.SourceId == "P-15" && item.Probability == "28 %" && item.State == ProjectionState.Active));
		Check("P-15 is shown for the 125 point overnight", Has(ProbabilityEngine.Build(acceptedSnapshot), "P-15"));

		// --- PH/PL: after PH the contrary PL switches from 76 % to 11 %.
		var previous = Engine();
		var previousBar = 0;
		FeedCandle(previous, previousBar++, new DateTime(2026, 3, 10, 9, 31, 0), 20_000m, 20_100m, 19_900m, 20_000m);
		FeedCandle(previous, previousBar++, new DateTime(2026, 3, 10, 15, 59, 0), 20_000m, 20_050m, 19_950m, 20_000m);
		FeedCandle(previous, previousBar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_005m, 20_020m, 19_990m, 20_005m);
		FeedCandle(previous, previousBar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_000m, 20_110m, 19_995m, 20_100m);

		var phSnapshot = previous.Snapshot();
		var phProjections = ProjectionEngine.Build(phSnapshot);

		Check("PH touch bar is tracked", phSnapshot.PreviousHighTouchBar == 3 && phSnapshot.PreviousLowTouchBar == -1);
		Check("PH keeps the initial 76 % and is reached",
			phProjections.Any(item => item.Target == "PH" && item.SourceId == "P-18" && item.Probability == "76 %" && item.IsReached));
		Check("PL switches to the contrary 11 % scenario",
			phProjections.Any(item => item.Target == "PL" && item.SourceId == "P-19" && item.Probability == "11 %"
				&& item.State == ProjectionState.Active && item.IsOpposite));
		Check("PL no longer shows the initial 76 %",
			phProjections.All(item => !(item.Target == "PL" && item.Probability == "76 %")));
		Check("contrary PH/PL scenario starts at the first extreme bar",
			phProjections.First(item => item.Target == "PL").ActivationBar == phSnapshot.PreviousHighTouchBar);

		FeedCandle(previous, previousBar++, new DateTime(2026, 3, 11, 9, 32, 0), 20_050m, 20_060m, 19_890m, 19_900m);

		var bothPrevious = ProjectionEngine.Build(previous.Snapshot());

		Check("PL reached keeps the contrary 11 % and changes state",
			bothPrevious.Any(item => item.Target == "PL" && item.SourceId == "P-19" && item.Probability == "11 %" && item.IsReached));
		Check("PH stays reached with 76 %",
			bothPrevious.Any(item => item.Target == "PH" && item.SourceId == "P-18" && item.Probability == "76 %" && item.IsReached));

		// --- IB: P-16 is tested after the first hour; the contrary P-17 switches to 21 %.
		var drive = Engine();
		var driveBar = 0;
		FeedCandle(drive, driveBar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_120m, 19_995m, 20_115m);
		FeedCandle(drive, driveBar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_115m, 20_180m, 20_110m, 20_175m);
		FeedCandle(drive, driveBar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_170m, 20_175m, 20_100m, 20_150m);

		var ibClosed = drive.Snapshot();
		var ibClosedProjections = ProjectionEngine.Build(ibClosed);

		Check("IB closed without a touch keeps both P-16 figures",
			ibClosed.InitialBalance.IsComplete && ibClosed.InitialBalanceHighTestBar == -1 && ibClosed.InitialBalanceLowTestBar == -1
			&& ibClosedProjections.Any(item => item.Target == "IBH" && item.SourceId == "P-16" && item.Probability == "96 %" && item.State == ProjectionState.Active)
			&& ibClosedProjections.Any(item => item.Target == "IBL" && item.SourceId == "P-16" && item.Probability == "96 %" && item.State == ProjectionState.Active));
		Check("P-16 waits until an IB extreme is tested after the first hour",
			Stat(ProbabilityEngine.Build(ibClosed), "P-16").State == "PENDIENTE");

		FeedCandle(drive, driveBar++, new DateTime(2026, 3, 11, 11, 0, 0), 20_150m, 20_190m, 20_160m, 20_180m);

		var ibTouched = drive.Snapshot();
		var ibTouchedProjections = ProjectionEngine.Build(ibTouched);
		var ibOpposite = ibTouchedProjections.First(item => item.Target == "IBL");

		Check("IBH reached after the first hour keeps 96 %",
			ibTouchedProjections.Any(item => item.Target == "IBH" && item.SourceId == "P-16" && item.Probability == "96 %" && item.IsReached));
		Check("P-16 is done after the post-IB touch",
			Stat(ProbabilityEngine.Build(ibTouched), "P-16").State == "CUMPLIDO");
		Check("IBL switches to P-17 21 % as the opposite extreme without the initial 96 %",
			ibOpposite.SourceId == "P-17" && ibOpposite.HasProbability && ibOpposite.Probability == "21 %"
			&& ibOpposite.Scenario == "EXTREMO CONTRARIO" && ibOpposite.IsOpposite && ibOpposite.IsDrawn
			&& ibOpposite.State == ProjectionState.Active && ibOpposite.Price == ibTouched.InitialBalance.Low
			&& ibOpposite.ActivationBar == ibTouched.InitialBalanceHighTestBar
			&& ibTouchedProjections.All(item => !(item.Target == "IBL" && item.Probability == "96 %")));
		Check("P-17 is shown in the shared block with the same 21 %",
			DashboardBuilder.Build(new DashboardOptions(), "NQ", ibTouched, null,
				ProbabilityEngine.Build(ibTouched), ibTouchedProjections)
				.First(section => section.Title == "PROBABILIDADES Y PROYECCIONES ACTIVAS")
				.Rows.Any(row => row.Target == "IBL" && row.Label == "ALCANCE IBH → EXTREMO CONTRARIO"
					&& row.Extra == "21 %" && row.BadgeText == "ACTIVO" && row.HasBar
					&& Math.Abs((row.BarTo ?? 0) - 0.21) < 1e-9));

		// IBL reached first: IBH switches to the contrary 21 % and is drawn.
		var lowSide = Engine();
		var lowSideBar = 0;
		FeedCandle(lowSide, lowSideBar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_100m, 19_900m, 20_050m);
		FeedCandle(lowSide, lowSideBar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_050m, 20_060m, 19_950m, 19_980m);
		FeedCandle(lowSide, lowSideBar++, new DateTime(2026, 3, 11, 10, 30, 0), 19_980m, 20_030m, 19_960m, 19_970m);
		FeedCandle(lowSide, lowSideBar++, new DateTime(2026, 3, 11, 11, 0, 0), 19_970m, 19_980m, 19_880m, 19_910m);

		var lowSnapshot = lowSide.Snapshot();
		var lowIbProjections = ProjectionEngine.Build(lowSnapshot);
		var ibhOpposite = lowIbProjections.First(item => item.Target == "IBH");

		Check("IBL reached first keeps 96 % and is reached",
			lowIbProjections.Any(item => item.Target == "IBL" && item.SourceId == "P-16" && item.Probability == "96 %" && item.IsReached)
			&& lowSnapshot.InitialBalanceLowTestBar == 3 && lowSnapshot.InitialBalanceHighTestBar == -1);
		Check("IBH switches to 21 % as the opposite extreme and is drawn",
			ibhOpposite.SourceId == "P-17" && ibhOpposite.HasProbability && ibhOpposite.Probability == "21 %"
			&& ibhOpposite.Scenario == "EXTREMO CONTRARIO" && ibhOpposite.State == ProjectionState.Active
			&& ibhOpposite.Price == 20_100m && ibhOpposite.ActivationBar == lowSnapshot.InitialBalanceLowTestBar
			&& ibhOpposite.IsDrawn && lowIbProjections.All(item => !(item.Target == "IBH" && item.Probability == "96 %")));

		// --- Half GAP 94 % (P-22): applies only from outside the previous range.
		// Open inside prev (19 900-20 100), previous close 20 000, open 20 030: gap exists.
		var insideGap = Engine();
		var insideBar = 0;
		FeedCandle(insideGap, insideBar++, new DateTime(2026, 3, 10, 9, 31, 0), 20_000m, 20_100m, 19_900m, 20_000m);
		FeedCandle(insideGap, insideBar++, new DateTime(2026, 3, 10, 15, 59, 0), 20_000m, 20_050m, 19_950m, 20_000m);
		FeedCandle(insideGap, insideBar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_030m, 20_060m, 20_020m, 20_050m);

		var insideSnapshot = insideGap.Snapshot();
		var insideStats = ProbabilityEngine.Build(insideSnapshot);
		var insideProjections = ProjectionEngine.Build(insideSnapshot);
		var insideHg = insideProjections.First(item => item.Target == "HG");

		Check("inside-prev open with gap is classified as inside",
			insideSnapshot.Opening == OpeningLocation.Inside && insideSnapshot.Gap.IsValid);
		Check("inside-prev open hides the 94 % catalog figure P-22", !Has(insideStats, "P-22"));
		Check("inside-prev HALF GAP has no 94 % and is NO APLICABLE",
			insideHg.SourceId == "P-22" && !insideHg.HasProbability && insideHg.Probability == ProjectionEngine.NotApplicableProbability
			&& insideHg.State == ProjectionState.NotApplicable && insideHg.Scenario == "HALF GAP" && !insideHg.IsDrawn);
		Check("inside-prev HALF GAP reason is SIN CONDICIÓN (open must be outside)",
			insideHg.Note.StartsWith("SIN CONDICIÓN") && insideHg.Note.Contains("FUERA DEL RANGO PREVIO"));
		Check("inside-prev HALF GAP keeps its price as a level",
			TargetEngine.BuildLevels(insideSnapshot, 0.25m).Any(level => level.Name == "HG"
				&& Math.Abs(level.Price - insideSnapshot.Gap.HalfGap) < 0.0001m));

		var insideSections = DashboardBuilder.Build(new DashboardOptions(), "NQ", insideSnapshot, null, insideStats, insideProjections);
		var insideRow = insideSections.First(section => section.Title == "PROBABILIDADES Y PROYECCIONES ACTIVAS")
			.Rows.First(row => row.Target == "HG");

		Check("inside-prev dashboard row shows NO APLICABLE, SIN CONDICIÓN note and no 94 %",
			insideRow.BadgeText == "NO APLICABLE" && insideRow.Extra == "NO APLICA"
			&& !insideRow.HasBar && insideRow.Note.Contains("SIN CONDICIÓN")
			&& insideSections.First(section => section.Title == "PROBABILIDADES")
				.Rows.All(row => !row.Label.StartsWith("P-22")));

		// Open above the previous range (20 200 > 20 150): the 94 % applies.
		var outsideGap = Engine();
		var outsideBar = 0;
		FeedCandle(outsideGap, outsideBar++, new DateTime(2026, 3, 10, 9, 31, 0), 20_000m, 20_150m, 19_900m, 20_000m);
		FeedCandle(outsideGap, outsideBar++, new DateTime(2026, 3, 10, 15, 59, 0), 20_000m, 20_150m, 19_950m, 20_000m);
		FeedCandle(outsideGap, outsideBar++, new DateTime(2026, 3, 11, 9, 31, 0), 20_200m, 20_230m, 20_190m, 20_210m);

		var outsideSnapshot = outsideGap.Snapshot();
		var outsideStats = ProbabilityEngine.Build(outsideSnapshot);
		var outsideProjections = ProjectionEngine.Build(outsideSnapshot);
		var outsideHg = outsideProjections.First(item => item.Target == "HG");

		Check("outside-prev open with gap is classified as out of range",
			outsideSnapshot.Opening == OpeningLocation.AboveRange && outsideSnapshot.Gap.IsValid);
		Check("outside-prev HALF GAP uses P-22 94 % and is drawn",
			outsideHg.SourceId == "P-22" && outsideHg.HasProbability && outsideHg.Probability == "94 %"
			&& outsideHg.State == ProjectionState.Active && outsideHg.IsDrawn);
		Check("outside-prev catalog shows P-22 with the same 94 %",
			Has(outsideStats, "P-22") && Stat(outsideStats, "P-22").Value == "94 %");

		var outsideSections = DashboardBuilder.Build(new DashboardOptions(), "NQ", outsideSnapshot, null, outsideStats, outsideProjections);
		var outsideRow = outsideSections.First(section => section.Title == "PROBABILIDADES Y PROYECCIONES ACTIVAS")
			.Rows.First(row => row.Target == "HG");

		Check("outside-prev dashboard row shows 94 %, ACTIVO and its bar",
			outsideRow.Extra == "94 %" && outsideRow.BadgeText == "ACTIVO" && outsideRow.HasBar
			&& Math.Abs((outsideRow.BarTo ?? 0) - 0.94) < 1e-9
			&& outsideSections.First(section => section.Title == "PROBABILIDADES")
				.Rows.Any(row => row.Label.StartsWith("P-22") && row.Value == "94 %"));

		// --- ORB break has no rule: no projection is created.
		var orb = Engine();
		var orbBar = 0;
		FeedCandle(orb, orbBar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_040m, 19_960m, 20_000m);
		FeedCandle(orb, orbBar++, new DateTime(2026, 3, 11, 9, 45, 0), 20_000m, 20_080m, 19_920m, 20_070m);

		var orbProjections = ProjectionEngine.Build(orb.Snapshot());

		Check("ORB break creates no projection",
			orbProjections.All(item => item.Target != "ORBH" && item.Target != "ORBL" && !item.Event.Contains("ORB") && !item.Scenario.Contains("ORB")));

		// --- IB break down: T-01 extensions start at the break bar.
		var down = Engine();
		var downBar = 0;
		FeedCandle(down, downBar++, new DateTime(2026, 3, 11, 9, 30, 0), 20_000m, 20_060m, 19_990m, 20_050m);
		FeedCandle(down, downBar++, new DateTime(2026, 3, 11, 10, 0, 0), 20_050m, 20_100m, 20_040m, 20_060m);
		FeedCandle(down, downBar++, new DateTime(2026, 3, 11, 10, 30, 0), 20_060m, 20_090m, 20_020m, 20_070m);
		FeedCandle(down, downBar++, new DateTime(2026, 3, 11, 11, 0, 0), 20_070m, 20_070m, 19_950m, 19_960m);

		var downSnapshot = down.Snapshot();
		var downTargets = TargetEngine.BuildExtensions(downSnapshot, 0.25m, ExtensionAnchor.BrokenExtreme);
		var downProjections = ProjectionEngine.Build(downSnapshot, downTargets);
		var downExtensions = downProjections.Where(item => item.SourceId == "T-01").ToList();

		Check("IB break down on a non Normal Variation day stays as reference",
			downSnapshot.DayType != DayType.NormalVariation && downExtensions.Count == 0
			&& downTargets.Count == 8 && downTargets.All(item => item.IsReference));

		// --- States: no invalidation rule exists; discarded scenarios are not drawn.
		Check("no projection is invalidated without a written rule",
			onhProjections.Concat(hugeProjections).Concat(phProjections).Concat(ibTouchedProjections)
				.All(item => item.State != ProjectionState.Invalidated));
		Check("discarded and not applicable scenarios are not drawn",
			onhProjections.Concat(hugeProjections).Concat(phProjections).Concat(ibTouchedProjections)
				.Where(item => item.State is ProjectionState.Discarded or ProjectionState.NotApplicable)
				.All(item => !item.IsDrawn));
		Check("reached projections stay drawn",
			onhProjections.Concat(phProjections).Concat(ibTouchedProjections)
				.Where(item => item.IsReached).All(item => item.IsDrawn));
	}

	/// <summary>
	/// The main structure (opening type, OTF, phase, day type) uses 30-minute
	/// candles on the 1, 3, 5 and 15 minute charts. 5-minute movement cannot be
	/// built on 3 and 15 minute charts and stays INDETERMINADO.
	/// </summary>
	private static void StructureIsIndependentOfChartTimeframe()
	{
		var start = new DateTime(2026, 3, 11, 9, 30, 0);
		var minutes = new List<SessionCandle>();

		for (var m = 0; m < 180; m++)
		{
			var price = 20_000m + m * 1.5m;
			minutes.Add(new SessionCandle(ToBarTime(start.AddMinutes(m)), price, price + 4m,
				m == 0 ? 19_999m : price - 1m, price + 2m, 100m));
		}

		SessionSnapshot Build(int timeframe)
		{
			var engine = Engine();
			var bar = 0;

			for (var i = 0; i < minutes.Count; i += timeframe)
			{
				var group = minutes.Skip(i).Take(timeframe).ToList();
				var candle = new SessionCandle(
					group[0].Time,
					group[0].Open,
					group.Max(item => item.High),
					group.Min(item => item.Low),
					group[^1].Close,
					group.Sum(item => item.Volume));

				engine.Apply(candle, bar++);
			}

			return engine.Snapshot();
		}

		var one = Build(1);
		var three = Build(3);
		var five = Build(5);
		var fifteen = Build(15);

		foreach (var (label, snapshot) in new[] { ("1m", one), ("3m", three), ("5m", five), ("15m", fifteen) })
		{
			Check("main structure opening on " + label + " chart",
				snapshot.OpeningType == OpeningType.OpenDriveUp);
			Check("main structure OTF on " + label + " chart",
				snapshot.OtfDirection == OtfDirection.Up && snapshot.OtfCount == one.OtfCount && one.OtfCount == 5);
			Check("main structure phase on " + label + " chart",
				snapshot.MarketPhase == MarketPhase.TrendUp);
			Check("day type on " + label + " chart", snapshot.DayType == one.DayType);
			Check("structure is reliable on " + label + " chart", snapshot.OpeningContextReliable);
		}

		Check("5-minute reading is available on 1 minute chart", one.ImmediateReliable);
		Check("5-minute reading is available on 5 minute chart", five.ImmediateReliable);
		Check("3 minute chart cannot build the 5-minute reading", !three.ImmediateReliable && three.ImmediateCandles == 0);
		Check("15 minute chart cannot build the 5-minute reading", !fifteen.ImmediateReliable && fifteen.ImmediateCandles == 0);

		var fifteenRows = DashboardBuilder.Build(new DashboardOptions(), "NQ", fifteen)
			.SelectMany(section => section.Rows).ToList();

		Check("15 minute chart shows INDETERMINADO for the immediate movement",
			fifteenRows.Any(row => row.Label == "DIRECCIÓN 5M" && row.Value == "INDETERMINADO")
			&& fifteenRows.Any(row => row.Label == "IMPULSO INMEDIATO" && row.Value == "INDETERMINADO")
			&& fifteenRows.Any(row => row.Label == "TENDENCIA ESTRUCTURAL" && row.Value == "ALCISTA"));
	}

	/// <summary>
	/// Bearish 5-minute candles inside a 30-minute bucket do not change an
	/// up 30-minute structure; bullish 5-minute candles do not change a down one.
	/// </summary>
	private static void ImmediateMovementIsSeparateFromStructure()
	{
		var start = new DateTime(2026, 3, 11, 9, 30, 0);

		// 9:30-11:00: three rising 30m candles. 11:00-11:10: two bearish 5m candles.
		var up = Engine();
		var upBar = 0;

		for (var b = 0; b < 18; b++)
		{
			var price = 20_000m + b * 6m;
			FeedCandle(up, upBar++, start.AddMinutes(b * 5), price, price + 5m, price - 1m, price + 4m);
		}

		FeedCandle(up, upBar++, start.AddMinutes(90), 20_106m, 20_106m, 20_090m, 20_092m);
		FeedCandle(up, upBar++, start.AddMinutes(95), 20_092m, 20_094m, 20_075m, 20_078m);
		FeedCandle(up, upBar++, start.AddMinutes(100), 20_078m, 20_080m, 20_070m, 20_072m);

		var upSnapshot = up.Snapshot();
		var upRows = DashboardBuilder.Build(new DashboardOptions(), "NQ", upSnapshot)
			.SelectMany(section => section.Rows).ToList();

		Check("two bearish 5m candles do not change the 30m up structure",
			upSnapshot.OtfDirection == OtfDirection.Up && upSnapshot.OtfCount == 3
			&& upSnapshot.MarketPhase == MarketPhase.TrendUp);
		Check("immediate 5m direction is down while the structure is up",
			upSnapshot.ImmediateDirection == OtfDirection.Down && upSnapshot.ImmediateImpulse == OtfDirection.Down
			&& upSnapshot.ImmediateImpulseCount == 3);
		Check("dashboard shows structure and immediate movement apart",
			upRows.Any(row => row.Label == "TENDENCIA ESTRUCTURAL" && row.Value == "ALCISTA")
			&& upRows.Any(row => row.Label == "FASE DE MERCADO" && row.Value == "TENDENCIA ALCISTA")
			&& upRows.Any(row => row.Label == "DIRECCIÓN 5M" && row.Value == "BAJISTA")
			&& upRows.Any(row => row.Label == "IMPULSO INMEDIATO" && row.Value == "BAJISTA x3"));

		// 9:30-11:00: three falling 30m candles. 11:00-11:10: two bullish 5m candles.
		var down = Engine();
		var downBar = 0;

		for (var b = 0; b < 18; b++)
		{
			var price = 20_200m - b * 6m;
			FeedCandle(down, downBar++, start.AddMinutes(b * 5), price, price + 1m, price - 5m, price - 4m);
		}

		FeedCandle(down, downBar++, start.AddMinutes(90), 20_094m, 20_110m, 20_095m, 20_108m);
		FeedCandle(down, downBar++, start.AddMinutes(95), 20_108m, 20_125m, 20_106m, 20_122m);
		FeedCandle(down, downBar++, start.AddMinutes(100), 20_122m, 20_130m, 20_118m, 20_120m);

		var downSnapshot = down.Snapshot();
		var downRows = DashboardBuilder.Build(new DashboardOptions(), "NQ", downSnapshot)
			.SelectMany(section => section.Rows).ToList();

		Check("two bullish 5m candles do not change the 30m down structure",
			downSnapshot.OtfDirection == OtfDirection.Down && downSnapshot.OtfCount == 3
			&& downSnapshot.MarketPhase == MarketPhase.TrendDown);
		Check("immediate 5m direction is up while the structure is down",
			downSnapshot.ImmediateDirection == OtfDirection.Up && downSnapshot.ImmediateImpulse == OtfDirection.Up
			&& downSnapshot.ImmediateImpulseCount == 3);
		Check("dashboard keeps the down structure with an up 5m bounce",
			downRows.Any(row => row.Label == "TENDENCIA ESTRUCTURAL" && row.Value == "BAJISTA")
			&& downRows.Any(row => row.Label == "FASE DE MERCADO" && row.Value == "TENDENCIA BAJISTA")
			&& downRows.Any(row => row.Label == "DIRECCIÓN 5M" && row.Value == "ALCISTA")
			&& downRows.Any(row => row.Label == "IMPULSO INMEDIATO" && row.Value == "ALCISTA x3"));

		// Not enough data to confirm the structure: INDETERMINADO, not a guess.
		var thin = Engine();
		FeedCandle(thin, 0, start, 20_000m, 20_050m, 19_990m, 20_040m);

		var thinSnapshot = thin.Snapshot();
		var thinRows = DashboardBuilder.Build(new DashboardOptions(), "NQ", thinSnapshot)
			.SelectMany(section => section.Rows).ToList();

		Check("insufficient data leaves the structure undetermined",
			thinSnapshot.MarketPhase == MarketPhase.Undetermined && thinSnapshot.OtfDirection == OtfDirection.None);
		Check("dashboard shows INDETERMINADO without enough structure data",
			thinRows.Any(row => row.Label == "FASE DE MERCADO" && row.Value == "INDETERMINADO")
			&& thinRows.Any(row => row.Label == "OTF" && row.Value == "INDETERMINADO")
			&& thinRows.Any(row => row.Label == "TENDENCIA ESTRUCTURAL" && row.Value == "INDETERMINADO"));
	}

	/// <summary>
	/// Contextual IB extensions: Normal Variation Day shows the broken side as
	/// operational and the opposite side as a reference; Normal Day and other
	/// sessions keep every extension as a reference; no valid break, no boxes.
	/// </summary>
	private static void ContextualIbExtensions()
	{
		SessionEngine Feed(params (DateTime Time, decimal Open, decimal High, decimal Low, decimal Close)[] bars)
		{
			var engine = Engine();
			var index = 0;

			foreach (var bar in bars)
				FeedCandle(engine, index++, bar.Time, bar.Open, bar.High, bar.Low, bar.Close);

			return engine;
		}

		DateTime At(int hour, int minute) => new(2026, 3, 11, hour, minute, 0);

		// --- Normal Variation Day up: Open Drive up, IB 130 points, opening excess.
		var up = Feed(
			(At(9, 30), 20_000m, 20_060m, 19_995m, 20_055m),
			(At(10, 0), 20_065m, 20_125m, 20_060m, 20_120m),
			(At(10, 30), 20_120m, 20_140m, 20_110m, 20_135m));

		var upSnapshot = up.Snapshot();
		var upTargets = TargetEngine.BuildExtensions(upSnapshot, 0.25m, ExtensionAnchor.BrokenExtreme);
		var upProjections = ProjectionEngine.Build(upSnapshot, upTargets);
		var upT01 = upProjections.Where(item => item.SourceId == "T-01").ToList();
		var upRows = upTargets.Where(item => item.Name.EndsWith(" U", StringComparison.Ordinal)).ToList();
		var downRows = upTargets.Where(item => item.Name.EndsWith(" D", StringComparison.Ordinal)).ToList();

		Check("Normal Variation up day is classified with the three partial filters",
			upSnapshot.DayType == DayType.NormalVariation && upSnapshot.NormalVariation
			&& upSnapshot.OpeningType == OpeningType.OpenDriveUp
			&& upSnapshot.InitialBalance.Size == 130m && upSnapshot.InitialBalanceBreakUpBar == 2);
		Check("Normal Variation up shows four operational up extensions",
			upRows.Count == 4 && upRows.All(item => !item.IsReference));
		Check("Normal Variation up keeps the down side as four references",
			downRows.Count == 4 && downRows.All(item => item.IsReference && item.ContextNote.Contains("LADO CONTRARIO")));
		Check("Normal Variation up projects only the four up extensions",
			upT01.Count == 4 && upT01.All(item => item.Event == "RUPTURA IBH" && item.Target.EndsWith(" U"))
			&& upT01.All(item => item.ActivationBar == 2 && !item.HasProbability && item.Probability == ProjectionEngine.NoProbability));
		Check("Normal Variation up extension prices come from the IB high",
			upT01.Select(item => item.Price).SequenceEqual(new[] { 20_190m, 20_255m, 20_320m, 20_385m }));
		Check("Normal Variation up down-side prices come from the IB low",
			downRows[0].Price == 19_930m && downRows[3].Price == 19_735m);

		var upSections = DashboardBuilder.Build(new DashboardOptions(), "NQ", upSnapshot, upTargets,
			ProbabilityEngine.Build(upSnapshot), upProjections);
		var upObjectives = upSections.First(section => section.Title == "OBJETIVOS");

		Check("dashboard marks the Normal Variation context",
			upSections.First(section => section.Title == "CONTEXTO DE MERCADO")
				.Rows.Any(row => row.Label == "NORMAL VARIATION" && row.Value == "SÍ"));
		Check("dashboard separates operational and reference IB extensions",
			upObjectives.Rows.Any(row => row.Label == "EXTENSIONES IB")
			&& upObjectives.Rows.Any(row => row.Label == "EXTENSIONES IB (REFERENCIA)")
			&& upObjectives.Rows.Count(row => row.Label.StartsWith("IB ") && row.BadgeText == "REFERENCIA") == 4
			&& upObjectives.Rows.Count(row => row.Label.StartsWith("IB ") && row.BadgeText != "REFERENCIA") == 4);

		// The price reaches IB 50%: the target and the projection stay and change state.
		FeedCandle(up, 3, At(11, 0), 20_135m, 20_200m, 20_130m, 20_195m);

		var upLater = up.Snapshot();
		var upLaterTargets = TargetEngine.BuildExtensions(upLater, 0.25m, ExtensionAnchor.BrokenExtreme);
		var upLaterProjections = ProjectionEngine.Build(upLater, upLaterTargets);

		Check("an operational up extension changes to reached and stays projected",
			upLaterTargets.Any(item => item.Name == "IB 50% U" && !item.IsReference && item.State == TargetState.Reached)
			&& upLaterProjections.Any(item => item.SourceId == "T-01" && Math.Abs(item.Price - 20_190m) < 0.0001m && item.IsReached)
			&& upLaterProjections.Any(item => item.SourceId == "T-01" && Math.Abs(item.Price - 20_385m) < 0.0001m && item.State == ProjectionState.Active));

		// --- Normal Variation Day down.
		var down = Feed(
			(At(9, 30), 20_200m, 20_205m, 20_140m, 20_145m),
			(At(10, 0), 20_135m, 20_140m, 20_075m, 20_080m),
			(At(10, 30), 20_080m, 20_090m, 20_060m, 20_075m));

		var downSnapshot = down.Snapshot();
		var downTargets = TargetEngine.BuildExtensions(downSnapshot, 0.25m, ExtensionAnchor.BrokenExtreme);
		var downProjections = ProjectionEngine.Build(downSnapshot, downTargets);
		var downT01 = downProjections.Where(item => item.SourceId == "T-01").ToList();

		Check("Normal Variation down day is classified",
			downSnapshot.DayType == DayType.NormalVariation
			&& downSnapshot.OpeningType == OpeningType.OpenDriveDown
			&& downSnapshot.InitialBalanceBreakDownBar == 2 && downSnapshot.InitialBalanceBreakUpBar == -1);
		Check("Normal Variation down projects only the four down extensions",
			downT01.Count == 4 && downT01.All(item => item.Event == "RUPTURA IBL" && item.Target.EndsWith(" D"))
			&& downT01.Select(item => item.Price).SequenceEqual(new[] { 20_010m, 19_945m, 19_880m, 19_815m }));
		Check("Normal Variation down keeps the up side as four references",
			downTargets.Count(item => item.Name.EndsWith(" U", StringComparison.Ordinal) && item.IsReference) == 4);

		// --- Normal Day: no continuation target; all extensions are references.
		var normal = Feed(
			(At(9, 30), 20_000m, 20_240m, 19_990m, 20_235m),
			(At(10, 0), 20_245m, 20_260m, 20_240m, 20_255m),
			(At(10, 30), 20_255m, 20_280m, 20_250m, 20_270m));

		var normalSnapshot = normal.Snapshot();
		var normalTargets = TargetEngine.BuildExtensions(normalSnapshot, 0.25m, ExtensionAnchor.BrokenExtreme);
		var normalProjections = ProjectionEngine.Build(normalSnapshot, normalTargets);
		var normalSections = DashboardBuilder.Build(new DashboardOptions(), "NQ", normalSnapshot, normalTargets,
			ProbabilityEngine.Build(normalSnapshot), normalProjections);
		var normalObjectives = normalSections.First(section => section.Title == "OBJETIVOS");

		Check("Normal Day keeps every extension as a reference",
			normalSnapshot.DayType == DayType.NormalDay && normalSnapshot.NormalDay
			&& normalTargets.Count == 8 && normalTargets.All(item => item.IsReference && item.ContextNote.Contains("DÍA NORMAL")));
		Check("Normal Day creates no continuation projection",
			normalProjections.All(item => item.SourceId != "T-01"));
		Check("dashboard shows Normal Day extensions only as references",
			normalSections.First(section => section.Title == "CONTEXTO DE MERCADO")
				.Rows.Any(row => row.Label == "DÍA NORMAL" && row.Value == "SÍ")
			&& !normalObjectives.Rows.Any(row => row.Label == "EXTENSIONES IB")
			&& normalObjectives.Rows.Count(row => row.Label.StartsWith("IB ") && row.BadgeText == "REFERENCIA") == 8);

		// --- No valid break: the price stays inside the IB after it closes.
		var noBreak = Feed(
			(At(9, 30), 20_000m, 20_060m, 19_995m, 20_055m),
			(At(10, 0), 20_065m, 20_125m, 20_060m, 20_120m),
			(At(10, 30), 20_120m, 20_124m, 20_100m, 20_110m));

		var noBreakSnapshot = noBreak.Snapshot();

		Check("no extension exists without a valid IB break",
			noBreakSnapshot.InitialBalanceBreakUpBar == -1 && noBreakSnapshot.InitialBalanceBreakDownBar == -1
			&& TargetEngine.BuildExtensions(noBreakSnapshot, 0.25m, ExtensionAnchor.BrokenExtreme).Count == 0
			&& ProjectionEngine.Build(noBreakSnapshot, TargetEngine.BuildExtensions(noBreakSnapshot, 0.25m, ExtensionAnchor.BrokenExtreme))
				.All(item => item.SourceId != "T-01"));

		// --- Both sides broken: only the first break side is operational.
		var both = Feed(
			(At(9, 30), 20_000m, 20_060m, 19_995m, 20_055m),
			(At(10, 0), 20_065m, 20_125m, 20_060m, 20_120m),
			(At(10, 30), 20_120m, 20_140m, 20_110m, 20_135m),
			(At(11, 0), 20_135m, 20_140m, 19_900m, 19_910m));

		var bothSnapshot = both.Snapshot();
		var bothTargets = TargetEngine.BuildExtensions(bothSnapshot, 0.25m, ExtensionAnchor.BrokenExtreme);
		var bothT01 = ProjectionEngine.Build(bothSnapshot, bothTargets).Where(item => item.SourceId == "T-01").ToList();

		Check("both sides broken keep only the first side operational",
			bothSnapshot.InitialBalanceBreakUpBar == 2 && bothSnapshot.InitialBalanceBreakDownBar == 3
			&& bothT01.Count == 4 && bothT01.All(item => item.Target.EndsWith(" U"))
			&& bothTargets.Count(item => item.IsReference && item.Name.EndsWith(" D", StringComparison.Ordinal)) == 4);
	}

	/// <summary>
	/// Spanish dashboard and probability bars: the bar only reads the original
	/// percentage text and there is no current price in the panel.
	/// </summary>
	private static void ProbabilityBarsAndSpanishDashboard()
	{
		var snapshot = FeedTwoDays(20_000m);
		var stats = ProbabilityEngine.Build(snapshot);
		var sections = DashboardBuilder.Build(new DashboardOptions(), "NQ", snapshot, null, stats);
		var titles = sections.Select(section => section.Title).ToList();

		Check("dashboard titles are in Spanish",
			titles.Contains("ESTADO DEL MERCADO") && titles.Contains("RANGOS DE SESIÓN")
			&& titles.Contains("CONTEXTO DE MERCADO") && titles.Contains("PROBABILIDADES"));
		Check("no English section title remains",
			titles.All(title => title != "MARKET STATUS" && title != "SESSION RANGES"
				&& title != "MARKET CONTEXT" && title != "PROBABILITIES" && title != "TARGETS"));

		var status = sections.First(section => section.Title == "ESTADO DEL MERCADO");

		Check("status block has no price row",
			status.Rows.All(row => !row.Label.Contains("PRECIO") && !row.Label.Contains("PRICE")));
		Check("status block separates 30m structure and 5m movement",
			status.Rows.Any(row => row.Label == "ESTRUCTURA PRINCIPAL · 30 MIN")
			&& status.Rows.Any(row => row.Label == "TENDENCIA ESTRUCTURAL")
			&& status.Rows.Any(row => row.Label == "FASE DE MERCADO")
			&& status.Rows.Any(row => row.Label == "OTF")
			&& status.Rows.Any(row => row.Label == "MOVIMIENTO INMEDIATO · 5 MIN")
			&& status.Rows.Any(row => row.Label == "DIRECCIÓN 5M")
			&& status.Rows.Any(row => row.Label == "IMPULSO INMEDIATO"));
		Check("status row values carry no price", status.Rows.All(row => !row.Value.Contains('.')));

		var probabilities = sections.First(section => section.Title == "PROBABILIDADES");
		var inside = probabilities.Rows.First(row => row.Label.StartsWith("P-01"));

		Check("range figure keeps its original text", inside.Value == "64-70 %");
		Check("range figure bar goes from 64 to 70 percent",
			Math.Abs((inside.BarFrom ?? 0) - 0.64) < 1e-9 && Math.Abs((inside.BarTo ?? 0) - 0.70) < 1e-9);

		var previous = probabilities.Rows.First(row => row.Label.StartsWith("P-20"));

		Check("single figure bar uses the same percentage",
			previous.Value == "86 %" && Math.Abs((previous.BarTo ?? 0) - 0.86) < 1e-9 && previous.BarFrom == previous.BarTo);
		Check("probability rows carry their state badge",
			previous.BadgeText == "CUMPL. CIERRE" || previous.BadgeText == "PENDIENTE");
		Check("every probability row has a bar",
			probabilities.Rows.Where(row => row.Label.StartsWith("P-")).All(row => row.HasBar));

		Check("percentage parser reads a range",
			DashboardBuilder.TryParseFraction("64-70 %", out var low, out var high) && low == 0.64 && high == 0.70);
		Check("percentage parser reads an estimate",
			DashboardBuilder.TryParseFraction("45 % EST", out var estLow, out var estHigh) && estLow == 0.45 && estHigh == 0.45);
		Check("percentage parser ignores empty text", !DashboardBuilder.TryParseFraction(string.Empty, out _, out _));
		Check("no projections block without projections",
			sections.All(section => section.Title != "PROBABILIDADES Y PROYECCIONES ACTIVAS"));

		var rows = sections.SelectMany(section => section.Rows).ToList();
		var labels = rows.Select(row => row.Label).ToList();

		Check("state badges are marked as badges",
			rows.Any(row => row.Label == "UBICACIÓN APERTURA" && row.ValueIsBadge));
		Check("dashboard labels are in Spanish",
			!labels.Any(label => label == "OPEN LOCATION" || label == "OPEN TYPE" || label == "SESSION"
				|| label == "PHASE" || label == "TARGETS" || label == "BAR SIZE"));
	}

	/// <summary>Label column: no overlap, order kept and inside the visible area.</summary>
	private static void LabelLayoutAvoidsOverlap()
	{
		var spaced = LabelLayout.Arrange(new[] { 100, 300 }, new[] { 16, 16 }, 10, 500, 2);

		Check("far labels keep their center", spaced[0] == 92 && spaced[1] == 292);

		var crowded = LabelLayout.Arrange(new[] { 100, 100, 100, 100, 100 }, new[] { 14, 14, 14, 14, 14 }, 2, 200, 2);
		var separated = true;

		for (var i = 1; i < crowded.Length; i++)
			separated &= crowded[i] >= crowded[i - 1] + 14 + 2;

		Check("crowded labels never overlap", separated);
		Check("crowded labels stay inside the chart", crowded[0] >= 2 && crowded[^1] + 14 <= 200);

		var bottom = LabelLayout.Arrange(new[] { 195, 196, 197 }, new[] { 14, 14, 14 }, 2, 200, 2);

		Check("labels at the bottom are pushed up",
			bottom[2] + 14 <= 200 && bottom[1] >= bottom[0] + 16 && bottom[2] >= bottom[1] + 16);

		var mixed = LabelLayout.Arrange(new[] { 50, 60 }, new[] { 20, 12 }, 0, 100, 2);

		Check("labels of different heights keep the gap", mixed[1] >= mixed[0] + 20 + 2);
	}

	private static void LongHistoryPerformance()
	{
		var engine = Engine();
		var bar = 0;
		var price = 20_000m;
		var watch = System.Diagnostics.Stopwatch.StartNew();

		for (var day = 0; day < 15; day++)
		{
			var date = new DateTime(2026, 3, 2, 0, 0, 0).AddDays(day);

			if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
				continue;

			foreach (var time in SessionMinutes(date, overnight: true))
			{
				price = NextPrice(price, bar);
				Feed(engine, bar++, time, price, price + 5m, price - 5m);
			}

			foreach (var time in SessionMinutes(date, overnight: false))
			{
				price = NextPrice(price, bar);
				Feed(engine, bar++, time, price, price + 5m, price - 5m);
			}
		}

		watch.Stop();

		Console.WriteLine($"     {bar} bars in {watch.ElapsedMilliseconds} ms");
		Check("20k bars under 3 s", watch.ElapsedMilliseconds < 3000);
	}

	// ----------------------------------------------------------------- helpers

	private static SessionEngine Engine() => new(SessionSpec.Default);

	/// <summary>
	/// The one-minute bars of a session day: overnight 18:00 → 09:29 and RTH 09:30 → 15:59.
	/// </summary>
	private static IEnumerable<DateTime> SessionMinutes(DateTime date, bool overnight)
	{
		var start = overnight
			? date.AddDays(-1).AddHours(18)
			: date.AddHours(9).AddMinutes(30);

		var count = overnight ? 930 : 390;

		for (var i = 0; i < count; i++)
			yield return start.AddMinutes(i);
	}

	/// <summary>Deterministic price walk, so a failure can be reproduced.</summary>
	private static decimal NextPrice(decimal price, int bar)
	{
		var step = bar % 7 switch
		{
			0 => 2.5m,
			1 => -1.5m,
			2 => 0.5m,
			3 => -3m,
			4 => 1m,
			5 => 4m,
			_ => -0.5m
		};

		return Math.Max(1_000m, price + step);
	}

	private static SessionSnapshot FeedTwoDays(decimal secondDayOpen)
	{
		var engine = Engine();
		var bar = 0;

		Feed(engine, bar++, new DateTime(2026, 3, 10, 9, 31, 0), 20_000m, 20_100m, 19_900m);
		Feed(engine, bar++, new DateTime(2026, 3, 10, 15, 59, 0), 20_000m, 20_100m, 19_900m);
		Feed(engine, bar++, new DateTime(2026, 3, 10, 19, 0, 0), 20_000m, 20_010m, 19_990m);
		Feed(engine, bar++, new DateTime(2026, 3, 11, 9, 31, 0), secondDayOpen, secondDayOpen + 20m, secondDayOpen - 20m);

		return engine.Snapshot();
	}

	/// <summary>One bar given in New York wall clock; the bar time is converted to UTC.</summary>
	private static void Feed(
		SessionEngine engine,
		int bar,
		DateTime newYorkTime,
		decimal open,
		decimal high,
		decimal low)
		=> engine.Apply(Bar(ToBarTime(newYorkTime), open, high, low), bar);

	/// <summary>One bar with an explicit close, for the 30-minute context rules.</summary>
	private static void FeedCandle(
		SessionEngine engine,
		int bar,
		DateTime newYorkTime,
		decimal open,
		decimal high,
		decimal low,
		decimal close)
		=> engine.Apply(new SessionCandle(ToBarTime(newYorkTime), open, high, low, close, 100m), bar);

	private static SessionCandle Bar(DateTime time, decimal open, decimal high, decimal low) =>
		new(time, open, high, low, open, 100m);

	/// <summary>
	/// One synthetic overnight bar that trades every price of the range, with the
	/// given volume at each step. Bars are single, so the profile is exact.
	/// </summary>
	private static SessionCandle OvernightProfile(decimal start, decimal step, params decimal[] volumes)
		=> ProfileBar(new DateTime(2026, 3, 10, 19, 0, 0), start, step, volumes);

	/// <summary>One bar that trades every price of its range with the given volume.</summary>
	private static SessionCandle ProfileBar(DateTime newYorkTime, decimal start, decimal step, params decimal[] volumes)
	{
		var levels = new List<PriceLevelVolume>(volumes.Length);

		for (var i = 0; i < volumes.Length; i++)
			levels.Add(new PriceLevelVolume(start + i * step, volumes[i]));

		return new SessionCandle(
			ToBarTime(newYorkTime),
			start,
			start + (volumes.Length - 1) * step,
			start,
			start,
			volumes.Sum(),
			() => levels);
	}

	private static DateTime ToBarTime(DateTime newYorkTime)
	{
		var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
		var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(newYorkTime, DateTimeKind.Unspecified), zone);

		return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
	}

	private static DateTime Utc(int year, int month, int day, int hour, int minute)
		=> new(year, month, day, hour, minute, 0);

	private static IEnumerable<DateTime> Minutes(DateTime start, int count)
	{
		for (var i = 0; i < count; i++)
			yield return start.AddMinutes(i);
	}

	private static void Check(string name, bool condition)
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
