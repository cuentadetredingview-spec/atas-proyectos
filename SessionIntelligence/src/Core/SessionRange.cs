namespace SessionIntelligence.Core;

/// <summary>High, low and bar span of one session window.</summary>
public struct SessionRange
{
	public string Name;
	public decimal High;
	public decimal Low;
	public DateTime StartTime;
	public DateTime EndTime;
	public int StartBar;
	public int EndBar;
	public bool IsFormed;

	/// <summary>True only when the window has closed, never before.</summary>
	public bool IsComplete;

	public readonly decimal Size => IsFormed ? High - Low : 0m;

	public readonly decimal Midpoint => (High + Low) / 2m;

	public static SessionRange Create(string name) => new()
	{
		Name = name,
		StartBar = -1,
		EndBar = -1
	};

	public void Add(SessionCandle candle, int bar, DateTime newYorkTime)
	{
		if (!IsFormed)
		{
			High = candle.High;
			Low = candle.Low;
			StartBar = bar;
			StartTime = newYorkTime;
			IsFormed = true;
		}
		else
		{
			if (candle.High > High)
				High = candle.High;

			if (candle.Low < Low)
				Low = candle.Low;
		}

		EndBar = bar;
		EndTime = newYorkTime;
	}

	public readonly SessionRange Copy() => this;
}

/// <summary>Turns a range size into the class given by the course reference metrics.</summary>
public static class RangeSizeClassifier
{
	public static RangeSizeClass Classify(decimal size, decimal normalMin, decimal normalMax, decimal largeFrom)
	{
		if (size <= 0m)
			return RangeSizeClass.Unknown;

		if (size < normalMin)
			return RangeSizeClass.BelowNormal;

		if (size <= normalMax)
			return RangeSizeClass.Normal;

		return size < largeFrom ? RangeSizeClass.AboveNormal : RangeSizeClass.Large;
	}

	public static RangeSizeClass Overnight(decimal size, SessionSpec spec)
		=> Classify(size, spec.OvernightNormalMin, spec.OvernightNormalMax, spec.OvernightExceptional);

	public static RangeSizeClass InitialBalance(decimal size, SessionSpec spec)
		=> Classify(size, spec.InitialBalanceNormalMin, spec.InitialBalanceNormalMax, spec.InitialBalanceLarge);

	public static string ToLabel(RangeSizeClass value) => value switch
	{
		RangeSizeClass.BelowNormal => "BAJO LO NORMAL",
		RangeSizeClass.Normal => "NORMAL",
		RangeSizeClass.AboveNormal => "SOBRE LO NORMAL",
		RangeSizeClass.Large => "GRANDE",
		_ => "-"
	};
}
