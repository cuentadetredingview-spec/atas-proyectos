using AIScenarios.Market;
using SessionIntelligence.Core;

namespace AIScenarios.Tests;

/// <summary>
/// Checks for the Hito 2 data layer. All inputs are synthetic and ATAS-free:
/// fake candle source, raw bars with Bid/Ask/Delta and levels, and the linked
/// Core fed through SessionCandleFactory.
/// </summary>
internal static class MarketDataChecks
{
	public static void Run()
	{
		CandleFactoryChecks();
		OrderFlowBarChecks();
		ReaderChecks();
		QualityChecks();
	}

	// ------------------------------------------------------- SessionCandleFactory

	private static void CandleFactoryChecks()
	{
		var calls = 0;

		var raw = new RawBar
		{
			Time = new DateTime(2026, 3, 11, 13, 30, 0),
			Open = 20000.25m,
			High = 20010.5m,
			Low = 19995.75m,
			Close = 20005m,
			Volume = 1234m,
			Bid = 600m,
			Ask = 700m,
			Delta = -100m,
			Levels = () =>
			{
				calls++;

				return new[]
				{
					new RawPriceLevel(20000m, 100m, 60m, 40m),
					new RawPriceLevel(0m, 50m, 10m, 10m),
					new RawPriceLevel(20001m, 0m, 5m, 5m),
					new RawPriceLevel(20002m, 25m, 0m, 0m)
				};
			}
		};

		var candle = SessionCandleFactory.From(raw);

		Program.Check("factory copies time", candle.Time == raw.Time);
		Program.Check("factory copies open", candle.Open == 20000.25m);
		Program.Check("factory copies high", candle.High == 20010.5m);
		Program.Check("factory copies low", candle.Low == 19995.75m);
		Program.Check("factory copies close", candle.Close == 20005m);
		Program.Check("factory copies volume", candle.Volume == 1234m);
		Program.Check("factory keeps levels lazy", calls == 0);

		var levels = candle.GetLevels();

		Program.Check("factory invokes levels on demand", calls == 1);
		Program.Check("factory filters price <= 0 and volume <= 0 and keeps order",
			levels is not null
			&& levels.Count == 2
			&& levels[0].Price == 20000m
			&& levels[0].Volume == 100m
			&& levels[1].Price == 20002m
			&& levels[1].Volume == 25m);

		var empty = SessionCandleFactory.From(new RawBar
		{
			Time = new DateTime(2026, 3, 11, 13, 30, 0),
			Open = 20000m,
			High = 20010m,
			Low = 19990m,
			Close = 20005m,
			Volume = 10m
		});

		var emptyLevels = empty.GetLevels();

		Program.Check("factory without levels returns an empty list",
			emptyLevels is not null && emptyLevels.Count == 0);
	}

	// -------------------------------------------------------------- OrderFlowBar

	private static void OrderFlowBarChecks()
	{
		var raw = new RawBar
		{
			Time = new DateTime(2026, 3, 11, 13, 30, 0),
			Open = 20000m,
			High = 20010m,
			Low = 19990m,
			Close = 20005m,
			Volume = 100m,
			Bid = 120m,
			Ask = 150m,
			Delta = 30m,
			Levels = () => new[]
			{
				new RawPriceLevel(20000m, 100m, 60m, 40m),
				new RawPriceLevel(-1m, 50m, 10m, 10m),
				new RawPriceLevel(20001m, 10m, 0m, 0m)
			}
		};

		var flow = OrderFlowBar.From(raw);

		Program.Check("order flow keeps bar Bid/Ask/Delta",
			flow.Bid == 120m && flow.Ask == 150m && flow.Delta == 30m);
		Program.Check("order flow keeps levels with price > 0 and their Ask/Bid",
			flow.Levels.Count == 2
			&& flow.Levels[0].Price == 20000m
			&& flow.Levels[0].Ask == 60m
			&& flow.Levels[0].Bid == 40m
			&& flow.Levels[1].Price == 20001m);
		Program.Check("order flow available with bar values", flow.HasBarOrderFlow && flow.IsAvailable);

		var zero = new RawBar
		{
			Time = new DateTime(2026, 3, 11, 13, 30, 0),
			Open = 20000m,
			High = 20010m,
			Low = 19990m,
			Close = 20005m,
			Volume = 100m,
			Levels = () => new[] { new RawPriceLevel(20000m, 100m, 0m, 0m) }
		};

		var zeroFlow = OrderFlowBar.From(zero);

		Program.Check("zero order flow is marked not available",
			!zeroFlow.IsAvailable && !zeroFlow.HasBarOrderFlow && !zeroFlow.HasLevelOrderFlow);
		Program.Check("zero order flow still keeps the level for the profile", zeroFlow.Levels.Count == 1);

		var levelOnly = new RawBar
		{
			Time = new DateTime(2026, 3, 11, 13, 30, 0),
			Open = 20000m,
			High = 20010m,
			Low = 19990m,
			Close = 20005m,
			Volume = 100m,
			Levels = () => new[] { new RawPriceLevel(20000m, 100m, 5m, 0m) }
		};

		var levelFlow = OrderFlowBar.From(levelOnly);

		Program.Check("level Ask makes order flow available without bar values",
			levelFlow.IsAvailable && !levelFlow.HasBarOrderFlow && levelFlow.HasLevelOrderFlow);

		var negative = new RawBar
		{
			Time = new DateTime(2026, 3, 11, 13, 30, 0),
			Open = 20000m,
			High = 20010m,
			Low = 19990m,
			Close = 20005m,
			Volume = 100m,
			Delta = -25m
		};

		var negativeFlow = OrderFlowBar.From(negative);

		Program.Check("negative delta is preserved and counts as available",
			negativeFlow.Delta == -25m && negativeFlow.IsAvailable && negativeFlow.HasBarOrderFlow);
		Program.Check("static empty order flow is not available", !OrderFlowBar.Empty.IsAvailable);
	}

	// ------------------------------------------------------------ AtasCandleReader

	private static void ReaderChecks()
	{
		var bars = new List<RawBar?>
		{
			new()
			{
				Time = new DateTime(2026, 3, 11, 13, 30, 0),
				Open = 20000m,
				High = 20010m,
				Low = 19990m,
				Close = 20005m,
				Volume = 100m
			},
			null,
			new RawBar()
		};

		var reader = new AtasCandleReader(new FakeSource(bars));

		Program.Check("reader rejects a negative index", !reader.TryRead(-1, out _));
		Program.Check("reader rejects an index outside the loaded range",
			!reader.TryRead(bars.Count, out _) && !reader.TryRead(bars.Count + 5, out _));
		Program.Check("reader reads a valid bar",
			reader.TryRead(0, out var read) && read is not null && read.Close == 20005m && read.Volume == 100m);
		Program.Check("reader skips a null bar", !reader.TryRead(1, out _));
		Program.Check("reader skips a bar without time", !reader.TryRead(2, out _));

		var throwing = new AtasCandleReader(new ThrowingSource());

		Program.Check("reader catches a source exception and returns false",
			!throwing.TryRead(0, out var failed) && failed is null);
	}

	// ---------------------------------------------------------------- DataQuality

	private static void QualityChecks()
	{
		var healthyBars = MakeSession(withLevels: true, withOrderFlow: true, barMinutes: 30);
		var (snapshot, flow) = RunSession(healthyBars);
		var report = DataQuality.Evaluate(snapshot, flow);

		Program.Check("synthetic fixture: Bid/Ask/Delta are captured from the bars and levels",
			flow.Bid == 120m && flow.Ask == 150m && flow.Delta == 30m
			&& flow.Levels.Count > 0 && flow.Levels[0].Ask == 3m && flow.Levels[0].Bid == 2m);
		Program.Check("quality healthy: 30m structure is reliable", snapshot.OpeningContextReliable && snapshot.BarMinutes == 30);
		Program.Check("quality healthy: volume profile exists", report.HasVolumeProfile);
		Program.Check("quality healthy: order flow is available", report.OrderFlowAvailable && flow.IsAvailable);
		Program.Check("quality healthy: status OK with no flags",
			report.Status == DataQualityStatus.Ok && report.Flags.Count == 0 && report.IsUsable);

		var (noFlowSnapshot, noFlowBar) = RunSession(MakeSession(withLevels: true, withOrderFlow: false, barMinutes: 30));
		var noFlowReport = DataQuality.Evaluate(noFlowSnapshot, noFlowBar);

		Program.Check("quality without order flow: Warning and NO_ORDER_FLOW flag",
			!noFlowReport.OrderFlowAvailable
			&& noFlowReport.Status == DataQualityStatus.Warning
			&& noFlowReport.Flags.Contains(DataQualityFlags.NoOrderFlow));

		var (noProfileSnapshot, noProfileFlowBar) = RunSession(MakeSession(withLevels: false, withOrderFlow: true, barMinutes: 30));
		var noProfileReport = DataQuality.Evaluate(noProfileSnapshot, noProfileFlowBar);

		Program.Check("quality without volume profile: Warning and NO_VOLUME_PROFILE flag",
			!noProfileReport.HasVolumeProfile
			&& noProfileReport.Status == DataQualityStatus.Warning
			&& noProfileReport.Flags.Contains(DataQualityFlags.NoVolumeProfile));

		var (largeSnapshot, largeFlow) = RunSession(MakeSession(withLevels: true, withOrderFlow: true, barMinutes: 60));
		var largeReport = DataQuality.Evaluate(largeSnapshot, largeFlow);

		Program.Check("quality on 60m bars: Warning and TIMEFRAME_TOO_LARGE flag",
			!largeReport.StructureReliable
			&& largeReport.Status == DataQualityStatus.Warning
			&& largeReport.Flags.Contains(DataQualityFlags.TimeframeTooLarge));

		var badSpec = SessionSpec.Default;
		badSpec.RthEnd = new TimeSpan(9, 0, 0);

		var (badSnapshot, badFlow) = RunSession(healthyBars, badSpec);
		var badReport = DataQuality.Evaluate(badSnapshot, badFlow);

		Program.Check("quality with invalid sessions: Unavailable with SESSIONS_INVALID and NO_DATA",
			!badReport.SessionsValid
			&& badReport.Status == DataQualityStatus.Unavailable
			&& badReport.Flags.Contains(DataQualityFlags.SessionsInvalid)
			&& badReport.Flags.Contains(DataQualityFlags.NoData));

		var staleReport = DataQuality.Evaluate(snapshot, flow, snapshot.NewYorkTime.AddMinutes(10));

		Program.Check("quality marks STALE_BAR on an open market when the bar is old",
			staleReport.Stale
			&& staleReport.Status == DataQualityStatus.Warning
			&& staleReport.Flags.Contains(DataQualityFlags.StaleBar));

		var freshReport = DataQuality.Evaluate(snapshot, flow, snapshot.NewYorkTime.AddMinutes(3));

		Program.Check("quality does not mark a fresh bar as stale",
			!freshReport.Stale
			&& !freshReport.Flags.Contains(DataQualityFlags.StaleBar)
			&& freshReport.Status == DataQualityStatus.Ok);

		var customThreshold = DataQuality.Evaluate(snapshot, flow, snapshot.NewYorkTime.AddMinutes(10), 15);

		Program.Check("quality stale threshold is configurable", !customThreshold.Stale);

		var closedBars = new List<RawBar>(healthyBars)
		{
			MakeBar(new DateTime(2026, 3, 11, 16, 30, 0), 20020m, 20025m, 20015m, 20020m, true, true)
		};

		var (closedSnapshot, closedFlow) = RunSession(closedBars);
		var closedReport = DataQuality.Evaluate(closedSnapshot, closedFlow, closedSnapshot.NewYorkTime.AddHours(2));

		Program.Check("quality on a closed market: SessionClosed, not stale, status OK",
			closedReport.SessionClosed
			&& !closedReport.Stale
			&& !closedReport.Flags.Contains(DataQualityFlags.StaleBar)
			&& closedReport.Status == DataQualityStatus.Ok);

		var nullReport = DataQuality.Evaluate(null);

		Program.Check("quality with a null snapshot: Unavailable with NO_DATA",
			nullReport.Status == DataQualityStatus.Unavailable
			&& nullReport.Flags.Count == 1
			&& nullReport.Flags[0] == DataQualityFlags.NoData);

		// Order flow must never reach the Core: same OHLC and levels with and
		// without Bid/Ask/Delta give the same snapshot.
		var (withoutFlowSnapshot, _) = RunSession(MakeSession(withLevels: true, withOrderFlow: false, barMinutes: 30));
		var coreDiffs = Program.SnapshotDiffs(snapshot, withoutFlowSnapshot);

		Program.Check("order flow does not change the linked Core snapshot", coreDiffs.Count == 0);

		if (coreDiffs.Count > 0)
		{
			foreach (var diff in coreDiffs.Take(5))
				Console.WriteLine($"     DIFF {diff}");
		}
	}

	// ------------------------------------------------------------------ helpers

	private static (SessionSnapshot Snapshot, OrderFlowBar Flow) RunSession(
		IReadOnlyList<RawBar> bars,
		SessionSpec? spec = null)
	{
		var engine = new SessionEngine(spec ?? SessionSpec.Default);
		var source = new FakeSource(bars.Select(bar => (RawBar?)bar).ToList());
		var reader = new AtasCandleReader(source);
		var lastFlow = OrderFlowBar.Empty;

		for (var bar = 0; bar < bars.Count; bar++)
		{
			if (!reader.TryRead(bar, out var raw) || raw is null)
				continue;

			engine.Apply(SessionCandleFactory.From(raw), bar);
			lastFlow = OrderFlowBar.From(raw);
		}

		return (engine.Snapshot(), lastFlow);
	}

	private static List<RawBar> MakeSession(bool withLevels, bool withOrderFlow, int barMinutes)
	{
		var bars = new List<RawBar>
		{
			MakeBar(new DateTime(2026, 3, 10, 19, 0, 0), 20000m, 20019m, 20000m, 20009m, withLevels, withOrderFlow)
		};

		var start = new DateTime(2026, 3, 11, 9, 30, 0);

		for (var i = 0; i < 5; i++)
		{
			var time = start.AddMinutes(i * barMinutes);
			var open = 20010m + i * 2m;

			bars.Add(MakeBar(time, open, open + 12m, open - 8m, open + 5m, withLevels, withOrderFlow));
		}

		return bars;
	}

	private static RawBar MakeBar(
		DateTime newYorkTime,
		decimal open,
		decimal high,
		decimal low,
		decimal close,
		bool withLevels,
		bool withOrderFlow) =>
		new()
		{
			Time = ToBarTime(newYorkTime),
			Open = open,
			High = high,
			Low = low,
			Close = close,
			Volume = 100m,
			Bid = withOrderFlow ? 120m : 0m,
			Ask = withOrderFlow ? 150m : 0m,
			Delta = withOrderFlow ? 30m : 0m,
			Levels = withLevels ? () => BuildLevels(low, high, withOrderFlow) : null
		};

	private static IReadOnlyList<RawPriceLevel> BuildLevels(decimal low, decimal high, bool withOrderFlow)
	{
		var levels = new List<RawPriceLevel>();

		for (var price = low; price <= high; price += 1m)
			levels.Add(new RawPriceLevel(price, 5m, withOrderFlow ? 3m : 0m, withOrderFlow ? 2m : 0m));

		return levels;
	}

	private static DateTime ToBarTime(DateTime newYorkTime)
	{
		var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
		var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(newYorkTime, DateTimeKind.Unspecified), zone);

		return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
	}

	private sealed class FakeSource : ICandleSource
	{
		private readonly List<RawBar?> _bars;

		public FakeSource(List<RawBar?> bars)
		{
			_bars = bars;
		}

		public int Count => _bars.Count;

		public RawBar? TryGetBar(int index) => _bars[index];
	}

	private sealed class ThrowingSource : ICandleSource
	{
		public int Count => 1;

		public RawBar? TryGetBar(int index) => throw new InvalidOperationException("source failure");
	}
}
