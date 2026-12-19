namespace AIScenarios.Market;

/// <summary>Ask and Bid traded at one price level of a bar.</summary>
public readonly struct OrderFlowLevel
{
	public OrderFlowLevel(decimal price, decimal ask, decimal bid)
	{
		Price = price;
		Ask = ask;
		Bid = bid;
	}

	public decimal Price { get; }
	public decimal Ask { get; }
	public decimal Bid { get; }
}

/// <summary>
/// Order flow data of one bar, kept apart from the linked Core. Bid/Ask/Delta
/// and the Ask/Bid by price are captured as delivered by ATAS. When the
/// connection returns zeros everywhere, <see cref="IsAvailable"/> is false and
/// the rest of the system continues normally (Issue #3).
/// </summary>
public sealed class OrderFlowBar
{
	public static readonly OrderFlowBar Empty = new(
		DateTime.MinValue,
		0m,
		0m,
		0m,
		Array.Empty<OrderFlowLevel>());

	public OrderFlowBar(
		DateTime time,
		decimal bid,
		decimal ask,
		decimal delta,
		IReadOnlyList<OrderFlowLevel>? levels = null)
	{
		Time = time;
		Bid = bid;
		Ask = ask;
		Delta = delta;
		Levels = levels ?? Array.Empty<OrderFlowLevel>();
	}

	public DateTime Time { get; }

	/// <summary>Bar Bid volume (0 = not delivered).</summary>
	public decimal Bid { get; }

	/// <summary>Bar Ask volume (0 = not delivered).</summary>
	public decimal Ask { get; }

	/// <summary>Bar Delta (can be negative; 0 = not delivered or balanced).</summary>
	public decimal Delta { get; }

	/// <summary>Levels with Price &gt; 0 that carry Ask/Bid data.</summary>
	public IReadOnlyList<OrderFlowLevel> Levels { get; }

	public bool HasBarOrderFlow => Bid != 0m || Ask != 0m || Delta != 0m;

	public bool HasLevelOrderFlow
	{
		get
		{
			for (var i = 0; i < Levels.Count; i++)
			{
				if (Levels[i].Ask > 0m || Levels[i].Bid > 0m)
					return true;
			}

			return false;
		}
	}

	/// <summary>True when the connection delivered order flow in the bar or its levels.</summary>
	public bool IsAvailable => HasBarOrderFlow || HasLevelOrderFlow;

	public static OrderFlowBar From(RawBar bar)
	{
		ArgumentNullException.ThrowIfNull(bar);

		var levels = new List<OrderFlowLevel>();
		var rawLevels = bar.GetLevels();

		for (var i = 0; i < rawLevels.Count; i++)
		{
			var level = rawLevels[i];

			if (level.Price <= 0m)
				continue;

			levels.Add(new OrderFlowLevel(level.Price, level.Ask, level.Bid));
		}

		return new OrderFlowBar(bar.Time, bar.Bid, bar.Ask, bar.Delta, levels);
	}
}
