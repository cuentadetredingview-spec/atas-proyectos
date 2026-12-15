using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using ATAS.Indicators;
using OFT.Rendering.Context;
using SessionIntelligence.Chart;
using SessionIntelligence.Core;
using Utils.Common.Logging;
using Color = System.Drawing.Color;

namespace SessionIntelligence;

/// <summary>
/// Session Intelligence: session ranges, levels and market context for NQ / MNQ.
/// Chart drawing and dashboard live in separate modules; this class only reads
/// the settings, feeds the session engine and calls the renderers.
/// </summary>
[DisplayName("Session Intelligence")]
[Category(IndicatorCategories.ClustersProfilesLevels)]
[Description("Session ranges (OVN, IB, ORB), previous RTH levels and market context dashboard for NQ / MNQ.")]
public class SessionIntelligenceIndicator : Indicator
{
	private readonly ChartProjection _projection = new();
	private readonly DashboardRenderer _dashboard = new();

	private SessionEngine? _engine;
	private SessionSnapshot _snapshot = new();

	// Built once per calculation, not once per render: OnRender runs on every
	// scroll and every tick, and the text does not change until the data does.
	private SessionSnapshot? _renderedSnapshot;
	private List<DashboardSection> _dashboardSections = new();
	private ChartOptions _chartOptions = new();
	private List<TargetLevel> _targets = new();
	private List<CourseStat> _stats = new();
	private int _debugBar = -1;

	public SessionIntelligenceIndicator()
	{
		((ValueDataSeries)DataSeries[0]).VisualType = VisualMode.Hide;
		DataSeries[0].IsHidden = true;

		// A price-panel overlay: never let it move to its own panel, where the
		// price container does not exist and nothing would be drawn.
		DenyToChangePanel = true;
		EnableCustomDrawing = true;
		SubscribeToDrawingEvents(DrawingLayouts.Historical | DrawingLayouts.LatestBar | DrawingLayouts.Final);
	}

	// ---------------------------------------------------------------- general

	[Display(Name = "Time base of bar time", GroupName = "General", Order = 10)]
	public TimeBaseMode TimeBase { get; set; } = TimeBaseMode.Utc;

	[Display(Name = "Show dashboard", GroupName = "General", Order = 20)]
	public bool ShowDashboard { get; set; } = true;

	[Display(Name = "Dashboard corner", GroupName = "General", Order = 30)]
	public DashboardCorner DashboardCorner { get; set; } = DashboardCorner.TopRight;

	[Display(Name = "Dashboard font size", GroupName = "General", Order = 40)]
	public float DashboardFontSize { get; set; } = 8.5f;

	[Display(Name = "Debug mode (log)", GroupName = "General", Order = 50)]
	public bool DebugMode { get; set; }

	// --------------------------------------------------------------- sessions

	[Display(Name = "Overnight start (NY, HH:mm)", GroupName = "Sessions", Order = 10)]
	public string OvernightStart { get; set; } = "18:00";

	[Display(Name = "Overnight end (NY, HH:mm)", GroupName = "Sessions", Order = 20)]
	public string OvernightEnd { get; set; } = "09:30";

	[Display(Name = "RTH start (NY, HH:mm)", GroupName = "Sessions", Order = 30)]
	public string RthStart { get; set; } = "09:30";

	[Display(Name = "RTH end (NY, HH:mm)", GroupName = "Sessions", Order = 40)]
	public string RthEnd { get; set; } = "16:00";

	[Display(Name = "Opening range end (NY, HH:mm)", GroupName = "Sessions", Order = 50)]
	public string OpeningRangeEnd { get; set; } = "10:00";

	[Display(Name = "Initial balance end (NY, HH:mm)", GroupName = "Sessions", Order = 60)]
	public string InitialBalanceEnd { get; set; } = "10:30";

	[Display(Name = "Skip holiday sessions as reference", GroupName = "Sessions", Order = 70)]
	public bool IgnoreHolidaySessions { get; set; } = true;

	[Display(Name = "Extra holiday dates (yyyy-MM-dd, comma)", GroupName = "Sessions", Order = 80)]
	public string ExtraHolidayDates { get; set; } = "";

	// ---------------------------------------------------------- chart display

	[Display(Name = "Show overnight", GroupName = "Chart display", Order = 10)]
	public bool ShowOvernight { get; set; } = true;

	[Display(Name = "Show initial balance", GroupName = "Chart display", Order = 20)]
	public bool ShowInitialBalance { get; set; } = true;

	[Display(Name = "Show opening range", GroupName = "Chart display", Order = 30)]
	public bool ShowOpeningRange { get; set; } = true;

	[Display(Name = "Show previous RTH levels", GroupName = "Chart display", Order = 40)]
	public bool ShowPreviousRth { get; set; } = true;

	[Display(Name = "Show RTH value area (POC/VAH/VAL)", GroupName = "Chart display", Order = 45)]
	public bool ShowValueArea { get; set; } = true;

	[Display(Name = "Show gap and half gap", GroupName = "Chart display", Order = 46)]
	public bool ShowGap { get; set; } = true;

	[Display(Name = "Show targets on the chart", GroupName = "Chart display", Order = 47)]
	public bool ShowTargets { get; set; } = true;

	[Display(Name = "Show midpoints", GroupName = "Chart display", Order = 50)]
	public bool ShowMidpoints { get; set; }

	[Display(Name = "Show labels", GroupName = "Chart display", Order = 60)]
	public bool ShowLabels { get; set; } = true;

	[Display(Name = "Level extension", GroupName = "Chart display", Order = 70)]
	public LevelExtension LevelExtension { get; set; } = LevelExtension.SessionEnd;

	[Display(Name = "Fill opacity (0-100)", GroupName = "Chart display", Order = 80)]
	public int FillOpacity { get; set; } = 18;

	[Display(Name = "Line width", GroupName = "Chart display", Order = 90)]
	public float LineWidth { get; set; } = 1f;

	[Display(Name = "Label font size", GroupName = "Chart display", Order = 100)]
	public float LabelFontSize { get; set; } = 7.5f;

	[Display(Name = "Overnight color", GroupName = "Chart display", Order = 110)]
	public Color OvernightColor { get; set; } = Color.FromArgb(120, 140, 170);

	[Display(Name = "Initial balance color", GroupName = "Chart display", Order = 120)]
	public Color InitialBalanceColor { get; set; } = Color.FromArgb(70, 130, 200);

	[Display(Name = "Opening range color", GroupName = "Chart display", Order = 130)]
	public Color OpeningRangeColor { get; set; } = Color.FromArgb(150, 110, 190);

	[Display(Name = "Previous day color", GroupName = "Chart display", Order = 140)]
	public Color PreviousColor { get; set; } = Color.FromArgb(110, 115, 125);

	[Display(Name = "Value area color", GroupName = "Chart display", Order = 150)]
	public Color ValueAreaColor { get; set; } = Color.FromArgb(205, 160, 80);

	[Display(Name = "Gap color", GroupName = "Chart display", Order = 160)]
	public Color GapColor { get; set; } = Color.FromArgb(90, 170, 160);

	[Display(Name = "Target color", GroupName = "Chart display", Order = 170)]
	public Color TargetColor { get; set; } = Color.FromArgb(215, 185, 95);

	[Display(Name = "Target reached color", GroupName = "Chart display", Order = 180)]
	public Color TargetReachedColor { get; set; } = Color.FromArgb(120, 140, 125);

	// -------------------------------------------------------------- dashboard

	[Display(Name = "Show status block", GroupName = "Dashboard", Order = 10)]
	public bool ShowStatusBlock { get; set; } = true;

	[Display(Name = "Show ranges block", GroupName = "Dashboard", Order = 20)]
	public bool ShowRangesBlock { get; set; } = true;

	[Display(Name = "Show context block", GroupName = "Dashboard", Order = 30)]
	public bool ShowContextBlock { get; set; } = true;

	[Display(Name = "Show targets block", GroupName = "Dashboard", Order = 40)]
	public bool ShowTargetsBlock { get; set; } = true;

	[Display(Name = "Show probabilities block", GroupName = "Dashboard", Order = 50)]
	public bool ShowProbabilitiesBlock { get; set; } = true;

	// ------------------------------------------------------------------ targets

	[Display(Name = "Target 1 price (0 = off)", GroupName = "Targets", Order = 10)]
	public decimal Target1Price { get; set; }

	[Display(Name = "Target 1 distance (points, 0 = off)", GroupName = "Targets", Order = 11)]
	public decimal Target1Distance { get; set; }

	[Display(Name = "Target 2 price (0 = off)", GroupName = "Targets", Order = 20)]
	public decimal Target2Price { get; set; }

	[Display(Name = "Target 2 distance (points, 0 = off)", GroupName = "Targets", Order = 21)]
	public decimal Target2Distance { get; set; }

	[Display(Name = "Target 3 price (0 = off)", GroupName = "Targets", Order = 30)]
	public decimal Target3Price { get; set; }

	[Display(Name = "Target 3 distance (points, 0 = off)", GroupName = "Targets", Order = 31)]
	public decimal Target3Distance { get; set; }

	[Display(Name = "Distance anchor", GroupName = "Targets", Order = 40)]
	public TargetAnchor DistanceAnchor { get; set; } = TargetAnchor.RthOpen;

	[Display(Name = "Show level targets", GroupName = "Targets", Order = 50)]
	public bool ShowLevelTargets { get; set; } = true;

	[Display(Name = "Show IB extensions (50/100/150/200%)", GroupName = "Targets", Order = 60)]
	public bool ShowInitialBalanceExtensions { get; set; } = true;

	[Display(Name = "IB extension anchor", GroupName = "Targets", Order = 70)]
	public ExtensionAnchor InitialBalanceExtensionAnchor { get; set; } = ExtensionAnchor.BrokenExtreme;

	// ------------------------------------------------------- reference metrics

	[Display(Name = "Overnight normal min (pts)", GroupName = "Reference metrics", Order = 10)]
	public decimal OvernightNormalMin { get; set; } = 80m;

	[Display(Name = "Overnight normal max (pts)", GroupName = "Reference metrics", Order = 20)]
	public decimal OvernightNormalMax { get; set; } = 120m;

	[Display(Name = "Overnight exceptional (pts)", GroupName = "Reference metrics", Order = 30)]
	public decimal OvernightExceptional { get; set; } = 130m;

	[Display(Name = "Initial balance normal min (pts)", GroupName = "Reference metrics", Order = 40)]
	public decimal InitialBalanceNormalMin { get; set; } = 120m;

	[Display(Name = "Initial balance normal max (pts)", GroupName = "Reference metrics", Order = 50)]
	public decimal InitialBalanceNormalMax { get; set; } = 150m;

	[Display(Name = "Initial balance large (pts)", GroupName = "Reference metrics", Order = 60)]
	public decimal InitialBalanceLarge { get; set; } = 180m;

	// ----------------------------------------------------------------- profile

	[Display(Name = "Value area percent", GroupName = "Profile", Order = 10)]
	public int ProfileValueAreaPercent { get; set; } = 70;

	[Display(Name = "Balance: value area / range (%)", GroupName = "Profile", Order = 20)]
	public int BalanceValueAreaRatioPercent { get; set; } = 50;

	[Display(Name = "Balance: POC band (%)", GroupName = "Profile", Order = 30)]
	public int BalancePocBandPercent { get; set; } = 35;

	// ----------------------------------------------------------- market context

	[Display(Name = "Open Drive max first wick (%)", GroupName = "Market context", Order = 10)]
	public int OpenDriveMaxWickPercent { get; set; } = 25;

	[Display(Name = "Open Drive close near extreme (%)", GroupName = "Market context", Order = 20)]
	public int OpenDriveCloseExtremePercent { get; set; } = 25;

	[Display(Name = "Open Auction: returns in a row", GroupName = "Market context", Order = 30)]
	public int AuctionReturnCount { get; set; } = 3;

	[Display(Name = "Open Auction: first candle min (pts)", GroupName = "Market context", Order = 40)]
	public decimal AuctionFirstCandleMin { get; set; } = 90m;

	[Display(Name = "Open Auction: first candle max (pts)", GroupName = "Market context", Order = 50)]
	public decimal AuctionFirstCandleMax { get; set; } = 120m;

	[Display(Name = "Normal Day: IB min (pts)", GroupName = "Market context", Order = 60)]
	public decimal NormalDayInitialBalance { get; set; } = 230m;

	protected override void OnInitialize()
	{
		_engine = null;
		_snapshot = new SessionSnapshot();
		_renderedSnapshot = null;
		_dashboardSections = new List<DashboardSection>();
		_targets = new List<TargetLevel>();
		_stats = new List<CourseStat>();
		_debugBar = -1;
	}

	protected override void OnCalculate(int bar, decimal value)
	{
		// ATAS throws when a bar index is outside the loaded range, which happens
		// while the chart switches instrument or time frame.
		if (bar < 0 || bar >= CurrentBar)
			return;

		// No engine means first bar, a settings change, or a failed read on an
		// earlier bar. Replay the history from bar 0, otherwise the ranges stay
		// empty until the chart is reloaded.
		if (_engine is null && !Rebuild(bar))
			return;

		var engine = _engine;

		if (engine is null)
			return;

		if (!TryReadCandle(bar, out var candle) || candle is null)
		{
			_engine = null;

			return;
		}

		try
		{
			engine.Apply(ToSessionCandle(candle), bar);
			_snapshot = engine.Snapshot();
			_targets = BuildTargets();
			WriteDebug(bar);
		}
		catch (ArgumentOutOfRangeException)
		{
			// The chart changed under the calculation; the next bar rebuilds.
			_engine = null;
		}
	}

	/// <summary>
	/// Builds a new engine and feeds it bars 0..bar-1 in order, so a bar that
	/// could not be read does not leave the session without history. Returns
	/// false when the history cannot be replayed; the next bar tries again.
	/// </summary>
	private bool Rebuild(int bar)
	{
		_engine = null;
		_snapshot = new SessionSnapshot();
		_targets = new List<TargetLevel>();

		var engine = new SessionEngine(BuildSpec());

		for (var index = 0; index < bar; index++)
		{
			if (!TryReadCandle(index, out var previous) || previous is null)
				continue;

			try
			{
				engine.Apply(ToSessionCandle(previous), index);
			}
			catch (ArgumentOutOfRangeException)
			{
				return false;
			}
		}

		_engine = engine;

		return true;
	}

	/// <summary>
	/// Optional diagnostic: one line per new bar in the ATAS log, with the New York
	/// time, the bar size and the V4 context, so the user can confirm the time base.
	/// </summary>
	private void WriteDebug(int bar)
	{
		if (!DebugMode || bar == _debugBar)
			return;

		_debugBar = bar;
		this.LogInfo("[SessionIntelligence] {0}", SessionDiagnostics.Describe(_snapshot, bar));
	}

	/// <summary>A bar that is missing, empty or outside the chart is skipped.</summary>
	private bool TryReadCandle(int index, out IndicatorCandle? candle)
	{
		candle = null;

		if (index < 0 || index >= CurrentBar)
			return false;

		try
		{
			candle = GetCandle(index);
		}
		catch (Exception)
		{
			return false;
		}

		return candle is not null && candle.Time != default;
	}

	protected override void OnRender(RenderContext context, DrawingLayouts layout)
	{
		var chart = ChartInfo;

		if (chart is null || !_snapshot.HasData)
			return;

		if (!ReferenceEquals(_renderedSnapshot, _snapshot))
		{
			_chartOptions = BuildChartOptions();
			_stats = ProbabilityEngine.Build(_snapshot);
			_dashboardSections = ShowDashboard
				? DashboardBuilder.Build(
					BuildDashboardOptions(),
					InstrumentInfo?.Instrument ?? string.Empty,
					_snapshot,
					_targets,
					_stats)
				: new List<DashboardSection>();
			_renderedSnapshot = _snapshot;
		}

		_projection.Render(context, chart, _snapshot, _chartOptions, LevelExtension, _targets);

		if (_dashboardSections.Count == 0)
			return;

		_dashboard.Render(context, _dashboardSections, "SESSION INTELLIGENCE", DashboardCorner, DashboardFontSize);
	}

	private DashboardOptions BuildDashboardOptions() => new()
	{
		ShowStatus = ShowStatusBlock,
		ShowRanges = ShowRangesBlock,
		ShowContext = ShowContextBlock,
		ShowProbabilities = ShowProbabilitiesBlock,
		ShowTargets = ShowTargetsBlock
	};

	/// <summary>
	/// Manual targets. A price wins over a distance; the distance counts from the
	/// configured anchor, so it does not move with the price.
	/// </summary>
	private List<TargetLevel> BuildTargets()
	{
		var tickSize = InstrumentInfo?.TickSize ?? 0m;
		var targets = TargetEngine.Build(
			[
				new ManualTargetSpec("T1", Target1Price, Target1Distance),
				new ManualTargetSpec("T2", Target2Price, Target2Distance),
				new ManualTargetSpec("T3", Target3Price, Target3Distance)
			],
			_snapshot.LastClose,
			tickSize,
			_snapshot.RthOpen,
			_snapshot.Rth.IsFormed ? _snapshot.Rth.High : null,
			_snapshot.Rth.IsFormed ? _snapshot.Rth.Low : null,
			DistanceAnchor);

		if (ShowLevelTargets)
			targets.AddRange(TargetEngine.BuildLevels(_snapshot, tickSize, targets));

		if (ShowInitialBalanceExtensions)
			targets.AddRange(TargetEngine.BuildExtensions(_snapshot, tickSize, InitialBalanceExtensionAnchor, targets));

		return targets;
	}

	private SessionCandle ToSessionCandle(IndicatorCandle candle) =>
		new(
			candle.Time,
			candle.Open,
			candle.High,
			candle.Low,
			candle.Close,
			candle.Volume,
			() => MapLevels(candle));

	private static IReadOnlyList<PriceLevelVolume> MapLevels(IndicatorCandle candle)
	{
		var levels = new List<PriceLevelVolume>();

		foreach (var level in candle.GetAllPriceLevels())
		{
			if (level.Price <= 0m || level.Volume <= 0m)
				continue;

			levels.Add(new PriceLevelVolume(level.Price, level.Volume));
		}

		return levels;
	}

	private SessionSpec BuildSpec()
	{
		var defaults = SessionSpec.Default;

		return new SessionSpec
		{
			TimeBase = TimeBase,
			OvernightStart = ParseTime(OvernightStart, defaults.OvernightStart),
			OvernightEnd = ParseTime(OvernightEnd, defaults.OvernightEnd),
			RthStart = ParseTime(RthStart, defaults.RthStart),
			RthEnd = ParseTime(RthEnd, defaults.RthEnd),
			OpeningRangeEnd = ParseTime(OpeningRangeEnd, defaults.OpeningRangeEnd),
			InitialBalanceEnd = ParseTime(InitialBalanceEnd, defaults.InitialBalanceEnd),
			IgnoreHolidaySessions = IgnoreHolidaySessions,
			ExtraHolidayDates = ParseDates(ExtraHolidayDates),
			OvernightNormalMin = OvernightNormalMin,
			OvernightNormalMax = OvernightNormalMax,
			OvernightExceptional = OvernightExceptional,
			InitialBalanceNormalMin = InitialBalanceNormalMin,
			InitialBalanceNormalMax = InitialBalanceNormalMax,
			InitialBalanceLarge = InitialBalanceLarge,
			ValueAreaPercent = Math.Clamp(ProfileValueAreaPercent, 1, 100),
			BalanceMinValueAreaRatio = Math.Clamp(BalanceValueAreaRatioPercent, 1, 100) / 100d,
			BalancePocBand = Math.Clamp(BalancePocBandPercent, 5, 45) / 100d,
			OpenDriveMaxWickRatio = Math.Clamp(OpenDriveMaxWickPercent, 1, 100) / 100d,
			OpenDriveCloseExtremeRatio = Math.Clamp(OpenDriveCloseExtremePercent, 1, 100) / 100d,
			AuctionReturnCount = Math.Clamp(AuctionReturnCount, 1, 20),
			AuctionFirstCandleMin = Math.Max(0m, AuctionFirstCandleMin),
			AuctionFirstCandleMax = Math.Max(0m, AuctionFirstCandleMax),
			NormalDayInitialBalance = Math.Max(0m, NormalDayInitialBalance)
		};
	}

	private ChartOptions BuildChartOptions() => new()
	{
		ShowOvernight = ShowOvernight,
		ShowInitialBalance = ShowInitialBalance,
		ShowOpeningRange = ShowOpeningRange,
		ShowPreviousRth = ShowPreviousRth,
		ShowValueArea = ShowValueArea,
		ShowGap = ShowGap,
		ShowTargets = ShowTargets,
		ShowMidpoints = ShowMidpoints,
		ShowLabels = ShowLabels,
		OvernightColor = OvernightColor,
		InitialBalanceColor = InitialBalanceColor,
		OpeningRangeColor = OpeningRangeColor,
		PreviousColor = PreviousColor,
		ValueAreaColor = ValueAreaColor,
		GapColor = GapColor,
		TargetColor = TargetColor,
		TargetReachedColor = TargetReachedColor,
		FillOpacity = Math.Clamp(FillOpacity, 0, 100),
		LineWidth = Math.Clamp(LineWidth, 0.5f, 4f),
		LabelFontSize = Math.Clamp(LabelFontSize, 5f, 20f)
	};

	private static List<DateOnly> ParseDates(string? text)
	{
		var dates = new List<DateOnly>();

		if (string.IsNullOrWhiteSpace(text))
			return dates;

		foreach (var part in text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
		{
			if (DateOnly.TryParseExact(
				part.Trim(),
				"yyyy-MM-dd",
				CultureInfo.InvariantCulture,
				DateTimeStyles.None,
				out var date))
			{
				dates.Add(date);
			}
		}

		return dates;
	}

	/// <summary>
	/// A wrong time string must never move the session silently: the default is
	/// used and the field name is kept for the log.
	/// </summary>
	private static TimeSpan ParseTime(string? text, TimeSpan fallback)
	{
		if (!string.IsNullOrWhiteSpace(text)
			&& TimeSpan.TryParse(text.Trim(), CultureInfo.InvariantCulture, out var parsed)
			&& parsed >= TimeSpan.Zero
			&& parsed < TimeSpan.FromDays(1))
		{
			return parsed;
		}

		return fallback;
	}

	public override string ToString() => "Session Intelligence";
}
