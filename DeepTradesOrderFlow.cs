using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;
using Color = System.Drawing.Color;

namespace DeepTradesOrderFlow;

/// <summary>
/// Deep Trades: draws the strongest trade of a bar as a round bubble with its size
/// inside and a short line to the right, like the original indicator.
/// </summary>
[DisplayName("Deep Trades")]
[Category("Order Flow")]
[Description("Marks only the strongest deep trade of each bar with a round bubble, its size and a level line.")]
public class DeepTradesOrderFlow : Indicator
{
	private const float MinBubbleDiameter = 13f;
	private const float MaxBubbleDiameter = 17f;
	private const int MinSamples = 10;

	private readonly object _sync = new();
	private readonly Dictionary<int, DeepTrade> _marks = new();
	private readonly Dictionary<int, decimal> _barStrength = new();

	// Marks inside the visible range, copied under the lock so that drawing does
	// not hold it while it measures and paints.
	private readonly List<RenderItem> _visible = new();

	// Two pens at most: one for the buy line and one for the sell line. They are
	// rebuilt only when a color or the opacity changes.
	private RenderPen? _penBuy;
	private RenderPen? _penSell;
	private int _penBuyArgb = int.MinValue;
	private int _penSellArgb = int.MinValue;

	private decimal[] _scratch = Array.Empty<decimal>();

	private RenderFont _font = new("Segoe UI", 6f);
	private float _fontSize = 6f;
	private int _opacity = 100;

	// Colors taken from the Deep Trades chart: green bubble for the buy side and
	// violet bubble for the sell side. The level line has its own color.
	private Color _askColor = Color.FromArgb(26, 140, 20);
	private Color _bidColor = Color.FromArgb(122, 40, 216);
	private Color _lineColorBuy = Color.FromArgb(45, 200, 185);
	private Color _lineColorSell = Color.FromArgb(170, 110, 255);

	[Display(Name = "Sensitivity (percentile)", GroupName = "Filter", Order = 10)]
	public int Sensitivity { get; set; } = 90;

	[Display(Name = "Bars to compare", GroupName = "Filter", Order = 20)]
	public int LookbackBars { get; set; } = 100;

	[Display(Name = "Minimum times the bar average", GroupName = "Filter", Order = 30)]
	public decimal BarDominance { get; set; } = 2m;

	[Display(Name = "Minimum size (lots)", GroupName = "Filter", Order = 40)]
	public decimal MinSize { get; set; } = 60m;

	[Display(Name = "Size for the largest bubble", GroupName = "Filter", Order = 50)]
	public decimal MaxSize { get; set; } = 200m;

	[Display(Name = "Show size text", GroupName = "Plot", Order = 60)]
	public bool ShowText { get; set; } = true;

	[Display(Name = "Text size", GroupName = "Plot", Order = 70)]
	public float TextSize
	{
		get => _fontSize;
		set
		{
			_fontSize = Math.Clamp(value, 3f, 20f);
			_font = new RenderFont("Segoe UI", _fontSize);
			InvalidateMeasuredText();
		}
	}

	[Display(Name = "Bubble padding", GroupName = "Plot", Order = 75)]
	public int BubblePadding { get; set; } = 2;

	[Display(Name = "Number of bars", GroupName = "Plot", Order = 80)]
	public int LevelBars { get; set; } = 6;

	[Display(Name = "Opacity", GroupName = "Color", Order = 90)]
	public int Opacity
	{
		get => _opacity;
		set
		{
			var clamped = Math.Clamp(value, 0, 100);

			if (clamped == _opacity)
				return;

			_opacity = clamped;
			InvalidatePens();
		}
	}

	[Display(Name = "Buy bubble color", GroupName = "Color", Order = 100)]
	public Color AskColor
	{
		get => _askColor;
		set
		{
			_askColor = value;
			InvalidatePens();
		}
	}

	[Display(Name = "Sell bubble color", GroupName = "Color", Order = 110)]
	public Color BidColor
	{
		get => _bidColor;
		set
		{
			_bidColor = value;
			InvalidatePens();
		}
	}

	[Display(Name = "Buy line color", GroupName = "Color", Order = 120)]
	public Color LineColorBuy
	{
		get => _lineColorBuy;
		set
		{
			_lineColorBuy = value;
			InvalidatePens();
		}
	}

	[Display(Name = "Sell line color", GroupName = "Color", Order = 130)]
	public Color LineColorSell
	{
		get => _lineColorSell;
		set
		{
			_lineColorSell = value;
			InvalidatePens();
		}
	}

	public DeepTradesOrderFlow()
	{
		((ValueDataSeries)DataSeries[0]).VisualType = VisualMode.Hide;
		DataSeries[0].IsHidden = true;

		EnableCustomDrawing = true;
		SubscribeToDrawingEvents(DrawingLayouts.Historical | DrawingLayouts.LatestBar | DrawingLayouts.Final);
	}

	protected override void OnInitialize()
	{
		lock (_sync)
		{
			_marks.Clear();
			_barStrength.Clear();
		}

		InvalidatePens();
		InvalidateMeasuredText();
	}

	protected override void OnCalculate(int bar, decimal value)
	{
		// ATAS throws when the index is outside the loaded range, which happens
		// while the chart switches instrument or time frame.
		if (bar < 0 || bar >= CurrentBar)
			return;

		if (bar == 0)
		{
			lock (_sync)
			{
				_marks.Clear();
				_barStrength.Clear();
			}
		}

		IndicatorCandle candle;

		try
		{
			candle = GetCandle(bar);
		}
		catch (Exception)
		{
			lock (_sync)
				_marks.Remove(bar);

			return;
		}

		if (candle is null)
			return;

		var levels = candle.GetAllPriceLevels();

		lock (_sync)
			_marks.Remove(bar);

		if (levels is null)
			return;

		// One pass over the bar: the two strongest sides, the total volume and the
		// level count. No sort, no second pass for the average.
		PriceVolumeInfo? bestBuy = null;
		PriceVolumeInfo? bestSell = null;
		var ask = 0m;
		var bid = 0m;
		var volume = 0m;
		var counted = 0;

		foreach (var priceLevel in levels)
		{
			if (priceLevel.Volume <= 0m || priceLevel.Price <= 0m)
				continue;

			counted++;
			volume += priceLevel.Volume;

			if (priceLevel.Ask > ask)
			{
				ask = priceLevel.Ask;
				bestBuy = priceLevel;
			}

			if (priceLevel.Bid > bid)
			{
				bid = priceLevel.Bid;
				bestSell = priceLevel;
			}
		}

		if (counted == 0)
			return;

		var strength = Math.Max(ask, bid);

		lock (_sync)
			_barStrength[bar] = strength;

		// This bar must be one of the strongest of the recent history. The
		// threshold is computed once and reused to size the bubble.
		var threshold = GetPercentileThreshold(bar);

		if (strength < threshold)
			return;

		var average = volume / counted;

		if (strength < MinSize || strength < average * Math.Max(1m, BarDominance))
			return;

		var isBuy = ask >= bid;
		var chosen = isBuy ? bestBuy : bestSell;

		if (chosen is null)
			return;

		var reference = Math.Max(threshold, MinSize);
		var mark = new DeepTrade(chosen.Price, strength, isBuy, reference, FormatSize(strength));

		lock (_sync)
			_marks[bar] = mark;
	}

	protected override void OnRender(RenderContext context, DrawingLayouts layout)
	{
		var chart = ChartInfo;
		var container = chart?.PriceChartContainer;

		if (chart == null || container == null)
			return;

		var first = Math.Max(0, container.FirstVisibleBarNumber);
		var last = container.LastVisibleBarNumber;

		if (last < first)
			return;

		CopyVisible(first, last);

		var barsWidth = (float)container.BarsWidth;
		var barOffset = (int)(barsWidth / 2f);
		var tailLength = (int)(barsWidth * Math.Max(0, LevelBars));
		var limit = context.Size.Width + 80;

		foreach (var item in _visible)
		{
			var mark = item.Mark;
			var x = chart.GetXByBar(item.Bar, true) + barOffset;

			if (x < -80 || x > limit)
				continue;

			var y = chart.GetYByPrice(mark.Price, false);

			var bubbleColor = WithOpacity(mark.IsBuy ? _askColor : _bidColor, _opacity);
			var pen = GetPen(mark.IsBuy);
			var diameter = GetBubbleDiameter(mark);

			if (ShowText)
				diameter = Math.Max(diameter, NeededDiameter(context, mark, diameter));

			var radius = diameter / 2f;

			if (tailLength > 0)
				context.DrawLine(pen, (int)(x + radius), y, (int)(x + radius) + tailLength, y);

			DrawBubble(context, bubbleColor, x, y, diameter);

			if (!ShowText)
				continue;

			var textSize = mark.Measured;

			context.DrawString(mark.Text, _font, GetTextColor(mark.IsBuy ? _askColor : _bidColor),
				(int)Math.Round(x - textSize.Width / 2f),
				(int)Math.Round(y - textSize.Height / 2f));
		}
	}

	/// <summary>
	/// Copies the marks of the visible bars. Drawing then runs without the lock,
	/// so a live tick never waits for the paint.
	/// </summary>
	private void CopyVisible(int first, int last)
	{
		_visible.Clear();

		lock (_sync)
		{
			for (var bar = first; bar <= last; bar++)
			{
				if (_marks.TryGetValue(bar, out var mark))
					_visible.Add(new RenderItem(bar, mark));
			}
		}
	}

	/// <summary>
	/// The circle must hold the number, or the text spills out. The measured size
	/// is kept on the mark so a scroll does not measure the same text again.
	/// </summary>
	private float NeededDiameter(RenderContext context, DeepTrade mark, float current)
	{
		if (!mark.HasMeasured)
		{
			try
			{
				mark.Measured = context.MeasureString(mark.Text, _font);
				mark.HasMeasured = true;
			}
			catch (Exception)
			{
				return current;
			}
		}

		var pad = Math.Max(1, BubblePadding) * 2f;
		var needed = Math.Max(mark.Measured.Width, mark.Measured.Height) + pad + 4f;

		return Math.Max(current, needed);
	}

	/// <summary>
	/// Percentile of the bar strengths already stored, without sorting the whole
	/// window: a quick-select visits the array once on average.
	/// </summary>
	private decimal GetPercentileThreshold(int bar)
	{
		var lookback = Math.Max(MinSamples, LookbackBars);
		var start = Math.Max(0, bar - lookback);
		var count = 0;

		if (_scratch.Length < lookback)
			_scratch = new decimal[lookback];

		lock (_sync)
		{
			for (var i = start; i < bar; i++)
			{
				if (_barStrength.TryGetValue(i, out var value))
					_scratch[count++] = value;
			}
		}

		if (count < MinSamples)
			return 0m;

		var index = (int)(count * Math.Clamp(Sensitivity, 1, 99) / 100.0);

		return SelectNth(_scratch, count, Math.Clamp(index, 0, count - 1));
	}

	/// <summary>
	/// Returns the value that would sit at <paramref name="n"/> in a sorted array.
	/// </summary>
	private static decimal SelectNth(decimal[] values, int count, int n)
	{
		var left = 0;
		var right = count - 1;

		while (left < right)
		{
			var pivot = values[left + ((right - left) >> 1)];
			var i = left;
			var j = right;

			while (i <= j)
			{
				while (values[i] < pivot)
					i++;

				while (values[j] > pivot)
					j--;

				if (i > j)
					continue;

				(values[i], values[j]) = (values[j], values[i]);
				i++;
				j--;
			}

			if (n <= j)
				right = j;
			else if (n >= i)
				left = i;
			else
				break;
		}

		return values[Math.Clamp(n, 0, count - 1)];
	}

	private RenderPen GetPen(bool isBuy)
	{
		var color = WithOpacity(isBuy ? _lineColorBuy : _lineColorSell, _opacity);
		var argb = color.ToArgb();

		if (isBuy)
		{
			if (_penBuy is not null && _penBuyArgb == argb)
				return _penBuy;

			_penBuy = new RenderPen(color, 2f);
			_penBuyArgb = argb;

			return _penBuy;
		}

		if (_penSell is not null && _penSellArgb == argb)
			return _penSell;

		_penSell = new RenderPen(color, 2f);
		_penSellArgb = argb;

		return _penSell;
	}

	private void InvalidatePens()
	{
		_penBuy = null;
		_penSell = null;
		_penBuyArgb = int.MinValue;
		_penSellArgb = int.MinValue;
	}

	private void InvalidateMeasuredText()
	{
		lock (_sync)
		{
			foreach (var mark in _marks.Values)
				mark.HasMeasured = false;
		}
	}

	/// <summary>
	/// Deep Trades bubble: a plain filled circle, no border, soft edge.
	/// </summary>
	private static void DrawBubble(RenderContext context, Color color, float centerX, float centerY, float diameter)
	{
		var d = Math.Max(4, (int)Math.Round(diameter));
		var x = (int)Math.Round(centerX - d / 2f);
		var y = (int)Math.Round(centerY - d / 2f);

		context.FillEllipse(color, new System.Drawing.Rectangle(x, y, d, d));
	}

	/// <summary>
	/// The number uses a light tone of the bubble color, like in the video.
	/// </summary>
	private static Color GetTextColor(Color color)
	{
		static int Light(int c) => c + (int)((255 - c) * 0.62);

		return Color.FromArgb(Light(color.R), Light(color.G), Light(color.B));
	}

	private float GetBubbleDiameter(DeepTrade mark)
	{
		var span = MaxSize - mark.Reference;

		if (span <= 0m)
			return MinBubbleDiameter;

		var ratio = Math.Clamp((double)((mark.Size - mark.Reference) / span), 0.0, 1.0);

		return (float)(MinBubbleDiameter + (MaxBubbleDiameter - MinBubbleDiameter) * ratio);
	}

	private static Color WithOpacity(Color color, int opacity)
	{
		var alpha = (int)Math.Round(255.0 * Math.Clamp(opacity, 0, 100) / 100.0);

		return Color.FromArgb(alpha, color);
	}

	private static string FormatSize(decimal volume) =>
		Math.Round(volume).ToString("0", CultureInfo.InvariantCulture);

	public override string ToString() => "Deep Trades";

	private readonly struct RenderItem
	{
		public RenderItem(int bar, DeepTrade mark)
		{
			Bar = bar;
			Mark = mark;
		}

		public int Bar { get; }
		public DeepTrade Mark { get; }
	}

	private sealed class DeepTrade
	{
		public DeepTrade(decimal price, decimal size, bool isBuy, decimal reference, string text)
		{
			Price = price;
			Size = size;
			IsBuy = isBuy;
			Reference = reference;
			Text = text;
		}

		public decimal Price { get; }
		public decimal Size { get; }
		public bool IsBuy { get; }
		public decimal Reference { get; }
		public string Text { get; }

		/// <summary>Text size in pixels, kept after the first measure.</summary>
		public System.Drawing.Size Measured { get; set; }

		/// <summary>True when <see cref="Measured"/> holds a real measurement.</summary>
		public bool HasMeasured { get; set; }
	}
}
