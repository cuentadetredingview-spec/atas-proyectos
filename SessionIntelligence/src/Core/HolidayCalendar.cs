namespace SessionIntelligence.Core;

/// <summary>
/// US market holidays and CME early-close dates. On these dates the course
/// ignores the session range: the next session takes the previous normal
/// american session as reference (PH/PL, POC/VAH/VAL and previous close).
/// The list covers 2024–2027; extra dates can be added from the settings.
/// </summary>
public static class HolidayCalendar
{
	private static readonly HashSet<DateOnly> NonReferenceDates =
	[
		// 2024 — market holidays
		new(2024, 1, 1), new(2024, 1, 15), new(2024, 2, 19), new(2024, 3, 29),
		new(2024, 5, 27), new(2024, 6, 19), new(2024, 7, 4), new(2024, 9, 2),
		new(2024, 11, 28), new(2024, 12, 25),
		// 2024 — early closes
		new(2024, 7, 3), new(2024, 11, 29), new(2024, 12, 24),

		// 2025 — market holidays
		new(2025, 1, 1), new(2025, 1, 20), new(2025, 2, 17), new(2025, 4, 18),
		new(2025, 5, 26), new(2025, 6, 19), new(2025, 7, 4), new(2025, 9, 1),
		new(2025, 11, 27), new(2025, 12, 25),
		// 2025 — early closes
		new(2025, 7, 3), new(2025, 11, 28), new(2025, 12, 24),

		// 2026 — market holidays
		new(2026, 1, 1), new(2026, 1, 19), new(2026, 2, 16), new(2026, 4, 3),
		new(2026, 5, 25), new(2026, 6, 19), new(2026, 7, 3), new(2026, 9, 7),
		new(2026, 11, 26), new(2026, 12, 25),
		// 2026 — early closes
		new(2026, 7, 2), new(2026, 11, 27), new(2026, 12, 24),

		// 2027 — market holidays
		new(2027, 1, 1), new(2027, 1, 18), new(2027, 2, 15), new(2027, 3, 26),
		new(2027, 5, 31), new(2027, 6, 18), new(2027, 7, 5), new(2027, 9, 6),
		new(2027, 11, 25), new(2027, 12, 24),
		// 2027 — early close (Jun 18 is listed above as a short holiday session)
		new(2027, 11, 26)
	];

	/// <summary>True for a market holiday or a CME early-close date, or an extra date.</summary>
	public static bool IsNonReference(DateOnly date, IReadOnlyCollection<DateOnly>? extra = null)
	{
		if (NonReferenceDates.Contains(date))
			return true;

		if (extra is not null)
		{
			foreach (var item in extra)
			{
				if (item == date)
					return true;
			}
		}

		return false;
	}
}
