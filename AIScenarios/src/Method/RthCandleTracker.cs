using AIScenarios.Market;
using SessionIntelligence.Core;

namespace AIScenarios.Method;

/// <summary>30m RTH candles available for the informative rules of one snapshot.</summary>
public sealed class MethodCandleSet
{
	public static readonly MethodCandleSet Empty = new();

	/// <summary>Closed 30m candles of the current RTH session, oldest first.</summary>
	public IReadOnlyList<Candle30> Completed { get; init; } = Array.Empty<Candle30>();

	/// <summary>30m candle still in progress, when the last bar is inside its window.</summary>
	public Candle30? Forming { get; init; }

	/// <summary>True when the chart bars are shorter than 30 minutes (intraday data).</summary>
	public bool HasIntradayBars { get; init; }

	public TimeSpan BarInterval { get; init; }

	public bool HasRthData => Completed.Count > 0 || Forming is not null;
}

/// <summary>
/// Builds the 30m RTH candles of AI SCENARIOS from the raw chart bars, apart
/// from the linked Core. It follows the same RTH window and 30m index as
/// SessionEngine, supports reticks of the current bar and resets on a new RTH
/// day. It never changes the Core snapshot.
/// </summary>
public sealed class RthCandleTracker
{
	private readonly SessionSpec _spec;
	private readonly SessionClock _clock;
	private readonly SortedDictionary<int, (RawBar Bar, DateTime NewYork)> _bars = new();

	private DateOnly? _rthDate;
	private int _lastBarIndex = -1;
	private DateTime _lastBarTime;
	private TimeSpan _barInterval;

	public RthCandleTracker(SessionSpec spec)
	{
		_spec = spec ?? throw new ArgumentNullException(nameof(spec));
		_clock = new SessionClock(spec);
	}

	public void Reset()
	{
		_bars.Clear();
		_rthDate = null;
		_lastBarIndex = -1;
		_lastBarTime = default;
		_barInterval = default;
	}

	/// <summary>Adds or replaces one chart bar. Retick of the same index is safe.</summary>
	public void Apply(int barIndex, RawBar? bar)
	{
		if (bar is null || bar.Time == default)
			return;

		var newYork = _clock.ToNewYork(bar.Time);

		if (barIndex != _lastBarIndex)
		{
			if (_lastBarTime != default)
			{
				var difference = newYork - _lastBarTime;

				if (difference > TimeSpan.Zero && difference <= TimeSpan.FromHours(2))
					_barInterval = difference;
			}

			_lastBarIndex = barIndex;
			_lastBarTime = newYork;
		}

		if (!_clock.IsRth(newYork))
			return;

		var date = _clock.ResolveRthDate(newYork);

		if (date is null)
			return;

		if (_rthDate != date)
		{
			_rthDate = date;
			_bars.Clear();
		}

		_bars[barIndex] = (bar, newYork);
	}

	public MethodCandleSet Snapshot()
	{
		var hasIntraday = _barInterval > TimeSpan.Zero
			&& _barInterval < TimeSpan.FromMinutes(MarketContextEngine.CandleMinutes);

		if (_bars.Count == 0)
			return new MethodCandleSet { HasIntradayBars = hasIntraday, BarInterval = _barInterval };

		var total = (int)Math.Floor(
			(_spec.RthEnd - _spec.RthStart).TotalMinutes / MarketContextEngine.CandleMinutes);
		var byIndex = new SortedDictionary<int, Candle30>();

		foreach (var pair in _bars)
		{
			var bar = pair.Value.Bar;
			var newYork = pair.Value.NewYork;
			var elapsed = (newYork.TimeOfDay - _spec.RthStart).TotalMinutes;
			var index = (int)Math.Floor(elapsed / MarketContextEngine.CandleMinutes);

			if (index < 0 || index >= total)
				continue;

			if (byIndex.TryGetValue(index, out var existing))
			{
				byIndex[index] = new Candle30(
					index,
					existing.Open,
					Math.Max(existing.High, bar.High),
					Math.Min(existing.Low, bar.Low),
					bar.Close,
					false);
			}
			else
			{
				byIndex[index] = new Candle30(index, bar.Open, bar.High, bar.Low, bar.Close, false);
			}
		}

		if (byIndex.Count == 0)
			return new MethodCandleSet { HasIntradayBars = hasIntraday, BarInterval = _barInterval };

		var lastNewYork = _bars.Values.Last().NewYork;
		var currentIndex = (int)Math.Floor(
			(lastNewYork.TimeOfDay - _spec.RthStart).TotalMinutes / MarketContextEngine.CandleMinutes);
		var completed = new List<Candle30>();
		Candle30? forming = null;

		foreach (var pair in byIndex)
		{
			if (pair.Key < currentIndex)
				completed.Add(pair.Value.CompleteCandle());
			else if (pair.Key == currentIndex)
				forming = pair.Value;
		}

		return new MethodCandleSet
		{
			Completed = completed,
			Forming = forming,
			HasIntradayBars = hasIntraday,
			BarInterval = _barInterval
		};
	}
}
