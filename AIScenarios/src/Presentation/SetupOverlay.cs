using System.Globalization;
using ATAS.Indicators;
using AIScenarios.Entries;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;
using Color = System.Drawing.Color;
using FontStyle = System.Drawing.FontStyle;
using Rectangle = System.Drawing.Rectangle;

namespace AIScenarios.Presentation;

/// <summary>
/// Chart layer of AI SCENARIOS: draws the projected entry zone, target and
/// stop of the primary active setup directly on the price chart. It replaces
/// the dashboard-first arrows: the chart shows where the entry is projected,
/// where the Core target is and which observed structural level invalidates
/// the idea. Nothing is drawn before an active Core projection exists, and the
/// optional panel area is avoided.
/// </summary>
public sealed class SetupOverlay
{
	private const int LabelMargin = 2;
	private const int LabelPad = 4;
	private const int LabelGap = 2;

	private static readonly Color Bull = Color.FromArgb(0x20, 0xC9, 0x97);
	private static readonly Color Bear = Color.FromArgb(0xF0, 0x5B, 0x70);
	private static readonly Color RewardFill = Color.FromArgb(22, 0x20, 0xC9, 0x97);
	private static readonly Color RiskFill = Color.FromArgb(22, 0xF0, 0x5B, 0x70);
	private static readonly Color LabelBackground = Color.FromArgb(232, 0x11, 0x15, 0x1D);
	private static readonly Color LabelBorder = Color.FromArgb(255, 0x2A, 0x33, 0x45);

	private readonly Dictionary<int, RenderFont> _fonts = new();
	private readonly Dictionary<PenKey, RenderPen> _pens = new();

	private readonly record struct PenKey(int Argb, int Thickness);

	private sealed record Label(int CenterY, string Text, Color Color)
	{
		public int Top { get; set; }
		public int Width { get; set; }
		public int Height { get; set; }
	}

	public void Render(
		RenderContext context,
		IChart chart,
		TradeSetup? setup,
		int lastBar,
		Rectangle avoid)
	{
		if (setup is null || !setup.IsComplete)
			return;

		var container = chart?.PriceChartContainer;

		if (container is null)
			return;

		if (lastBar < container.FirstVisibleBarNumber || lastBar > container.LastVisibleBarNumber)
			return;

		var height = context.Size.Height;
		var width = context.Size.Width;

		if (height <= 0 || width <= 0)
			return;

		var leftX = container.GetXByBar(lastBar, false) + (int)container.BarsWidth;

		var minY = 4;
		var maxY = Math.Max(minY, height - 4);
		var yEntryLow = ClampY(container.GetYByPrice(setup.EntryZoneLow, false), minY, maxY);
		var yEntryHigh = ClampY(container.GetYByPrice(setup.EntryZoneHigh, false), minY, maxY);
		var yTarget = ClampY(container.GetYByPrice(setup.Target, false), minY, maxY);
		var yStop = ClampY(container.GetYByPrice(setup.Stop, false), minY, maxY);

		if (yEntryLow is null || yEntryHigh is null || yTarget is null || yStop is null)
			return;

		// The entry band stays on the last bars. If it would reach the top or
		// bottom edge it moves to the opposite half so it stays visible, and
		// the labels stay inside the chart. No price is changed.
		var bandHeight = Math.Max(40, Math.Abs(yEntryHigh.Value - yEntryLow.Value) + 36);
		var rightX = !avoid.IsEmpty ? Math.Min(width - 8, avoid.Left - 12) : width - 8;

		if (rightX - leftX < 48)
			return;

		if (yEntryLow.Value < bandHeight || yEntryHigh.Value > maxY - bandHeight)
		{
			leftX += width / 2;
			rightX = width - 8;
		}

		var entryTop = Math.Min(yEntryHigh.Value, yEntryLow.Value);
		var entryBottom = Math.Max(yEntryHigh.Value, yEntryLow.Value);
		var heightEntry = Math.Max(2, entryBottom - entryTop);
		var directionColor = setup.IsLong ? Bull : Bear;

		// Reward and risk areas as soft rectangles so the projection reads quickly.
		if (setup.IsLong)
		{
			FillBetween(context, leftX, rightX, yTarget.Value, entryTop, RewardFill);
			FillBetween(context, leftX, rightX, entryBottom, yStop.Value, RiskFill);
		}
		else
		{
			FillBetween(context, leftX, rightX, entryBottom, yTarget.Value, RewardFill);
			FillBetween(context, leftX, rightX, yStop.Value, entryTop, RiskFill);
		}

		// Entry zone: filled band with a solid border.
		var zone = new Rectangle(leftX, entryTop, Math.Max(1, rightX - leftX), heightEntry);
		context.FillRectangle(Color.FromArgb(58, directionColor.R, directionColor.G, directionColor.B), zone);
		context.DrawRectangle(GetPen(Color.FromArgb(225, directionColor.R, directionColor.G, directionColor.B), 1.2f), zone);

		// Target and stop: dashed horizontal lines.
		var targetPen = GetPen(Color.FromArgb(235, Bull.R, Bull.G, Bull.B), 1.4f);
		var stopPen = GetPen(Color.FromArgb(235, Bear.R, Bear.G, Bear.B), 1.4f);
		DrawDashedLine(context, targetPen, leftX, yTarget.Value, rightX, yTarget.Value);
		DrawDashedLine(context, stopPen, leftX, yStop.Value, rightX, yStop.Value);

		var font = GetFont(7.5f, bold: true);
		var entryMiddle = (entryTop + entryBottom) / 2;

		var labels = new List<Label>
		{
			new(entryMiddle,
				string.Create(CultureInfo.InvariantCulture,
					$"ENTRADA PROYECTADA {setup.DirectionCode} {setup.EntryLevelName} {setup.EntryZoneLow:0.##}–{setup.EntryZoneHigh:0.##}"),
				directionColor),
			new(yTarget.Value,
				string.Create(CultureInfo.InvariantCulture,
					$"OBJETIVO {setup.TargetName} {setup.Target:0.##} ({Signed(setup.Target - setup.Entry)})"),
				Bull),
			new(yStop.Value,
				string.Create(CultureInfo.InvariantCulture,
					$"STOP {setup.StopLevelName} {setup.Stop:0.##} ({Signed(setup.Stop - setup.Entry)})"),
				Bear)
		};

		DrawLabels(context, labels, font, leftX, rightX, minY, maxY);
	}

	private static int? ClampY(int rawY, int minY, int maxY)
	{
		if (rawY < -2000 || rawY > maxY + 2000)
			return null;

		return Math.Clamp(rawY, minY, maxY);
	}

	private static void FillBetween(RenderContext context, int left, int right, int y1, int y2, Color color)
	{
		var top = Math.Min(y1, y2);
		var height = Math.Abs(y2 - y1);

		if (height <= 0 || right <= left)
			return;

		context.FillRectangle(color, new Rectangle(left, top, right - left, height));
	}

	private void DrawLabels(
		RenderContext context,
		List<Label> labels,
		RenderFont font,
		int leftX,
		int rightX,
		int minY,
		int maxY)
	{
		// Measure first.
		foreach (var label in labels)
		{
			var size = context.MeasureString(label.Text, font);

			if (size.Width <= 0 || size.Height <= 0)
				continue;

			label.Width = size.Width + LabelPad * 2;
			label.Height = size.Height + 2;
			label.Top = Math.Clamp(label.CenterY - label.Height / 2, minY, Math.Max(minY, maxY - label.Height));
		}

		// Separate overlapping boxes without moving the projected price lines.
		var ordered = labels.Where(label => label.Width > 0).OrderBy(label => label.Top).ToList();

		for (var i = 1; i < ordered.Count; i++)
		{
			var previous = ordered[i - 1];
			var current = ordered[i];

			if (current.Top < previous.Top + previous.Height + LabelGap)
				current.Top = previous.Top + previous.Height + LabelGap;
		}

		var bottom = ordered.Count > 0 ? ordered[^1].Top + ordered[^1].Height : minY;

		if (bottom > maxY)
		{
			var shift = bottom - maxY;

			foreach (var label in ordered)
				label.Top -= shift;

			for (var i = ordered.Count - 2; i >= 0; i--)
			{
				var next = ordered[i + 1];
				var current = ordered[i];

				if (current.Top + current.Height + LabelGap > next.Top)
					current.Top = next.Top - current.Height - LabelGap;
			}
		}

		foreach (var label in ordered)
		{
			// Anchor the labels to the start of the projection, next to the last
			// bar: the right edge sits under the price scale. Right-align only when
			// the box does not fit there.
			var x = leftX + LabelMargin;

			if (x + label.Width > rightX - LabelMargin)
				x = Math.Max(leftX + LabelMargin, rightX - label.Width - LabelMargin);
			var top = Math.Clamp(label.Top, minY, Math.Max(minY, maxY - label.Height));
			var box = new Rectangle(x, top, label.Width, label.Height);

			context.FillRectangle(LabelBackground, box);
			context.DrawRectangle(GetPen(LabelBorder, 1f), box);
			context.DrawString(label.Text, font, label.Color, x + LabelPad, top + 1);
		}
	}

	private static void DrawDashedLine(
		RenderContext context,
		RenderPen pen,
		int x1,
		int y1,
		int x2,
		int y2)
	{
		const int dash = 7;
		const int space = 4;

		if (x2 < x1)
			(x1, x2) = (x2, x1);

		for (var x = x1; x < x2; x += dash + space)
		{
			var end = Math.Min(x2, x + dash);
			context.DrawLine(pen, x, y1, end, y2);
		}
	}

	private static string Signed(decimal value) =>
		value >= 0m
			? "+" + value.ToString("0.##", CultureInfo.InvariantCulture)
			: value.ToString("0.##", CultureInfo.InvariantCulture);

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
