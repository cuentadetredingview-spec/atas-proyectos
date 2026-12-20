namespace AIScenarios.Market;

/// <summary>
/// Guarded bar reader with the same rules as the original indicator's
/// TryReadCandle: index inside the loaded range, the source may throw, and a
/// missing bar or a bar without time is skipped. It has no ATAS type, so the
/// test project can exercise every guard with a fake source.
/// </summary>
public sealed class AtasCandleReader
{
	private readonly ICandleSource _source;

	public AtasCandleReader(ICandleSource source)
	{
		_source = source ?? throw new ArgumentNullException(nameof(source));
	}

	public bool TryRead(int index, out RawBar? bar)
	{
		bar = null;

		if (index < 0 || index >= _source.Count)
			return false;

		try
		{
			bar = _source.TryGetBar(index);
		}
		catch (Exception)
		{
			bar = null;

			return false;
		}

		return bar is not null && bar.Time != default;
	}
}
