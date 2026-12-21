namespace AIScenarios.Method;

/// <summary>State of an informative rule reading.</summary>
public enum MethodStatus
{
	Undetermined,
	NotDetected,
	Detected
}

public enum ExcessDirection
{
	None,
	Bullish,
	Bearish
}

public enum WeakExtremeMode
{
	None,
	ReferenceReaction,
	Stagnation
}

/// <summary>Opening excess between the first and second 30m RTH candles (R-12).</summary>
public sealed class ExcessReading
{
	public MethodStatus Status { get; init; }
	public ExcessDirection Direction { get; init; }
	public decimal SpacePoints { get; init; }
	public decimal SpaceTicks { get; init; }
	public decimal FirstExtreme { get; init; }
	public decimal SecondExtreme { get; init; }
	public string Note { get; init; } = string.Empty;
	public string RuleId => "R-12";
	public bool IsInformative => true;

	public string Label => Status switch
	{
		MethodStatus.Detected => Direction == ExcessDirection.Bullish ? "ALCISTA" : "BAJISTA",
		MethodStatus.NotDetected => "NO",
		_ => "INDETERMINADO"
	};
}

/// <summary>Poor High or Poor Low: two or more 30m candles with flat extremes.</summary>
public sealed class PoorExtremeReading
{
	public bool Detected { get; init; }
	public decimal Price { get; init; }
	public int CandleCount { get; init; }
	public int StartIndex { get; init; } = -1;
	public int EndIndex { get; init; } = -1;
	public int ToleranceTicks { get; init; }
	public string Note { get; init; } = string.Empty;
}

public sealed class PoorHighLowReading
{
	public MethodStatus Status { get; init; }
	public PoorExtremeReading High { get; init; } = new();
	public PoorExtremeReading Low { get; init; } = new();
	public string Note { get; init; } = string.Empty;
	public string RuleId => "R-12";
	public bool IsInformative => true;

	public bool Detected => High.Detected || Low.Detected;

	public string Label
	{
		get
		{
			if (High.Detected && Low.Detected)
				return "POOR HIGH + LOW";

			if (High.Detected)
				return "POOR HIGH";

			if (Low.Detected)
				return "POOR LOW";

			return Status == MethodStatus.Undetermined ? "INDETERMINADO" : "NO";
		}
	}
}

/// <summary>Weak High or Weak Low: exact reaction at a reference or stagnation.</summary>
public sealed class WeakExtremeReading
{
	public bool Detected { get; init; }
	public WeakExtremeMode Mode { get; init; }
	public string LevelName { get; init; } = string.Empty;
	public decimal LevelPrice { get; init; }
	public decimal Price { get; init; }
	public int CandleIndex { get; init; } = -1;
	public decimal DistanceTicks { get; init; }
	public string Note { get; init; } = string.Empty;
}

public sealed class WeakHighLowReading
{
	public MethodStatus Status { get; init; }
	public WeakExtremeReading High { get; init; } = new();
	public WeakExtremeReading Low { get; init; } = new();
	public string Note { get; init; } = string.Empty;
	public string RuleId => "R-12";
	public bool IsInformative => true;

	public bool Detected => High.Detected || Low.Detected;

	public string Label
	{
		get
		{
			if (High.Detected && Low.Detected)
				return "WEAK HIGH + LOW";

			if (High.Detected)
				return "WEAK HIGH";

			if (Low.Detected)
				return "WEAK LOW";

			return Status == MethodStatus.Undetermined ? "INDETERMINADO" : "NO";
		}
	}
}

/// <summary>Rule of 50 %: consecutive 30m candles returning half of their range (C-06).</summary>
public sealed class ReturnsHalfReading
{
	public const string IntradayCriterion = "INTRAVELA";
	public const string ClosedFallbackCriterion = "VELAS_CERRADAS_FALLBACK";

	public MethodStatus Status { get; init; }
	public bool Detected { get; init; }
	public int RunCount { get; init; }
	public int RequiredRun { get; init; }
	public string Criterion { get; init; } = string.Empty;
	public string Note { get; init; } = string.Empty;
	public string RuleId => "C-06";
	public bool IsInformative => true;

	public string CriterionLabel => Criterion switch
	{
		IntradayCriterion => "INTRAVELA",
		ClosedFallbackCriterion => "FALLBACK",
		_ => string.Empty
	};

	public string Label => Status switch
	{
		MethodStatus.Detected => "SÍ",
		MethodStatus.NotDetected => "NO",
		_ => "INDETERMINADO"
	};
}

/// <summary>Aggregate of the informative rules of one snapshot.</summary>
public sealed class MethodReading
{
	public static readonly MethodReading Empty = Undetermined("SIN VELAS 30M RTH");

	/// <summary>All four rules UNDETERMINED with the same explicit reason.</summary>
	public static MethodReading Undetermined(string reason) => new()
	{
		Excess = new ExcessReading
		{
			Status = MethodStatus.Undetermined,
			Note = reason
		},
		PoorHighLow = new PoorHighLowReading
		{
			Status = MethodStatus.Undetermined,
			Note = reason
		},
		WeakHighLow = new WeakHighLowReading
		{
			Status = MethodStatus.Undetermined,
			Note = reason
		},
		ReturnsHalf = new ReturnsHalfReading
		{
			Status = MethodStatus.Undetermined,
			Note = reason
		}
	};

	public ExcessReading Excess { get; init; } = new() { Status = MethodStatus.Undetermined };
	public PoorHighLowReading PoorHighLow { get; init; } = new() { Status = MethodStatus.Undetermined };
	public WeakHighLowReading WeakHighLow { get; init; } = new() { Status = MethodStatus.Undetermined };
	public ReturnsHalfReading ReturnsHalf { get; init; } = new() { Status = MethodStatus.Undetermined };

	/// <summary>Always true: these rules never confirm, invalidate or change a scenario state.</summary>
	public bool IsInformative => true;

	public string Source => MethodEngine.Source;

	public IReadOnlyList<string> RuleIds => ["R-12", "C-06"];
}
