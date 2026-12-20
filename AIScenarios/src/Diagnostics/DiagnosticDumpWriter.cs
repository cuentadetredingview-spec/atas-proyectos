using System.Text;

namespace AIScenarios.Diagnostics;

/// <summary>
/// Appends diagnostic lines to a plain text file (UTF-8, no BOM), one line per
/// bar. Used only when debug mode is on. An empty configured path uses a file
/// in the system temp folder so no chart folder is touched.
/// </summary>
public static class DiagnosticDumpWriter
{
	public const string DefaultFileName = "ai-scenarios-diagnostic.log";

	private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

	public static string ResolvePath(string? configuredPath) =>
		string.IsNullOrWhiteSpace(configuredPath)
			? Path.Combine(Path.GetTempPath(), DefaultFileName)
			: configuredPath.Trim();

	public static void Append(string path, string line)
	{
		if (string.IsNullOrWhiteSpace(path))
			throw new ArgumentException("A dump path is required.", nameof(path));

		var fullPath = Path.GetFullPath(path);
		var directory = Path.GetDirectoryName(fullPath);

		if (!string.IsNullOrEmpty(directory))
			Directory.CreateDirectory(directory);

		File.AppendAllText(fullPath, line + Environment.NewLine, Utf8NoBom);
	}
}
