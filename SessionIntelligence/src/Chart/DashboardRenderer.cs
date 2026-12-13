using OFT.Rendering.Context;
using OFT.Rendering.Tools;
using SessionIntelligence.Core;
using Color = System.Drawing.Color;
using FontStyle = System.Drawing.FontStyle;

namespace SessionIntelligence.Chart;

/// <summary>
/// Draws the market intelligence dashboard: a dark panel with small text, one
/// section per block. It sizes itself from the text, so nothing overlaps.
/// </summary>
public sealed class DashboardRenderer
{
	private const int Margin = 8;
	private const int Padding = 8;
	private const int ColumnGap = 10;

	private readonly Dictionary<int, RenderFont> _fonts = new();
	private readonly Dictionary<PenKey, RenderPen> _pens = new();

	private readonly record struct PenKey(int Argb, int Thickness);

	public void Render(
		RenderContext context,
		IReadOnlyList<DashboardSection> sections,
		string title,
		DashboardCorner corner,
		float fontSize)
	{
		if (sections is null || sections.Count == 0)
			return;

		var font = GetFont(fontSize, bold: false);
		var titleFont = GetFont(fontSize + 0.5f, bold: true);

		var lineHeight = Math.Max(11, (int)Math.Ceiling(fontSize * 1.85f));
		var gap = Math.Max(4, lineHeight / 3);

		var labelWidth = 0;
		var valueWidth = 0;
		var extraWidth = 0;

		foreach (var section in sections)
		{
			foreach (var row in section.Rows)
			{
				labelWidth = Math.Max(labelWidth, Measure(context, row.Label, font));
				valueWidth = Math.Max(valueWidth, Measure(context, row.Value, font));
				extraWidth = Math.Max(extraWidth, Measure(context, row.Extra, font));
			}
		}

		var titleWidth = Measure(context, title, titleFont);

		var columnsWidth = labelWidth + ColumnGap + valueWidth
			+ (extraWidth > 0 ? ColumnGap + extraWidth : 0);

		var contentWidth = Math.Max(Math.Max(columnsWidth, titleWidth), 150);
		var width = contentWidth + Padding * 2;

		var height = Padding * 2 + lineHeight + gap;

		foreach (var section in sections)
			height += lineHeight + section.Rows.Count * lineHeight + gap;

		width = Math.Min(width, Math.Max(120, context.Size.Width - Margin * 2));
		height = Math.Min(height, Math.Max(80, context.Size.Height - Margin * 2));

		var left = corner is DashboardCorner.TopLeft or DashboardCorner.BottomLeft
			? Margin
			: Math.Max(Margin, context.Size.Width - width - Margin);

		var top = corner is DashboardCorner.TopLeft or DashboardCorner.TopRight
			? Margin
			: Math.Max(Margin, context.Size.Height - height - Margin);

		var panel = new System.Drawing.Rectangle(left, top, width, height);

		context.FillRectangle(Background, panel);
		context.DrawRectangle(GetPen(Border, 1f), panel);

		var y = top + Padding;

		context.DrawString(title, titleFont, TitleColor, left + Padding, y);
		y += lineHeight + gap / 2;

		var valueRight = left + width - Padding - (extraWidth > 0 ? extraWidth + ColumnGap : 0);
		var extraRight = left + width - Padding;

		foreach (var section in sections)
		{
			context.DrawLine(GetPen(Separator, 1f), left + Padding, y - 1, left + width - Padding, y - 1);
			context.DrawString(section.Title, font, SectionColor, left + Padding, y + 1);
			y += lineHeight;

			foreach (var row in section.Rows)
			{
				if (row.Label.Length > 0)
					context.DrawString(row.Label, font, LabelColor, left + Padding, y);

				if (row.Value.Length > 0)
				{
					var size = context.MeasureString(row.Value, font);
					context.DrawString(row.Value, font, ToneColor(row.Tone), valueRight - size.Width, y);
				}

				if (row.Extra.Length > 0)
				{
					var size = context.MeasureString(row.Extra, font);
					context.DrawString(row.Extra, font, ToneColor(row.Tone), extraRight - size.Width, y);
				}

				y += lineHeight;

				if (y > top + height - Padding)
					return;
			}

			y += gap;
		}
	}

	private static int Measure(RenderContext context, string text, RenderFont font)
	{
		if (string.IsNullOrEmpty(text))
			return 0;

		return context.MeasureString(text, font).Width;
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

	private static Color ToneColor(DashboardTone tone) => tone switch
	{
		DashboardTone.Bull => Color.FromArgb(95, 190, 125),
		DashboardTone.Bear => Color.FromArgb(220, 105, 105),
		DashboardTone.Warn => Color.FromArgb(228, 186, 90),
		DashboardTone.Muted => Color.FromArgb(145, 153, 166),
		_ => ValueColor
	};

	private static readonly Color Background = Color.FromArgb(240, 20, 24, 31);
	private static readonly Color Border = Color.FromArgb(90, 62, 70, 84);
	private static readonly Color Separator = Color.FromArgb(60, 62, 70, 84);
	private static readonly Color TitleColor = Color.FromArgb(240, 244, 250);
	private static readonly Color SectionColor = Color.FromArgb(125, 140, 162);
	private static readonly Color LabelColor = Color.FromArgb(150, 158, 170);
	private static readonly Color ValueColor = Color.FromArgb(210, 217, 227);
}
