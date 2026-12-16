namespace SessionIntelligence.Core;

/// <summary>
/// Places chart labels in one vertical column without overlap. Each label
/// keeps its order; when two labels are too close, the lower one moves down
/// and the last pass pushes them back up inside the visible area. The real
/// level lines are never moved by this layout.
/// </summary>
public static class LabelLayout
{
	/// <summary>
	/// Returns the top coordinate of each label. The input centers must be
	/// sorted in ascending Y. Labels that do not fit between <paramref name="top"/>
	/// and <paramref name="bottom"/> are clamped to the visible strip.
	/// </summary>
	public static int[] Arrange(
		IReadOnlyList<int> center,
		IReadOnlyList<int> height,
		int top,
		int bottom,
		int gap)
	{
		var count = Math.Min(center.Count, height.Count);
		var result = new int[count];

		if (count == 0)
			return result;

		gap = Math.Max(0, gap);

		for (var i = 0; i < count; i++)
			result[i] = center[i] - height[i] / 2;

		for (var i = 1; i < count; i++)
		{
			var minimum = result[i - 1] + height[i - 1] + gap;

			if (result[i] < minimum)
				result[i] = minimum;
		}

		var last = count - 1;
		var limit = Math.Max(top, bottom - height[last]);

		if (result[last] > limit)
			result[last] = limit;

		for (var i = last - 1; i >= 0; i--)
		{
			var maximum = result[i + 1] - gap - height[i];

			if (result[i] > maximum)
				result[i] = maximum;
		}

		if (result[0] < top)
		{
			result[0] = top;

			for (var i = 1; i < count; i++)
			{
				var minimum = result[i - 1] + height[i - 1] + gap;

				if (result[i] < minimum)
					result[i] = minimum;
			}
		}

		return result;
	}
}
