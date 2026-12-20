using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;
using SessionIntelligence.Core;
using Color = System.Drawing.Color;
using FontStyle = System.Drawing.FontStyle;
using Rectangle = System.Drawing.Rectangle;

namespace AIScenarios.Presentation;

/// <summary>
/// Chart layer of AI SCENARIOS: draws one arrow from the last price to every
/// active projection of the linked Core, with its rule id, target and course
/// figure. Only active scenarios are drawn; reached or discarded ones stay in
/// the panel. The panel area is avoided so the arrows never hide its text.
/// </summary>
public sealed class ProjectionOverlay
{
	private const int MaxArrows = 6;
	private const int ArrowLength = 110;

	private static readonly Color Bull = Color.FromArgb(0x20, 0xC9, 0x97);
	private static readonly Color Bear = Color.FromArgb(0xF0, 0x5B, 0x70);
	private static readonly Color Info = Color.FromArgb(0x65, 0x9B, 0xFF);
	private static readonly Color LabelBackground = Color.FromArgb(225, 0x11, 0x15, 0x1D);
	private static readonly Color LabelBorder = Color.FromArgb(255, 0x2A, 0x33, 0x45);
	private static readonly Color LabelText = Color.FromArgb(0xE8, 0xED, 0xF5);

	private readonly Dictionary<int, RenderFont> _fonts = new();
	private readonly Dictionary<PenKey, RenderPen> _pens = new();

	private readonly record struct PenKey(int Argb, int Thickness);

	public void Render(
		RenderContext context,
		IChart chart,
		IReadOnlyList<Projection> projections,
		int lastBar,
		decimal lastClose,
		Rectangle avoid)
	{
		if (projections is null || projections.Count == 0 || lastClose <= 0m)
			return;

		var container = chart?.PriceChartContainer;

		if (container is null)
			return;

		if (lastBar < container.FirstVisibleBarNumber || lastBar > container.LastVisibleBarNumber)
			return;

		var active = projections
			.Where(projection => projection.IsActive && projection.Price > 0m)
			.OrderBy(projection => projection.Tier == ProjectionTier.Primary ? 0 : 1)
			.ThenBy(projection => Math.Abs(projection.Price - lastClose))
			.Take(MaxArrows)
			.ToList();

		if (active.Count == 0)
			return;

		var height = context.Size.Height;
		var width = context.Size.Width;

		if (height <= 0 || width <= 0)
			return;

		var startX = container.GetXByBar(lastBar, false) + (int)container.BarsWidth;
		var startY = Math.Clamp(container.GetYByPrice(lastClose, false), 4, Math.Max(4, height - 4));
		var limitX = !avoid.IsEmpty ? Math.Min(width - 8, avoid.Left - 12) : width - 8;
		var endX = Math.Min(startX + ArrowLength, limitX);

		if (endX - startX < 28)
			return;

		var font = GetFont(8.5f, bold: true);

		foreach (var projection in active)
		{
			var rawY = container.GetYByPrice(projection.Price, false);

			if (rawY < -2000 || rawY > height + 2000)
				continue;

			var endY = Math.Clamp(rawY, 6, Math.Max(6, height - 6));
			var color = ColorOf(projection);
			var pen = GetPen(Color.FromArgb(215, color.R, color.G, color.B), 1.2f);

			DrawDashedLine(context, pen, startX, startY, endX, endY);
			DrawArrowHead(context, pen, startX, startY, endX, endY);

			var text = LabelOf(projection);
			var size = context.MeasureString(text, font);

			if (size.Width <= 0 || size.Height <= 0)
				continue;

			var boxWidth = size.Width + 8;
			var boxHeight = size.Height + 4;
			var boxX = endX + 6;

			if (boxX + boxWidth > width - 4 || (!avoid.IsEmpty && boxX + boxWidth > avoid.Left - 4))
				boxX = Math.Max(2, endX - boxWidth - 6);

			var boxY = Math.Clamp(endY - boxHeight / 2, 2, Math.Max(2, height - boxHeight - 2));
			var box = new Rectangle(boxX, boxY, boxWidth, boxHeight);

			context.FillRectangle(LabelBackground, box);
			context.DrawRectangle(GetPen(LabelBorder, 1f), box);
			context.DrawString(text, font, color, boxX + 4, boxY + 2);
		}
	}

	private static string LabelOf(Projection projection)
	{
		var probability = projection.HasProbability
			? projection.Probability.Replace(" ", string.Empty, StringComparison.Ordinal)
			: string.Empty;
		var head = projection.SourceId + " " + projection.Target;

		return probability.Length > 0 ? head + " " + probability : head;
	}

	private static Color ColorOf(Projection projection)
	{
		if (projection.Tier == ProjectionTier.Secondary)
			return Info;

		return projection.IsUp ? Bull : Bear;
	}

	private static void DrawDashedLine(
		RenderContext context,
		RenderPen pen,
		int x1,
		int y1,
		int x2,
		int y2)
	{
		const int dash = 6;
		const int space = 4;

		var dx = x2 - x1;
		var dy = y2 - y1;
		var length = Math.Sqrt(dx * dx + dy * dy);

		if (length <= 0)
			return;

		var ux = dx / length;
		var uy = dy / length;

		for (var travelled = 0d; travelled < length; travelled += dash + space)
		{
			var from = travelled;
			var to = Math.Min(length, travelled + dash);

			context.DrawLine(
				pen,
				(int)Math.Round(x1 + ux * from),
				(int)Math.Round(y1 + uy * from),
				(int)Math.Round(x1 + ux * to),
				(int)Math.Round(y1 + uy * to));
		}
	}

	private static void DrawArrowHead(
		RenderContext context,
		RenderPen pen,
		int x1,
		int y1,
		int x2,
		int y2)
	{
		const int head = 7;
		const int wing = 4;

		var dx = x2 - x1;
		var dy = y2 - y1;
		var length = Math.Sqrt(dx * dx + dy * dy);

		if (length <= 0)
			return;

		var ux = dx / length;
		var uy = dy / length;
		var bx = x2 - ux * head;
		var by = y2 - uy * head;

		context.DrawLine(pen, x2, y2, (int)Math.Round(bx - uy * wing), (int)Math.Round(by + ux * wing));
		context.DrawLine(pen, x2, y2, (int)Math.Round(bx + uy * wing), (int)Math.Round(by - ux * wing));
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

	private RenderPen GetPen(Color color, float width)
	{
		var key = new PenKey(color.ToArgb(), (int)Math.Round(width * 100f));

		if (_pens.TryGetValue(key, out var pen))
			return pen;

		pen = new RenderPen(color, width);
		_pens[key] = pen;

		return pen;
	}
}
