using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using AIScenarios.Context;
using AIScenarios.Diagnostics;
using AIScenarios.Entries;
using AIScenarios.Market;
using AIScenarios.Method;
using AIScenarios.Presentation;
using ATAS.Indicators;
using OFT.Rendering.Context;
using SessionIntelligence.Core;
using Utils.Common.Logging;

namespace AIScenarios;

/// <summary>
/// AI SCENARIOS indicator (Hito 2: data layer + diagnostic dump). It reads chart
/// bars through AtasCandleReader, feeds the linked SessionEngine with
/// SessionCandleFactory and keeps the separate OrderFlowBar and DataQuality
/// report. With DebugMode on, it writes one diagnostic line per bar. With
/// ParityDumpEnabled on, it writes the canonical parity JSON of the last bar.
/// Fase 3: builds the deterministic context reading and scenarios from the Core.
/// Fase 7 chart-first: projects entry zone, target and stop of the primary
/// active setup directly on the chart. The old panel is opt-in and off by
/// default. No AI calls and no order execution.
/// </summary>
[DisplayName("AI SCENARIOS")]
[Category(IndicatorCategories.ClustersProfilesLevels)]
[Description("Contexto, escenarios operativos y proyección de oportunidades para NQ / MNQ. Usa el Core de Session Intelligence como código de solo lectura.")]
public class AIScenariosIndicator : Indicator
{
	private readonly AtasCandleReader _reader;
	private readonly DashboardRenderer _panel = new();
	private readonly SetupOverlay _setupLayer = new();

	private SessionEngine? _engine;
	private RthCandleTracker? _methodTracker;
	private SessionSpec? _spec;
	private SessionSnapshot _snapshot = new();
	private OrderFlowBar? _orderFlow;
	private DataQualityReport _quality = DataQualityReport.Empty;
	private OvnInventoryInput? _ovnInput;
	private int _debugBar = -1;
	private int _parityBar = -1;

	// Panel text is built once per calculation, not on every render tick.
	private SessionSnapshot? _renderedSnapshot;
	private SessionSpec? _renderedSpec;
	private List<DashboardSection> _panelSections = new();
	private EntryPlan _entryPlan = new();

	public AIScenariosIndicator()
	{
		_reader = new AtasCandleReader(new AtasCandleSource(index => GetCandle(index), () => CurrentBar));

		((ValueDataSeries)DataSeries[0]).VisualType = VisualMode.Hide;
		DataSeries[0].IsHidden = true;

		// A price-panel overlay: never let it move to its own panel.
		DenyToChangePanel = true;
		EnableCustomDrawing = true;
		SubscribeToDrawingEvents(DrawingLayouts.Historical | DrawingLayouts.LatestBar | DrawingLayouts.Final);
	}

	// ---------------------------------------------------------------- general

	[Display(Name = "Base horaria de la barra", GroupName = "General", Order = 10)]
	public TimeBaseMode TimeBase { get; set; } = TimeBaseMode.Utc;

	// ----------------------------------------------------------------- profile

	[Display(Name = "Porcentaje de área de valor", GroupName = "Perfil", Order = 10)]
	public int ProfileValueAreaPercent { get; set; } = AIScenariosSpec.DefaultValueAreaPercent;

	// --------------------------------------------------------------- contexto

	[Display(Name = "Tolerancia apertura≈cierre OVN (puntos, provisional)", GroupName = "Contexto", Order = 10)]
	public decimal OvnOpenCloseTolerancePoints { get; set; } = AIScenariosSpec.OvnOpenCloseTolerancePoints;

	[Display(Name = "Tolerancia cierre≈extremo OVN (puntos, provisional)", GroupName = "Contexto", Order = 20)]
	public decimal OvnCloseExtremeTolerancePoints { get; set; } = AIScenariosSpec.OvnCloseExtremeTolerancePoints;

	[Display(Name = "Tolerancia POC≈centro OVN (puntos, provisional)", GroupName = "Contexto", Order = 30)]
	public decimal OvnPocMidTolerancePoints { get; set; } = AIScenariosSpec.OvnPocMidTolerancePoints;

	// ------------------------------------------------- método (informativo)

	[Display(Name = "Exceso mínimo de apertura (ticks, provisional)", GroupName = "Método (informativo)", Order = 10)]
	public int ExcessMinTicks { get; set; } = MethodOptions.DefaultExcessMinTicks;

	[Display(Name = "Tolerancia Poor High/Low (ticks, 0-2, provisional)", GroupName = "Método (informativo)", Order = 20)]
	public int PoorToleranceTicks { get; set; } = MethodOptions.DefaultPoorToleranceTicks;

	[Display(Name = "Tolerancia Weak High/Low (ticks, 0-2, provisional)", GroupName = "Método (informativo)", Order = 30)]
	public int WeakTouchToleranceTicks { get; set; } = MethodOptions.DefaultWeakTouchToleranceTicks;

	[Display(Name = "Estancamiento Weak: distancia (puntos, 1-2, provisional)", GroupName = "Método (informativo)", Order = 40)]
	public decimal WeakStagnationDistancePoints { get; set; } = MethodOptions.DefaultWeakStagnationDistancePoints;

	[Display(Name = "Estancamiento Weak: horas (1-3, provisional)", GroupName = "Método (informativo)", Order = 50)]
	public int WeakStagnationMinHours { get; set; } = MethodOptions.DefaultWeakStagnationMinHours;

	[Display(Name = "Estancamiento Weak: intentos (2-4, provisional)", GroupName = "Método (informativo)", Order = 60)]
	public int WeakStagnationAttempts { get; set; } = MethodOptions.DefaultWeakStagnationAttempts;

	[Display(Name = "Regla del 50 %: velas seguidas (2-3, provisional)", GroupName = "Método (informativo)", Order = 70)]
	public int ReturnsHalfRun { get; set; } = MethodOptions.DefaultReturnsHalfRun;

	// --------------------------------------------------------------- entradas

	[Display(Name = "Dibujar entrada, objetivo y stop en el gráfico", GroupName = "Entradas", Order = 10)]
	public bool ShowSetupLayer { get; set; } = true;

	[Display(Name = "Media anchura de la zona de entrada (ticks, provisional)", GroupName = "Entradas", Order = 20)]
	public int EntryZoneTicks { get; set; } = AIScenariosSpec.EntryZoneTicks;

	// ------------------------------------------------------------------ panel

	[Display(Name = "Mostrar panel (opcional; apagado por defecto)", GroupName = "Panel", Order = 10)]
	public bool ShowDashboard { get; set; }

	[Display(Name = "Esquina del panel", GroupName = "Panel", Order = 20)]
	public DashboardCorner DashboardCorner { get; set; } = DashboardCorner.TopRight;

	[Display(Name = "Tamaño de letra del panel", GroupName = "Panel", Order = 30)]
	public float DashboardFontSize { get; set; } = 9f;

	[Display(Name = "Mostrar bloque estado", GroupName = "Panel", Order = 40)]
	public bool ShowStatusBlock { get; set; } = true;

	[Display(Name = "Mostrar bloque rangos", GroupName = "Panel", Order = 50)]
	public bool ShowRangesBlock { get; set; } = true;

	[Display(Name = "Mostrar bloque contexto", GroupName = "Panel", Order = 60)]
	public bool ShowContextBlock { get; set; } = true;

	[Display(Name = "Mostrar bloque objetivos", GroupName = "Panel", Order = 70)]
	public bool ShowTargetsBlock { get; set; } = true;

	[Display(Name = "Mostrar bloque probabilidades", GroupName = "Panel", Order = 80)]
	public bool ShowProbabilitiesBlock { get; set; } = true;

	[Display(Name = "Mostrar bloque proyecciones", GroupName = "Panel", Order = 90)]
	public bool ShowProjectionsBlock { get; set; } = true;

	[Display(Name = "Mostrar bloque escenarios", GroupName = "Panel", Order = 95)]
	public bool ShowScenariosBlock { get; set; } = true;

	// -------------------------------------------------------------- diagnóstico

	[Display(Name = "Modo diagnóstico (una línea por barra)", GroupName = "Diagnóstico", Order = 10)]
	public bool DebugMode { get; set; }

	[Display(Name = "Ruta del volcado diagnóstico (vacío = archivo temporal)", GroupName = "Diagnóstico", Order = 20)]
	public string DiagnosticDumpPath { get; set; } = string.Empty;

	[Display(Name = "Volcado JSON de paridad (última barra)", GroupName = "Diagnóstico", Order = 30)]
	public bool ParityDumpEnabled { get; set; }

	[Display(Name = "Ruta del volcado JSON de paridad (vacío = archivo temporal)", GroupName = "Diagnóstico", Order = 40)]
	public string ParityDumpPath { get; set; } = string.Empty;

	/// <summary>Last snapshot of the linked Core. Read-only, for diagnostics.</summary>
	public SessionSnapshot Snapshot => _snapshot;

	/// <summary>Order flow of the last bar, kept apart from the Core.</summary>
	public OrderFlowBar? OrderFlow => _orderFlow;

	/// <summary>Data quality of the last bar.</summary>
	public DataQualityReport Quality => _quality;

	protected override void OnInitialize()
	{
		_engine = null;
		_methodTracker = null;
		_spec = null;
		_snapshot = new SessionSnapshot();
		_orderFlow = null;
		_quality = DataQualityReport.Empty;
		_ovnInput = null;
		_debugBar = -1;
		_parityBar = -1;
		_renderedSnapshot = null;
		_renderedSpec = null;
		_panelSections = new List<DashboardSection>();
		_entryPlan = new EntryPlan();
		_panel.ResetScroll();
	}

	/// <summary>
	/// Mouse wheel over the panel scrolls its content when the panel is taller
	/// than the chart area. Outside the panel the chart keeps its normal wheel action.
	/// </summary>
	public override bool ProcessMouseWheel(int delta)
	{
		if (ShowDashboard && _panelSections.Count > 0)
		{
			var position = MouseLocationInfo?.LastPosition ?? System.Drawing.Point.Empty;

			if (_panel.LastPanelBounds.Contains(position) && _panel.HandleWheel(delta))
			{
				RedrawChart(new RedrawArg(_panel.LastPanelBounds) { ForceRedraw = true });

				return true;
			}
		}

		return base.ProcessMouseWheel(delta);
	}

	protected override void OnRender(RenderContext context, DrawingLayouts layout)
	{
		if (ChartInfo is null)
			return;

		var instrument = InstrumentInfo?.Instrument ?? string.Empty;

		if (_snapshot.HasData && _spec is not null)
		{
			if (!ReferenceEquals(_renderedSnapshot, _snapshot) || !ReferenceEquals(_renderedSpec, _spec))
			{
				var options = new PanelModel.PanelOptions
				{
					ShowStatus = ShowStatusBlock,
					ShowRanges = ShowRangesBlock,
					ShowContext = ShowContextBlock,
					ShowProbabilities = ShowProbabilitiesBlock,
					ShowTargets = ShowTargetsBlock,
					ShowProjections = ShowProjectionsBlock,
					ShowScenarios = ShowScenariosBlock
				};

				var tickSize = InstrumentInfo?.TickSize ?? 0m;
				var method = _methodTracker is not null
					? MethodEngine.Build(_snapshot, _spec, _methodTracker.Snapshot(), tickSize, BuildMethodOptions())
					: MethodReading.Empty;

				var content = PanelModel.BuildContent(
					_snapshot,
					_spec,
					tickSize,
					instrument,
					options,
					_quality,
					_ovnInput,
					BuildOvnOptions(),
					method,
					BuildEntryOptions());

				_panelSections = content.Sections;
				_entryPlan = content.EntryPlan;
				_renderedSnapshot = _snapshot;
				_renderedSpec = _spec;
			}
		}
		else if (_panelSections.Count == 0)
		{
			_panelSections = PanelModel.WaitingSections(instrument);
		}

		// Setup projection first: the optional panel is drawn after it on top.
		if (ShowSetupLayer && _entryPlan.Primary is not null && _snapshot.LastClose > 0m)
		{
			var avoid = ShowDashboard ? _panel.LastPanelBounds : System.Drawing.Rectangle.Empty;

			var setup = _entryPlan.Primary;

			_setupLayer.Render(context, ChartInfo, setup, _snapshot.LastBarIndex, avoid);
		}

		if (!ShowDashboard || _panelSections.Count == 0)
			return;

		_panel.Render(context, _panelSections, PanelModel.DefaultTitle, DashboardCorner, DashboardFontSize);
	}

	protected override void OnCalculate(int bar, decimal value)
	{
		// ATAS throws when a bar index is outside the loaded range, which happens
		// while the chart switches instrument or time frame.
		if (bar < 0 || bar >= CurrentBar)
			return;

		// No engine means first bar, a settings change, or a failed read on an
		// earlier bar. Replay the history from bar 0, as the original does.
		if (_engine is null && !Rebuild(bar))
			return;

		var engine = _engine;

		if (engine is null)
			return;

		if (!_reader.TryRead(bar, out var rawBar) || rawBar is null)
		{
			_engine = null;

			return;
		}

		try
		{
			_methodTracker?.Apply(bar, rawBar);
			engine.Apply(SessionCandleFactory.From(rawBar), bar);
			_snapshot = engine.Snapshot();
			_orderFlow = OrderFlowBar.From(rawBar);
			_quality = DataQuality.Evaluate(_snapshot, _orderFlow);
			_ovnInput = ReadOvnInput(_snapshot);
			WriteDiagnostic(bar);
			WriteParityDump(bar);
		}
		catch (ArgumentOutOfRangeException)
		{
			// The chart changed under the calculation; the next bar rebuilds.
			_engine = null;
		}
	}

	/// <summary>
	/// Builds a new engine and feeds it bars 0..bar-1 in order. Returns false when
	/// the history cannot be replayed; the next bar tries again.
	/// </summary>
	private bool Rebuild(int bar)
	{
		_engine = null;
		_methodTracker = null;
		_spec = null;
		_snapshot = new SessionSnapshot();
		_orderFlow = null;
		_quality = DataQualityReport.Empty;
		_ovnInput = null;
		_debugBar = -1;
		_parityBar = -1;

		var spec = BuildSpec();
		var engine = new SessionEngine(spec);
		var methodTracker = new RthCandleTracker(spec);

		for (var index = 0; index < bar; index++)
		{
			if (!_reader.TryRead(index, out var previous) || previous is null)
				continue;

			try
			{
				engine.Apply(SessionCandleFactory.From(previous), index);
				methodTracker.Apply(index, previous);
			}
			catch (ArgumentOutOfRangeException)
			{
				return false;
			}
		}

		_engine = engine;
		_methodTracker = methodTracker;
		_spec = spec;

		return true;
	}

	/// <summary>
	/// Hito 2 debug mode: one line per new bar with the New York time and the key
	/// levels. It goes to the ATAS log and to a plain text file so the user can
	/// compare it with the Session Intelligence panel at the same NY time.
	/// </summary>
	private void WriteDiagnostic(int bar)
	{
		if (!DebugMode || bar == _debugBar)
			return;

		_debugBar = bar;

		var line = DiagnosticDump.Describe(_snapshot, bar);
		this.LogInfo("[AI SCENARIOS] {0}", line);

		try
		{
			DiagnosticDumpWriter.Append(DiagnosticDumpWriter.ResolvePath(DiagnosticDumpPath), line);
		}
		catch (Exception error)
		{
			// A read-only disk or a bad path must never stop the indicator.
			this.LogInfo("[AI SCENARIOS] diagnostic dump file error: {0}", error.Message);
		}
	}

	/// <summary>
	/// Hito 3 wiring: writes the canonical parity JSON of the current bar (the last
	/// loaded bar) to one file, overwritten on each new bar. The historical replay
	/// does not write files. It never stops the indicator.
	/// </summary>
	private void WriteParityDump(int bar)
	{
		if (!ParityDumpEnabled || bar != CurrentBar - 1 || bar == _parityBar)
			return;

		var spec = _spec;

		if (spec is null)
			return;

		_parityBar = bar;

		try
		{
			var tickSize = InstrumentInfo?.TickSize ?? 0m;
			var instrument = InstrumentInfo?.Instrument ?? string.Empty;
			var json = ParitySnapshotWriter.Write(_snapshot, spec, bar, tickSize, instrument);

			ParityDumpWriter.Write(ParityDumpWriter.ResolvePath(ParityDumpPath), json);
			this.LogInfo("[AI SCENARIOS] parity JSON dump written for bar {0}", bar);
		}
		catch (Exception error)
		{
			// A read-only disk or a bad path must never stop the indicator.
			this.LogInfo("[AI SCENARIOS] parity JSON dump file error: {0}", error.Message);
		}
	}

	private SessionSpec BuildSpec() =>
		new AIScenariosSpec
		{
			TimeBase = TimeBase,
			ValueAreaPercent = ProfileValueAreaPercent
		}.Build();

	private OvnClassificationOptions BuildOvnOptions() => new()
	{
		OpenCloseTolerancePoints = OvnOpenCloseTolerancePoints,
		CloseExtremeTolerancePoints = OvnCloseExtremeTolerancePoints,
		PocMidTolerancePoints = OvnPocMidTolerancePoints
	};

	private EntryOptions BuildEntryOptions() => new()
	{
		EntryZoneTicks = EntryZoneTicks
	};

	private MethodOptions BuildMethodOptions() => new()
	{
		ExcessMinTicks = ExcessMinTicks,
		PoorToleranceTicks = PoorToleranceTicks,
		WeakTouchToleranceTicks = WeakTouchToleranceTicks,
		WeakStagnationDistancePoints = WeakStagnationDistancePoints,
		WeakStagnationMinHours = WeakStagnationMinHours,
		WeakStagnationAttempts = WeakStagnationAttempts,
		ReturnsHalfRun = ReturnsHalfRun
	};

	/// <summary>
	/// Overnight open and close from the chart bars, for the OVN inventory
	/// classifier. Missing bars leave the input null and the classifier says
	/// UNDETERMINED; nothing is guessed.
	/// </summary>
	private OvnInventoryInput? ReadOvnInput(SessionSnapshot snapshot)
	{
		if (!snapshot.Overnight.IsFormed)
			return null;

		var startBar = snapshot.Overnight.StartBar;
		var endBar = snapshot.Overnight.EndBar;

		if (startBar < 0 || endBar < 0)
			return null;

		if (!_reader.TryRead(startBar, out var openBar) || openBar is null)
			return null;

		if (!_reader.TryRead(endBar, out var closeBar) || closeBar is null)
			return null;

		return new OvnInventoryInput
		{
			OvernightOpen = openBar.Open,
			OvernightClose = closeBar.Close
		};
	}

	public override string ToString() => "AI SCENARIOS";
}
