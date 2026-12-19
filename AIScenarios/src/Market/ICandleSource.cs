namespace AIScenarios.Market;

/// <summary>
/// Where AtasCandleReader reads bars. In ATAS it is implemented by
/// <see cref="AtasCandleSource"/> over GetCandle; in tests it is a fake list.
/// </summary>
public interface ICandleSource
{
	/// <summary>Number of bars currently loaded.</summary>
	int Count { get; }

	/// <summary>Raw bar at the index, or null when it cannot be read.</summary>
	RawBar? TryGetBar(int index);
}
