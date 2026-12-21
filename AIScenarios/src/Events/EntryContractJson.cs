using System.Globalization;
using System.Text.Json;
using AIScenarios.Entries;

namespace AIScenarios.Events;

/// <summary>
/// Canonical JSON of the projected entry zones (plan §5.2 entries.levelA).
/// They are opportunities, never confirmed setups: levelB stays null and
/// noTradeReason keeps saying that no confirmed setup exists.
/// </summary>
public static class EntryContractJson
{
	public const string Source = EntryProjector.Source;

	public static IReadOnlyList<JsonElement> ToElements(IReadOnlyList<TradeSetup>? setups)
	{
		if (setups is null || setups.Count == 0)
			return Array.Empty<JsonElement>();

		var elements = new List<JsonElement>(setups.Count);

		foreach (var setup in setups)
			elements.Add(ToElement(setup));

		return elements;
	}

	public static JsonElement ToElement(TradeSetup setup)
	{
		ArgumentNullException.ThrowIfNull(setup);

		using var stream = new MemoryStream();

		using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
		{
			writer.WriteStartObject();
			writer.WriteString("scenarioId", setup.ScenarioId);
			writer.WriteString("direction", setup.DirectionCode);
			writer.WriteString("sourceRuleId", setup.SourceRuleId);
			writer.WriteString("level", setup.EntryLevelName);

			writer.WritePropertyName("entryZone");
			writer.WriteStartObject();
			writer.WriteString("low", Price(setup.EntryZoneLow));
			writer.WriteString("high", Price(setup.EntryZoneHigh));
			writer.WriteEndObject();

			writer.WriteString("entry", Price(setup.Entry));
			writer.WriteString("target", Price(setup.Target));
			writer.WriteString("stop", Price(setup.Stop));
			writer.WriteString("stopLevel", setup.StopLevelName);
			writer.WriteString("stopRuleId", setup.StopRuleId);
			writer.WriteString("riskPoints", Price(setup.RiskPoints));
			writer.WriteString("rewardPoints", Price(setup.RewardPoints));
			if (setup.RewardRisk is { } ratio)
				writer.WriteString("rewardRisk", Price(ratio));
			else
				writer.WriteNull("rewardRisk");
			writer.WriteString("status", "PROJECTED");
			writer.WriteBoolean("confirmed", false);
			writer.WriteString("source", Source);
			writer.WriteString("note", setup.Note);
			writer.WriteEndObject();
		}

		using var document = JsonDocument.Parse(stream.ToArray());

		return document.RootElement.Clone();
	}

	private static string Price(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}
