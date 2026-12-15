using System.Globalization;

namespace SessionIntelligence.Core;

/// <summary>
/// One-line diagnostic for the ATAS log (Debug mode). It lets whoever has the
/// chart open confirm the New York time and the V4 context at a glance.
/// </summary>
public static class SessionDiagnostics
{
	public static string Describe(SessionSnapshot snapshot, int bar) =>
		string.Format(
			CultureInfo.InvariantCulture,
			"bar {0} | NY {1:yyyy-MM-dd HH:mm} | bar size {2} min | session {3} | opening {4} | phase {5} | OTF {6} x{7} | context reliable {8}",
			bar,
			snapshot.NewYorkTime,
			snapshot.BarMinutes,
			snapshot.PhaseLabel,
			snapshot.OpeningType,
			snapshot.MarketPhase,
			snapshot.OtfDirection,
			snapshot.OtfCount,
			snapshot.OpeningContextReliable ? "yes" : "no");
}
