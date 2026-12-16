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
[Description("Rangos de sesión (OVN, IB, ORB), niveles RTH anteriores y panel de contexto de mercado para NQ / MNQ.")]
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
	private List<Projection> _projections = new();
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

	[Display(Name = "Base horaria de la barra", GroupName = "General", Order = 10)]
	public TimeBaseMode TimeBase { get; set; } = TimeBaseMode.Utc;

	[Display(Name = "Mostrar panel", GroupName = "General", Order = 20)]
	public bool ShowDashboard { get; set; } = true;

	[Display(Name = "Esquina del panel", GroupName = "General", Order = 30)]
	public DashboardCorner DashboardCorner { get; set; } = DashboardCorner.TopRight;

	[Display(Name = "Tamaño de letra del panel", GroupName = "General", Order = 40)]
	public float DashboardFontSize { get; set; } = 9f;

	[Display(Name = "Modo diagnóstico (log)", GroupName = "General", Order = 50)]
	public bool DebugMode { get; set; }

	// --------------------------------------------------------------- sessions

	[Display(Name = "Inicio nocturno (NY, HH:mm)", GroupName = "Sesiones", Order = 10)]
	public string OvernightStart { get; set; } = "18:00";

	[Display(Name = "Fin nocturno (NY, HH:mm)", GroupName = "Sesiones", Order = 20)]
	public string OvernightEnd { get; set; } = "09:30";

	[Display(Name = "Inicio RTH (NY, HH:mm)", GroupName = "Sesiones", Order = 30)]
	public string RthStart { get; set; } = "09:30";

	[Display(Name = "Fin RTH (NY, HH:mm)", GroupName = "Sesiones", Order = 40)]
	public string RthEnd { get; set; } = "16:00";

	[Display(Name = "Fin del ORB (NY, HH:mm)", GroupName = "Sesiones", Order = 50)]
	public string OpeningRangeEnd { get; set; } = "10:00";

	[Display(Name = "Fin del IB (NY, HH:mm)", GroupName = "Sesiones", Order = 60)]
	public string InitialBalanceEnd { get; set; } = "10:30";

	[Display(Name = "Omitir festivos como referencia", GroupName = "Sesiones", Order = 70)]
	public bool IgnoreHolidaySessions { get; set; } = true;

	[Display(Name = "Festivos extra (yyyy-MM-dd, coma)", GroupName = "Sesiones", Order = 80)]
	public string ExtraHolidayDates { get; set; } = "";

	// ---------------------------------------------------------- chart display

	[Display(Name = "Mostrar OVN", GroupName = "Gráfico", Order = 10)]
	public bool ShowOvernight { get; set; } = true;

	[Display(Name = "Mostrar IB", GroupName = "Gráfico", Order = 20)]
	public bool ShowInitialBalance { get; set; } = true;

	[Display(Name = "Mostrar ORB", GroupName = "Gráfico", Order = 30)]
	public bool ShowOpeningRange { get; set; } = true;

	[Display(Name = "Mostrar niveles del día anterior", GroupName = "Gráfico", Order = 40)]
	public bool ShowPreviousRth { get; set; } = true;

	[Display(Name = "Mostrar área de valor RTH (POC/VAH/VAL)", GroupName = "Gráfico", Order = 45)]
	public bool ShowValueArea { get; set; } = true;

	[Display(Name = "Mostrar GAP y Half GAP", GroupName = "Gráfico", Order = 46)]
	public bool ShowGap { get; set; } = true;

	[Display(Name = "Mostrar objetivos en el gráfico", GroupName = "Gráfico", Order = 47)]
	public bool ShowTargets { get; set; } = true;

	[Display(Name = "Mostrar proyecciones en el gráfico", GroupName = "Gráfico", Order = 48)]
	public bool ShowProjections { get; set; } = true;

	[Display(Name = "Mostrar puntos medios", GroupName = "Gráfico", Order = 50)]
	public bool ShowMidpoints { get; set; }

	[Display(Name = "Mostrar etiquetas", GroupName = "Gráfico", Order = 60)]
	public bool ShowLabels { get; set; } = true;

	[Display(Name = "Extensión de niveles", GroupName = "Gráfico", Order = 70)]
	public LevelExtension LevelExtension { get; set; } = LevelExtension.SessionEnd;

	[Display(Name = "Opacidad de relleno (0-100)", GroupName = "Gráfico", Order = 80)]
	public int FillOpacity { get; set; } = 14;

	[Display(Name = "Opacidad de relleno OVN (0-100)", GroupName = "Gráfico", Order = 85)]
	public int OvernightFillOpacity { get; set; } = 6;

	[Display(Name = "Grosor de línea", GroupName = "Gráfico", Order = 90)]
	public float LineWidth { get; set; } = 1f;

	[Display(Name = "Tamaño de letra de etiquetas", GroupName = "Gráfico", Order = 100)]
	public float LabelFontSize { get; set; } = 8f;

	[Display(Name = "Color OVN", GroupName = "Gráfico", Order = 110)]
	public Color OvernightColor { get; set; } = Color.FromArgb(135, 146, 165);

	[Display(Name = "Color IB", GroupName = "Gráfico", Order = 120)]
	public Color InitialBalanceColor { get; set; } = Color.FromArgb(101, 155, 255);

	[Display(Name = "Color ORB", GroupName = "Gráfico", Order = 130)]
	public Color OpeningRangeColor { get; set; } = Color.FromArgb(154, 136, 214);

	[Display(Name = "Color día anterior", GroupName = "Gráfico", Order = 140)]
	public Color PreviousColor { get; set; } = Color.FromArgb(107, 118, 134);

	[Display(Name = "Color área de valor", GroupName = "Gráfico", Order = 150)]
	public Color ValueAreaColor { get; set; } = Color.FromArgb(229, 184, 92);

	[Display(Name = "Color GAP", GroupName = "Gráfico", Order = 160)]
	public Color GapColor { get; set; } = Color.FromArgb(90, 169, 160);

	[Display(Name = "Color objetivos", GroupName = "Gráfico", Order = 170)]
	public Color TargetColor { get; set; } = Color.FromArgb(229, 184, 92);

	[Display(Name = "Color objetivo alcanzado", GroupName = "Gráfico", Order = 180)]
	public Color TargetReachedColor { get; set; } = Color.FromArgb(107, 118, 134);

	// -------------------------------------------------------------- dashboard

	[Display(Name = "Mostrar bloque estado", GroupName = "Panel", Order = 10)]
	public bool ShowStatusBlock { get; set; } = true;

	[Display(Name = "Mostrar bloque rangos", GroupName = "Panel", Order = 20)]
	public bool ShowRangesBlock { get; set; } = true;

	[Display(Name = "Mostrar bloque contexto", GroupName = "Panel", Order = 30)]
	public bool ShowContextBlock { get; set; } = true;

	[Display(Name = "Mostrar bloque objetivos", GroupName = "Panel", Order = 40)]
	public bool ShowTargetsBlock { get; set; } = true;

	[Display(Name = "Mostrar bloque probabilidades", GroupName = "Panel", Order = 50)]
	public bool ShowProbabilitiesBlock { get; set; } = true;

	[Display(Name = "Mostrar bloque proyecciones", GroupName = "Panel", Order = 60)]
	public bool ShowProjectionsBlock { get; set; } = true;

	// ------------------------------------------------------------------ targets

	[Display(Name = "Objetivo 1 precio (0 = apagado)", GroupName = "Objetivos", Order = 10)]
	public decimal Target1Price { get; set; }

	[Display(Name = "Objetivo 1 distancia (puntos, 0 = apagado)", GroupName = "Objetivos", Order = 11)]
	public decimal Target1Distance { get; set; }

	[Display(Name = "Objetivo 2 precio (0 = apagado)", GroupName = "Objetivos", Order = 20)]
	public decimal Target2Price { get; set; }

	[Display(Name = "Objetivo 2 distancia (puntos, 0 = apagado)", GroupName = "Objetivos", Order = 21)]
	public decimal Target2Distance { get; set; }

	[Display(Name = "Objetivo 3 precio (0 = apagado)", GroupName = "Objetivos", Order = 30)]
	public decimal Target3Price { get; set; }

	[Display(Name = "Objetivo 3 distancia (puntos, 0 = apagado)", GroupName = "Objetivos", Order = 31)]
	public decimal Target3Distance { get; set; }

	[Display(Name = "Ancla de distancia", GroupName = "Objetivos", Order = 40)]
	public TargetAnchor DistanceAnchor { get; set; } = TargetAnchor.RthOpen;

	[Display(Name = "Mostrar objetivos por niveles", GroupName = "Objetivos", Order = 50)]
	public bool ShowLevelTargets { get; set; } = true;

	[Display(Name = "Mostrar extensiones del IB (50/100/150/200%)", GroupName = "Objetivos", Order = 60)]
	public bool ShowInitialBalanceExtensions { get; set; } = true;

	[Display(Name = "Ancla de extensión del IB", GroupName = "Objetivos", Order = 70)]
	public ExtensionAnchor InitialBalanceExtensionAnchor { get; set; } = ExtensionAnchor.BrokenExtreme;

	[Display(Name = "Mostrar extensiones IB de referencia", GroupName = "Objetivos", Order = 80)]
	public bool ShowReferenceExtensions { get; set; }

	// ------------------------------------------------------- reference metrics

	[Display(Name = "OVN normal mínimo (pts)", GroupName = "Métricas de referencia", Order = 10)]
	public decimal OvernightNormalMin { get; set; } = 80m;

	[Display(Name = "OVN normal máximo (pts)", GroupName = "Métricas de referencia", Order = 20)]
	public decimal OvernightNormalMax { get; set; } = 120m;

	[Display(Name = "OVN excepcional (pts)", GroupName = "Métricas de referencia", Order = 30)]
	public decimal OvernightExceptional { get; set; } = 130m;

	[Display(Name = "IB normal mínimo (pts)", GroupName = "Métricas de referencia", Order = 40)]
	public decimal InitialBalanceNormalMin { get; set; } = 120m;

	[Display(Name = "IB normal máximo (pts)", GroupName = "Métricas de referencia", Order = 50)]
	public decimal InitialBalanceNormalMax { get; set; } = 150m;

	[Display(Name = "IB grande (pts)", GroupName = "Métricas de referencia", Order = 60)]
	public decimal InitialBalanceLarge { get; set; } = 180m;

	// ----------------------------------------------------------------- profile

	[Display(Name = "Porcentaje de área de valor", GroupName = "Perfil", Order = 10)]
	public int ProfileValueAreaPercent { get; set; } = 70;

	[Display(Name = "Balance: área de valor / rango (%)", GroupName = "Perfil", Order = 20)]
	public int BalanceValueAreaRatioPercent { get; set; } = 50;

	[Display(Name = "Balance: banda del POC (%)", GroupName = "Perfil", Order = 30)]
	public int BalancePocBandPercent { get; set; } = 35;

	// ----------------------------------------------------------- market context

	[Display(Name = "Open Drive: mecha inicial máx. (%)", GroupName = "Contexto de mercado", Order = 10)]
	public int OpenDriveMaxWickPercent { get; set; } = 25;

	[Display(Name = "Open Drive: cierre cerca del extremo (%)", GroupName = "Contexto de mercado", Order = 20)]
	public int OpenDriveCloseExtremePercent { get; set; } = 25;

	[Display(Name = "Open Auction: devoluciones seguidas", GroupName = "Contexto de mercado", Order = 30)]
	public int AuctionReturnCount { get; set; } = 3;

	[Display(Name = "Open Auction: primera vela mín. (pts)", GroupName = "Contexto de mercado", Order = 40)]
	public decimal AuctionFirstCandleMin { get; set; } = 90m;

	[Display(Name = "Open Auction: primera vela máx. (pts)", GroupName = "Contexto de mercado", Order = 50)]
	public decimal AuctionFirstCandleMax { get; set; } = 120m;

	[Display(Name = "Día normal: IB mínimo (pts)", GroupName = "Contexto de mercado", Order = 60)]
	public decimal NormalDayInitialBalance { get; set; } = 230m;

	protected override void OnInitialize()
	{
		_engine = null;
		_snapshot = new SessionSnapshot();
		_renderedSnapshot = null;
		_dashboardSections = new List<DashboardSection>();
		_targets = new List<TargetLevel>();
		_stats = new List<CourseStat>();
		_projections = new List<Projection>();
		_debugBar = -1;
		_dashboard.ResetScroll();
	}

	/// <summary>
	/// Mouse wheel over the dashboard scrolls its content when the panel is taller
	/// than the screen. Outside the panel the chart keeps its normal wheel action.
	/// </summary>
	public override bool ProcessMouseWheel(int delta)
	{
		if (ShowDashboard && _dashboardSections.Count > 0)
		{
			var position = MouseLocationInfo?.LastPosition ?? System.Drawing.Point.Empty;

			if (_dashboard.LastPanelBounds.Contains(position) && _dashboard.HandleWheel(delta))
			{
				RedrawChart(new RedrawArg(_dashboard.LastPanelBounds) { ForceRedraw = true });

				return true;
			}
		}

		return base.ProcessMouseWheel(delta);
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
			_projections = ProjectionEngine.Build(_snapshot, _targets, BuildSpec());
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
		_projections = new List<Projection>();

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
			_stats = ProbabilityEngine.Build(_snapshot, BuildSpec());
			_dashboardSections = ShowDashboard
				? DashboardBuilder.Build(
					BuildDashboardOptions(),
					InstrumentInfo?.Instrument ?? string.Empty,
					_snapshot,
					_targets,
					_stats,
					_projections)
				: new List<DashboardSection>();
			_renderedSnapshot = _snapshot;
		}

		_projection.Render(context, chart, _snapshot, _chartOptions, LevelExtension, _targets, _projections);

		if (_dashboardSections.Count == 0)
			return;

		_dashboard.Render(context, _dashboardSections, "INTELIGENCIA DE SESIÓN", DashboardCorner, DashboardFontSize);
	}

	private DashboardOptions BuildDashboardOptions() => new()
	{
		ShowStatus = ShowStatusBlock,
		ShowRanges = ShowRangesBlock,
		ShowContext = ShowContextBlock,
		ShowProbabilities = ShowProbabilitiesBlock,
		ShowTargets = ShowTargetsBlock,
		ShowProjections = ShowProjectionsBlock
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
		ShowProjections = ShowProjections,
		ShowReferenceExtensions = ShowReferenceExtensions,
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
		OvernightFillOpacity = Math.Clamp(OvernightFillOpacity, 0, 100),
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
