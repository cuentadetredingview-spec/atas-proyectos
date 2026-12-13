namespace SessionIntelligence.Core;

/// <summary>Result of a volume-by-price analysis of one session window.</summary>
public readonly struct ProfileResult
{
	public ProfileResult(
		decimal poc,
		decimal valueAreaHigh,
		decimal valueAreaLow,
		double valueAreaRatio,
		double pocPosition,
		ProfileShape shape)
	{
		Poc = poc;
		ValueAreaHigh = valueAreaHigh;
		ValueAreaLow = valueAreaLow;
		ValueAreaRatio = valueAreaRatio;
		PocPosition = pocPosition;
		Shape = shape;
	}

	public static ProfileResult Empty => default;

	public decimal Poc { get; }
	public decimal ValueAreaHigh { get; }
	public decimal ValueAreaLow { get; }

	/// <summary>Value area width / range width, 0..1.</summary>
	public double ValueAreaRatio { get; }

	/// <summary>POC position inside the range, 0 = low, 1 = high.</summary>
	public double PocPosition { get; }

	public ProfileShape Shape { get; }

	public bool HasValue => ValueAreaHigh > ValueAreaLow;
}

/// <summary>
/// Builds the volume profile of a window and classifies its shape.
/// </summary>
/// <remarks>
/// The classification is a volume rule, not a picture rule: the course describes
/// the overnight shapes (D, P, b) but gives no numeric threshold, so the three
/// thresholds below are parameters and are marked PROVISIONAL in the dashboard.
/// See docs/02-ambiguedades.md.
/// </remarks>
public sealed class ProfileClassifier
{
	private readonly SessionSpec _spec;

	public ProfileClassifier(SessionSpec spec)
	{
		_spec = spec ?? throw new ArgumentNullException(nameof(spec));
	}

	public ProfileResult Analyze(IReadOnlyDictionary<decimal, decimal> profile, decimal high, decimal low)
	{
		if (profile is null || profile.Count < 3 || high <= low)
			return ProfileResult.Empty;

		var prices = new List<decimal>(profile.Count);

		foreach (var pair in profile)
		{
			if (pair.Value > 0m)
				prices.Add(pair.Key);
		}

		if (prices.Count < 3)
			return ProfileResult.Empty;

		prices.Sort();

		var total = 0m;
		var pocIndex = 0;
		var pocVolume = 0m;

		for (var i = 0; i < prices.Count; i++)
		{
			var volume = profile[prices[i]];
			total += volume;

			if (volume > pocVolume)
			{
				pocVolume = volume;
				pocIndex = i;
			}
		}

		if (total <= 0m || pocVolume <= 0m)
			return ProfileResult.Empty;

		var target = total * Math.Clamp(_spec.ValueAreaPercent, 1, 100) / 100m;
		var accumulated = pocVolume;
		var upper = pocIndex;
		var lower = pocIndex;

		while (accumulated < target && (lower > 0 || upper < prices.Count - 1))
		{
			var upVolume = upper < prices.Count - 1 ? profile[prices[upper + 1]] : -1m;
			var downVolume = lower > 0 ? profile[prices[lower - 1]] : -1m;

			if (upVolume >= downVolume)
			{
				upper++;
				accumulated += upVolume;
			}
			else
			{
				lower--;
				accumulated += downVolume;
			}
		}

		var valueAreaHigh = prices[upper];
		var valueAreaLow = prices[lower];
		var range = high - low;
		var ratio = range > 0m ? (double)Math.Clamp((valueAreaHigh - valueAreaLow) / range, 0m, 1m) : 0d;
		var pocPosition = range > 0m ? (double)Math.Clamp((prices[pocIndex] - low) / range, 0m, 1m) : 0.5d;

		return new ProfileResult(
			prices[pocIndex],
			valueAreaHigh,
			valueAreaLow,
			ratio,
			pocPosition,
			Classify(ratio, pocPosition));
	}

	/// <summary>
	/// A D profile has a wide value area around the middle of the range.
	/// A P or b profile has the value concentrated in one end.
	/// </summary>
	private ProfileShape Classify(double valueAreaRatio, double pocPosition)
	{
		var band = Math.Clamp(_spec.BalancePocBand, 0.05, 0.45);

		if (valueAreaRatio >= _spec.BalanceMinValueAreaRatio
			&& Math.Abs(pocPosition - 0.5) <= band)
			return ProfileShape.Balance;

		if (pocPosition >= 1d - band)
			return ProfileShape.ImbalanceBullish;

		if (pocPosition <= band)
			return ProfileShape.ImbalanceBearish;

		return ProfileShape.Unknown;
	}
}
