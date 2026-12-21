namespace AIScenarios.Method;

/// <summary>
/// Parameters of the informative rules of docs/05 §2.3 and §2.5. The course
/// gives ranges, not fixed numbers; the defaults below are AI SCENARIOS
/// configuration values inside those ranges and are marked PROVISIONAL. They
/// never confirm or invalidate a scenario.
/// </summary>
public sealed class MethodOptions
{
	public const int DefaultExcessMinTicks = 0;
	public const int DefaultPoorToleranceTicks = 0;
	public const int DefaultWeakTouchToleranceTicks = 0;
	public const decimal DefaultWeakStagnationDistancePoints = 2m;
	public const int DefaultWeakStagnationMinHours = 1;
	public const int DefaultWeakStagnationAttempts = 2;
	public const int DefaultReturnsHalfRun = 3;

	/// <summary>Minimum opening excess in ticks. 0 = any real space above Poor tolerance.</summary>
	public int ExcessMinTicks { get; set; } = DefaultExcessMinTicks;

	/// <summary>Poor High/Low tolerance in ticks (documented range 0-2).</summary>
	public int PoorToleranceTicks { get; set; } = DefaultPoorToleranceTicks;

	/// <summary>Weak High/Low touch tolerance in ticks (documented range 0-2).</summary>
	public int WeakTouchToleranceTicks { get; set; } = DefaultWeakTouchToleranceTicks;

	/// <summary>Stagnation band around a reference level in points (documented range 1-2).</summary>
	public decimal WeakStagnationDistancePoints { get; set; } = DefaultWeakStagnationDistancePoints;

	/// <summary>Stagnation duration in hours (documented range 1-3).</summary>
	public int WeakStagnationMinHours { get; set; } = DefaultWeakStagnationMinHours;

	/// <summary>Stagnation attempts at the level (documented range 2-4).</summary>
	public int WeakStagnationAttempts { get; set; } = DefaultWeakStagnationAttempts;

	/// <summary>Consecutive 30m candles returning 50 % or more (documented range 2-3).</summary>
	public int ReturnsHalfRun { get; set; } = DefaultReturnsHalfRun;

	/// <summary>Clamps every value to the documented range; nothing outside it is used.</summary>
	public MethodOptions Normalized() => new()
	{
		ExcessMinTicks = Math.Max(0, ExcessMinTicks),
		PoorToleranceTicks = Math.Clamp(PoorToleranceTicks, 0, 2),
		WeakTouchToleranceTicks = Math.Clamp(WeakTouchToleranceTicks, 0, 2),
		WeakStagnationDistancePoints = Math.Clamp(WeakStagnationDistancePoints, 1m, 2m),
		WeakStagnationMinHours = Math.Clamp(WeakStagnationMinHours, 1, 3),
		WeakStagnationAttempts = Math.Clamp(WeakStagnationAttempts, 2, 4),
		ReturnsHalfRun = Math.Clamp(ReturnsHalfRun, 2, 3)
	};
}
