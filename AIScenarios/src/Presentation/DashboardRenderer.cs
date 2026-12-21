using OFT.Rendering.Context;
using OFT.Rendering.Tools;
using SessionIntelligence.Core;
using Color = System.Drawing.Color;
using FontStyle = System.Drawing.FontStyle;
using Rectangle = System.Drawing.Rectangle;

namespace AIScenarios.Presentation;

/// <summary>
/// Draws the AI SCENARIOS panel: a dark card list with a header strip, one card
/// per module, state badges and probability bars. When the chart is too short,
/// the content clips and scrolls inside the panel with the mouse wheel. Only
/// drawing lives here; the text comes from PanelModel.
/// </summary>
public sealed class DashboardRenderer
{
	private const int Margin = 8;
	private const int PanelPad = 6;
	private const int HeaderPad = 8;
	private const int CardPad = 4;
	private const int ModuleGap = 5;
	private const int RowGap = 1;
	private const int ColumnGap = 10;
	private const int BadgePad = 3;
	private const int BarHeight = 2;
	private const int ScrollBarWidth = 4;
	private const int AccentWidth = 3;

	private readonly Dictionary<int, RenderFont> _fonts = new();
	private readonly Dictionary<PenKey, RenderPen> _pens = new();

	private readonly record struct PenKey(int Argb, int Thickness);

	private int _scroll;
	private int _scrollStep = 32;

	/// <summary>Panel bounds from the last render, used for the mouse wheel hit test.</summary>
	public Rectangle LastPanelBounds { get; private set; }

	/// <summary>Maximum internal scroll in pixels. 0 = everything fits on screen.</summary>
	public int MaxScroll { get; private set; }

	public void ResetScroll()
	{
		_scroll = 0;
		MaxScroll = 0;
	}

	/// <summary>
	/// Scrolls the panel content. Positive wheel delta moves up. Returns false
	/// when the panel has nothing to scroll.
	/// </summary>
	public bool HandleWheel(int delta)
	{
		if (MaxScroll <= 0 || delta == 0)
			return false;

		var step = Math.Max(20, _scrollStep);
		var next = Math.Clamp(_scroll - Math.Sign(delta) * step, 0, MaxScroll);

		if (next != _scroll)
			_scroll = next;

		return true;
	}

	public void Render(
		RenderContext context,
		IReadOnlyList<DashboardSection> sections,
		string title,
		DashboardCorner corner,
		float fontSize)
	{
		if (sections is null || sections.Count == 0)
			return;

		var baseSize = Math.Clamp(fontSize, 6.5f, 16f);
		var body = GetFont(baseSize, bold: false);
		var bodyBold = GetFont(baseSize, bold: true);
		var titleFont = GetFont(baseSize + 1.5f, bold: true);
		var sectionFont = GetFont(baseSize + 0.2f, bold: true);
		var badgeFont = GetFont(Math.Max(6.5f, baseSize - 0.5f), bold: true);
		var noteFont = GetFont(Math.Max(6.5f, baseSize - 1.0f), bold: false);

		var lineHeight = Math.Max(12, (int)Math.Ceiling(baseSize * 1.85f));
		var headerRowHeight = Math.Max(10, lineHeight - 4);
		var barRowExtra = 1 + BarHeight;
		var noteHeight = Math.Max(9, (int)Math.Ceiling(baseSize * 1.25f));
		var titleHeight = context.MeasureString(title, titleFont).Height + HeaderPad * 2;
		var sectionTitleHeight = context.MeasureString("Ag", sectionFont).Height + 3;
		var scrollStep = lineHeight * 3;

		_scrollStep = scrollStep;

		int RowHeight(DashboardRow row)
		{
			if (row.IsHeader)
				return headerRowHeight;

			var height = row.HasBar ? lineHeight + barRowExtra : lineHeight;

			if (row.HasNote)
				height += noteHeight;

			return height;
		}

		// ---- measure columns
		var labelWidth = 0;
		var targetWidth = 0;
		var valueWidth = 0;
		var valueBadgeWidth = 0;
		var extraWidth = 0;
		var badgeWidth = 0;

		foreach (var section in sections)
		{
			foreach (var row in section.Rows)
			{
				labelWidth = Math.Max(labelWidth, Measure(context, row.Label, body));
				targetWidth = Math.Max(targetWidth, Measure(context, row.Target, body));

				if (string.IsNullOrEmpty(row.Value))
				{
				}
				else if (row.ValueIsBadge)
				{
					valueBadgeWidth = Math.Max(valueBadgeWidth,
						Measure(context, row.Value, badgeFont) + BadgePad * 2);
				}
				else
				{
					valueWidth = Math.Max(valueWidth, Measure(context, row.Value, bodyBold));
				}

				extraWidth = Math.Max(extraWidth, Measure(context, row.Extra, body));

				if (!string.IsNullOrEmpty(row.BadgeText))
				{
					badgeWidth = Math.Max(badgeWidth,
						Measure(context, row.BadgeText, badgeFont) + BadgePad * 2);
				}
			}
		}

		var valueColumn = Math.Max(valueWidth, valueBadgeWidth);
		var titleWidth = Measure(context, title, titleFont) + AccentWidth + 6;

		var columnsWidth = labelWidth
			+ (targetWidth > 0 ? ColumnGap + targetWidth : 0)
			+ (valueColumn > 0 ? ColumnGap + valueColumn : 0)
			+ (extraWidth > 0 ? ColumnGap + extraWidth : 0)
			+ (badgeWidth > 0 ? ColumnGap + badgeWidth : 0);

		var contentWidth = Math.Max(Math.Max(columnsWidth, titleWidth), 220);
		var chrome = (PanelPad + CardPad) * 2;
		var maxWidth = Math.Max(160, context.Size.Width - Margin * 2);
		var width = Math.Min(contentWidth + chrome, maxWidth);

		var sectionHeights = new int[sections.Count];
		var contentHeight = 0;

		for (var i = 0; i < sections.Count; i++)
		{
			var sectionHeight = CardPad * 2 + sectionTitleHeight;

			foreach (var row in sections[i].Rows)
				sectionHeight += RowHeight(row) + RowGap;

			sectionHeight -= RowGap;
			sectionHeights[i] = sectionHeight;
			contentHeight += sectionHeight + (i < sections.Count - 1 ? ModuleGap : 0);
		}

		// The header strip sits inside the panel and does not scroll.
		var headerHeight = titleHeight;
		var maxHeight = Math.Max(120, context.Size.Height - Margin * 2);
		var totalHeight = PanelPad * 2 + headerHeight + contentHeight;
		var height = Math.Min(totalHeight, maxHeight);
		var viewportHeight = Math.Max(0, height - PanelPad * 2 - headerHeight);

		MaxScroll = Math.Max(0, contentHeight - viewportHeight);
		_scroll = Math.Clamp(_scroll, 0, MaxScroll);

		var left = corner is DashboardCorner.TopLeft or DashboardCorner.BottomLeft
			? Margin
			: Math.Max(Margin, context.Size.Width - width - Margin);

		var top = corner is DashboardCorner.TopLeft or DashboardCorner.TopRight
			? Margin
			: Math.Max(Margin, context.Size.Height - height - Margin);

		var panel = new Rectangle(left, top, width, height);
		LastPanelBounds = panel;

		context.FillRectangle(PanelBackground, panel);
		context.DrawRectangle(GetPen(PanelBorder, 1f), panel);

		// Header strip: accent bar plus title.
		var header = new Rectangle(left + 1, top + 1, width - 2, headerHeight);
		context.FillRectangle(HeaderBackground, header);
		context.FillRectangle(Accent, new Rectangle(left + 1, top + 1, AccentWidth, headerHeight));
		context.DrawString(title, titleFont, TextPrimary, left + PanelPad + AccentWidth + 4, top + PanelPad);

		var contentLeft = left + PanelPad + CardPad;
		var contentRight = left + width - PanelPad - CardPad;
		var availableWidth = Math.Max(60, contentRight - contentLeft);

		var fixedColumns = (targetWidth > 0 ? ColumnGap + targetWidth : 0)
			+ (valueColumn > 0 ? ColumnGap + valueColumn : 0)
			+ (extraWidth > 0 ? ColumnGap + extraWidth : 0)
			+ (badgeWidth > 0 ? ColumnGap + badgeWidth : 0);
		var labelMaxWidth = Math.Max(40, availableWidth - fixedColumns);

		var badgeRight = contentRight;
		var extraRight = contentRight - (badgeWidth > 0 ? badgeWidth + ColumnGap : 0);
		var valueRight = extraRight - (extraWidth > 0 ? extraWidth + ColumnGap : 0);
		var targetRight = valueRight - (valueColumn > 0 ? valueColumn + ColumnGap : 0);

		var contentTop = top + PanelPad + headerHeight;
		var contentBottom = top + height - PanelPad;
		var viewport = new Rectangle(
			left + PanelPad,
			contentTop,
			width - PanelPad * 2,
			Math.Max(0, contentBottom - contentTop));

		if (viewport.Height > 0)
		{
			context.SetClip(viewport);

			var y = contentTop - _scroll;

			for (var i = 0; i < sections.Count; i++)
			{
				var cardHeight = sectionHeights[i];

				if (y >= contentBottom)
					break;

				if (y + cardHeight > contentTop)
				{
					var card = new Rectangle(left + PanelPad, y, width - PanelPad * 2, cardHeight);

					context.FillRectangle(CardBackground, card);
					context.DrawRectangle(GetPen(CardBorder, 1f), card);

					var rowY = y + CardPad;

					context.DrawString(sections[i].Title, sectionFont, SectionColor, contentLeft, rowY);
					rowY += sectionTitleHeight;

					foreach (var row in sections[i].Rows)
					{
						var rowHeight = RowHeight(row);

						if (rowY + rowHeight > card.Bottom - CardPad + 1)
							break;

						if (rowY + rowHeight > contentTop && rowY < contentBottom)
						{
							DrawRow(
								context,
								row,
								rowY,
								rowHeight,
								lineHeight,
								noteHeight,
								contentLeft,
								contentRight,
								targetRight,
								valueRight,
								extraRight,
								badgeRight,
								labelMaxWidth,
								availableWidth,
								body,
								bodyBold,
								badgeFont,
								noteFont);
						}

						rowY += rowHeight + RowGap;
					}
				}

				y += cardHeight + ModuleGap;
			}

			context.ResetClip();
		}

		if (MaxScroll > 0)
			DrawScrollBar(context, left + width - PanelPad - 1, contentTop, contentBottom, viewportHeight, contentHeight);
	}

	private void DrawScrollBar(
		RenderContext context,
		int right,
		int top,
		int bottom,
		int viewportHeight,
		int contentHeight)
	{
		var trackHeight = Math.Max(1, bottom - top);
		var track = new Rectangle(right - ScrollBarWidth, top, ScrollBarWidth, trackHeight);

		context.FillRectangle(BarTrack, track);

		var thumbHeight = Math.Max(18, (int)Math.Round(trackHeight * (double)viewportHeight / Math.Max(1, contentHeight)));
		thumbHeight = Math.Min(trackHeight, thumbHeight);

		var travel = Math.Max(0, trackHeight - thumbHeight);
		var thumbTop = top + (MaxScroll > 0 ? (int)Math.Round(travel * (double)_scroll / MaxScroll) : 0);
		var thumb = new Rectangle(right - ScrollBarWidth, thumbTop, ScrollBarWidth, thumbHeight);

		context.FillRectangle(ScrollThumb, thumb);
	}

	private void DrawRow(
		RenderContext context,
		DashboardRow row,
		int rowY,
		int rowHeight,
		int lineHeight,
		int noteHeight,
		int contentLeft,
		int contentRight,
		int targetRight,
		int valueRight,
		int extraRight,
		int badgeRight,
		int labelMaxWidth,
		int noteMaxWidth,
		RenderFont body,
		RenderFont bodyBold,
		RenderFont badgeFont,
		RenderFont noteFont)
	{
		var label = Fit(context, row.Label, body, labelMaxWidth);
		var target = Fit(context, row.Target, body, labelMaxWidth);

		if (row.IsHeader)
		{
			if (label.Length > 0)
				context.DrawString(label, bodyBold, HeaderColor, contentLeft, rowY);

			DrawRight(context, target, body, HeaderColor, targetRight, rowY);
			DrawRight(context, row.Value, body, HeaderColor, valueRight, rowY);
			DrawRight(context, row.Extra, body, HeaderColor, extraRight, rowY);

			return;
		}

		if (label.Length > 0)
			context.DrawString(label, body, LabelColor, contentLeft, rowY);

		if (row.HasNote)
		{
			// The note sits on its own line under the label columns, so it can
			// use the full card width and show the rule reasons without cutting.
			var note = Fit(context, row.Note, noteFont, noteMaxWidth);
			context.DrawString(note, noteFont, TextSecondary, contentLeft, rowY + lineHeight - 1);
		}

		if (target.Length > 0)
			DrawRight(context, target, body, TextSecondary, targetRight, rowY);

		if (row.Value.Length > 0)
		{
			if (row.ValueIsBadge)
				DrawBadge(context, row.Value, badgeFont, row.Tone, valueRight, rowY, lineHeight, rightAligned: true);
			else
				DrawRight(context, row.Value, bodyBold, ToneColor(row.Tone), valueRight, rowY);
		}

		if (row.Extra.Length > 0)
		{
			var color = row.Tone == DashboardTone.Normal ? TextSecondary : ToneColor(row.Tone);
			DrawRight(context, row.Extra, body, color, extraRight, rowY);
		}

		if (row.BadgeText.Length > 0)
			DrawBadge(context, row.BadgeText, badgeFont, row.BadgeTone, badgeRight, rowY, lineHeight, rightAligned: true);

		if (!row.HasBar)
			return;

		var barTop = rowY + lineHeight + (row.HasNote ? noteHeight : 0) + 1;
		var barWidth = Math.Max(1, contentRight - contentLeft);
		var track = new Rectangle(contentLeft, barTop, barWidth, BarHeight);

		context.FillRectangle(BarTrack, track);

		var from = Math.Clamp(row.BarFrom ?? 0d, 0d, 1d);
		var to = Math.Clamp(row.BarTo ?? 0d, 0d, 1d);
		var barColor = ToneColor(row.Tone);

		if (to <= 0d)
			return;

		if (from > 0d && to > from)
		{
			// Range figure such as 64-70 %: soft bar to the top, solid band to the bottom.
			var full = Math.Max(1, (int)Math.Round(barWidth * to));
			context.FillRectangle(WithAlpha(barColor, 80), new Rectangle(contentLeft, barTop, full, BarHeight));

			var bandStart = (int)Math.Round(barWidth * from);
			var bandWidth = Math.Max(1, full - bandStart);
			context.FillRectangle(WithAlpha(barColor, 235), new Rectangle(contentLeft + bandStart, barTop, bandWidth, BarHeight));

			return;
		}

		var width = Math.Max(1, (int)Math.Round(barWidth * to));
		context.FillRectangle(WithAlpha(barColor, 220), new Rectangle(contentLeft, barTop, width, BarHeight));
	}

	private void DrawBadge(
		RenderContext context,
		string text,
		RenderFont font,
		DashboardTone tone,
		int right,
		int rowY,
		int lineHeight,
		bool rightAligned)
	{
		var size = context.MeasureString(text, font);

		if (size.Width <= 0 || size.Height <= 0)
			return;

		var badgeWidth = size.Width + BadgePad * 2;
		var badgeHeight = Math.Max(size.Height + 1, lineHeight - 6);
		var x = rightAligned ? right - badgeWidth : right;
		var y = rowY + Math.Max(0, (lineHeight - badgeHeight) / 2);
		var rect = new Rectangle(x, y, badgeWidth, badgeHeight);
		var color = ToneColor(tone);

		context.FillRectangle(WithAlpha(color, 30), rect);
		context.DrawRectangle(GetPen(WithAlpha(color, 100), 1f), rect);
		context.DrawString(text, font, color, x + BadgePad, y + Math.Max(0, (badgeHeight - size.Height) / 2));
	}

	private static void DrawRight(
		RenderContext context,
		string text,
		RenderFont font,
		Color color,
		int right,
		int y)
	{
		if (text.Length == 0)
			return;

		var size = context.MeasureString(text, font);

		if (size.Width <= 0)
			return;

		context.DrawString(text, font, color, right - size.Width, y);
	}

	private static string Fit(RenderContext context, string text, RenderFont font, int maxWidth)
	{
		if (string.IsNullOrEmpty(text) || maxWidth <= 0)
			return text;

		if (context.MeasureString(text, font).Width <= maxWidth)
			return text;

		var trimmed = text;

		while (trimmed.Length > 1
			&& context.MeasureString(trimmed + "…", font).Width > maxWidth)
		{
			trimmed = trimmed[..^1];
		}

		return trimmed + "…";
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

	private static Color WithAlpha(Color color, int alpha) =>
		Color.FromArgb(Math.Clamp(alpha, 0, 255), color.R, color.G, color.B);

	private static Color ToneColor(DashboardTone tone) => tone switch
	{
		DashboardTone.Bull => Bull,
		DashboardTone.Bear => Bear,
		DashboardTone.Warn => Warn,
		DashboardTone.Info => Info,
		DashboardTone.Muted => TextSecondary,
		_ => TextPrimary
	};

	// Same dark, sober, semantic palette as the project docs.
	private static readonly Color PanelBackground = Color.FromArgb(247, 0x11, 0x15, 0x1D);
	private static readonly Color HeaderBackground = Color.FromArgb(250, 0x15, 0x1C, 0x29);
	private static readonly Color CardBackground = Color.FromArgb(238, 0x19, 0x1F, 0x2B);
	private static readonly Color PanelBorder = Color.FromArgb(255, 0x2A, 0x33, 0x45);
	private static readonly Color CardBorder = Color.FromArgb(255, 0x22, 0x2A, 0x3A);
	private static readonly Color BarTrack = Color.FromArgb(255, 0x23, 0x2B, 0x3A);
	private static readonly Color ScrollThumb = Color.FromArgb(180, 0x65, 0x9B, 0xFF);
	private static readonly Color Accent = Color.FromArgb(255, 0x65, 0x9B, 0xFF);
	private static readonly Color TextPrimary = Color.FromArgb(0xE8, 0xED, 0xF5);
	private static readonly Color TextSecondary = Color.FromArgb(0x87, 0x92, 0xA5);
	private static readonly Color HeaderColor = Color.FromArgb(0x87, 0x92, 0xA5);
	private static readonly Color SectionColor = Color.FromArgb(0x65, 0x9B, 0xFF);
	private static readonly Color LabelColor = Color.FromArgb(0xA7, 0xB2, 0xC4);
	private static readonly Color Bull = Color.FromArgb(0x20, 0xC9, 0x97);
	private static readonly Color Bear = Color.FromArgb(0xF0, 0x5B, 0x70);
	private static readonly Color Warn = Color.FromArgb(0xE5, 0xB8, 0x5C);
	private static readonly Color Info = Color.FromArgb(0x65, 0x9B, 0xFF);
}
