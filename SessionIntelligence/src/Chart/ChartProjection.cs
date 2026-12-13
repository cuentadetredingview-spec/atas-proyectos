using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;
using SessionIntelligence.Core;
using Color = System.Drawing.Color;

namespace SessionIntelligence.Chart;

/// <summary>
/// Draws the session ranges as light rectangles with clean level lines and small
/// labels. The shapes are cached by color so the render pass allocates almost nothing.
/// </summary>
public sealed class ChartProjection
{
	private readonly Dictionary<PenKey, RenderPen> _pens = new();
	private readonly Dictionary<int, RenderFont> _fonts = new();

	private readonly record struct PenKey(int Argb, int Thickness);

	public void Render(
		RenderContext context,
		IChart chart,
		SessionSnapshot snapshot,
		ChartOptions options,
		LevelExtension extension,
		IReadOnlyList<TargetLevel>? targets = null)
	{
		var container = chart.PriceChartContainer;

		if (container is null)
			return;

		var rightBar = ResolveRightBar(container, extension, snapshot.LastBarIndex);

		if (options.ShowOvernight && snapshot.Overnight.IsFormed)
		{
			DrawRange(context, chart, container, snapshot.Overnight, options.OvernightColor, "OVN",
				options.ShowMidpoints ? snapshot.OvernightMidpoint : null, options, rightBar, extension);
		}

		if (options.ShowInitialBalance && snapshot.InitialBalance.IsFormed)
		{
			DrawRange(context, chart, container, snapshot.InitialBalance, options.InitialBalanceColor, "IB",
				options.ShowMidpoints ? snapshot.InitialBalanceMidpoint : null, options, rightBar, extension);
		}

		if (options.ShowOpeningRange && snapshot.OpeningRange.IsFormed)
		{
			// No fill: the ORB sits inside the IB and must not hide it.
			DrawRange(context, chart, container, snapshot.OpeningRange, options.OpeningRangeColor, "ORB",
				options.ShowMidpoints ? snapshot.OpeningRangeMidpoint : null, options, rightBar, extension, fill: false);
		}

		if (options.ShowPreviousRth && snapshot.PreviousRth.IsFormed)
			DrawPrevious(context, chart, container, snapshot, options, rightBar);

		if (options.ShowValueArea)
			DrawValueArea(context, chart, container, snapshot, options, rightBar);

		if (options.ShowGap)
			DrawGap(context, chart, container, snapshot, options, rightBar);

		if (options.ShowTargets)
			DrawTargets(context, chart, container, snapshot, options, rightBar, targets);
	}

	/// <summary>POC and value area of the RTH session, plus the overnight POC.</summary>
	private void DrawValueArea(
		RenderContext context,
		IChart chart,
		IChartContainer container,
		SessionSnapshot snapshot,
		ChartOptions options,
		int rightBar)
	{
		if (snapshot.RthValueAreaAvailable && snapshot.Rth.IsFormed)
		{
			var leftBar = Math.Max(0, snapshot.Rth.StartBar);

			DrawLevel(context, chart, container, leftBar, rightBar, snapshot.RthValueAreaHigh!.Value, "VAH", options.ValueAreaColor, options);
			DrawLevel(context, chart, container, leftBar, rightBar, snapshot.RthValueAreaLow!.Value, "VAL", options.ValueAreaColor, options);
			DrawLevel(context, chart, container, leftBar, rightBar, snapshot.RthPoc!.Value, "POC", options.ValueAreaColor, options, 1.8f);
		}

		if (snapshot.Poc is { } overnightPoc && snapshot.Overnight.IsFormed)
		{
			var leftBar = Math.Max(0, snapshot.Overnight.StartBar);

			DrawLevel(context, chart, container, leftBar, rightBar, overnightPoc, "OVN POC", options.ValueAreaColor, options, 1.4f);
		}
	}

	/// <summary>The gap zone and the Half GAP level, as its own event.</summary>
	private void DrawGap(
		RenderContext context,
		IChart chart,
		IChartContainer container,
		SessionSnapshot snapshot,
		ChartOptions options,
		int rightBar)
	{
		if (!snapshot.Gap.IsValid)
			return;

		var leftBar = Math.Max(0, snapshot.Rth.IsFormed ? snapshot.Rth.StartBar : rightBar);
		var x1 = container.GetXByBar(leftBar, false);
		var x2 = container.GetXByBar(rightBar, false) + (int)container.BarsWidth;

		if (x2 > x1)
		{
			var yHigh = container.GetYByPrice(snapshot.Gap.High, false);
			var yLow = container.GetYByPrice(snapshot.Gap.Low, false);
			var top = Math.Min(yHigh, yLow);
			var height = Math.Max(1, Math.Abs(yLow - yHigh));

			context.FillRectangle(WithAlpha(options.GapColor, 10), new System.Drawing.Rectangle(x1, top, x2 - x1, height));
		}

		DrawLevel(
			context,
			chart,
			container,
			leftBar,
			rightBar,
			snapshot.Gap.HalfGap,
			snapshot.Gap.HalfGapReached ? "HG*" : "HG",
			options.GapColor,
			options,
			1.2f);
	}

	private void DrawTargets(
		RenderContext context,
		IChart chart,
		IChartContainer container,
		SessionSnapshot snapshot,
		ChartOptions options,
		int rightBar,
		IReadOnlyList<TargetLevel>? targets)
	{
		if (targets is null || targets.Count == 0)
			return;

		var leftBar = Math.Max(0, snapshot.Rth.IsFormed ? snapshot.Rth.StartBar : container.FirstVisibleBarNumber);

		foreach (var target in targets)
		{
			var color = target.State == TargetState.Reached ? options.TargetReachedColor : options.TargetColor;

			DrawLevel(context, chart, container, leftBar, rightBar, target.Price, target.Name, color, options, 1.2f);
		}
	}

	private void DrawPrevious(
		RenderContext context,
		IChart chart,
		IChartContainer container,
		SessionSnapshot snapshot,
		ChartOptions options,
		int rightBar)
	{
		var range = snapshot.PreviousRth;
		var leftBar = Math.Max(0, snapshot.Rth.IsFormed ? snapshot.Rth.StartBar : range.StartBar);

		if (leftBar > rightBar)
			leftBar = Math.Max(0, range.StartBar);

		DrawLevel(context, chart, container, leftBar, rightBar, range.High, "PH", options.PreviousColor, options);
		DrawLevel(context, chart, container, leftBar, rightBar, range.Low, "PL", options.PreviousColor, options);

		if (snapshot.PreviousClose is { } close)
			DrawLevel(context, chart, container, leftBar, rightBar, close, "PC", options.PreviousColor, options);
	}

	private void DrawRange(
		RenderContext context,
		IChart chart,
		IChartContainer container,
		SessionRange range,
		Color color,
		string name,
		decimal? midpoint,
		ChartOptions options,
		int rightBar,
		LevelExtension extension,
		bool fill = true)
	{
		var leftBar = Math.Max(0, range.StartBar);
		var endBar = extension == LevelExtension.SessionEnd && range.EndBar >= 0
			? Math.Max(leftBar, range.EndBar)
			: Math.Max(leftBar, rightBar);

		var x1 = container.GetXByBar(leftBar, false);
		var x2 = container.GetXByBar(endBar, false) + (int)container.BarsWidth;

		if (x2 <= x1)
			return;

		var yHigh = container.GetYByPrice(range.High, false);
		var yLow = container.GetYByPrice(range.Low, false);
		var top = Math.Min(yHigh, yLow);
		var height = Math.Max(1, Math.Abs(yLow - yHigh));

		var rectangle = new System.Drawing.Rectangle(x1, top, x2 - x1, height);

		if (fill && options.FillOpacity > 0)
			context.FillRectangle(WithAlpha(color, options.FillOpacity), rectangle);

		context.DrawRectangle(GetPen(WithAlpha(color, 150), options.LineWidth), rectangle);

		DrawLevel(context, chart, container, leftBar, endBar, range.High, name + "H", color, options);
		DrawLevel(context, chart, container, leftBar, endBar, range.Low, name + "L", color, options);

		if (midpoint is { } mid)
			DrawLevel(context, chart, container, leftBar, endBar, mid, name + " MID", color, options);

		if (options.ShowLabels)
		{
			var label = name + " " + DashboardBuilder.Size(range.Size);

			DrawTag(context, x1 + 3, top - (int)(options.LabelFontSize * 1.9f) - 2, label, color, options);
		}
	}

	private void DrawLevel(
		RenderContext context,
		IChart chart,
		IChartContainer container,
		int leftBar,
		int rightBar,
		decimal price,
		string name,
		Color color,
		ChartOptions options,
		float widthScale = 1f)
	{
		var x1 = container.GetXByBar(leftBar, false);
		var x2 = container.GetXByBar(rightBar, false) + (int)container.BarsWidth;
		var y = container.GetYByPrice(price, false);

		if (x2 <= x1)
			return;

		context.DrawLine(GetPen(WithAlpha(color, 190), options.LineWidth * widthScale), x1, y, x2, y);

		if (!options.ShowLabels)
			return;

		var text = name + " " + Price(chart, price);

		DrawTag(context, x2 + 3, y - (int)(options.LabelFontSize * 0.9f), text, color, options);
	}

	private void DrawTag(RenderContext context, int x, int y, string text, Color color, ChartOptions options)
	{
		var font = GetFont(options.LabelFontSize);
		var size = context.MeasureString(text, font);

		if (size.Width <= 0 || size.Height <= 0)
			return;

		var maxX = context.Size.Width - size.Width - 3;

		if (x > maxX)
			x = Math.Max(1, maxX);

		// A label above the top of the panel would be invisible.
		y = Math.Clamp(y, 0, Math.Max(0, context.Size.Height - size.Height - 1));

		var background = new System.Drawing.Rectangle(x - 2, y - 1, size.Width + 4, size.Height + 2);

		context.FillRectangle(options.LabelBackground, background);
		context.DrawString(text, font, Lighten(color), x, y);
	}

	private static int ResolveRightBar(IChartContainer container, LevelExtension extension, int lastBar)
	{
		return extension == LevelExtension.LastVisibleBar
			? Math.Max(0, container.LastVisibleBarNumber)
			: Math.Max(0, lastBar);
	}

	private static string Price(IChart chart, decimal price)
	{
		try
		{
			return chart.GetPriceString(price);
		}
		catch (Exception)
		{
			return DashboardBuilder.Price(price);
		}
	}

	private RenderPen GetPen(Color color, float width)
	{
		var key = new PenKey(color.ToArgb(), (int)Math.Round(width * 100f));

		if (_pens.TryGetValue(key, out var pen))
			return pen;

		pen = new RenderPen(color, width);
		_pens[key] = pen;

		return pen;
	}

	private RenderFont GetFont(float size)
	{
		var key = (int)Math.Round(size * 10f);

		if (_fonts.TryGetValue(key, out var font))
			return font;

		font = new RenderFont("Segoe UI", size);
		_fonts[key] = font;

		return font;
	}

	private static Color WithAlpha(Color color, int alpha) =>
		Color.FromArgb(Math.Clamp(alpha, 0, 255), color.R, color.G, color.B);

	private static Color Lighten(Color color) =>
		Color.FromArgb(
			Math.Min(255, color.R + 70),
			Math.Min(255, color.G + 70),
			Math.Min(255, color.B + 70));
}
