using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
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
	private const float MinBubbleDiameter = 9f;
	private const float MaxBubbleDiameter = 22f;

	private readonly object _sync = new();
	private readonly Dictionary<int, List<DeepTrade>> _marks = new();
	private readonly Dictionary<int, decimal> _barStrength = new();
	private readonly Dictionary<int, RenderPen> _pens = new();

	private RenderFont _font = new("Segoe UI", 5f);
	private float _fontSize = 5f;

	private Color _askColor = Color.FromArgb(0, 255, 255);
	private Color _bidColor = Color.FromArgb(255, 0, 255);
	private Color _textColor = Color.Black;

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
		}
	}

	[Display(Name = "Bubble padding", GroupName = "Plot", Order = 75)]
	public int BubblePadding { get; set; } = 2;

	[Display(Name = "Number of bars", GroupName = "Plot", Order = 80)]
	public int LevelBars { get; set; } = 10;

	[Display(Name = "Opacity", GroupName = "Color", Order = 90)]
	public int Opacity { get; set; } = 100;

	[Display(Name = "Ask (buy) color", GroupName = "Color", Order = 100)]
	public Color AskColor
	{
		get => _askColor;
		set
		{
			_askColor = value;
			_pens.Clear();
		}
	}

	[Display(Name = "Bid (sell) color", GroupName = "Color", Order = 110)]
	public Color BidColor
	{
		get => _bidColor;
		set
		{
			_bidColor = value;
			_pens.Clear();
		}
	}

	[Display(Name = "Text color", GroupName = "Color", Order = 120)]
	public Color TextColor
	{
		get => _textColor;
		set => _textColor = value;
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
	}

	protected override void OnCalculate(int bar, decimal value)
	{
		if (bar == 0)
		{
			lock (_sync)
			{
				_marks.Clear();
				_barStrength.Clear();
			}
		}

		var candle = GetCandle(bar);
		var levels = candle.GetAllPriceLevels()
			.Where(l => l.Volume > 0 && l.Price > 0)
			.OrderBy(l => l.Price)
			.ToList();

		lock (_sync)
			_marks.Remove(bar);

		if (levels.Count == 0)
			return;

		// The two biggest levels of the bar, one per side.
		var bestBuy = levels.MaxBy(l => l.Ask);
		var bestSell = levels.MaxBy(l => l.Bid);

		var strength = Math.Max(bestBuy?.Ask ?? 0m, bestSell?.Bid ?? 0m);

		lock (_sync)
			_barStrength[bar] = strength;

		var average = levels.Average(l => l.Volume);

		// This bar must be one of the strongest of the recent history.
		if (strength < GetPercentileThreshold(bar))
			return;

		if (strength < MinSize || strength < average * Math.Max(1m, BarDominance))
			return;

		var isBuy = (bestBuy?.Ask ?? 0m) >= (bestSell?.Bid ?? 0m);
		var level = isBuy ? bestBuy : bestSell;

		if (level == null)
			return;

		var mark = new DeepTrade(level.Price, strength, isBuy, GetReference(bar));

		lock (_sync)
			_marks[bar] = new List<DeepTrade>(1) { mark };
	}

	protected override void OnRender(RenderContext context, DrawingLayouts layout)
	{
		var chart = ChartInfo;
		var container = chart?.PriceChartContainer;

		if (chart == null || container == null)
			return;

		var first = container.FirstVisibleBarNumber;
		var last = container.LastVisibleBarNumber;

		if (first < 0 || last < first)
			return;

		var barsWidth = (float)container.BarsWidth;
		var barOffset = (int)(barsWidth / 2f);
		var tailLength = (int)(barsWidth * Math.Max(0, LevelBars));

		lock (_sync)
		{
			for (var bar = Math.Max(0, first); bar <= last; bar++)
			{
				if (!_marks.TryGetValue(bar, out var marks))
					continue;

				foreach (var mark in marks)
				{
					var x = chart.GetXByBar(bar, true) + barOffset;
					var y = chart.GetYByPrice(mark.Price, false);

					if (x < -80 || x > context.Size.Width + 80)
						continue;

					var color = WithOpacity(mark.IsBuy ? _askColor : _bidColor, Opacity);
					var pen = GetPen(color);
					var text = FormatSize(mark.Size);
					var textSize = context.MeasureString(text, _font);

					var diameter = GetBubbleDiameter(mark);

					// The circle must hold the number, or the text spills out.
					if (ShowText)
					{
						var pad = Math.Max(1, BubblePadding) * 2f;
						var needed = Math.Max(textSize.Width, textSize.Height) + pad + 4f;
						diameter = Math.Max(diameter, needed);
					}

					var radius = diameter / 2f;

					if (tailLength > 0)
						context.DrawLine(pen, (int)(x + radius), y, (int)(x + radius) + tailLength, y);

					DrawBubble(context, color, x, y, diameter);

					if (!ShowText)
						continue;

					context.DrawString(text, _font, _textColor,
						(int)Math.Round(x - textSize.Width / 2f),
						(int)Math.Round(y - textSize.Height / 2f));
				}
			}
		}
	}

	/// <summary>
	/// Value used to size the bubble: the size the bar needs to reach to pass the filter.
	/// </summary>
	private decimal GetReference(int bar) => Math.Max(GetPercentileThreshold(bar), MinSize);

	private decimal GetPercentileThreshold(int bar)
	{
		var values = new List<decimal>();
		var start = Math.Max(0, bar - Math.Max(10, LookbackBars));

		lock (_sync)
		{
			for (var i = start; i < bar; i++)
			{
				if (_barStrength.TryGetValue(i, out var value))
					values.Add(value);
			}
		}

		if (values.Count < 10)
			return 0m;

		values.Sort();

		var index = (int)(values.Count * Math.Clamp(Sensitivity, 1, 99) / 100.0);

		return values[Math.Min(index, values.Count - 1)];
	}

	private RenderPen GetPen(Color color)
	{
		if (_pens.TryGetValue(color.ToArgb(), out var pen))
			return pen;

		pen = new RenderPen(color, 2f);
		_pens[color.ToArgb()] = pen;

		return pen;
	}

	/// <summary>
	/// Round bubble: a filled circle with a darker rim.
	/// </summary>
	private static void DrawBubble(RenderContext context, Color color, float centerX, float centerY, float diameter)
	{
		var d = Math.Max(4, (int)Math.Round(diameter));
		var x = (int)Math.Round(centerX - d / 2f);
		var y = (int)Math.Round(centerY - d / 2f);

		var rim = Color.FromArgb(color.A, Math.Max(0, color.R - 70), Math.Max(0, color.G - 70), Math.Max(0, color.B - 70));

		context.FillEllipse(rim, new System.Drawing.Rectangle(x, y, d, d));
		context.FillEllipse(color, new System.Drawing.Rectangle(x + 1, y + 1, Math.Max(1, d - 2), Math.Max(1, d - 2)));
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

	private static string FormatSize(decimal volume) => Math.Round(volume).ToString("0");

	public override string ToString() => "Deep Trades";

	private sealed class DeepTrade
	{
		public DeepTrade(decimal price, decimal size, bool isBuy, decimal reference)
		{
			Price = price;
			Size = size;
			IsBuy = isBuy;
			Reference = reference;
		}

		public decimal Price { get; }
		public decimal Size { get; }
		public bool IsBuy { get; }
		public decimal Reference { get; }
	}
}
