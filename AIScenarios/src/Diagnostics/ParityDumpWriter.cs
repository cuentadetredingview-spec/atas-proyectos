using System.Text;

namespace AIScenarios.Diagnostics;

/// <summary>
/// Writes the canonical parity JSON (Hito 3) to one file (UTF-8, no BOM).
/// Used only when the parity JSON dump is on. An empty configured path uses a
/// file in the system temp folder so no chart folder is touched.
/// </summary>
public static class ParityDumpWriter
{
	public const string DefaultFileName = "ai-scenarios-parity.json";

	private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

	public static string ResolvePath(string? configuredPath) =>
		string.IsNullOrWhiteSpace(configuredPath)
			? Path.Combine(Path.GetTempPath(), DefaultFileName)
			: configuredPath.Trim();

	public static void Write(string path, string json)
	{
		if (string.IsNullOrWhiteSpace(path))
			throw new ArgumentException("A dump path is required.", nameof(path));

		var fullPath = Path.GetFullPath(path);
		var directory = Path.GetDirectoryName(fullPath);

		if (!string.IsNullOrEmpty(directory))
			Directory.CreateDirectory(directory);

		// The canonical writer already uses "\n"; keep one trailing newline.
		File.WriteAllText(fullPath, json + "\n", Utf8NoBom);
	}
}
