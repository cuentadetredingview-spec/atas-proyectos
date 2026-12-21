using System.Globalization;
using System.Text.Json;
using AIScenarios.Scenarios;

namespace AIScenarios.Events;

/// <summary>
/// Canonical JSON of one scenario inside the read-only event contract. Key
/// order is fixed and decimals are exact invariant text, like the rest of the
/// contract. entryZone, entry and stop carry the projected setup of an active
/// scenario (EntryProjector); they stay null when no complete projection exists.
/// </summary>
public static class ScenarioContractJson
{
	public const string Source = "AIScenarios.Scenarios.ScenarioEngine";

	public static IReadOnlyList<JsonElement> ToElements(IReadOnlyList<Scenario>? scenarios)
	{
		if (scenarios is null || scenarios.Count == 0)
			return Array.Empty<JsonElement>();

		var elements = new List<JsonElement>(scenarios.Count);

		foreach (var scenario in scenarios)
			elements.Add(ToElement(scenario));

		return elements;
	}

	public static JsonElement ToElement(Scenario scenario)
	{
		ArgumentNullException.ThrowIfNull(scenario);

		using var stream = new MemoryStream();

		using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
		{
			writer.WriteStartObject();
			writer.WriteString("id", scenario.Id);
			writer.WriteString("family", scenario.Family);
			writer.WriteString("direction", scenario.DirectionCode);
			writer.WriteString("state", scenario.StateCode);
			writer.WriteString("sourceRuleId", scenario.SourceRuleId);
			writer.WriteString("event", scenario.EventName);
			writer.WriteString("scenario", scenario.ScenarioName);

			writer.WritePropertyName("level");
			writer.WriteStartObject();
			writer.WriteString("name", scenario.LevelName);
			writer.WriteString("price", Price(scenario.LevelPrice));
			writer.WriteEndObject();

			writer.WritePropertyName("probability");
			writer.WriteStartObject();
			if (scenario.ProbabilityText is null)
				writer.WriteNull("text");
			else
				writer.WriteString("text", scenario.ProbabilityText);

			writer.WriteBoolean("isReference", scenario.ProbabilityIsReference);
			writer.WriteString("source", scenario.ProbabilitySource);
			writer.WriteEndObject();

			WriteStringList(writer, "originContext", scenario.OriginContext);
			WriteConditions(writer, "neededConditions", scenario.NeededConditions);
			WriteConditions(writer, "confirmations", scenario.Confirmations);
			WriteConditions(writer, "informativeConditions", scenario.InformativeConditions);

			if (scenario.EntryZoneLow is { } entryLow && scenario.EntryZoneHigh is { } entryHigh)
			{
				writer.WritePropertyName("entryZone");
				writer.WriteStartObject();
				writer.WriteString("low", Price(entryLow));
				writer.WriteString("high", Price(entryHigh));
				writer.WriteEndObject();
			}
			else
			{
				writer.WriteNull("entryZone");
			}

			if (scenario.Entry is { } entry)
				writer.WriteString("entry", Price(entry));
			else
				writer.WriteNull("entry");

			if (scenario.Stop is { } stop)
				writer.WriteString("stop", Price(stop));
			else
				writer.WriteNull("stop");

			writer.WritePropertyName("targets");
			writer.WriteStartArray();

			foreach (var target in scenario.Targets)
			{
				writer.WriteStartObject();
				writer.WriteString("name", target.Name);
				writer.WriteString("price", Price(target.Price));
				writer.WriteBoolean("reached", target.Reached);
				writer.WriteString("ruleId", target.RuleId);
				writer.WriteEndObject();
			}

			writer.WriteEndArray();

			writer.WritePropertyName("invalidation");
			writer.WriteStartObject();
			writer.WriteString("ruleId", scenario.Invalidation.RuleId);
			writer.WriteBoolean("defined", scenario.Invalidation.IsDefined);
			writer.WriteString("status", scenario.Invalidation.Status);
			if (scenario.Invalidation.Level is { } level)
				writer.WriteString("level", Price(level));
			else
				writer.WriteNull("level");
			writer.WriteString("reason", scenario.Invalidation.Reason);
			writer.WriteEndObject();

			writer.WriteString("lastReason", scenario.LastReason);
			if (scenario.UpdatedAt == default)
				writer.WriteNull("updatedAt");
			else
				writer.WriteString("updatedAt", scenario.UpdatedAt.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture));
			writer.WriteNumber("updatedBar", scenario.UpdatedBar);

			writer.WritePropertyName("traceability");
			writer.WriteStartObject();
			WriteStringList(writer, "ruleIds", scenario.RuleIds);
			writer.WriteString("source", Source);
			writer.WriteEndObject();

			writer.WritePropertyName("evidence");
			writer.WriteStartArray();

			foreach (var evidence in scenario.Evidence)
			{
				writer.WriteStartObject();
				writer.WriteString("ruleId", evidence.RuleId);
				writer.WriteString("code", evidence.Code);
				writer.WritePropertyName("value");
				WriteScalar(writer, evidence.Value);
				writer.WriteEndObject();
			}

			writer.WriteEndArray();
			writer.WriteEndObject();
		}

		using var document = JsonDocument.Parse(stream.ToArray());

		return document.RootElement.Clone();
	}

	private static void WriteConditions(Utf8JsonWriter writer, string name, IReadOnlyList<ScenarioCondition> conditions)
	{
		writer.WritePropertyName(name);
		writer.WriteStartArray();

		foreach (var condition in conditions)
		{
			writer.WriteStartObject();
			writer.WriteString("ruleId", condition.RuleId);
			writer.WriteString("code", condition.Code);
			writer.WriteString("kind", condition.Kind switch
			{
				ScenarioConditionKind.Confirmation => "CONFIRMATION",
				ScenarioConditionKind.Informative => "INFORMATIVE",
				_ => "NEEDED"
			});
			writer.WriteString("status", condition.StatusCode);
			writer.WriteString("observed", condition.Observed);
			writer.WriteString("note", condition.Note);
			writer.WriteEndObject();
		}

		writer.WriteEndArray();
	}

	private static void WriteScalar(Utf8JsonWriter writer, object? value)
	{
		switch (value)
		{
			case null:
				writer.WriteNullValue();

				return;
			case bool flag:
				writer.WriteBooleanValue(flag);

				return;
			case decimal number:
				writer.WriteStringValue(Price(number));

				return;
			case int number:
				writer.WriteNumberValue(number);

				return;
			default:
				writer.WriteStringValue(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);

				return;
		}
	}

	private static void WriteStringList(Utf8JsonWriter writer, string name, IReadOnlyList<string> values)
	{
		writer.WritePropertyName(name);
		writer.WriteStartArray();

		foreach (var value in values)
			writer.WriteStringValue(value);

		writer.WriteEndArray();
	}

	private static string Price(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}
