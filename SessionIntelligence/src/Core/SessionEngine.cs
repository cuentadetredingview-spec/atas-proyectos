namespace SessionIntelligence.Core;

/// <summary>
/// Builds the session ranges bar by bar: overnight, opening range, initial
/// balance, RTH and the previous RTH session. It never looks ahead, so a
/// historical pass gives the same values a live pass gives.
/// </summary>
public sealed class SessionEngine
{
	private const int MaxSpacingSamples = 33;

	private readonly SessionSpec _spec;
	private readonly SessionClock _clock;
	private readonly ProfileClassifier _classifier;

	private readonly List<int> _spacing = new();

	private DayState _state = new();
	private DayState _committed = new();
	private int _lastBar = -1;
	private DateTime? _lastCandleTime;

	public SessionEngine(SessionSpec spec)
	{
		_spec = spec ?? throw new ArgumentNullException(nameof(spec));
		_clock = new SessionClock(_spec);
		_classifier = new ProfileClassifier(_spec);
	}

	public SessionSpec Spec => _spec;

	public SessionClock Clock => _clock;

	public void Reset()
	{
		_state = new DayState();
		_committed = new DayState();
		_lastBar = -1;
		_lastCandleTime = null;
		_spacing.Clear();
	}

	/// <summary>
	/// Adds one bar. Calling it again with the same bar index (live update of an
	/// unfinished bar) gives the same result as one call, so nothing doubles.
	/// </summary>
	public void Apply(SessionCandle candle, int bar)
	{
		if (!_spec.HasValidSessions)
			return;

		if (_lastBar >= 0 && bar <= _lastBar)
		{
			if (bar == _lastBar)
				_state = _committed.Clone();
			else
				Reset();
		}

		_committed = _state.Clone();

		// The committed copy reads the same profile dictionary, so this state must
		// copy it before it writes (see EnsureProfileOwnership).
		_state.ProfileShared = true;

		_lastBar = bar;

		TrackSpacing(candle.Time);
		Process(candle, bar);
	}

	public SessionSnapshot Snapshot()
	{
		var state = _state;
		var spacing = MedianSpacingMinutes();

		return new SessionSnapshot
		{
			RthDate = state.RthDate,
			NewYorkTime = state.LastNewYorkTime,
			Phase = state.Phase,
			Overnight = state.Overnight,
			OpeningRange = state.OpeningRange,
			InitialBalance = state.InitialBalance,
			Rth = state.Rth,
			PreviousRth = state.PreviousRth,
			PreviousClose = state.PreviousClose,
			LastClose = state.LastClose,
			Opening = state.Opening,
			RthOpen = state.RthOpen,
			BrokeAboveOvernight = state.BrokeAbove,
			BrokeBelowOvernight = state.BrokeBelow,
			ReenteredOvernight = state.ReenteredAbove || state.ReenteredBelow,
			OvernightShape = state.OvernightShape,
			Poc = state.Poc,
			ValueAreaHigh = state.ValueAreaHigh,
			ValueAreaLow = state.ValueAreaLow,
			Gap = BuildGap(),
			OvernightSizeClass = RangeSizeClassifier.Overnight(state.Overnight.Size, _spec),
			InitialBalanceSizeClass = RangeSizeClassifier.InitialBalance(state.InitialBalance.Size, _spec),
			BarMinutes = spacing,
			OpeningRangeReliable = spacing <= Minutes(_spec.OpeningRangeEnd - _spec.RthStart),
			InitialBalanceReliable = spacing <= Minutes(_spec.InitialBalanceEnd - _spec.RthStart),
			SessionsValid = _spec.HasValidSessions
		};
	}

	private void Process(SessionCandle candle, int bar)
	{
		if (!candle.IsValid)
			return;

		var newYork = _clock.ToNewYork(candle.Time);

		if (newYork == default)
			return;

		_state.LastNewYorkTime = newYork;
		_state.LastClose = candle.Close;

		var rthDate = _clock.ResolveRthDate(newYork);

		if (rthDate is null)
		{
			// Between the RTH close and the overnight open: no range grows here.
			_state.Phase = SessionPhase.Closed;
			UpdateCompletion(newYork);
			return;
		}

		if (_state.RthDate != rthDate)
			StartDay(rthDate.Value);

		if (_clock.IsRth(newYork))
		{
			_state.Phase = SessionPhase.Rth;
			UpdateRth(candle, bar, newYork);
		}
		else
		{
			_state.Phase = SessionPhase.Overnight;
			UpdateOvernight(candle, bar, newYork);
		}

		UpdateCompletion(newYork);
	}

	private void StartDay(DateOnly date)
	{
		var previousRange = _state.PreviousRth;
		var previousClose = _state.PreviousClose;

		if (_state.Rth.IsFormed)
		{
			var finished = _state.Rth.Copy();
			finished.IsComplete = true;
			previousRange = finished;
			previousClose = _state.LastRthClose;
		}

		_state = new DayState
		{
			RthDate = date,
			PreviousRth = previousRange,
			PreviousClose = previousClose
		};
	}

	private void UpdateOvernight(SessionCandle candle, int bar, DateTime newYork)
	{
		_state.Overnight.Add(candle, bar, newYork);

		var levels = candle.GetLevels();

		if (levels is null || levels.Count == 0)
			return;

		_state.EnsureProfileOwnership();

		foreach (var level in levels)
		{
			if (level.Volume <= 0m)
				continue;

			_state.Profile.TryGetValue(level.Price, out var sum);
			_state.Profile[level.Price] = sum + level.Volume;
		}
	}

	private void UpdateRth(SessionCandle candle, int bar, DateTime newYork)
	{
		if (_state.RthOpen is null)
		{
			_state.RthOpen = candle.Open;
			_state.RthExtremeHigh = candle.High;
			_state.RthExtremeLow = candle.Low;
			_state.Opening = ResolveOpening(candle.Open);

			// The overnight window closes when the RTH opens.
			if (_state.Overnight.IsFormed)
				_state.Overnight.IsComplete = true;

			ClassifyOvernight();
		}

		_state.Rth.Add(candle, bar, newYork);
		_state.LastRthClose = candle.Close;

		if (_state.RthDate is { } date)
		{
			if (_clock.IsInOpeningRange(newYork, date))
				_state.OpeningRange.Add(candle, bar, newYork);

			if (_clock.IsInInitialBalance(newYork, date))
				_state.InitialBalance.Add(candle, bar, newYork);
		}

		if (candle.High > _state.RthExtremeHigh)
			_state.RthExtremeHigh = candle.High;

		if (candle.Low < _state.RthExtremeLow)
			_state.RthExtremeLow = candle.Low;

		UpdateOvernightBreaks(candle);
	}

	/// <summary>
	/// A break counts when a bar closes outside the overnight range; a re-entry
	/// counts when a bar closes back inside after that break. Both stay true for
	/// the rest of the day, so the dashboard can show what happened.
	/// </summary>
	private void UpdateOvernightBreaks(SessionCandle candle)
	{
		if (!_state.Overnight.IsFormed || !_state.Overnight.IsComplete)
			return;

		var high = _state.Overnight.High;
		var low = _state.Overnight.Low;

		if (candle.Close > high)
			_state.BrokeAbove = true;
		else if (_state.BrokeAbove && candle.Close < high)
			_state.ReenteredAbove = true;

		if (candle.Close < low)
			_state.BrokeBelow = true;
		else if (_state.BrokeBelow && candle.Close > low)
			_state.ReenteredBelow = true;
	}

	private void UpdateCompletion(DateTime newYork)
	{
		if (_state.RthDate is not { } date || DateOnly.FromDateTime(newYork) != date)
			return;

		var tod = newYork.TimeOfDay;

		if (tod >= _spec.OpeningRangeEnd && _state.OpeningRange.IsFormed)
			_state.OpeningRange.IsComplete = true;

		if (tod >= _spec.InitialBalanceEnd && _state.InitialBalance.IsFormed)
			_state.InitialBalance.IsComplete = true;

		if (tod >= _spec.RthEnd && _state.Rth.IsFormed)
			_state.Rth.IsComplete = true;
	}

	private void ClassifyOvernight()
	{
		_state.OvernightShape = ProfileShape.Unknown;
		_state.Poc = null;
		_state.ValueAreaHigh = null;
		_state.ValueAreaLow = null;

		if (!_state.Overnight.IsFormed || _state.Profile.Count < 3)
			return;

		var result = _classifier.Analyze(_state.Profile, _state.Overnight.High, _state.Overnight.Low);

		if (!result.HasValue)
			return;

		_state.OvernightShape = result.Shape;
		_state.Poc = result.Poc;
		_state.ValueAreaHigh = result.ValueAreaHigh;
		_state.ValueAreaLow = result.ValueAreaLow;
	}

	private OpeningLocation ResolveOpening(decimal open)
	{
		if (!_state.PreviousRth.IsFormed)
			return OpeningLocation.Unknown;

		if (open > _state.PreviousRth.High)
			return OpeningLocation.AboveRange;

		if (open < _state.PreviousRth.Low)
			return OpeningLocation.BelowRange;

		return OpeningLocation.Inside;
	}

	private GapInfo BuildGap()
	{
		if (_state.PreviousClose is not { } previousClose || _state.RthOpen is not { } open)
			return GapInfo.Empty;

		if (open > previousClose)
		{
			var size = open - previousClose;
			var filled = _state.RthExtremeLow < decimal.MaxValue
				? (double)Math.Clamp((open - _state.RthExtremeLow) / size, 0m, 1m)
				: 0d;

			return new GapInfo(GapDirection.Up, previousClose, open, open, previousClose, size, filled);
		}

		if (open < previousClose)
		{
			var size = previousClose - open;
			var filled = _state.RthExtremeHigh > decimal.MinValue
				? (double)Math.Clamp((_state.RthExtremeHigh - open) / size, 0m, 1m)
				: 0d;

			return new GapInfo(GapDirection.Down, previousClose, open, previousClose, open, size, filled);
		}

		return GapInfo.Empty;
	}

	private void TrackSpacing(DateTime time)
	{
		if (_lastCandleTime is { } previous && time > previous)
		{
			var minutes = Minutes(time - previous);

			if (minutes > 0)
			{
				_spacing.Add(minutes);

				if (_spacing.Count > MaxSpacingSamples)
					_spacing.RemoveAt(0);
			}
		}

		_lastCandleTime = time;
	}

	/// <summary>Median bar length in minutes, ignoring weekend and session gaps.</summary>
	private int MedianSpacingMinutes()
	{
		var samples = new List<int>(_spacing.Count);

		foreach (var value in _spacing)
		{
			if (value <= 240)
				samples.Add(value);
		}

		if (samples.Count == 0)
			return 0;

		samples.Sort();

		return samples[samples.Count / 2];
	}

	private static int Minutes(TimeSpan span) => (int)Math.Round(span.TotalMinutes);

	/// <summary>Mutable state of one RTH day; cloned to make live updates repeatable.</summary>
	private sealed class DayState
	{
		public DateOnly? RthDate;
		public SessionRange Overnight = SessionRange.Create("OVN");
		public SessionRange OpeningRange = SessionRange.Create("ORB");
		public SessionRange InitialBalance = SessionRange.Create("IB");
		public SessionRange Rth = SessionRange.Create("RTH");
		public SessionRange PreviousRth = SessionRange.Create("PREV");
		public SessionPhase Phase = SessionPhase.Closed;
		public DateTime LastNewYorkTime;
		public decimal LastRthClose;
		public decimal LastClose;
		public decimal? PreviousClose;
		public decimal? RthOpen;
		public decimal RthExtremeHigh = decimal.MinValue;
		public decimal RthExtremeLow = decimal.MaxValue;
		public OpeningLocation Opening = OpeningLocation.Unknown;
		public bool BrokeAbove;
		public bool BrokeBelow;
		public bool ReenteredAbove;
		public bool ReenteredBelow;
		public ProfileShape OvernightShape = ProfileShape.Unknown;
		public decimal? Poc;
		public decimal? ValueAreaHigh;
		public decimal? ValueAreaLow;
		public Dictionary<decimal, decimal> Profile = new();
		public bool ProfileShared;

		/// <summary>
		/// Copy the profile only when this state is about to write into a dictionary
		/// that a committed copy still reads.
		/// </summary>
		public void EnsureProfileOwnership()
		{
			if (!ProfileShared)
				return;

			Profile = new Dictionary<decimal, decimal>(Profile);
			ProfileShared = false;
		}

		public DayState Clone() => new()
		{
			RthDate = RthDate,
			Overnight = Overnight,
			OpeningRange = OpeningRange,
			InitialBalance = InitialBalance,
			Rth = Rth,
			PreviousRth = PreviousRth,
			Phase = Phase,
			LastNewYorkTime = LastNewYorkTime,
			LastRthClose = LastRthClose,
			LastClose = LastClose,
			PreviousClose = PreviousClose,
			RthOpen = RthOpen,
			RthExtremeHigh = RthExtremeHigh,
			RthExtremeLow = RthExtremeLow,
			Opening = Opening,
			BrokeAbove = BrokeAbove,
			BrokeBelow = BrokeBelow,
			ReenteredAbove = ReenteredAbove,
			ReenteredBelow = ReenteredBelow,
			OvernightShape = OvernightShape,
			Poc = Poc,
			ValueAreaHigh = ValueAreaHigh,
			ValueAreaLow = ValueAreaLow,
			Profile = Profile,
			ProfileShared = true
		};
	}
}
