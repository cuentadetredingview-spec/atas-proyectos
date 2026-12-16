using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;
using SessionIntelligence.Core;
using Color = System.Drawing.Color;
using FontStyle = System.Drawing.FontStyle;
using Rectangle = System.Drawing.Rectangle;

namespace SessionIntelligence.Chart;

/// <summary>
/// Draws the session ranges as light rectangles, thin level lines, projected
/// targets and one label column on the right. Level prices are never moved:
/// only their labels are arranged to avoid overlap.
/// </summary>
public sealed class ChartProjection
{
	private readonly Dictionary<PenKey, RenderPen> _pens = new();
	private readonly Dictionary<int, RenderFont> _fonts = new();
	private readonly List<LabelCandidate> _labels = new();
	private readonly HashSet<decimal> _labelPrices = new();

	private readonly record struct PenKey(int Argb, int Thickness);

	private sealed class LabelCandidate
	{
		public LabelCandidate(decimal price, string text, Color color, int priority)
		{
			Price = price;
			Text = text;
			Color = color;
			Priority = priority;
		}

		public decimal Price { get; }
		public string Text { get; }
		public Color Color { get; }
		public int Priority { get; }
	}

	public void Render(
		RenderContext context,
		IChart chart,
		SessionSnapshot snapshot,
		ChartOptions options,
		LevelExtension extension,
		IReadOnlyList<TargetLevel>? targets = null,
		IReadOnlyList<Projection>? projections = null)
	{
		var container = chart.PriceChartContainer;

		if (container is null)
			return;

		_labels.Clear();
		_labelPrices.Clear();

		var rightBar = ResolveRightBar(container, extension, snapshot.LastBarIndex);
		var shownProjections = options.ShowProjections && projections is { Count: > 0 }
			? projections
			: null;

		// Projection labels are reserved first: a level at the same price does not
		// repeat its label, and the projection line carries the probability.
		if (shownProjections is not null && options.ShowLabels)
		{
			foreach (var projection in shownProjections)
			{
				AddLabel(
					projection.Price,
					ProjectionLabel(chart, projection),
					ProjectionColor(options, projection),
					projection.Tier == ProjectionTier.Primary ? 0 : 1);
			}
		}

		if (options.ShowOvernight && snapshot.Overnight.IsFormed)
		{
			DrawRange(context, chart, container, snapshot.Overnight, options.OvernightColor, "OVN", "ONH", "ONL",
				options.ShowMidpoints ? snapshot.OvernightMidpoint : null, options, rightBar, extension);
		}

		if (options.ShowInitialBalance && snapshot.InitialBalance.IsFormed)
		{
			DrawRange(context, chart, container, snapshot.InitialBalance, options.InitialBalanceColor, "IB", "IBH", "IBL",
				options.ShowMidpoints ? snapshot.InitialBalanceMidpoint : null, options, rightBar, extension);
		}

		if (options.ShowOpeningRange && snapshot.OpeningRange.IsFormed)
		{
			// No fill: the ORB sits inside the IB and must not hide it.
			DrawRange(context, chart, container, snapshot.OpeningRange, options.OpeningRangeColor, "ORB", "ORBH", "ORBL",
				options.ShowMidpoints ? snapshot.OpeningRangeMidpoint : null, options, rightBar, extension, fill: false);
		}

		if (options.ShowPreviousRth && snapshot.PreviousRth.IsFormed)
			DrawPrevious(context, chart, container, snapshot, options, rightBar);

		if (options.ShowValueArea)
			DrawValueArea(context, chart, container, snapshot, options, rightBar);

		if (options.ShowGap)
			DrawGap(context, chart, container, snapshot, options, rightBar);

		if (options.ShowTargets)
			DrawTargets(context, chart, container, snapshot, options, rightBar, targets, shownProjections);

		if (shownProjections is not null)
		{
			foreach (var projection in shownProjections)
				DrawProjection(context, chart, container, snapshot, options, rightBar, projection);
		}

		if (options.ShowLabels)
			DrawLabelColumn(context, chart, container, rightBar, options);
	}

	// ------------------------------------------------------------ projection

	private void DrawProjection(
		RenderContext context,
		IChart chart,
		IChartContainer container,
		SessionSnapshot snapshot,
		ChartOptions options,
		int rightBar,
		Projection projection)
	{
		var startBar = Math.Clamp(projection.ActivationBar, 0, Math.Max(0, rightBar));
		var x1 = container.GetXByBar(startBar, false);
		var x2 = container.GetXByBar(rightBar, false) + (int)container.BarsWidth;

		if (x2 <= x1)
			return;

		var y = container.GetYByPrice(projection.Price, false);
		var color = ProjectionColor(options, projection);
		var alpha = projection.IsReached ? 110 : 215;
		var width = options.LineWidth * (projection.Tier == ProjectionTier.Primary ? 1.15f : 0.95f);
		var pen = GetPen(WithAlpha(color, alpha), width);

		if (projection.Tier == ProjectionTier.Primary)
			context.DrawLine(pen, x1, y, x2, y);
		else
			DrawDashedLine(context, pen, x1, y, x2, y);
	}

	private static void DrawDashedLine(
		RenderContext context,
		RenderPen pen,
		int x1,
		int y,
		int x2,
		int y2)
	{
		const int dash = 6;
		const int space = 4;

		if (x2 < x1)
			(x1, x2) = (x2, x1);

		for (var x = x1; x < x2; x += dash + space)
		{
			var end = Math.Min(x2, x + dash);

			context.DrawLine(pen, x, y, end, y2);
		}
	}

	private static string ProjectionLabel(IChart chart, Projection projection)
	{
		var text = projection.Event + " → " + projection.Target;

		if (projection.HasProbability)
			text += " " + projection.Probability.Replace(" ", string.Empty, StringComparison.Ordinal);

		text += " " + Price(chart, projection.Price);

		if (projection.IsReached)
			text += " · ALC";

		return text;
	}

	private static Color ProjectionColor(ChartOptions options, Projection projection) =>
		projection.Tier == ProjectionTier.Secondary
			? options.ProjectionSecondaryColor
			: projection.IsUp ? options.ProjectionBullColor : options.ProjectionBearColor;

	// ------------------------------------------------------------ label column

	private void DrawLabelColumn(
		RenderContext context,
		IChart chart,
		IChartContainer container,
		int rightBar,
		ChartOptions options)
	{
		if (_labels.Count == 0)
			return;

		var font = GetFont(options.LabelFontSize, bold: false);
		var boldFont = GetFont(options.LabelFontSize, bold: true);

		var items = new List<(LabelCandidate Label, int RealY, int Width, int Height, RenderFont Font)>();

		foreach (var label in _labels)
		{
			var y = container.GetYByPrice(label.Price, false);

			if (y < -20 || y > context.Size.Height + 20)
				continue;

			var labelFont = label.Priority == 0 ? boldFont : font;
			var size = context.MeasureString(label.Text, labelFont);

			if (size.Width <= 0 || size.Height <= 0)
				continue;

			items.Add((label, y, size.Width + 6, size.Height + 2, labelFont));
		}

		if (items.Count == 0)
			return;

		items.Sort((left, right) =>
		{
			var byY = left.RealY.CompareTo(right.RealY);

			if (byY != 0)
				return byY;

			var byPriority = left.Label.Priority.CompareTo(right.Label.Priority);

			return byPriority != 0 ? byPriority : right.Label.Price.CompareTo(left.Label.Price);
		});

		var centers = new int[items.Count];
		var heights = new int[items.Count];

		for (var i = 0; i < items.Count; i++)
		{
			centers[i] = items[i].RealY;
			heights[i] = items[i].Height;
		}

		var tops = LabelLayout.Arrange(centers, heights, 2, Math.Max(4, context.Size.Height - 3), gap: 2);

		var maxWidth = items.Max(item => item.Width);
		var lineEnd = container.GetXByBar(rightBar, false) + (int)container.BarsWidth;
		var columnX = Math.Clamp(lineEnd + 5, 2, Math.Max(2, context.Size.Width - maxWidth - 4));

		for (var i = 0; i < items.Count; i++)
		{
			var item = items[i];
			var textY = tops[i];
			var rect = new Rectangle(columnX, textY, item.Width, item.Height);
			var color = item.Label.Color;

			context.FillRectangle(options.LabelBackground, rect);

			// Small color bar on the left: the label keeps its line color even when
			// the layout moves it away from the level.
			var accent = new Rectangle(columnX, textY, 2, item.Height);
			context.FillRectangle(WithAlpha(color, 220), accent);

			context.DrawString(item.Label.Text, item.Font, color, columnX + 4, textY + 1);
		}
	}

	private void AddLabel(decimal price, string text, Color color, int priority)
	{
		if (price <= 0m || _labelPrices.Contains(price))
			return;

		_labelPrices.Add(price);
		_labels.Add(new LabelCandidate(price, text, color, priority));
	}

	// ------------------------------------------------------------ value area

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

			DrawLevel(context, chart, container, leftBar, rightBar, snapshot.RthValueAreaHigh!.Value, "VAH",
				options.ValueAreaColor, options, secondary: true);
			DrawLevel(context, chart, container, leftBar, rightBar, snapshot.RthValueAreaLow!.Value, "VAL",
				options.ValueAreaColor, options, secondary: true);
			DrawLevel(context, chart, container, leftBar, rightBar, snapshot.RthPoc!.Value, "POC",
				options.ValueAreaColor, options, 1.6f, secondary: true);
		}

		if (snapshot.Poc is { } overnightPoc && snapshot.Overnight.IsFormed)
		{
			var leftBar = Math.Max(0, snapshot.Overnight.StartBar);

			DrawLevel(context, chart, container, leftBar, rightBar, overnightPoc, "POC OVN",
				options.ValueAreaColor, options, 1.3f, secondary: true);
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

			context.FillRectangle(WithAlpha(options.GapColor, 10), new Rectangle(x1, top, x2 - x1, height));
		}

		DrawLevel(
			context,
			chart,
			container,
			leftBar,
			rightBar,
			snapshot.Gap.HalfGap,
			"HALF GAP",
			options.GapColor,
			options,
			1.1f,
			secondary: true);
	}

	private void DrawTargets(
		RenderContext context,
		IChart chart,
		IChartContainer container,
		SessionSnapshot snapshot,
		ChartOptions options,
		int rightBar,
		IReadOnlyList<TargetLevel>? targets,
		IReadOnlyList<Projection>? projections)
	{
		if (targets is null || targets.Count == 0)
			return;

		var leftBar = Math.Max(0, snapshot.Rth.IsFormed ? snapshot.Rth.StartBar : container.FirstVisibleBarNumber);

		foreach (var target in targets)
		{
			// A projected price is drawn by its projection, not twice.
			if (projections is not null && projections.Any(projection => projection.Price == target.Price))
				continue;

			var color = target.State == TargetState.Reached ? options.TargetReachedColor : options.TargetColor;

			DrawLevel(context, chart, container, leftBar, rightBar, target.Price, target.Name, color, options,
				1.05f, secondary: true);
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
		string highName,
		string lowName,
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

		var rectangle = new Rectangle(x1, top, x2 - x1, height);

		if (fill && options.FillOpacity > 0)
			context.FillRectangle(WithAlpha(color, options.FillOpacity), rectangle);

		context.DrawRectangle(GetPen(WithAlpha(color, 120), options.LineWidth), rectangle);

		DrawLevel(context, chart, container, leftBar, endBar, range.High, highName, color, options);
		DrawLevel(context, chart, container, leftBar, endBar, range.Low, lowName, color, options);

		if (midpoint is { } mid)
			DrawLevel(context, chart, container, leftBar, endBar, mid, name + " MID", color, options, 0.9f, secondary: true);

		if (options.ShowLabels)
		{
			var label = name + " · " + DashboardBuilder.Size(range.Size);

			DrawRangeTag(context, x1 + 3, top - (int)(options.LabelFontSize * 1.8f) - 2, label, color, options);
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
		float widthScale = 1f,
		bool secondary = false)
	{
		var x1 = container.GetXByBar(leftBar, false);
		var x2 = container.GetXByBar(rightBar, false) + (int)container.BarsWidth;

		if (x2 <= x1)
			return;

		var y = container.GetYByPrice(price, false);
		var alpha = secondary ? 120 : 190;
		var width = options.LineWidth * widthScale * (secondary ? 0.85f : 1f);

		context.DrawLine(GetPen(WithAlpha(color, alpha), width), x1, y, x2, y);

		if (!options.ShowLabels)
			return;

		AddLabel(price, name + " " + Price(chart, price), color, secondary ? 1 : 0);
	}

	private void DrawRangeTag(RenderContext context, int x, int y, string text, Color color, ChartOptions options)
	{
		var font = GetFont(options.LabelFontSize, bold: false);
		var size = context.MeasureString(text, font);

		if (size.Width <= 0 || size.Height <= 0)
			return;

		y = Math.Clamp(y, 0, Math.Max(0, context.Size.Height - size.Height - 3));

		var rect = new Rectangle(x, y, size.Width + 4, size.Height + 2);

		context.FillRectangle(WithAlpha(options.LabelBackground, 180), rect);
		context.FillRectangle(WithAlpha(color, 180), new Rectangle(x, y, 2, rect.Height));
		context.DrawString(text, font, color, x + 4, y + 1);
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

	private RenderFont GetFont(float size, bool bold)
	{
		var key = (int)Math.Round(size * 10f) + (bold ? 1000 : 0);

		if (_fonts.TryGetValue(key, out var font))
			return font;

		font = bold
			? new RenderFont("Segoe UI", size, FontStyle.Bold)
			: new RenderFont("Segoe UI", size);

		_fonts[key] = font;

		return font;
	}

	private static Color WithAlpha(Color color, int alpha) =>
		Color.FromArgb(Math.Clamp(alpha, 0, 255), color.R, color.G, color.B);
}
