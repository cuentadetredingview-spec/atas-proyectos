namespace SessionIntelligence.Core;

/// <summary>One manual target, as the user typed it in the settings.</summary>
public sealed class ManualTargetSpec
{
	public ManualTargetSpec(string name, decimal price, decimal distance)
	{
		Name = name;
		Price = price;
		Distance = distance;
	}

	public string Name { get; }

	/// <summary>Absolute price. 0 means "use the distance".</summary>
	public decimal Price { get; }

	/// <summary>Points from the anchor. 0 means "use the price".</summary>
	public decimal Distance { get; }

	public bool IsDefined => Price > 0m || Distance != 0m;
}

/// <summary>A manual target with its distance and its state.</summary>
public sealed class TargetLevel
{
	public TargetLevel(
		string name,
		decimal price,
		decimal signedDistance,
		decimal distanceTicks,
		TargetMethod method,
		TargetState state)
	{
		Name = name;
		Price = price;
		SignedDistance = signedDistance;
		DistanceTicks = distanceTicks;
		Method = method;
		State = state;
	}

	public string Name { get; }

	public decimal Price { get; }

	/// <summary>Price minus the current price. Positive = target above.</summary>
	public decimal SignedDistance { get; }

	public decimal DistancePoints => Math.Abs(SignedDistance);

	public decimal DistanceTicks { get; }

	public TargetMethod Method { get; }

	public TargetState State { get; }

	public bool IsAbove => SignedDistance >= 0m;
}

/// <summary>
/// Builds the manual targets. A target is reached when the RTH range touched it,
/// so the state never depends on the order of the ticks, only on the data.
/// </summary>
public static class TargetEngine
{
	public static List<TargetLevel> Build(
		IReadOnlyList<ManualTargetSpec>? specs,
		decimal lastPrice,
		decimal tickSize,
		decimal? rthOpen,
		decimal? rthHigh,
		decimal? rthLow,
		TargetAnchor anchor)
	{
		var targets = new List<TargetLevel>();

		if (specs is null || specs.Count == 0)
			return targets;

		foreach (var spec in specs)
		{
			if (spec is null || !spec.IsDefined)
				continue;

			var method = TargetMethod.ManualPrice;
			var price = spec.Price;

			if (price <= 0m)
			{
				var anchorPrice = ResolveAnchor(anchor, lastPrice, rthOpen);

				if (anchorPrice is null)
					continue;

				price = anchorPrice.Value + spec.Distance;
				method = TargetMethod.ManualDistance;
			}

			if (price <= 0m)
				continue;

			var signed = price - lastPrice;
			var points = Math.Abs(signed);
			var ticks = tickSize > 0m ? points / tickSize : 0m;

			targets.Add(new TargetLevel(
				spec.Name,
				price,
				signed,
				ticks,
				method,
				ResolveState(price, rthHigh, rthLow)));
		}

		return targets;
	}

	private static decimal? ResolveAnchor(TargetAnchor anchor, decimal lastPrice, decimal? rthOpen) => anchor switch
	{
		TargetAnchor.CurrentPrice => lastPrice > 0m ? lastPrice : null,
		_ => rthOpen
	};

	private static TargetState ResolveState(decimal price, decimal? rthHigh, decimal? rthLow)
	{
		if (rthHigh is not { } high || rthLow is not { } low)
			return TargetState.Pending;

		return price <= high && price >= low ? TargetState.Reached : TargetState.Pending;
	}
}
