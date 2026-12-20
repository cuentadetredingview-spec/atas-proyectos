using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using SessionIntelligence.Core;

namespace AIScenarios.Diagnostics;

/// <summary>
/// Deterministic JSON dump for parity diagnostics (Hito 3). It serializes the
/// SessionSnapshot, targets, course statistics, projections and dashboard with
/// a fixed key order, invariant culture and decimals as exact text.
/// The same state always produces the same text.
/// </summary>
public static class ParitySnapshotWriter
{
	public const string SchemaVersion = "ai-scenarios.parity.v1";

	/// <summary>
	/// Builds the full parity payload for one bar using the linked Core and the
	/// given spec (parity 70 % or production 68 %).
	/// </summary>
	public static string Write(
		SessionSnapshot snapshot,
		SessionSpec spec,
		int barIndex,
		decimal tickSize = 0.25m,
		string instrument = "NQ",
		IReadOnlyList<ManualTargetSpec>? manualTargets = null)
	{
		ArgumentNullException.ThrowIfNull(snapshot);
		ArgumentNullException.ThrowIfNull(spec);

		var targets = TargetEngine.Build(
			manualTargets ?? Array.Empty<ManualTargetSpec>(),
			snapshot.LastClose,
			tickSize,
			snapshot.RthOpen,
			snapshot.Rth.IsFormed ? (decimal?)snapshot.Rth.High : null,
			snapshot.Rth.IsFormed ? (decimal?)snapshot.Rth.Low : null,
			TargetAnchor.RthOpen);

		targets.AddRange(TargetEngine.BuildLevels(snapshot, tickSize, targets));
		targets.AddRange(TargetEngine.BuildExtensions(snapshot, tickSize, ExtensionAnchor.BrokenExtreme, targets));

		var probabilities = ProbabilityEngine.Build(snapshot, spec);
		var projections = ProjectionEngine.Build(snapshot, targets, spec);
		var dashboard = DashboardBuilder.Build(
			new DashboardOptions(),
			instrument,
			snapshot,
			targets,
			probabilities,
			projections);

		return Compose(snapshot, barIndex, instrument, targets, probabilities, projections, dashboard);
	}

	/// <summary>
	/// Serializes outputs already built by any Core assembly (the linked source or
	/// the original dist DLL) with the same canonical format, so both dumps can be
	/// compared character by character.
	/// </summary>
	public static string Compose(
		object snapshot,
		int barIndex,
		string instrument,
		object targets,
		object probabilities,
		object projections,
		object dashboard)
	{
		ArgumentNullException.ThrowIfNull(snapshot);
		ArgumentNullException.ThrowIfNull(targets);
		ArgumentNullException.ThrowIfNull(probabilities);
		ArgumentNullException.ThrowIfNull(projections);
		ArgumentNullException.ThrowIfNull(dashboard);

		using var stream = new MemoryStream();

		using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
		{
			Indented = true,
			NewLine = "\n"
		}))
		{
			writer.WriteStartObject();
			writer.WriteString("schemaVersion", SchemaVersion);
			writer.WriteNumber("barIndex", barIndex);
			writer.WriteString("instrument", instrument ?? string.Empty);
			WriteProperty(writer, "snapshot", snapshot);
			WriteProperty(writer, "targets", targets);
			WriteProperty(writer, "probabilities", probabilities);
			WriteProperty(writer, "projections", projections);
			WriteProperty(writer, "dashboard", dashboard);
			writer.WriteEndObject();
		}

		return Encoding.UTF8.GetString(stream.ToArray());
	}

	/// <summary>Serializes one value (or list) with the same canonical rules.</summary>
	public static string Serialize(object? value)
	{
		using var stream = new MemoryStream();

		using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
		{
			Indented = true,
			NewLine = "\n"
		}))
		{
			WriteValue(writer, value);
		}

		return Encoding.UTF8.GetString(stream.ToArray());
	}

	// ------------------------------------------------------------- canonical

	private static void WriteProperty(Utf8JsonWriter writer, string name, object? value)
	{
		writer.WritePropertyName(name);
		WriteValue(writer, value);
	}

	private static void WriteValue(Utf8JsonWriter writer, object? value)
	{
		if (value is null)
		{
			writer.WriteNullValue();

			return;
		}

		switch (value)
		{
			case string text:
				writer.WriteStringValue(text);

				return;
			case bool flag:
				writer.WriteBooleanValue(flag);

				return;
			case char character:
				writer.WriteStringValue(character.ToString());

				return;
			case decimal decimalValue:
				writer.WriteStringValue(decimalValue.ToString("G29", CultureInfo.InvariantCulture));

				return;
			case double doubleValue:
				writer.WriteStringValue(doubleValue.ToString("G17", CultureInfo.InvariantCulture));

				return;
			case float floatValue:
				writer.WriteStringValue(floatValue.ToString("G9", CultureInfo.InvariantCulture));

				return;
			case sbyte or byte or short or ushort or int or uint or long or ulong:
				writer.WriteNumberValue(Convert.ToDecimal(value, CultureInfo.InvariantCulture));

				return;
			case DateTime dateTime:
				writer.WriteStringValue(dateTime.ToString("O", CultureInfo.InvariantCulture));

				return;
			case DateOnly dateOnly:
				writer.WriteStringValue(dateOnly.ToString("O", CultureInfo.InvariantCulture));

				return;
			case TimeSpan timeSpan:
				writer.WriteStringValue(timeSpan.ToString("c", CultureInfo.InvariantCulture));

				return;
			case Enum enumValue:
				writer.WriteStringValue(enumValue.ToString());

				return;
			case IEnumerable sequence:
				writer.WriteStartArray();

				foreach (var item in sequence)
					WriteValue(writer, item);

				writer.WriteEndArray();

				return;
		}

		var type = value.GetType();

		if (string.Equals(type.FullName, "SessionIntelligence.Core.SessionRange", StringComparison.Ordinal))
		{
			WriteSessionRange(writer, value, type);

			return;
		}

		WriteObject(writer, value, type);
	}

	private static void WriteObject(Utf8JsonWriter writer, object value, Type type)
	{
		writer.WriteStartObject();

		var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
			.Where(property => property.GetIndexParameters().Length == 0)
			.OrderBy(property => property.Name, StringComparer.Ordinal);

		foreach (var property in properties)
		{
			object? propertyValue;

			try
			{
				propertyValue = property.GetValue(value);
			}
			catch (TargetInvocationException)
			{
				continue;
			}

			WriteProperty(writer, property.Name, propertyValue);
		}

		writer.WriteEndObject();
	}

	/// <summary>
	/// SessionRange is a struct with public fields, so it is written explicitly
	/// (its fields plus the computed Size and Midpoint). Works for both the linked
	/// Core and the original dist assembly.
	/// </summary>
	private static void WriteSessionRange(Utf8JsonWriter writer, object value, Type type)
	{
		writer.WriteStartObject();

		WriteField(writer, type, value, "EndBar");
		WriteField(writer, type, value, "EndTime");
		WriteField(writer, type, value, "High");
		WriteField(writer, type, value, "IsComplete");
		WriteField(writer, type, value, "IsFormed");
		WriteField(writer, type, value, "Low");
		WriteComputed(writer, type, value, "Midpoint");
		WriteField(writer, type, value, "Name");
		WriteComputed(writer, type, value, "Size");
		WriteField(writer, type, value, "StartBar");
		WriteField(writer, type, value, "StartTime");

		writer.WriteEndObject();
	}

	private static void WriteField(Utf8JsonWriter writer, Type type, object value, string name)
	{
		var field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
		WriteProperty(writer, name, field?.GetValue(value));
	}

	private static void WriteComputed(Utf8JsonWriter writer, Type type, object value, string name)
	{
		var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
		WriteProperty(writer, name, property?.GetValue(value));
	}
}
