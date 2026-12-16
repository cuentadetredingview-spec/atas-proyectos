namespace SessionIntelligence.Core;

/// <summary>
/// Builds the session ranges bar by bar: overnight, opening range, initial
/// balance, RTH, the previous RTH session and both volume profiles. It never
/// looks ahead, so a historical pass gives the same values a live pass gives.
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

		var isNewBar = bar != _lastBar;

		if (_lastBar >= 0 && bar <= _lastBar)
		{
			if (bar == _lastBar)
				_state = _committed.Clone();
			else
				Reset();
		}

		_committed = _state.Clone();

		// The committed copy reads the same profile dictionaries, so this state
		// must copy one before it writes into it (see EnsureProfileOwnership).
		_state.OvernightProfileShared = true;
		_state.RthProfileShared = true;

		_lastBar = bar;

		TrackSpacing(candle.Time);
		Process(candle, bar, isNewBar);
	}

	public SessionSnapshot Snapshot()
	{
		var state = _state;
		var spacing = MedianSpacingMinutes();
		var openingReliable = spacing > 0
			&& spacing <= MarketContextEngine.CandleMinutes
			&& MarketContextEngine.CandleMinutes % spacing == 0;
		var ibClosed = state.InitialBalance.IsFormed && state.InitialBalance.IsComplete;
		var normalDay = _spec.NormalDayInitialBalance > 0m
			&& ibClosed
			&& state.InitialBalance.Size > _spec.NormalDayInitialBalance;
		var context = openingReliable
			? MarketContextEngine.Evaluate(
				state.RthCandles30,
				state.RthOpen,
				state.Overnight.IsFormed ? (decimal?)state.Overnight.High : null,
				state.Overnight.IsFormed ? (decimal?)state.Overnight.Low : null,
				state.PreviousValueAreaHigh,
				state.PreviousValueAreaLow,
				_spec,
				ibClosed ? state.InitialBalance.Size : null)
			: MarketContext.Empty;
		var dayType = state.RthOpen is null || !openingReliable || !ibClosed
			? DayType.Unknown
			: normalDay
				? DayType.NormalDay
				: context.NormalVariation ? DayType.NormalVariation : DayType.Normal;
		var immediateReliable = spacing > 0
			&& spacing <= MarketContextEngine.ImmediateMinutes
			&& MarketContextEngine.ImmediateMinutes % spacing == 0;
		var immediate = immediateReliable
			? MarketContextEngine.EvaluateImmediate(state.RthCandles5)
			: ImmediateMovement.Empty;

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
			PreviousPoc = state.PreviousPoc,
			PreviousValueAreaHigh = state.PreviousValueAreaHigh,
			PreviousValueAreaLow = state.PreviousValueAreaLow,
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
			RthPoc = state.PocRth,
			RthValueAreaHigh = state.ValueAreaHighRth,
			RthValueAreaLow = state.ValueAreaLowRth,
			Gap = BuildGap(),
			OvernightSizeClass = RangeSizeClassifier.Overnight(state.Overnight.Size, _spec),
			InitialBalanceSizeClass = RangeSizeClassifier.InitialBalance(state.InitialBalance.Size, _spec),
			BarMinutes = spacing,
			OpeningRangeReliable = spacing <= Minutes(_spec.OpeningRangeEnd - _spec.RthStart),
			InitialBalanceReliable = spacing <= Minutes(_spec.InitialBalanceEnd - _spec.RthStart),
			SessionsValid = _spec.HasValidSessions,
			OpeningContextReliable = openingReliable,
			OpeningType = context.OpeningType,
			OtfDirection = context.OtfDirection,
			OtfCount = context.OtfCount,
			MarketPhase = context.Phase,
			BalanceHigh = context.BalanceHigh,
			BalanceLow = context.BalanceLow,
			NormalDay = normalDay,
			DayType = dayType,
			ImmediateReliable = immediateReliable,
			ImmediateDirection = immediate.Direction,
			ImmediateImpulse = immediate.Impulse,
			ImmediateImpulseCount = immediate.ImpulseCount,
			ImmediateCandles = immediate.Candles,
			OvernightFirstTouchBar = state.OvernightFirstTouchBar,
			OvernightHighTouchBar = state.OvernightHighTouchBar,
			OvernightLowTouchBar = state.OvernightLowTouchBar,
			PreviousFirstTouchBar = state.PreviousFirstTouchBar,
			PreviousHighTouchBar = state.PreviousHighTouchBar,
			PreviousLowTouchBar = state.PreviousLowTouchBar,
			InitialBalanceBreakUpBar = state.InitialBalanceBreakUpBar,
			InitialBalanceBreakDownBar = state.InitialBalanceBreakDownBar,
			InitialBalanceHighTestBar = state.InitialBalanceHighTestBar,
			InitialBalanceLowTestBar = state.InitialBalanceLowTestBar
		};
	}

	private void Process(SessionCandle candle, int bar, bool isNewBar)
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
			UpdateRth(candle, bar, newYork, isNewBar);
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
		var previousPoc = _state.PreviousPoc;
		var previousValueAreaHigh = _state.PreviousValueAreaHigh;
		var previousValueAreaLow = _state.PreviousValueAreaLow;

		if (_state.Rth.IsFormed && IsReferenceDay(_state.RthDate))
		{
			var finished = _state.Rth.Copy();
			finished.IsComplete = true;
			previousRange = finished;
			previousClose = _state.LastRthClose;

			// The profile of the finished day, for the previous POC / value area.
			var previousProfile = _classifier.Analyze(_state.ProfileRth, _state.Rth.High, _state.Rth.Low);

			if (previousProfile.HasValue)
			{
				previousPoc = previousProfile.Poc;
				previousValueAreaHigh = previousProfile.ValueAreaHigh;
				previousValueAreaLow = previousProfile.ValueAreaLow;
			}
		}

		_state = new DayState
		{
			RthDate = date,
			PreviousRth = previousRange,
			PreviousClose = previousClose,
			PreviousPoc = previousPoc,
			PreviousValueAreaHigh = previousValueAreaHigh,
			PreviousValueAreaLow = previousValueAreaLow
		};
	}

	/// <summary>Marks every 30-minute candle up to <paramref name="upToIndex"/> as complete.</summary>
	private void MarkRthCandlesComplete(int upToIndex)
	{
		if (upToIndex < 0)
			return;

		for (var i = 0; i < _state.RthCandles30.Count; i++)
		{
			var existing = _state.RthCandles30[i];

			if (!existing.Complete && existing.Index <= upToIndex)
				_state.RthCandles30[i] = existing.CompleteCandle();
		}
	}

	/// <summary>
	/// S-09: a holiday or early-close session is not used as the previous day.
	/// The next session keeps the previous normal american session as reference.
	/// </summary>
	private bool IsReferenceDay(DateOnly? date) =>
		date is { } value
		&& (!_spec.IgnoreHolidaySessions || !HolidayCalendar.IsNonReference(value, _spec.ExtraHolidayDates));

	private void UpdateOvernight(SessionCandle candle, int bar, DateTime newYork)
	{
		_state.Overnight.Add(candle, bar, newYork);
		AccumulateProfile(candle, rth: false);
	}

	/// <summary>Adds the volume by price of one bar to the profile of its session.</summary>
	private void AccumulateProfile(SessionCandle candle, bool rth)
	{
		var levels = candle.GetLevels();

		if (levels is null || levels.Count == 0)
			return;

		if (rth)
			_state.EnsureRthProfileOwnership();
		else
			_state.EnsureOvernightProfileOwnership();

		var profile = rth ? _state.ProfileRth : _state.Profile;

		foreach (var level in levels)
		{
			if (level.Volume <= 0m)
				continue;

			profile.TryGetValue(level.Price, out var sum);
			profile[level.Price] = sum + level.Volume;
		}
	}

	private void UpdateRth(SessionCandle candle, int bar, DateTime newYork, bool isNewBar)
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

		TrackRthCandles(candle, newYork);
		TrackRthCandles5(candle, newYork);

		AccumulateProfile(candle, rth: true);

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

		TrackProjectionEvents(candle, bar, newYork);

		// The value area needs a sort of the bins, so it is rebuilt on a new bar,
		// not on every tick of the bar in progress.
		if (isNewBar)
			AnalyzeRthProfile();
	}

	/// <summary>
	/// Records the bar where a projection scenario starts: the first touch of
	/// the overnight or the previous range, and the first break of the IB after
	/// it closed. Only the bar number is stored; no range or signal changes.
	/// </summary>
	private void TrackProjectionEvents(SessionCandle candle, int bar, DateTime newYork)
	{
		if (!_state.Rth.IsFormed)
			return;

		// Use the bar itself, not the whole RTH range: the IB extremes sit inside
		// the RTH range, so the range would always count as a touch.
		var high = candle.High;
		var low = candle.Low;

		if (_state.Overnight.IsFormed && _state.Overnight.IsComplete)
		{
			if (_state.OvernightHighTouchBar < 0 && high >= _state.Overnight.High)
				_state.OvernightHighTouchBar = bar;

			if (_state.OvernightLowTouchBar < 0 && low <= _state.Overnight.Low)
				_state.OvernightLowTouchBar = bar;

			if (_state.OvernightFirstTouchBar < 0
				&& (Touches(high, low, _state.Overnight.High) || Touches(high, low, _state.Overnight.Low)))
			{
				_state.OvernightFirstTouchBar = bar;
			}
		}

		if (_state.PreviousRth.IsFormed)
		{
			if (_state.PreviousHighTouchBar < 0 && high >= _state.PreviousRth.High)
				_state.PreviousHighTouchBar = bar;

			if (_state.PreviousLowTouchBar < 0 && low <= _state.PreviousRth.Low)
				_state.PreviousLowTouchBar = bar;

			if (_state.PreviousFirstTouchBar < 0
				&& (Touches(high, low, _state.PreviousRth.High) || Touches(high, low, _state.PreviousRth.Low)))
			{
				_state.PreviousFirstTouchBar = bar;
			}
		}

		var ib = _state.InitialBalance;
		var ibClosed = ib.IsFormed && (ib.IsComplete || newYork.TimeOfDay >= _spec.InitialBalanceEnd);

		if (!ibClosed)
			return;

		// P-16: the IB extremes are tested after the first hour, not during it.
		if (_state.InitialBalanceHighTestBar < 0 && high >= ib.High)
			_state.InitialBalanceHighTestBar = bar;

		if (_state.InitialBalanceLowTestBar < 0 && low <= ib.Low)
			_state.InitialBalanceLowTestBar = bar;

		if (_state.InitialBalanceBreakUpBar < 0 && high > ib.High)
			_state.InitialBalanceBreakUpBar = bar;

		if (_state.InitialBalanceBreakDownBar < 0 && low < ib.Low)
			_state.InitialBalanceBreakDownBar = bar;
	}

	private static bool Touches(decimal high, decimal low, decimal level) =>
		level <= high && level >= low;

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

	/// <summary>
	/// Builds the 30-minute candles of the RTH session from the chart bars. The
	/// rules of the opening type, One Time Framing and the inside bar use
	/// 30-minute candles, whatever the chart time frame is.
	/// </summary>
	private void TrackRthCandles(SessionCandle candle, DateTime newYork)
	{
		var tod = newYork.TimeOfDay;

		if (tod < _spec.RthStart || tod >= _spec.RthEnd || _state.RthDate is null)
			return;

		var elapsed = (tod - _spec.RthStart).TotalMinutes;
		var index = (int)Math.Floor(elapsed / MarketContextEngine.CandleMinutes);
		var total = (int)Math.Floor(
			(_spec.RthEnd - _spec.RthStart).TotalMinutes / MarketContextEngine.CandleMinutes);

		if (index < 0 || index >= total)
			return;

		if (_state.RthCandles30.Count > 0)
		{
			var last = _state.RthCandles30[^1];

			if (last.Index == index)
			{
				_state.RthCandles30[^1] = last.Merge(
					Math.Max(last.High, candle.High),
					Math.Min(last.Low, candle.Low),
					candle.Close);

				return;
			}

			if (last.Index > index)
				return;
		}

					_state.RthCandles30.Add(new Candle30(
				index,
				candle.Open,
				candle.High,
				candle.Low,
				candle.Close,
				false));
	}

	/// <summary>
	/// Builds the 5-minute candles of the RTH session from the chart bars. They only
	/// feed the immediate movement reading; the main structure always uses the 30m
	/// candles, whatever the chart time frame is.
	/// </summary>
	private void TrackRthCandles5(SessionCandle candle, DateTime newYork)
	{
		var tod = newYork.TimeOfDay;

		if (tod < _spec.RthStart || tod >= _spec.RthEnd || _state.RthDate is null)
			return;

		var elapsed = (tod - _spec.RthStart).TotalMinutes;
		var index = (int)Math.Floor(elapsed / MarketContextEngine.ImmediateMinutes);
		var total = (int)Math.Floor(
			(_spec.RthEnd - _spec.RthStart).TotalMinutes / MarketContextEngine.ImmediateMinutes);

		if (index < 0 || index >= total)
			return;

		if (_state.RthCandles5.Count > 0)
		{
			var last = _state.RthCandles5[^1];

			if (last.Index == index)
			{
				_state.RthCandles5[^1] = last.Merge(
					Math.Max(last.High, candle.High),
					Math.Min(last.Low, candle.Low),
					candle.Close);

				return;
			}

			if (last.Index > index)
				return;
		}

		_state.RthCandles5.Add(new Candle5(
			index,
			candle.Open,
			candle.High,
			candle.Low,
			candle.Close,
			false));
	}

	private void MarkRthCandles5Complete(int upToIndex)
	{
		if (upToIndex < 0)
			return;

		for (var i = 0; i < _state.RthCandles5.Count; i++)
		{
			var existing = _state.RthCandles5[i];

			if (!existing.Complete && existing.Index <= upToIndex)
				_state.RthCandles5[i] = existing.CompleteCandle();
		}
	}

	private void UpdateCompletion(DateTime newYork)
	{
		if (_state.RthDate is not { } date || DateOnly.FromDateTime(newYork) != date)
			return;

		var tod = newYork.TimeOfDay;
		var elapsed = (tod - _spec.RthStart).TotalMinutes;

		if (elapsed > 0)
		{
			MarkRthCandlesComplete((int)Math.Floor(elapsed / MarketContextEngine.CandleMinutes) - 1);
			MarkRthCandles5Complete((int)Math.Floor(elapsed / MarketContextEngine.ImmediateMinutes) - 1);
		}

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

	private void AnalyzeRthProfile()
	{
		_state.PocRth = null;
		_state.ValueAreaHighRth = null;
		_state.ValueAreaLowRth = null;

		if (!_state.Rth.IsFormed || _state.ProfileRth.Count < 3)
			return;

		var result = _classifier.Analyze(_state.ProfileRth, _state.Rth.High, _state.Rth.Low);

		if (!result.HasValue)
			return;

		_state.PocRth = result.Poc;
		_state.ValueAreaHighRth = result.ValueAreaHigh;
		_state.ValueAreaLowRth = result.ValueAreaLow;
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
		public decimal? PreviousPoc;
		public decimal? PreviousValueAreaHigh;
		public decimal? PreviousValueAreaLow;
		public decimal? RthOpen;
		public decimal RthExtremeHigh = decimal.MinValue;
		public decimal RthExtremeLow = decimal.MaxValue;
		public OpeningLocation Opening = OpeningLocation.Unknown;
		public bool BrokeAbove;
		public bool BrokeBelow;
		public bool ReenteredAbove;
		public bool ReenteredBelow;
		public int OvernightFirstTouchBar = -1;
		public int OvernightHighTouchBar = -1;
		public int OvernightLowTouchBar = -1;
		public int PreviousFirstTouchBar = -1;
		public int PreviousHighTouchBar = -1;
		public int PreviousLowTouchBar = -1;
		public int InitialBalanceBreakUpBar = -1;
		public int InitialBalanceBreakDownBar = -1;
		public int InitialBalanceHighTestBar = -1;
		public int InitialBalanceLowTestBar = -1;
		public ProfileShape OvernightShape = ProfileShape.Unknown;
		public decimal? Poc;
		public decimal? ValueAreaHigh;
		public decimal? ValueAreaLow;
		public decimal? PocRth;
		public decimal? ValueAreaHighRth;
		public decimal? ValueAreaLowRth;
		public List<Candle30> RthCandles30 = new();
		public List<Candle5> RthCandles5 = new();
		public Dictionary<decimal, decimal> Profile = new();
		public Dictionary<decimal, decimal> ProfileRth = new();
		public bool OvernightProfileShared;
		public bool RthProfileShared;

		/// <summary>
		/// Copy a profile only when this state is about to write into a dictionary
		/// that a committed copy still reads.
		/// </summary>
		public void EnsureOvernightProfileOwnership()
		{
			if (!OvernightProfileShared)
				return;

			Profile = new Dictionary<decimal, decimal>(Profile);
			OvernightProfileShared = false;
		}

		public void EnsureRthProfileOwnership()
		{
			if (!RthProfileShared)
				return;

			ProfileRth = new Dictionary<decimal, decimal>(ProfileRth);
			RthProfileShared = false;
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
			PreviousPoc = PreviousPoc,
			PreviousValueAreaHigh = PreviousValueAreaHigh,
			PreviousValueAreaLow = PreviousValueAreaLow,
			RthOpen = RthOpen,
			RthExtremeHigh = RthExtremeHigh,
			RthExtremeLow = RthExtremeLow,
			Opening = Opening,
			BrokeAbove = BrokeAbove,
			BrokeBelow = BrokeBelow,
			ReenteredAbove = ReenteredAbove,
			ReenteredBelow = ReenteredBelow,
			OvernightFirstTouchBar = OvernightFirstTouchBar,
			OvernightHighTouchBar = OvernightHighTouchBar,
			OvernightLowTouchBar = OvernightLowTouchBar,
			PreviousFirstTouchBar = PreviousFirstTouchBar,
			PreviousHighTouchBar = PreviousHighTouchBar,
			PreviousLowTouchBar = PreviousLowTouchBar,
			InitialBalanceBreakUpBar = InitialBalanceBreakUpBar,
			InitialBalanceBreakDownBar = InitialBalanceBreakDownBar,
			InitialBalanceHighTestBar = InitialBalanceHighTestBar,
			InitialBalanceLowTestBar = InitialBalanceLowTestBar,
			OvernightShape = OvernightShape,
			Poc = Poc,
			ValueAreaHigh = ValueAreaHigh,
			ValueAreaLow = ValueAreaLow,
			PocRth = PocRth,
			ValueAreaHighRth = ValueAreaHighRth,
			ValueAreaLowRth = ValueAreaLowRth,
			RthCandles30 = new List<Candle30>(RthCandles30),
			RthCandles5 = new List<Candle5>(RthCandles5),
			Profile = Profile,
			ProfileRth = ProfileRth,
			OvernightProfileShared = true,
			RthProfileShared = true
		};
	}
}
