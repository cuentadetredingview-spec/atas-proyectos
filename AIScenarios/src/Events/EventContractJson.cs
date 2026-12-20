using System.Globalization;
using System.Text;
using System.Text.Json;

namespace AIScenarios.Events;

/// <summary>
/// Canonical JSON serialization of the AI contract (plan 06 §5.2 and §5.3).
/// Fixed key order, invariant culture, decimals already stored as exact text
/// and UTF-8 without BOM. No HTTP calls and no AI calls live here.
/// </summary>
public static class EventContractJson
{
	public static string WriteEvent(EventEnvelope contract)
	{
		ArgumentNullException.ThrowIfNull(contract);

		return Write(writer =>
		{
			writer.WriteStartObject();
			writer.WriteString("schemaVersion", contract.SchemaVersion);
			writer.WriteString("eventId", contract.EventId);
			writer.WriteNumber("sequence", contract.Sequence);
			WriteNullableString(writer, "occurredAtUtc", contract.OccurredAtUtc);
			WriteNullableString(writer, "newYorkTime", contract.NewYorkTime);
			writer.WriteString("instrument", contract.Instrument);
			WriteTimeframes(writer, contract.Timeframes);
			writer.WriteNumber("barIndex", contract.BarIndex);
			WriteTrigger(writer, contract.Trigger);
			WriteDataQuality(writer, contract.DataQuality);
			WriteContext(writer, contract.Context);
			WriteProbabilities(writer, contract.Probabilities);
			WriteJsonList(writer, "scenarios", contract.Scenarios);
			WriteEntries(writer, contract.Entries);
			WriteOrderFlow(writer, contract.OrderFlowMetrics);
			WriteTraceability(writer, contract.Traceability);
			writer.WriteEndObject();
		});
	}

	public static string WriteReasoning(ReasoningResponse response)
	{
		ArgumentNullException.ThrowIfNull(response);

		return Write(writer =>
		{
			writer.WriteStartObject();
			writer.WriteString("schemaVersion", response.SchemaVersion);
			writer.WriteString("eventId", response.EventId);
			writer.WriteString("summary", response.Summary);
			WriteNullableString(writer, "primaryScenarioId", response.PrimaryScenarioId);
			WriteNullableString(writer, "alternativeScenarioId", response.AlternativeScenarioId);
			WriteStringList(writer, "missingConfirmations", response.MissingConfirmations);
			WriteNullableString(writer, "invalidation", response.Invalidation);
			writer.WriteString("whatChanged", response.WhatChanged);
			writer.WritePropertyName("citations");
			writer.WriteStartObject();
			WriteStringList(writer, "ruleIds", response.Citations.RuleIds);
			WriteStringList(writer, "scenarioIds", response.Citations.ScenarioIds);
			WriteStringList(writer, "fields", response.Citations.Fields);
			writer.WriteEndObject();
			WriteNullableString(writer, "rejectedReason", response.RejectedReason);
			writer.WriteEndObject();
		});
	}

	// ------------------------------------------------------------ event parts

	private static void WriteTimeframes(Utf8JsonWriter writer, EventTimeframes timeframes)
	{
		writer.WritePropertyName("timeframes");
		writer.WriteStartObject();
		writer.WriteString("structure", timeframes.Structure);
		writer.WriteString("movement", timeframes.Movement);
		writer.WriteString("execution", timeframes.Execution);
		writer.WriteEndObject();
	}

	private static void WriteTrigger(Utf8JsonWriter writer, EventTrigger trigger)
	{
		writer.WritePropertyName("trigger");
		writer.WriteStartObject();
		writer.WriteString("type", trigger.Type);
		WriteStringList(writer, "ruleIds", trigger.RuleIds);
		writer.WriteString("summary", trigger.Summary);
		writer.WriteEndObject();
	}

	private static void WriteDataQuality(Utf8JsonWriter writer, EventDataQuality quality)
	{
		writer.WritePropertyName("dataQuality");
		writer.WriteStartObject();
		writer.WriteString("status", quality.Status);
		WriteStringList(writer, "flags", quality.Flags);
		writer.WriteBoolean("sessionsValid", quality.SessionsValid);
		writer.WriteBoolean("structureReliable", quality.StructureReliable);
		writer.WriteBoolean("hasVolumeProfile", quality.HasVolumeProfile);
		writer.WriteBoolean("orderFlowAvailable", quality.OrderFlowAvailable);
		writer.WriteEndObject();
	}

	private static void WriteContext(Utf8JsonWriter writer, EventContext context)
	{
		writer.WritePropertyName("context");
		writer.WriteStartObject();
		writer.WriteString("phase", context.Phase);

		writer.WritePropertyName("opening");
		writer.WriteStartObject();
		writer.WriteString("type", context.Opening.Type);
		writer.WriteString("location", context.Opening.Location);
		writer.WriteEndObject();

		writer.WritePropertyName("overnight");
		writer.WriteStartObject();
		WriteNullableString(writer, "high", context.Overnight.High);
		WriteNullableString(writer, "low", context.Overnight.Low);
		WriteNullableString(writer, "poc", context.Overnight.Poc);
		WriteNullableString(writer, "vah", context.Overnight.Vah);
		WriteNullableString(writer, "val", context.Overnight.Val);
		WriteNullableString(writer, "sizePoints", context.Overnight.SizePoints);
		WriteNullableString(writer, "inventory", context.Overnight.Inventory);
		WriteNullableString(writer, "inventorySource", context.Overnight.InventorySource);
		writer.WriteEndObject();

		writer.WritePropertyName("ranges");
		writer.WriteStartObject();
		WriteRange(writer, "ib", context.Ranges.Ib);
		WriteRange(writer, "orb", context.Ranges.Orb);

		writer.WritePropertyName("previousRth");
		writer.WriteStartObject();
		WriteNullableString(writer, "high", context.Ranges.PreviousRth.High);
		WriteNullableString(writer, "low", context.Ranges.PreviousRth.Low);
		WriteNullableString(writer, "close", context.Ranges.PreviousRth.Close);
		writer.WriteEndObject();

		writer.WritePropertyName("rth");
		writer.WriteStartObject();
		WriteNullableString(writer, "high", context.Ranges.Rth.High);
		WriteNullableString(writer, "low", context.Ranges.Rth.Low);
		writer.WriteEndObject();
		writer.WriteEndObject();

		writer.WritePropertyName("gap");
		writer.WriteStartObject();
		writer.WriteString("direction", context.Gap.Direction);
		WriteNullableString(writer, "sizePoints", context.Gap.SizePoints);
		WriteNullableString(writer, "halfGap", context.Gap.HalfGap);
		WriteNullableString(writer, "filledFraction", context.Gap.FilledFraction);
		writer.WriteEndObject();

		writer.WritePropertyName("valueArea");
		writer.WriteStartObject();
		writer.WriteNumber("percent", context.ValueArea.Percent);
		writer.WriteString("source", context.ValueArea.Source);
		writer.WriteEndObject();

		writer.WritePropertyName("facts");
		writer.WriteStartArray();

		foreach (var fact in context.Facts)
		{
			writer.WriteStartObject();
			writer.WriteString("ruleId", fact.RuleId);
			writer.WritePropertyName("value");
			WriteScalar(writer, fact.Value);
			writer.WriteEndObject();
		}

		writer.WriteEndArray();
		writer.WriteEndObject();
	}

	private static void WriteRange(Utf8JsonWriter writer, string name, EventRange range)
	{
		writer.WritePropertyName(name);
		writer.WriteStartObject();
		WriteNullableString(writer, "high", range.High);
		WriteNullableString(writer, "low", range.Low);
		WriteNullableString(writer, "sizePoints", range.SizePoints);
		writer.WriteEndObject();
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
			case string text:
				writer.WriteStringValue(text);

				return;
			case decimal number:
				writer.WriteStringValue(number.ToString(CultureInfo.InvariantCulture));

				return;
			case int number:
				writer.WriteNumberValue(number);

				return;
			case double number:
				writer.WriteStringValue(number.ToString("G17", CultureInfo.InvariantCulture));

				return;
			default:
				writer.WriteStringValue(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);

				return;
		}
	}

	private static void WriteProbabilities(Utf8JsonWriter writer, IReadOnlyList<EventProbability> probabilities)
	{
		writer.WritePropertyName("probabilities");
		writer.WriteStartArray();

		foreach (var probability in probabilities)
		{
			writer.WriteStartObject();
			writer.WriteString("id", probability.Id);
			writer.WriteString("event", probability.Event);
			writer.WriteString("text", probability.Text);

			if (probability.Official is { } official)
				writer.WriteBoolean("official", official);
			else
				writer.WriteNull("official");

			WriteNullableString(writer, "condition", probability.Condition);
			writer.WriteString("state", probability.State);
			writer.WriteString("source", probability.Source);
			WriteStringList(writer, "ruleIds", probability.RuleIds);
			writer.WriteEndObject();
		}

		writer.WriteEndArray();
	}

	private static void WriteJsonList(Utf8JsonWriter writer, string name, IReadOnlyList<JsonElement> items)
	{
		writer.WritePropertyName(name);
		writer.WriteStartArray();

		foreach (var item in items)
			item.WriteTo(writer);

		writer.WriteEndArray();
	}

	private static void WriteEntries(Utf8JsonWriter writer, EventEntries entries)
	{
		writer.WritePropertyName("entries");
		writer.WriteStartObject();
		WriteJsonList(writer, "levelA", entries.LevelA);

		writer.WritePropertyName("levelB");

		if (entries.LevelB is { } levelB)
			levelB.WriteTo(writer);
		else
			writer.WriteNullValue();

		writer.WriteString("noTradeReason", entries.NoTradeReason);
		writer.WriteEndObject();
	}

	private static void WriteOrderFlow(Utf8JsonWriter writer, EventOrderFlowMetrics metrics)
	{
		writer.WritePropertyName("orderFlowMetrics");
		writer.WriteStartObject();
		writer.WriteBoolean("informativeOnly", metrics.InformativeOnly);
		WriteNullableString(writer, "barDelta", metrics.BarDelta);
		WriteNullableString(writer, "cumulativeDelta", metrics.CumulativeDelta);
		WriteNullableString(writer, "bidVolume", metrics.BidVolume);
		WriteNullableString(writer, "askVolume", metrics.AskVolume);
		writer.WriteString("note", metrics.Note);
		writer.WriteEndObject();
	}

	private static void WriteTraceability(Utf8JsonWriter writer, EventTraceability traceability)
	{
		writer.WritePropertyName("traceability");
		writer.WriteStartObject();
		writer.WriteNumber("snapshotBar", traceability.SnapshotBar);
		WriteStringList(writer, "ruleIds", traceability.RuleIds);
		writer.WritePropertyName("fieldSources");
		writer.WriteStartObject();

		foreach (var pair in traceability.FieldSources.OrderBy(pair => pair.Key, StringComparer.Ordinal))
			writer.WriteString(pair.Key, pair.Value);

		writer.WriteEndObject();
		writer.WriteEndObject();
	}

	// --------------------------------------------------------------- helpers

	private static void WriteStringList(Utf8JsonWriter writer, string name, IReadOnlyList<string> values)
	{
		writer.WritePropertyName(name);
		writer.WriteStartArray();

		foreach (var value in values)
			writer.WriteStringValue(value);

		writer.WriteEndArray();
	}

	private static void WriteNullableString(Utf8JsonWriter writer, string name, string? value)
	{
		if (value is null)
			writer.WriteNull(name);
		else
			writer.WriteString(name, value);
	}

	private static string Write(Action<Utf8JsonWriter> write)
	{
		using var stream = new MemoryStream();

		using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
		{
			Indented = true,
			NewLine = "\n"
		}))
		{
			write(writer);
		}

		return Encoding.UTF8.GetString(stream.ToArray());
	}
}
