using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ATAS.Indicators;
using AIScenarios.Diagnostics;
using SessionIntelligence.Core;
using Utils.Common.Logging;

namespace AIScenarios;

/// <summary>
/// AI SCENARIOS indicator (Hito 1 skeleton). It reads chart bars, feeds the
/// SessionEngine linked from SessionIntelligence/src/Core and keeps the last
/// snapshot. No dashboard, drawing, scenarios or AI calls yet.
/// </summary>
[DisplayName("AI SCENARIOS")]
[Category(IndicatorCategories.ClustersProfilesLevels)]
[Description("Contexto, escenarios operativos y proyección de oportunidades para NQ / MNQ. Usa el Core de Session Intelligence como código de solo lectura.")]
public class AIScenariosIndicator : Indicator
{
	private SessionEngine? _engine;
	private SessionSnapshot _snapshot = new();
	private int _debugBar = -1;

	public AIScenariosIndicator()
	{
		((ValueDataSeries)DataSeries[0]).VisualType = VisualMode.Hide;
		DataSeries[0].IsHidden = true;

		// A price-panel overlay: never let it move to its own panel.
		DenyToChangePanel = true;
	}

	// ---------------------------------------------------------------- general

	[Display(Name = "Base horaria de la barra", GroupName = "General", Order = 10)]
	public TimeBaseMode TimeBase { get; set; } = TimeBaseMode.Utc;

	// ----------------------------------------------------------------- profile

	[Display(Name = "Porcentaje de área de valor", GroupName = "Perfil", Order = 10)]
	public int ProfileValueAreaPercent { get; set; } = AIScenariosSpec.DefaultValueAreaPercent;

	// -------------------------------------------------------------- diagnóstico

	[Display(Name = "Modo diagnóstico (una línea por barra)", GroupName = "Diagnóstico", Order = 10)]
	public bool DebugMode { get; set; }

	[Display(Name = "Ruta del volcado diagnóstico (vacío = archivo temporal)", GroupName = "Diagnóstico", Order = 20)]
	public string DiagnosticDumpPath { get; set; } = string.Empty;

	/// <summary>Last snapshot of the linked Core. Read-only, for diagnostics.</summary>
	public SessionSnapshot Snapshot => _snapshot;

	protected override void OnInitialize()
	{
		_engine = null;
		_snapshot = new SessionSnapshot();
		_debugBar = -1;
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

		if (!TryReadCandle(bar, out var candle) || candle is null)
		{
			_engine = null;

			return;
		}

		try
		{
			engine.Apply(ToSessionCandle(candle), bar);
			_snapshot = engine.Snapshot();
			WriteDiagnostic(bar);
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
		_snapshot = new SessionSnapshot();
		_debugBar = -1;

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

	/// <summary>Same mapping as the original indicator (ToSessionCandle + MapLevels).</summary>
	private static SessionCandle ToSessionCandle(IndicatorCandle candle) =>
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

	private SessionSpec BuildSpec() =>
		new AIScenariosSpec
		{
			TimeBase = TimeBase,
			ValueAreaPercent = ProfileValueAreaPercent
		}.Build();

	public override string ToString() => "AI SCENARIOS";
}
