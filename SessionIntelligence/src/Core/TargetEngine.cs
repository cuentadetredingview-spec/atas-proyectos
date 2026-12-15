using System.Globalization;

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

	/// <summary>
	/// Targets from the levels already in the snapshot: previous high, low and
	/// close, the previous value area and the Half GAP. No level is invented.
	/// A price already in <paramref name="existing"/> or repeated by another
	/// level is skipped, so the same line is never drawn twice.
	/// </summary>
	public static List<TargetLevel> BuildLevels(
		SessionSnapshot? snapshot,
		decimal tickSize,
		IReadOnlyList<TargetLevel>? existing = null)
	{
		var targets = new List<TargetLevel>();

		if (snapshot is null || !snapshot.SessionsValid)
			return targets;

		var last = snapshot.LastClose;
		var high = snapshot.Rth.IsFormed ? snapshot.Rth.High : (decimal?)null;
		var low = snapshot.Rth.IsFormed ? snapshot.Rth.Low : (decimal?)null;

		if (snapshot.PreviousRth.IsFormed)
		{
			AddLevel(targets, existing, "PH", snapshot.PreviousRth.High, last, tickSize, high, low);
			AddLevel(targets, existing, "PL", snapshot.PreviousRth.Low, last, tickSize, high, low);
		}

		if (snapshot.PreviousClose is { } close)
			AddLevel(targets, existing, "PC", close, last, tickSize, high, low);

		if (snapshot.PreviousPoc is { } poc)
			AddLevel(targets, existing, "P-POC", poc, last, tickSize, high, low);

		if (snapshot.PreviousValueAreaHigh is { } vah)
			AddLevel(targets, existing, "P-VAH", vah, last, tickSize, high, low);

		if (snapshot.PreviousValueAreaLow is { } val)
			AddLevel(targets, existing, "P-VAL", val, last, tickSize, high, low);

		if (snapshot.Gap.IsValid)
			AddLevel(targets, existing, "HG", snapshot.Gap.HalfGap, last, tickSize, high, low);

		return targets;
	}

	private static readonly decimal[] ExtensionPercents = [50m, 100m, 150m, 200m];

	/// <summary>
	/// Extensions of the initial balance (T-01): 50, 100, 150 and 200 % of the IB
	/// range, on each side the RTH range broke after the IB closed (AMB-19). The
	/// anchor is configurable (AMB-08): the broken extreme (default), the IB
	/// midpoint or the RTH open. No extension exists before the IB closes or while
	/// the price has not left the IB.
	/// </summary>
	public static List<TargetLevel> BuildExtensions(
		SessionSnapshot? snapshot,
		decimal tickSize,
		ExtensionAnchor anchor,
		IReadOnlyList<TargetLevel>? existing = null)
	{
		var targets = new List<TargetLevel>();

		if (snapshot is null || !snapshot.SessionsValid)
			return targets;

		var ib = snapshot.InitialBalance;

		if (!ib.IsFormed || !ib.IsComplete || ib.Size <= 0m || !snapshot.Rth.IsFormed)
			return targets;

		var brokeUp = snapshot.Rth.High > ib.High;
		var brokeDown = snapshot.Rth.Low < ib.Low;

		if (!brokeUp && !brokeDown)
			return targets;

		// Both sides broken: the direction goes in the name so no two rows repeat.
		var both = brokeUp && brokeDown;

		if (brokeUp)
			AddExtensions(targets, existing, snapshot, tickSize, anchor, 1m, both ? " U" : string.Empty);

		if (brokeDown)
			AddExtensions(targets, existing, snapshot, tickSize, anchor, -1m, both ? " D" : string.Empty);

		return targets;
	}

	private static void AddExtensions(
		List<TargetLevel> targets,
		IReadOnlyList<TargetLevel>? existing,
		SessionSnapshot snapshot,
		decimal tickSize,
		ExtensionAnchor anchor,
		decimal direction,
		string suffix)
	{
		var ib = snapshot.InitialBalance;
		decimal? start = anchor switch
		{
			ExtensionAnchor.Midpoint => ib.Midpoint,
			ExtensionAnchor.RthOpen => snapshot.RthOpen,
			_ => direction > 0m ? ib.High : ib.Low
		};

		if (start is not { } basePrice)
			return;

		var high = snapshot.Rth.High;
		var low = snapshot.Rth.Low;

		foreach (var percent in ExtensionPercents)
		{
			var price = basePrice + direction * ib.Size * percent / 100m;
			var name = "IB " + percent.ToString("0", CultureInfo.InvariantCulture) + "%" + suffix;

			AddLevel(targets, existing, name, price, snapshot.LastClose, tickSize, high, low, TargetMethod.Extension);
		}
	}

	private static void AddLevel(
		List<TargetLevel> targets,
		IReadOnlyList<TargetLevel>? existing,
		string name,
		decimal price,
		decimal lastPrice,
		decimal tickSize,
		decimal? rthHigh,
		decimal? rthLow,
		TargetMethod method = TargetMethod.Level)
	{
		if (price <= 0m)
			return;

		if (existing is not null && existing.Any(target => target.Price == price))
			return;

		if (targets.Any(target => target.Price == price))
			return;

		var signed = price - lastPrice;
		var ticks = tickSize > 0m ? Math.Abs(signed) / tickSize : 0m;

		targets.Add(new TargetLevel(
			name,
			price,
			signed,
			ticks,
			method,
			ResolveState(price, rthHigh, rthLow)));
	}
}
