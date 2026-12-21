using AIScenarios.Context;
using AIScenarios.Entries;
using AIScenarios.Method;

namespace AIScenarios.Scenarios;

public enum ScenarioDirection
{
	Long,
	Short,
	Neutral
}

/// <summary>
/// Lifecycle of a scenario (docs/04 §4). Detected, Developing,
/// WaitingConfirmation, Confirmed, EntryActive, Completed, Invalidated and
/// Expired come from the plan. Undetermined (data missing) and Discarded (a
/// documented filter failed) are AI SCENARIOS states for Core projections that
/// are NO APLICABLE or DESCARTADO; they never move to an active state.
/// EntryActive belongs to Fase 5 and is not emitted yet.
/// </summary>
public enum ScenarioState
{
	Detected,
	Developing,
	WaitingConfirmation,
	Confirmed,
	EntryActive,
	Completed,
	Invalidated,
	Expired,
	Undetermined,
	Discarded
}

public enum ScenarioConditionKind
{
	Needed,
	Confirmation,
	Informative
}

public enum ScenarioConditionStatus
{
	Met,
	NotMet,
	Unknown
}

/// <summary>One condition with its rule, state and observed value.</summary>
public sealed class ScenarioCondition
{
	public string RuleId { get; init; } = string.Empty;
	public string Code { get; init; } = string.Empty;
	public ScenarioConditionKind Kind { get; init; }
	public ScenarioConditionStatus Status { get; init; }
	public string Observed { get; init; } = string.Empty;
	public string Note { get; init; } = string.Empty;

	/// <summary>Informative rules of the Method layer never affect the scenario state.</summary>
	public bool IsInformative => Kind == ScenarioConditionKind.Informative;

	public bool AffectsState => Kind != ScenarioConditionKind.Informative;

	public string StatusCode => Status switch
	{
		ScenarioConditionStatus.Met => "MET",
		ScenarioConditionStatus.NotMet => "NOT_MET",
		_ => "UNKNOWN"
	};
}

/// <summary>A possible target of the scenario, always taken from the Core.</summary>
public sealed class ScenarioTarget
{
	public string Name { get; init; } = string.Empty;
	public decimal Price { get; init; }
	public bool Reached { get; init; }
	public string RuleId { get; init; } = string.Empty;
}

/// <summary>
/// Invalidation of the scenario. M-02 (structural invalidation) has no written
/// rule yet, so IsDefined is false, Level stays null and no scenario becomes
/// INVALIDATED because of it.
/// </summary>
public sealed class ScenarioInvalidation
{
	public string RuleId { get; init; } = "M-02";
	public bool IsDefined { get; init; }
	public string Status { get; init; } = "SIN REGLA";
	public string Reason { get; init; } = "Regla de invalidación estructural (M-02) pendiente de material del curso.";
	public decimal? Level { get; init; }
}

public sealed class ScenarioEvidence
{
	public string RuleId { get; init; } = string.Empty;
	public string Code { get; init; } = string.Empty;
	public object? Value { get; init; }
}

/// <summary>
/// One deterministic scenario (Fases 3-4). Prices, targets and probabilities
/// come from the linked Core or the course catalog; missing rules stay SIN REGLA.
/// </summary>
public sealed class Scenario
{
	public string Id { get; init; } = string.Empty;
	public string Family { get; init; } = string.Empty;
	public ScenarioDirection Direction { get; init; }
	public ScenarioState State { get; init; }

	/// <summary>Core rule or catalog id that created the scenario (P-14, P-18, ...).</summary>
	public string SourceRuleId { get; init; } = string.Empty;
	public string EventName { get; init; } = string.Empty;
	public string ScenarioName { get; init; } = string.Empty;

	public string LevelName { get; init; } = string.Empty;
	public decimal LevelPrice { get; init; }

	/// <summary>Course catalog figure as text, or null when the rule has none.</summary>
	public string? ProbabilityText { get; init; }

	/// <summary>True when ProbabilityText is a course reference, never a win chance.</summary>
	public bool ProbabilityIsReference { get; init; }
	public string ProbabilitySource { get; init; } = string.Empty;

	public IReadOnlyList<string> OriginContext { get; init; } = Array.Empty<string>();
	public IReadOnlyList<ScenarioCondition> NeededConditions { get; init; } = Array.Empty<ScenarioCondition>();
	public IReadOnlyList<ScenarioCondition> Confirmations { get; init; } = Array.Empty<ScenarioCondition>();

	/// <summary>Informative Method rules (R-12, C-06). They never change State.</summary>
	public IReadOnlyList<ScenarioCondition> InformativeConditions { get; init; } = Array.Empty<ScenarioCondition>();
	public IReadOnlyList<ScenarioTarget> Targets { get; init; } = Array.Empty<ScenarioTarget>();
	public ScenarioInvalidation Invalidation { get; init; } = new();

	// Projected entry fields (EntryProjector). They stay null until an active
	// scenario gets a complete projection; they are never a confirmed entry.
	public decimal? EntryZoneLow { get; internal set; }
	public decimal? EntryZoneHigh { get; internal set; }
	public decimal? Entry { get; internal set; }
	public decimal? Stop { get; internal set; }

	// Projected target of the setup (EntryProjector). The contract aligns the
	// scenario targets with it when a complete projection exists.
	public string? ProjectedTargetName { get; internal set; }
	public decimal? ProjectedTarget { get; internal set; }

	public bool HasProjectedTarget =>
		ProjectedTarget is { } price && price > 0m && !string.IsNullOrEmpty(ProjectedTargetName);

	/// <summary>State that can receive a projected entry, target and stop.</summary>
	public bool IsProjectable => State is ScenarioState.WaitingConfirmation
		or ScenarioState.Confirmed or ScenarioState.EntryActive;

	public string LastReason { get; init; } = string.Empty;
	public DateTime UpdatedAt { get; init; }
	public int UpdatedBar { get; init; }
	public IReadOnlyList<string> RuleIds { get; init; } = Array.Empty<string>();
	public IReadOnlyList<ScenarioEvidence> Evidence { get; init; } = Array.Empty<ScenarioEvidence>();

	public bool IsActiveCandidate => State is ScenarioState.Detected or ScenarioState.Developing
		or ScenarioState.WaitingConfirmation or ScenarioState.Confirmed;

	public bool IsTerminal => State is ScenarioState.Completed or ScenarioState.Invalidated
		or ScenarioState.Expired or ScenarioState.Discarded or ScenarioState.Undetermined;

	public string StateCode => ScenarioEngine.StateCode(State);

	public string DirectionCode => ScenarioEngine.DirectionCode(Direction);
}

/// <summary>All scenarios of one snapshot plus the context reading.</summary>
public sealed class ScenarioReport
{
	public MarketReading Reading { get; init; } = new();

	/// <summary>Informative Method reading of the same snapshot (never changes scenario states).</summary>
	public MethodReading Method { get; init; } = MethodReading.Empty;
	public IReadOnlyList<Scenario> Scenarios { get; init; } = Array.Empty<Scenario>();

	/// <summary>Projected entry, target and stop of active scenarios (Fase 5 chart-first).</summary>
	public EntryPlan EntryPlan { get; init; } = new();

	/// <summary>Empty when there are scenarios; otherwise SIN DATOS, ESPERANDO RTH or SIN PROYECCIONES.</summary>
	public string WaitReason { get; init; } = string.Empty;

	public string Summary { get; init; } = string.Empty;
	public IReadOnlyList<string> RuleIds { get; init; } = Array.Empty<string>();

	public int ActiveCount => Scenarios.Count(scenario => scenario.IsActiveCandidate);
	public int CompletedCount => Scenarios.Count(scenario => scenario.State == ScenarioState.Completed);
	public int DiscardedCount => Scenarios.Count(scenario => scenario.State == ScenarioState.Discarded);
	public int UndeterminedCount => Scenarios.Count(scenario => scenario.State == ScenarioState.Undetermined);
}
