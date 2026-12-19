using System.Globalization;
using SessionIntelligence.Core;

namespace AIScenarios.Diagnostics;

/// <summary>
/// One-line diagnostic text for the ATAS dump (Hito 2, debug mode only). It
/// writes the New York time and the key levels of the linked Core so the user
/// can compare the line with the Session Intelligence panel at the same NY time.
/// Pure function: same snapshot, same text.
/// </summary>
public static class DiagnosticDump
{
	public static string Describe(SessionSnapshot snapshot, int bar)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		var fields = new List<string>
		{
			$"bar {bar}",
			$"NY {snapshot.NewYorkTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}",
			$"bar size {snapshot.BarMinutes} min",
			$"session {snapshot.PhaseLabel}",
			$"close {Price(snapshot.LastClose)}",
			$"ONH {Price(snapshot.Overnight.IsFormed ? snapshot.Overnight.High : null)}",
			$"ONL {Price(snapshot.Overnight.IsFormed ? snapshot.Overnight.Low : null)}",
			$"IBH {Price(snapshot.InitialBalance.IsFormed ? snapshot.InitialBalance.High : null)}",
			$"IBL {Price(snapshot.InitialBalance.IsFormed ? snapshot.InitialBalance.Low : null)}",
			$"ORBH {Price(snapshot.OpeningRange.IsFormed ? snapshot.OpeningRange.High : null)}",
			$"ORBL {Price(snapshot.OpeningRange.IsFormed ? snapshot.OpeningRange.Low : null)}",
			$"PH {Price(snapshot.PreviousRth.IsFormed ? snapshot.PreviousRth.High : null)}",
			$"PL {Price(snapshot.PreviousRth.IsFormed ? snapshot.PreviousRth.Low : null)}",
			$"PC {Price(snapshot.PreviousClose)}",
			$"POC {Price(snapshot.Poc)}",
			$"VAH {Price(snapshot.ValueAreaHigh)}",
			$"VAL {Price(snapshot.ValueAreaLow)}",
			$"RTHPOC {Price(snapshot.RthPoc)}",
			$"RTHVAH {Price(snapshot.RthValueAreaHigh)}",
			$"RTHVAL {Price(snapshot.RthValueAreaLow)}",
			$"gap {GapDirection(snapshot.Gap)}",
			$"gap size {Price(snapshot.Gap.IsValid ? snapshot.Gap.Size : null)}",
			$"gap filled {GapFilled(snapshot.Gap)}",
			$"half gap {Price(snapshot.Gap.IsValid ? snapshot.Gap.HalfGap : null)}",
			$"opening location {snapshot.Opening}",
			$"opening type {snapshot.OpeningType}",
			$"OTF {snapshot.OtfDirection} x{snapshot.OtfCount}",
			$"market phase {snapshot.MarketPhase}",
			$"balance {Balance(snapshot)}",
			$"day type {snapshot.DayType}",
			$"normal variation {YesNo(snapshot.NormalVariation)}",
			$"context reliable {YesNo(snapshot.OpeningContextReliable)}",
			$"sessions valid {YesNo(snapshot.SessionsValid)}"
		};

		return string.Join(" | ", fields);
	}

	private static string Price(decimal? value) =>
		value.HasValue ? value.Value.ToString("0.00", CultureInfo.InvariantCulture) : "-";

	private static string GapDirection(GapInfo gap) =>
		gap.IsValid ? gap.Direction.ToString() : "-";

	private static string GapFilled(GapInfo gap) =>
		gap.IsValid
			? (gap.FilledFraction * 100.0).ToString("0", CultureInfo.InvariantCulture) + "%"
			: "-";

	private static string Balance(SessionSnapshot snapshot) =>
		snapshot.BalanceLow.HasValue && snapshot.BalanceHigh.HasValue
			? Price(snapshot.BalanceLow) + "-" + Price(snapshot.BalanceHigh)
			: "-";

	private static string YesNo(bool value) => value ? "yes" : "no";
}
