using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;
using Color = System.Drawing.Color;

namespace DeepTradesOrderFlow;

/// <summary>
/// Deep Trades: finds the big trades of each bar and draws them like the original
/// indicator: a filled dot with the size inside and a short line to the right.
/// </summary>
[DisplayName("Deep Trades")]
[Category("Order Flow")]
[Description("Marks the deep trades of every bar with a dot, its size and a level line.")]
public class DeepTradesOrderFlow : Indicator
{
	private const float MinDotSize = 12f;
	private const float MaxDotSize = 20f;

	private readonly object _sync = new();
	private readonly Dictionary<int, List<DeepTrade>> _marks = new();
	private readonly Dictionary<int, RenderPen> _pens = new();

	private RenderFont _font = new("Segoe UI", 8f);
	private float _fontSize = 8f;

	private Color _askColor = Color.FromArgb(0, 255, 255);
	private Color _bidColor = Color.FromArgb(255, 0, 255);
	private Color _textColor = Color.Black;

	[Display(Name = "Days to load", GroupName = "Data", Order = 10)]
	public int DaysToLoad { get; set; } = 5;

	[Display(Name = "Filter mode", GroupName = "Data", Order = 20)]
	public FilterModes FilterMode { get; set; } = FilterModes.Manual;

	[Display(Name = "Automatic - intensity", GroupName = "Data", Order = 30)]
	public Intensities AutomaticIntensity { get; set; } = Intensities.Low;

	[Display(Name = "Manual - filter min (lots)", GroupName = "Data", Order = 40)]
	public decimal ManualFilterMin { get; set; } = 60m;

	[Display(Name = "Manual - filter max (0 = none)", GroupName = "Data", Order = 50)]
	public decimal ManualFilterMax { get; set; }

	[Display(Name = "Show size text", GroupName = "Plot", Order = 60)]
	public bool ShowText { get; set; } = true;

	[Display(Name = "Text size", GroupName = "Plot", Order = 70)]
	public float TextSize
	{
		get => _fontSize;
		set
		{
			_fontSize = Math.Clamp(value, 5f, 24f);
			_font = new RenderFont("Segoe UI", _fontSize);
		}
	}

	[Display(Name = "Number of bars", GroupName = "Plot", Order = 80)]
	public int LevelBars { get; set; } = 10;

	[Display(Name = "Size for the largest dot", GroupName = "Plot", Order = 90)]
	public decimal MaxSize { get; set; } = 200m;

	[Display(Name = "Opacity", GroupName = "Color", Order = 100)]
	public int Opacity { get; set; } = 100;

	[Display(Name = "Ask (buy) color", GroupName = "Color", Order = 110)]
	public Color AskColor
	{
		get => _askColor;
		set
		{
			_askColor = value;
			_pens.Clear();
		}
	}

	[Display(Name = "Bid (sell) color", GroupName = "Color", Order = 120)]
	public Color BidColor
	{
		get => _bidColor;
		set
		{
			_bidColor = value;
			_pens.Clear();
		}
	}

	[Display(Name = "Text color", GroupName = "Color", Order = 130)]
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

	protected override void OnCalculate(int bar, decimal value)
	{
		if (bar == 0)
		{
			lock (_sync)
				_marks.Clear();
		}

		var candle = GetCandle(bar);
		var levels = candle.GetAllPriceLevels()
			.Where(l => l.Volume > 0 && l.Price > 0)
			.OrderBy(l => l.Price)
			.ToList();

		if (levels.Count == 0)
			return;

		var threshold = GetThreshold(levels);
		var max = ManualFilterMax > 0m ? ManualFilterMax : decimal.MaxValue;

		PriceVolumeInfo? bestBuy = null;
		PriceVolumeInfo? bestSell = null;

		foreach (var level in levels)
		{
			if (level.Ask >= threshold && level.Ask <= max && (bestBuy == null || level.Ask > bestBuy.Ask))
				bestBuy = level;

			if (level.Bid >= threshold && level.Bid <= max && (bestSell == null || level.Bid > bestSell.Bid))
				bestSell = level;
		}

		var marks = new List<DeepTrade>(2);

		if (bestSell != null)
			marks.Add(new DeepTrade(bar, bestSell.Price, bestSell.Bid, false, threshold));

		if (bestBuy != null)
			marks.Add(new DeepTrade(bar, bestBuy.Price, bestBuy.Ask, true, threshold));

		lock (_sync)
		{
			_marks.Remove(bar);

			if (marks.Count > 0)
				_marks[bar] = marks;
		}

		// Nothing else: the drawing happens in OnRender.
	}

	protected override void OnRender(RenderContext context, DrawingLayouts layout)
	{
		var container = ChartInfo.PriceChartContainer;
		if (container == null)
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
					var x = ChartInfo.GetXByBar(bar, true) + barOffset;
					var y = ChartInfo.GetYByPrice(mark.Price, false);

					if (x < -50 || x > context.Size.Width + 50)
						continue;

					var color = WithOpacity(mark.IsBuy ? _askColor : _bidColor, Opacity);
					var pen = GetPen(color);
					var radius = GetRadius(mark);

					if (tailLength > 0)
						context.DrawLine(pen, x + (int)radius, y, x + (int)radius + tailLength, y);

					context.FillEllipse(color, new System.Drawing.Rectangle(
						x - (int)radius, y - (int)radius, (int)(radius * 2), (int)(radius * 2)));

					if (!ShowText)
						continue;

					var text = FormatSize(mark.Size);
					var size = context.MeasureString(text, _font);

					context.DrawString(text, _font, _textColor,
						x - size.Width / 2, y - size.Height / 2);
				}
			}
		}
	}

	private RenderPen GetPen(Color color)
	{
		if (_pens.TryGetValue(color.ToArgb(), out var pen))
			return pen;

		pen = new RenderPen(color, 2f);
		_pens[color.ToArgb()] = pen;

		return pen;
	}

	private float GetRadius(DeepTrade mark)
	{
		var span = (double)(MaxSize - mark.Threshold);

		if (span <= 0)
			return MinDotSize / 2f;

		var ratio = Math.Clamp((double)((mark.Size - mark.Threshold) / (decimal)span), 0.0, 1.0);

		return (float)((MinDotSize + (MaxDotSize - MinDotSize) * ratio) / 2.0);
	}

	private decimal GetThreshold(List<PriceVolumeInfo> levels)
	{
		if (FilterMode == FilterModes.Manual)
			return ManualFilterMin;

		var volumes = levels.Select(l => (double)l.Volume).ToList();
		var mean = volumes.Average();
		var variance = volumes.Sum(v => (v - mean) * (v - mean)) / volumes.Count;
		var std = Math.Sqrt(variance);

		var multiplier = AutomaticIntensity switch
		{
			Intensities.Strong => 2.0,
			Intensities.Medium => 2.5,
			_ => 3.0
		};

		var threshold = (decimal)(mean + std * multiplier);

		return Math.Max(threshold, ManualFilterMin);
	}

	private static Color WithOpacity(Color color, int opacity)
	{
		var alpha = (int)Math.Round(255.0 * Math.Clamp(opacity, 0, 100) / 100.0);

		return Color.FromArgb(alpha, color);
	}

	private static string FormatSize(decimal volume) => Math.Round(volume).ToString("0");

	public override string ToString() => "Deep Trades";

	public enum FilterModes
	{
		[Display(Name = "Manual")]
		Manual,

		[Display(Name = "Automatic")]
		Automatic
	}

	public enum Intensities
	{
		[Display(Name = "Low")]
		Low,

		[Display(Name = "Medium")]
		Medium,

		[Display(Name = "Strong")]
		Strong
	}

	private sealed class DeepTrade
	{
		public DeepTrade(int bar, decimal price, decimal size, bool isBuy, decimal threshold)
		{
			Bar = bar;
			Price = price;
			Size = size;
			IsBuy = isBuy;
			Threshold = threshold;
		}

		public int Bar { get; }
		public decimal Price { get; }
		public decimal Size { get; }
		public bool IsBuy { get; }
		public decimal Threshold { get; }
	}
}
