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

		Check("dashboard has three blocks", sections.Count == 3);
		Check("dashboard shows the overnight row", labels.Contains("OVN"));
		Check("dashboard shows the instrument", values.Contains("NQ"));
		Check("dashboard shows the opening location", labels.Contains("OPEN LOCATION"));
		Check("dashboard does not invent a phase", values.Contains("UNDETERMINED"));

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

	// ----------------------------------------------------------------- helpers

	private static SessionEngine Engine() => new(SessionSpec.Default);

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

	private static SessionCandle Bar(DateTime time, decimal open, decimal high, decimal low) =>
		new(time, open, high, low, open, 100m);

	/// <summary>
	/// One synthetic overnight bar that trades every price of the range, with the
	/// given volume at each step. Bars are single, so the profile is exact.
	/// </summary>
	private static SessionCandle OvernightProfile(decimal start, decimal step, params decimal[] volumes)
	{
		var levels = new List<PriceLevelVolume>(volumes.Length);

		for (var i = 0; i < volumes.Length; i++)
			levels.Add(new PriceLevelVolume(start + i * step, volumes[i]));

		return new SessionCandle(
			ToBarTime(new DateTime(2026, 3, 10, 19, 0, 0)),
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
