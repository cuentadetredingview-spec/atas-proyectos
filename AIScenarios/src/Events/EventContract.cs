using System.Text.Json;

namespace AIScenarios.Events;

/// <summary>Schema identifiers of the AI contract.</summary>
public static class EventContractVersions
{
	public const string Event = "ai-scenarios.event.v1";
	public const string Reasoning = "ai-scenarios.reasoning.v1";
}

/// <summary>Draft trigger types of plan 06 §5.4.</summary>
public static class EventTriggerTypes
{
	public const string Session = "SESSION_EVENT";
	public const string Level = "LEVEL_EVENT";
	public const string StructureChange = "STRUCTURE_CHANGE";
	public const string Scenario = "SCENARIO_EVENT";
	public const string DataQuality = "DATA_QUALITY_EVENT";
	public const string UserRequest = "USER_REQUEST";

	public static readonly IReadOnlyList<string> All =
	[
		Session,
		Level,
		StructureChange,
		Scenario,
		DataQuality,
		UserRequest
	];

	public static bool IsKnown(string? type) =>
		type is not null && All.Contains(type, StringComparer.Ordinal);
}

public sealed class EventTimeframes
{
	public string Structure { get; init; } = "30m";
	public string Movement { get; init; } = "5m";
	public string Execution { get; init; } = "1m";
}

public sealed class EventTrigger
{
	public string Type { get; init; } = EventTriggerTypes.Session;
	public IReadOnlyList<string> RuleIds { get; init; } = Array.Empty<string>();
	public string Summary { get; init; } = string.Empty;
}

public sealed class EventDataQuality
{
	public string Status { get; init; } = "UNAVAILABLE";
	public IReadOnlyList<string> Flags { get; init; } = Array.Empty<string>();
	public bool SessionsValid { get; init; }
	public bool StructureReliable { get; init; }
	public bool HasVolumeProfile { get; init; }
	public bool OrderFlowAvailable { get; init; }
}

public sealed class EventOpening
{
	public string Type { get; init; } = "UNKNOWN";
	public string Location { get; init; } = "UNKNOWN";
}

public sealed class EventOvernight
{
	public string? High { get; init; }
	public string? Low { get; init; }
	public string? Poc { get; init; }
	public string? Vah { get; init; }
	public string? Val { get; init; }
	public string? SizePoints { get; init; }
	public string? Inventory { get; init; }
	public string? InventorySource { get; init; }
}

public sealed class EventRange
{
	public string? High { get; init; }
	public string? Low { get; init; }
	public string? SizePoints { get; init; }
}

public sealed class EventPreviousRange
{
	public string? High { get; init; }
	public string? Low { get; init; }
	public string? Close { get; init; }
}

public sealed class EventRthRange
{
	public string? High { get; init; }
	public string? Low { get; init; }
}

public sealed class EventRanges
{
	public EventRange Ib { get; init; } = new();
	public EventRange Orb { get; init; } = new();
	public EventPreviousRange PreviousRth { get; init; } = new();
	public EventRthRange Rth { get; init; } = new();
}

public sealed class EventGap
{
	public string Direction { get; init; } = "NONE";
	public string? SizePoints { get; init; }
	public string? HalfGap { get; init; }
	public string? FilledFraction { get; init; }
}

public sealed class EventValueArea
{
	public int Percent { get; init; }
	public string Source { get; init; } = "AIScenariosSpec";
}

/// <summary>A fact already decided by a rule. Value is a string, bool or decimal.</summary>
public sealed class EventFact
{
	public string RuleId { get; init; } = string.Empty;
	public object? Value { get; init; }
}

public sealed class EventContext
{
	public string Phase { get; init; } = "UNDETERMINED";
	public EventOpening Opening { get; init; } = new();
	public EventOvernight Overnight { get; init; } = new();
	public EventRanges Ranges { get; init; } = new();
	public EventGap Gap { get; init; } = new();
	public EventValueArea ValueArea { get; init; } = new();
	public IReadOnlyList<EventFact> Facts { get; init; } = Array.Empty<EventFact>();
}

public sealed class EventProbability
{
	public string Id { get; init; } = string.Empty;
	public string Event { get; init; } = string.Empty;
	public string Text { get; init; } = string.Empty;

	/// <summary>True/false when the source says it; null when the Core has no official marker yet.</summary>
	public bool? Official { get; init; }

	public string? Condition { get; init; }
	public string State { get; init; } = string.Empty;
	public string Source { get; init; } = string.Empty;
	public IReadOnlyList<string> RuleIds { get; init; } = Array.Empty<string>();
}

/// <summary>Fixed contract texts from plan 06 §5.2; one source, no copies.</summary>
public static class EventContractText
{
	public const string NoTradeReason = "WAIT / NO TRADE: sin setup confirmado";
	public const string OrderFlowNote = "Sin umbrales del curso; no confirma escenarios";
}

public sealed class EventEntries
{
	public IReadOnlyList<JsonElement> LevelA { get; init; } = Array.Empty<JsonElement>();
	public JsonElement? LevelB { get; init; }
	public string NoTradeReason { get; init; } = EventContractText.NoTradeReason;
}

public sealed class EventOrderFlowMetrics
{
	public bool InformativeOnly { get; init; } = true;
	public string? BarDelta { get; init; }
	public string? CumulativeDelta { get; init; }
	public string? BidVolume { get; init; }
	public string? AskVolume { get; init; }
	public string Note { get; init; } = EventContractText.OrderFlowNote;
}

public sealed class EventTraceability
{
	public int SnapshotBar { get; init; }
	public IReadOnlyList<string> RuleIds { get; init; } = Array.Empty<string>();
	public IReadOnlyDictionary<string, string> FieldSources { get; init; } =
		new Dictionary<string, string>(StringComparer.Ordinal);
}

/// <summary>Read-only event sent to the AI reasoning engine (plan 06 §5.2).</summary>
public sealed class EventEnvelope
{
	public string SchemaVersion { get; init; } = EventContractVersions.Event;
	public string EventId { get; init; } = string.Empty;
	public int Sequence { get; init; }
	public string? OccurredAtUtc { get; init; }
	public string? NewYorkTime { get; init; }
	public string Instrument { get; init; } = "NQ";
	public EventTimeframes Timeframes { get; init; } = new();
	public int BarIndex { get; init; }
	public EventTrigger Trigger { get; init; } = new();
	public EventDataQuality DataQuality { get; init; } = new();
	public EventContext Context { get; init; } = new();
	public IReadOnlyList<EventProbability> Probabilities { get; init; } = Array.Empty<EventProbability>();

	/// <summary>Scenarios are produced by the rule engine (Fase 4). Empty now.</summary>
	public IReadOnlyList<JsonElement> Scenarios { get; init; } = Array.Empty<JsonElement>();

	public EventEntries Entries { get; init; } = new();
	public EventOrderFlowMetrics OrderFlowMetrics { get; init; } = new();
	public EventTraceability Traceability { get; init; } = new();
}

// ---------------------------------------------------------------- reasoning

public sealed class ReasoningCitations
{
	public IReadOnlyList<string> RuleIds { get; init; } = Array.Empty<string>();
	public IReadOnlyList<string> ScenarioIds { get; init; } = Array.Empty<string>();
	public IReadOnlyList<string> Fields { get; init; } = Array.Empty<string>();
}

/// <summary>Expected AI response (plan 06 §5.3). Validation belongs to Fase 6.</summary>
public sealed class ReasoningResponse
{
	public string SchemaVersion { get; init; } = EventContractVersions.Reasoning;
	public string EventId { get; init; } = string.Empty;
	public string Summary { get; init; } = string.Empty;
	public string? PrimaryScenarioId { get; init; }
	public string? AlternativeScenarioId { get; init; }
	public IReadOnlyList<string> MissingConfirmations { get; init; } = Array.Empty<string>();
	public string? Invalidation { get; init; }
	public string WhatChanged { get; init; } = string.Empty;
	public ReasoningCitations Citations { get; init; } = new();
	public string? RejectedReason { get; init; }
}
