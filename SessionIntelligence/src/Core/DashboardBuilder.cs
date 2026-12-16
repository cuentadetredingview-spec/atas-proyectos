using System.Globalization;

namespace SessionIntelligence.Core;

/// <summary>
/// Turns a session snapshot into the text of the dashboard. No drawing here:
/// the renderer only places these rows on the chart, so the content is testable.
/// All visible text is in Spanish; trading abbreviations stay as they are.
/// </summary>
public static class DashboardBuilder
{
	private static readonly string[] TargetGroupOrder =
	[
		"MÁXIMOS",
		"MÍNIMOS",
		"POC",
		"VAH",
		"VAL",
		"HALF GAP",
		"EXTENSIONES IB",
		"EXTENSIONES IB (REFERENCIA)",
		"OBJETIVOS MANUALES",
		"OTROS NIVELES"
	];

	public static List<DashboardSection> Build(
		DashboardOptions options,
		string instrument,
		SessionSnapshot snapshot,
		IReadOnlyList<TargetLevel>? targets = null,
		IReadOnlyList<CourseStat>? stats = null,
		IReadOnlyList<Projection>? projections = null)
	{
		var sections = new List<DashboardSection>();

		if (options.ShowStatus)
			sections.Add(BuildStatus(instrument, snapshot));

		if (options.ShowRanges)
			sections.Add(BuildRanges(snapshot));

		if (options.ShowContext)
			sections.Add(BuildContext(snapshot));

		if (options.ShowProbabilities && stats is { Count: > 0 } course)
			sections.Add(BuildProbabilities(course));

		if (options.ShowTargets && targets is { Count: > 0 } defined)
			sections.Add(BuildTargets(defined));

		if (options.ShowProjections && projections is { Count: > 0 } active)
			sections.Add(BuildProjections(active));

		return sections;
	}

	// ------------------------------------------------------------- status

	private static DashboardSection BuildStatus(string instrument, SessionSnapshot snapshot)
	{
		var section = new DashboardSection("ESTADO DEL MERCADO");

		section.Add("INSTRUMENTO", string.IsNullOrWhiteSpace(instrument) ? "-" : instrument);
		section.Add("SESIÓN", SessionLabel(snapshot.Phase), badge: true, tone: PhaseTone(snapshot.Phase));
		section.Add(
			"HORA NUEVA YORK",
			snapshot.NewYorkTime == default
				? "-"
				: snapshot.NewYorkTime.ToString("HH:mm", CultureInfo.InvariantCulture));

		// Main structure (30m) and immediate movement (5m) are separate readings.
		section.Add("ESTRUCTURA PRINCIPAL · 30 MIN", string.Empty, string.Empty, DashboardTone.Muted, header: true);
		section.Add("TENDENCIA ESTRUCTURAL", StructureTrendLabel(snapshot.MarketPhase), badge: true,
			tone: StructureTrendTone(snapshot.MarketPhase));
		section.Add("FASE DE MERCADO", MarketPhaseLabel(snapshot.MarketPhase), badge: true,
			tone: MarketPhaseTone(snapshot.MarketPhase));
		section.Add("OTF", OtfLabel(snapshot), badge: true, tone: OtfTone(snapshot));

		section.Add("MOVIMIENTO INMEDIATO · 5 MIN", string.Empty, string.Empty, DashboardTone.Muted, header: true);
		section.Add("DIRECCIÓN 5M", ImmediateDirectionLabel(snapshot), badge: true,
			tone: ImmediateDirectionTone(snapshot));
		section.Add("IMPULSO INMEDIATO", ImmediateImpulseLabel(snapshot), badge: true,
			tone: ImmediateImpulseTone(snapshot));

		return section;
	}

	// ------------------------------------------------------------- ranges

	private static DashboardSection BuildRanges(SessionSnapshot snapshot)
	{
		var section = new DashboardSection("RANGOS DE SESIÓN");

		section.Add(string.Empty, "MÁXIMO      MÍNIMO", "TAMAÑO", DashboardTone.Muted, header: true);

		AddRange(section, "ONH / ONL", snapshot.Overnight);
		AddRange(section, "IBH / IBL", snapshot.InitialBalance);
		AddRange(section, "ORBH / ORBL", snapshot.OpeningRange);

		section.Add("REFERENCIAS", string.Empty, string.Empty, DashboardTone.Muted, header: true);

		if (snapshot.PreviousRth.IsFormed)
		{
			AddRange(section, "PH / PL", snapshot.PreviousRth);

			if (snapshot.PreviousClose is { } close)
				section.Add("CIERRE PREV", Price(close));
		}

		if (snapshot.Poc is { } poc)
			section.Add("POC OVN", Price(poc));

		if (snapshot.RthValueAreaAvailable)
		{
			section.Add("POC RTH", Price(snapshot.RthPoc!.Value));
			section.Add("VAH RTH", Price(snapshot.RthValueAreaHigh!.Value));
			section.Add("VAL RTH", Price(snapshot.RthValueAreaLow!.Value));
		}

		return section;
	}

	private static void AddRange(DashboardSection section, string label, SessionRange range)
	{
		if (!range.IsFormed)
		{
			section.Add(label, "-", string.Empty, DashboardTone.Muted);

			return;
		}

		section.Add(
			label,
			Price(range.High) + "  " + Price(range.Low),
			Size(range.Size),
			range.IsComplete ? DashboardTone.Normal : DashboardTone.Muted);
	}

	// ------------------------------------------------------------ context

	private static DashboardSection BuildContext(SessionSnapshot snapshot)
	{
		var section = new DashboardSection("CONTEXTO DE MERCADO");

		section.Add("UBICACIÓN APERTURA", OpeningLabel(snapshot.Opening), badge: true,
			tone: OpeningTone(snapshot.Opening));
		section.Add("TIPO DE APERTURA", OpeningTypeLabel(snapshot.OpeningType), badge: true,
			tone: OpeningTypeTone(snapshot.OpeningType));
		section.Add("INVENTARIO APERTURA", ShapeLabel(snapshot.OvernightShape), badge: true,
			tone: ShapeTone(snapshot.OvernightShape));

		if (snapshot.BalanceHigh is { } balanceHigh && snapshot.BalanceLow is { } balanceLow)
			section.Add("BALANCE", Price(balanceHigh) + "  " + Price(balanceLow));

		if (snapshot.Overnight.IsFormed && snapshot.Overnight.IsComplete)
		{
			section.Add("RUPTURA OVN", BreakLabel(snapshot), badge: true, tone: BreakTone(snapshot));

			if (snapshot.ReenteredOvernight)
				section.Add("REINGRESO OVN", "SÍ", badge: true, tone: DashboardTone.Warn);
		}

		if (snapshot.OvernightSizeClass != RangeSizeClass.Unknown)
		{
			section.Add("RANGO OVN", RangeSizeClassifier.ToLabel(snapshot.OvernightSizeClass), badge: true,
				tone: SizeTone(snapshot.OvernightSizeClass));
		}

		if (snapshot.InitialBalanceSizeClass != RangeSizeClass.Unknown)
		{
			section.Add("RANGO IB", RangeSizeClassifier.ToLabel(snapshot.InitialBalanceSizeClass), badge: true,
				tone: SizeTone(snapshot.InitialBalanceSizeClass));
		}

		if (snapshot.NormalVariation)
			section.Add("NORMAL VARIATION", "SÍ", badge: true, tone: DashboardTone.Info);

		if (snapshot.NormalDay)
			section.Add("DÍA NORMAL", "SÍ", badge: true, tone: DashboardTone.Warn);

		if (snapshot.Gap.IsValid)
		{
			var sign = snapshot.Gap.Direction == GapDirection.Up ? "+" : "-";

			section.Add(
				"GAP",
				sign + Size(snapshot.Gap.Size),
				"LLENADO " + Percent(snapshot.Gap.FilledFraction),
				snapshot.Gap.Filled ? DashboardTone.Muted : DashboardTone.Normal);

			// Half GAP is its own event, not a percentage of the fill.
			section.Add(
				"HALF GAP",
				snapshot.Gap.HalfGapReached ? "ALCANZADO" : "ESPERANDO",
				Price(snapshot.Gap.HalfGap),
				snapshot.Gap.HalfGapReached ? DashboardTone.Bull : DashboardTone.Warn,
				badge: true);
		}

		section.Add("TAMAÑO DE BARRA", snapshot.BarMinutes > 0 ? snapshot.BarMinutes + " MIN" : "-");

		if (snapshot.LastClose > 0m)
		{
			section.Add("PRECIO vs OVN", Location(snapshot.LastClose, snapshot.Overnight), badge: true,
				tone: LocationTone(snapshot.LastClose, snapshot.Overnight));
			section.Add("PRECIO vs IB", Location(snapshot.LastClose, snapshot.InitialBalance), badge: true,
				tone: LocationTone(snapshot.LastClose, snapshot.InitialBalance));
			section.Add("PRECIO vs ORB", Location(snapshot.LastClose, snapshot.OpeningRange), badge: true,
				tone: LocationTone(snapshot.LastClose, snapshot.OpeningRange));
		}

		if (!snapshot.OpeningRangeReliable || !snapshot.InitialBalanceReliable)
			section.Add("AVISO", "TEMPORALIDAD ALTA", "RANGOS", DashboardTone.Warn, badge: true);

		if (!snapshot.SessionsValid)
			section.Add("AVISO", "REVISAR HORARIO DE SESIÓN", string.Empty, DashboardTone.Warn, badge: true);

		return section;
	}

	// ------------------------------------------------------ probabilities

	/// <summary>
	/// Course figures, always under the not-verified marker. Each row is the event
	/// plus its number and a bar with the same percentage, never "chance to win".
	/// </summary>
	private static DashboardSection BuildProbabilities(IReadOnlyList<CourseStat> stats)
	{
		var section = new DashboardSection("PROBABILIDADES");

		section.Add("REFERENCIA DEL CURSO", string.Empty, string.Empty, DashboardTone.Warn,
			badgeText: ProbabilityEngine.NotVerified, badgeTone: DashboardTone.Warn);

		foreach (var stat in stats)
		{
			TryParseFraction(stat.Value, out var low, out var high);

			section.Add(
				stat.Label,
				stat.Value,
				string.Empty,
				stat.Tone,
				badgeText: stat.State,
				badgeTone: stat.Tone == DashboardTone.Normal ? DashboardTone.Info : stat.Tone,
				barFrom: low,
				barTo: high);
		}

		return section;
	}

	// ---------------------------------------------------------- targets

	private static DashboardSection BuildTargets(IReadOnlyList<TargetLevel> targets)
	{
		var section = new DashboardSection("OBJETIVOS");

		foreach (var group in TargetGroupOrder)
		{
			var rows = targets.Where(target => GroupOf(target) == group).ToList();

			if (rows.Count == 0)
				continue;

			section.Add(group, string.Empty, string.Empty, DashboardTone.Muted, header: true);

			foreach (var target in rows)
			{
				var reached = target.State == TargetState.Reached;

				if (target.IsReference)
				{
					section.Add(
						target.Name,
						Price(target.Price),
						Ticks(target.DistanceTicks) + "T",
						DashboardTone.Muted,
						badgeText: "REFERENCIA",
						badgeTone: DashboardTone.Muted);

					continue;
				}

				section.Add(
					target.Name,
					Price(target.Price),
					Ticks(target.DistanceTicks) + "T",
					reached ? DashboardTone.Bull : DashboardTone.Normal,
					badgeText: reached ? "ALCANZADO" : "PENDIENTE",
					badgeTone: reached ? DashboardTone.Bull : DashboardTone.Muted);
			}
		}

		return section;
	}

	// ------------------------------------------------------ projections

	/// <summary>
	/// One row per projection from the same list the chart uses: event, scenario,
	/// target, price, probability, state and a bar with the same percentage.
	/// Discarded or not applicable scenarios stay visible with their reason and
	/// without a bar; they are not drawn as active lines on the chart.
	/// </summary>
	private static DashboardSection BuildProjections(IReadOnlyList<Projection> projections)
	{
		var section = new DashboardSection("PROBABILIDADES Y PROYECCIONES ACTIVAS");

		section.Add("PROBABILIDAD HISTÓRICA", string.Empty, string.Empty, DashboardTone.Warn,
			badgeText: "NO ES SEÑAL", badgeTone: DashboardTone.Warn);

		foreach (var projection in projections)
		{
			var withoutFigure = projection.State is ProjectionState.Discarded or ProjectionState.NotApplicable;
			var tone = projection.IsReached || withoutFigure
				? DashboardTone.Muted
				: projection.Tier == ProjectionTier.Secondary
					? DashboardTone.Info
					: projection.IsUp ? DashboardTone.Bull : DashboardTone.Bear;

			var probability = projection.HasProbability
				? projection.Probability
				: withoutFigure ? ProjectionEngine.NotApplicableProbability : projection.Probability;

			double? barFrom = null;
			double? barTo = null;

			if (projection.HasProbability
				&& projection.State is ProjectionState.Active or ProjectionState.Reached or ProjectionState.Invalidated
				&& TryParseFraction(projection.Probability, out var low, out var high))
			{
				barFrom = low;
				barTo = high;
			}

			section.Add(
				projection.Event + " → " + projection.Scenario,
				Price(projection.Price),
				probability,
				tone,
				badgeText: projection.StateLabel,
				badgeTone: tone,
				barFrom: barFrom,
				barTo: barTo,
				target: projection.Target,
				note: projection.Note);
		}

		return section;
	}

	// ----------------------------------------------------------- helpers

	private static string GroupOf(TargetLevel target)
	{
		var name = target.Name;

		if (name.StartsWith("IB ", StringComparison.Ordinal) || target.Method == TargetMethod.Extension)
			return target.IsReference ? "EXTENSIONES IB (REFERENCIA)" : "EXTENSIONES IB";

		if (name == "PH")
			return "MÁXIMOS";

		if (name == "PL")
			return "MÍNIMOS";

		if (name == "P-POC")
			return "POC";

		if (name == "P-VAH")
			return "VAH";

		if (name == "P-VAL")
			return "VAL";

		if (name == "HG")
			return "HALF GAP";

		if (name.Length > 1 && name[0] == 'T' && char.IsDigit(name[1]))
			return "OBJETIVOS MANUALES";

		return "OTROS NIVELES";
	}

	/// <summary>
	/// Reads the percentage shown in a course figure for the bar length. It only
	/// parses the text: 64-70 % gives 0.64 and 0.70, 45 % EST gives 0.45. The
	/// figure itself is never recalculated.
	/// </summary>
	public static bool TryParseFraction(string? text, out double low, out double high)
	{
		low = 0d;
		high = 0d;

		if (string.IsNullOrWhiteSpace(text))
			return false;

		var numbers = new List<double>();
		var current = string.Empty;

		foreach (var character in text)
		{
			if (char.IsDigit(character) || character == '.')
			{
				current += character;
				continue;
			}

			TryFlush(current, numbers);
			current = string.Empty;
		}

		TryFlush(current, numbers);

		if (numbers.Count == 0)
			return false;

		low = Math.Clamp(numbers[0] / 100d, 0d, 1d);
		high = Math.Clamp((numbers.Count > 1 ? numbers[1] : numbers[0]) / 100d, 0d, 1d);

		if (high < low)
			(low, high) = (high, low);

		return true;
	}

	private static void TryFlush(string text, List<double> numbers)
	{
		if (text.Length > 0
			&& double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
		{
			numbers.Add(value);
		}
	}

	private static string SessionLabel(SessionPhase phase) => phase switch
	{
		SessionPhase.Overnight => "NOCTURNA (OVN)",
		SessionPhase.Rth => "RTH",
		_ => "CERRADA"
	};

	private static string OpeningLabel(OpeningLocation location) => location switch
	{
		OpeningLocation.Inside => "DENTRO PREV",
		OpeningLocation.AboveRange => "ENCIMA PREV",
		OpeningLocation.BelowRange => "DEBAJO PREV",
		_ => "-"
	};

	private static string BreakLabel(SessionSnapshot snapshot) => (snapshot.BrokeAboveOvernight, snapshot.BrokeBelowOvernight) switch
	{
		(true, true) => "AMBOS LADOS",
		(true, false) => "SOBRE ONH",
		(false, true) => "BAJO ONL",
		_ => "NINGUNA"
	};

	private static DashboardTone BreakTone(SessionSnapshot snapshot) => (snapshot.BrokeAboveOvernight, snapshot.BrokeBelowOvernight) switch
	{
		(true, true) => DashboardTone.Normal,
		(true, false) => DashboardTone.Bull,
		(false, true) => DashboardTone.Bear,
		_ => DashboardTone.Muted
	};

	private static string ShapeLabel(ProfileShape shape) => shape switch
	{
		ProfileShape.Balance => "BALANCEADO",
		ProfileShape.ImbalanceBullish => "DESEQUILIBRIO ALCISTA",
		ProfileShape.ImbalanceBearish => "DESEQUILIBRIO BAJISTA",
		_ => "-"
	};

	private static DashboardTone PhaseTone(SessionPhase phase) => phase switch
	{
		SessionPhase.Rth => DashboardTone.Info,
		_ => DashboardTone.Muted
	};

	private static DashboardTone OpeningTone(OpeningLocation location) => location switch
	{
		OpeningLocation.AboveRange => DashboardTone.Bull,
		OpeningLocation.BelowRange => DashboardTone.Bear,
		_ => DashboardTone.Muted
	};

	private static DashboardTone ShapeTone(ProfileShape shape) => shape switch
	{
		ProfileShape.ImbalanceBullish => DashboardTone.Bull,
		ProfileShape.ImbalanceBearish => DashboardTone.Bear,
		_ => DashboardTone.Muted
	};

	private static DashboardTone SizeTone(RangeSizeClass sizeClass) => sizeClass switch
	{
		RangeSizeClass.Normal => DashboardTone.Info,
		RangeSizeClass.AboveNormal or RangeSizeClass.Large => DashboardTone.Warn,
		_ => DashboardTone.Muted
	};

	private static DashboardTone LocationTone(decimal price, SessionRange range)
	{
		if (!range.IsFormed)
			return DashboardTone.Muted;

		if (price > range.High)
			return DashboardTone.Bull;

		if (price < range.Low)
			return DashboardTone.Bear;

		return DashboardTone.Muted;
	}

	private static string Location(decimal price, SessionRange range) => !range.IsFormed
		? "-"
		: price > range.High
			? "ENCIMA"
			: price < range.Low
				? "DEBAJO"
				: "DENTRO";

	private static string OpeningTypeLabel(OpeningType type) => type switch
	{
		OpeningType.OpenDriveUp => "OPEN DRIVE ALCISTA",
		OpeningType.OpenDriveDown => "OPEN DRIVE BAJISTA",
		OpeningType.OrrUp => "ORR ALCISTA",
		OpeningType.OrrDown => "ORR BAJISTA",
		OpeningType.OpenAuction => "OPEN AUCTION",
		_ => "-"
	};

	private static DashboardTone OpeningTypeTone(OpeningType type) => type switch
	{
		OpeningType.OpenDriveUp or OpeningType.OrrUp => DashboardTone.Bull,
		OpeningType.OpenDriveDown or OpeningType.OrrDown => DashboardTone.Bear,
		OpeningType.OpenAuction => DashboardTone.Warn,
		_ => DashboardTone.Muted
	};

	private static string MarketPhaseLabel(MarketPhase phase) => phase switch
	{
		MarketPhase.TrendUp => "TENDENCIA ALCISTA",
		MarketPhase.TrendDown => "TENDENCIA BAJISTA",
		MarketPhase.Balance => "BALANCE",
		_ => "INDETERMINADO"
	};

	private static string StructureTrendLabel(MarketPhase phase) => phase switch
	{
		MarketPhase.TrendUp => "ALCISTA",
		MarketPhase.TrendDown => "BAJISTA",
		MarketPhase.Balance => "LATERAL",
		_ => "INDETERMINADO"
	};

	private static DashboardTone StructureTrendTone(MarketPhase phase) => phase switch
	{
		MarketPhase.TrendUp => DashboardTone.Bull,
		MarketPhase.TrendDown => DashboardTone.Bear,
		MarketPhase.Balance => DashboardTone.Warn,
		_ => DashboardTone.Muted
	};

	private static string OtfLabel(SessionSnapshot snapshot)
	{
		if (!snapshot.OpeningContextReliable || snapshot.OtfDirection == OtfDirection.None)
			return "INDETERMINADO";

		return (snapshot.OtfDirection == OtfDirection.Up ? "ALCISTA" : "BAJISTA")
			+ " x" + snapshot.OtfCount.ToString(CultureInfo.InvariantCulture);
	}

	private static DashboardTone OtfTone(SessionSnapshot snapshot)
	{
		if (!snapshot.OpeningContextReliable || snapshot.OtfDirection == OtfDirection.None)
			return DashboardTone.Muted;

		return snapshot.OtfDirection == OtfDirection.Up ? DashboardTone.Bull : DashboardTone.Bear;
	}

	private static string ImmediateDirectionLabel(SessionSnapshot snapshot)
	{
		if (!snapshot.ImmediateReliable || snapshot.ImmediateCandles == 0)
			return "INDETERMINADO";

		return snapshot.ImmediateDirection switch
		{
			OtfDirection.Up => "ALCISTA",
			OtfDirection.Down => "BAJISTA",
			_ => "LATERAL"
		};
	}

	private static DashboardTone ImmediateDirectionTone(SessionSnapshot snapshot)
	{
		if (!snapshot.ImmediateReliable || snapshot.ImmediateCandles == 0)
			return DashboardTone.Muted;

		return snapshot.ImmediateDirection switch
		{
			OtfDirection.Up => DashboardTone.Bull,
			OtfDirection.Down => DashboardTone.Bear,
			_ => DashboardTone.Muted
		};
	}

	private static string ImmediateImpulseLabel(SessionSnapshot snapshot)
	{
		if (!snapshot.ImmediateReliable || snapshot.ImmediateCandles < 2)
			return "INDETERMINADO";

		if (snapshot.ImmediateImpulse == OtfDirection.None)
			return "SIN IMPULSO";

		return (snapshot.ImmediateImpulse == OtfDirection.Up ? "ALCISTA" : "BAJISTA")
			+ " x" + snapshot.ImmediateImpulseCount.ToString(CultureInfo.InvariantCulture);
	}

	private static DashboardTone ImmediateImpulseTone(SessionSnapshot snapshot)
	{
		if (!snapshot.ImmediateReliable || snapshot.ImmediateCandles < 2
			|| snapshot.ImmediateImpulse == OtfDirection.None)
			return DashboardTone.Muted;

		return snapshot.ImmediateImpulse == OtfDirection.Up ? DashboardTone.Bull : DashboardTone.Bear;
	}

	private static DashboardTone MarketPhaseTone(MarketPhase phase) => phase switch
	{
		MarketPhase.TrendUp => DashboardTone.Bull,
		MarketPhase.TrendDown => DashboardTone.Bear,
		MarketPhase.Balance => DashboardTone.Warn,
		_ => DashboardTone.Muted
	};

	public static string Price(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

	public static string Ticks(decimal value) => value.ToString("0", CultureInfo.InvariantCulture);

	public static string Size(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

	public static string Percent(double fraction) =>
		(fraction * 100d).ToString("0", CultureInfo.InvariantCulture) + "%";
}
