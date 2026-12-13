namespace SessionIntelligence.Core;

/// <summary>
/// Converts bar time to New York time and maps a bar to the RTH day it belongs to.
/// </summary>
/// <remarks>
/// ATAS bar times are in the market-data time of the instrument: UTC for most
/// instruments, including CME futures (NQ, MNQ). The values have
/// <see cref="DateTimeKind.Unspecified"/> and must not go through
/// <c>ToLocalTime</c> or <c>ToUniversalTime</c> (ATAS developer docs).
/// </remarks>
public sealed class SessionClock
{
	private static readonly string[] NewYorkIds = ["Eastern Standard Time", "America/New_York"];

	private readonly SessionSpec _spec;

	public SessionClock(SessionSpec spec)
	{
		_spec = spec ?? throw new ArgumentNullException(nameof(spec));
		NewYork = ResolveNewYork();
	}

	public TimeZoneInfo NewYork { get; }

	public DateTime ToNewYork(DateTime barTime)
	{
		if (barTime == default)
			return barTime;

		if (_spec.TimeBase == TimeBaseMode.MarketTimeZoneIsNewYork)
			return DateTime.SpecifyKind(barTime, DateTimeKind.Unspecified);

		var utc = DateTime.SpecifyKind(barTime, DateTimeKind.Utc);
		return TimeZoneInfo.ConvertTimeFromUtc(utc, NewYork);
	}

	/// <summary>
	/// The RTH day this New York time belongs to, or null when the time is in a
	/// closed window (between the RTH end and the overnight start).
	/// </summary>
	public DateOnly? ResolveRthDate(DateTime newYorkTime)
	{
		var tod = newYorkTime.TimeOfDay;
		var date = DateOnly.FromDateTime(newYorkTime);

		if (tod >= _spec.RthStart && tod < _spec.RthEnd)
			return date;

		if (tod >= _spec.OvernightStart)
			return date.AddDays(1);

		if (tod < _spec.OvernightEnd)
			return date;

		return null;
	}

	public bool IsRth(DateTime newYorkTime) =>
		newYorkTime.TimeOfDay >= _spec.RthStart && newYorkTime.TimeOfDay < _spec.RthEnd;

	public bool IsOvernight(DateTime newYorkTime)
	{
		var tod = newYorkTime.TimeOfDay;

		return tod >= _spec.OvernightStart || tod < _spec.OvernightEnd;
	}

	public bool IsInOpeningRange(DateTime newYorkTime, DateOnly rthDate) =>
		DateOnly.FromDateTime(newYorkTime) == rthDate
		&& newYorkTime.TimeOfDay < _spec.OpeningRangeEnd;

	public bool IsInInitialBalance(DateTime newYorkTime, DateOnly rthDate) =>
		DateOnly.FromDateTime(newYorkTime) == rthDate
		&& newYorkTime.TimeOfDay < _spec.InitialBalanceEnd;

	private static TimeZoneInfo ResolveNewYork()
	{
		foreach (var id in NewYorkIds)
		{
			try
			{
				return TimeZoneInfo.FindSystemTimeZoneById(id);
			}
			catch (TimeZoneNotFoundException)
			{
			}
			catch (InvalidTimeZoneException)
			{
			}
		}

		return TimeZoneInfo.Utc;
	}
}
