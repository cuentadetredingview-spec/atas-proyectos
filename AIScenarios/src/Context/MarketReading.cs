namespace AIScenarios.Context;

/// <summary>Market regime of the session, read from the linked Core structure.</summary>
public enum MarketRegime
{
	Undetermined,
	TrendUp,
	TrendDown,
	Balance
}

/// <summary>Relationship between the lower time frame and the 30-minute structure.</summary>
public enum TemporalAlignment
{
	Undetermined,
	Aligned,
	Contradiction
}

/// <summary>Position of the last price inside the active value area.</summary>
public enum ValueAreaLocation
{
	Undetermined,
	AboveValue,
	InsideValue,
	BelowValue
}

/// <summary>Position of the last price compared with a level.</summary>
public enum PriceRelation
{
	At,
	Above,
	Below
}

public enum MarketReadingStatus
{
	InsufficientData,
	WaitingRth,
	Ready
}

/// <summary>One relevant level of the snapshot and where the price is.</summary>
public sealed class LevelPosition
{
	public string Name { get; init; } = string.Empty;
	public string RuleId { get; init; } = string.Empty;
	public decimal Price { get; init; }

	/// <summary>Above = last price is above the level; Below = last price is below it.</summary>
	public PriceRelation PriceRelation { get; init; }

	public string Code => PriceRelation switch
	{
		PriceRelation.Above => "PRECIO ENCIMA",
		PriceRelation.Below => "PRECIO DEBAJO",
		_ => "PRECIO EN NIVEL"
	};
}

/// <summary>A fact already decided by a rule. Value is an enum code, bool or number.</summary>
public sealed class ReadingFact
{
	public string RuleId { get; init; } = string.Empty;
	public string Code { get; init; } = string.Empty;
	public object? Value { get; init; }
}

/// <summary>
/// Deterministic market reading (Fase 3). It only changes enum and number values
/// into structured data with rule IDs; the text appears in presentation or in
/// the AI explanation. Each field comes from the linked Core snapshot or from
/// the separate AI SCENARIOS OVN classifier. Missing data stays undetermined.
/// </summary>
public sealed class MarketReading
{
	public MarketReadingStatus Status { get; init; }

	/// <summary>Empty when the reading is ready; otherwise SIN DATOS, ESPERANDO RTH or a data flag.</summary>
	public string WaitReason { get; init; } = string.Empty;

	public DateTime NewYorkTime { get; init; }
	public int LastBarIndex { get; init; }
	public decimal LastClose { get; init; }

	public MarketRegime Regime { get; init; }
	public string RegimeReason { get; init; } = string.Empty;

	public string OpeningType { get; init; } = string.Empty;
	public string OpeningLocation { get; init; } = string.Empty;

	public string GapDirection { get; init; } = string.Empty;
	public bool GapValid { get; init; }
	public decimal? HalfGap { get; init; }

	public string DayType { get; init; } = string.Empty;
	public bool NormalVariation { get; init; }
	public bool NormalDay { get; init; }

	public OvnInventoryReading OvernightInventory { get; init; } = new();

	public TemporalAlignment Alignment { get; init; }
	public string AlignmentReason { get; init; } = string.Empty;

	public ValueAreaLocation ValueLocation { get; init; } = ValueAreaLocation.Undetermined;
	public string ValueLocationSource { get; init; } = "NONE";
	public decimal? ValueAreaHigh { get; init; }
	public decimal? ValueAreaLow { get; init; }
	public decimal? ValueAreaPoc { get; init; }

	public IReadOnlyList<LevelPosition> Levels { get; init; } = Array.Empty<LevelPosition>();
	public IReadOnlyList<string> Missing { get; init; } = Array.Empty<string>();
	public IReadOnlyList<string> RuleIds { get; init; } = Array.Empty<string>();
	public IReadOnlyList<ReadingFact> Facts { get; init; } = Array.Empty<ReadingFact>();

	public bool StructureReliable { get; init; }
	public bool ImmediateReliable { get; init; }

	public string RegimeLabel => Regime switch
	{
		MarketRegime.TrendUp => "TENDENCIA ALCISTA",
		MarketRegime.TrendDown => "TENDENCIA BAJISTA",
		MarketRegime.Balance => "BALANCE",
		_ => "INDETERMINADO"
	};

	public string AlignmentLabel => Alignment switch
	{
		TemporalAlignment.Aligned => "ALINEADO",
		TemporalAlignment.Contradiction => "CONTRADICCIÓN",
		_ => "INDETERMINADO"
	};

	public string ValueLocationLabel => ValueLocation switch
	{
		ValueAreaLocation.AboveValue => "ENCIMA DEL VALOR",
		ValueAreaLocation.InsideValue => "DENTRO DEL VALOR",
		ValueAreaLocation.BelowValue => "DEBAJO DEL VALOR",
		_ => "INDETERMINADO"
	};

	public bool HasMissing => Missing.Count > 0;
}
