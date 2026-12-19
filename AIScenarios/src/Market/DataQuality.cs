using SessionIntelligence.Core;

namespace AIScenarios.Market;

public enum DataQualityStatus
{
	Ok,
	Warning,
	Unavailable
}

public static class DataQualityFlags
{
	public const string NoData = "NO_DATA";
	public const string SessionsInvalid = "SESSIONS_INVALID";
	public const string TimeframeTooLarge = "TIMEFRAME_TOO_LARGE";
	public const string StaleBar = "STALE_BAR";
	public const string NoVolumeProfile = "NO_VOLUME_PROFILE";
	public const string NoOrderFlow = "NO_ORDER_FLOW";
}

/// <summary>Result of the data quality check for the last processed bar.</summary>
public sealed class DataQualityReport
{
	public static readonly DataQualityReport Empty = new();

	public bool HasData { get; init; }
	public bool SessionsValid { get; init; }
	public bool StructureReliable { get; init; }
	public bool HasVolumeProfile { get; init; }
	public bool OrderFlowAvailable { get; init; }
	public bool Stale { get; init; }
	public bool SessionClosed { get; init; }
	public DataQualityStatus Status { get; init; } = DataQualityStatus.Unavailable;
	public IReadOnlyList<string> Flags { get; init; } = Array.Empty<string>();

	public bool IsUsable => Status != DataQualityStatus.Unavailable;
}

/// <summary>
/// Evaluates data quality from the Core snapshot and the separate order flow
/// layer. It never changes the snapshot or the Core. Stale threshold is an
/// operational, configurable parameter (not a course rule).
/// </summary>
public static class DataQuality
{
	public const int DefaultStaleAfterMinutes = 5;

	public static DataQualityReport Evaluate(
		SessionSnapshot? snapshot,
		OrderFlowBar? orderFlow = null,
		DateTime? nowNewYork = null,
		int staleAfterMinutes = DefaultStaleAfterMinutes)
	{
		if (snapshot is null)
		{
			return new DataQualityReport
			{
				Status = DataQualityStatus.Unavailable,
				Flags = new[] { DataQualityFlags.NoData }
			};
		}

		var hasData = snapshot.HasData;
		var sessionsValid = snapshot.SessionsValid;
		var structureReliable = snapshot.OpeningContextReliable;
		var hasVolumeProfile = snapshot.Poc is not null || snapshot.RthPoc is not null;
		var orderFlowAvailable = orderFlow?.IsAvailable == true;
		var sessionClosed = snapshot.Phase == SessionPhase.Closed;
		var stale = false;

		if (!sessionClosed
			&& nowNewYork is { } now
			&& snapshot.NewYorkTime != default
			&& staleAfterMinutes > 0
			&& now - snapshot.NewYorkTime > TimeSpan.FromMinutes(staleAfterMinutes))
		{
			stale = true;
		}

		var flags = new List<string>();

		if (!hasData)
			flags.Add(DataQualityFlags.NoData);

		if (!sessionsValid)
			flags.Add(DataQualityFlags.SessionsInvalid);

		if (hasData && !structureReliable)
			flags.Add(DataQualityFlags.TimeframeTooLarge);

		if (stale)
			flags.Add(DataQualityFlags.StaleBar);

		if (hasData && !hasVolumeProfile)
			flags.Add(DataQualityFlags.NoVolumeProfile);

		if (!orderFlowAvailable)
			flags.Add(DataQualityFlags.NoOrderFlow);

		var status = !hasData || !sessionsValid
			? DataQualityStatus.Unavailable
			: flags.Count > 0
				? DataQualityStatus.Warning
				: DataQualityStatus.Ok;

		return new DataQualityReport
		{
			HasData = hasData,
			SessionsValid = sessionsValid,
			StructureReliable = structureReliable,
			HasVolumeProfile = hasVolumeProfile,
			OrderFlowAvailable = orderFlowAvailable,
			Stale = stale,
			SessionClosed = sessionClosed,
			Status = status,
			Flags = flags
		};
	}
}
