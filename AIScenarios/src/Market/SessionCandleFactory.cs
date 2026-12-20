using SessionIntelligence.Core;

namespace AIScenarios.Market;

/// <summary>
/// Maps a RawBar to the linked Core's SessionCandle with exactly the original
/// indicator rules: same fields in the same order and the same level filter
/// (Price &gt; 0 and Volume &gt; 0). Bid, Ask and Delta are NOT passed to the Core,
/// so the order flow layer cannot alter parity.
/// </summary>
public static class SessionCandleFactory
{
	public static SessionCandle From(RawBar bar)
	{
		ArgumentNullException.ThrowIfNull(bar);

		return new SessionCandle(
			bar.Time,
			bar.Open,
			bar.High,
			bar.Low,
			bar.Close,
			bar.Volume,
			() => MapLevels(bar));
	}

	private static IReadOnlyList<PriceLevelVolume> MapLevels(RawBar bar)
	{
		var levels = new List<PriceLevelVolume>();
		var rawLevels = bar.GetLevels();

		for (var i = 0; i < rawLevels.Count; i++)
		{
			var level = rawLevels[i];

			if (level.Price <= 0m || level.Volume <= 0m)
				continue;

			levels.Add(new PriceLevelVolume(level.Price, level.Volume));
		}

		return levels;
	}
}
