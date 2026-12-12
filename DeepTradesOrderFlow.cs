using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ATAS.Indicators;
using ATAS.Indicators.Drawing;
using Utils.Common;
using Color = System.Drawing.Color;

namespace DeepTradesOrderFlow;

/// <summary>
/// Deep Trades: finds the big trades of each bar (price levels whose volume is
/// above the average plus a standard deviation multiple), shows their size on the
/// bar, draws a horizontal level from them and paints the bars by delta side.
/// </summary>
[DisplayName("Deep Trades Order Flow")]
[Category("Order Flow")]
[Description("Marks deep trades with size labels and level lines, and paints bars by delta.")]
public class DeepTradesOrderFlow : Indicator
{
	private const int MaxMarksPerBar = 2;
	private const string Tag = "dtf";

	private readonly ValueDataSeries _delta;
	private readonly PaintbarsDataSeries _barColors;
	private readonly Dictionary<int, List<string>> _markLabels = new();
	private readonly Dictionary<int, List<LineTillTouch>> _markLines = new();
	private readonly Dictionary<int, VolumeStats> _barStats = new();

	private Color _askColor = Color.Cyan;
	private Color _bidColor = Color.Magenta;
	private Color _buyBarColor = Color.LimeGreen;
	private Color _sellBarColor = Color.BlueViolet;

	[Display(Name = "Show size text", GroupName = "Plot", Order = 10)]
	public bool ShowText { get; set; } = true;

	[Display(Name = "Draw level lines", GroupName = "Plot", Order = 20)]
	public bool ShowLevels { get; set; } = true;

	[Display(Name = "Level length (bars)", GroupName = "Plot", Order = 30)]
	public int LevelLength { get; set; } = 8;

	[Display(Name = "Text size", GroupName = "Plot", Order = 40)]
	public int TextSize { get; set; } = 12;

	[Display(Name = "Bars for average", GroupName = "Size", Order = 45)]
	public int BarsForAverage { get; set; } = 20;

	[Display(Name = "Standard deviations", GroupName = "Size", Order = 50)]
	public decimal StdDevMultiplier { get; set; } = 2.5m;

	[Display(Name = "Minimum size (lots)", GroupName = "Size", Order = 60)]
	public decimal MinSize { get; set; } = 10m;

	[Display(Name = "Size for full opacity", GroupName = "Size", Order = 70)]
	public decimal MaxSize { get; set; } = 200m;

	[Display(Name = "Minimum opacity", GroupName = "Color", Order = 80)]
	public int MinOpacity { get; set; } = 30;

	[Display(Name = "Maximum opacity", GroupName = "Color", Order = 90)]
	public int MaxOpacity { get; set; } = 100;

	[Display(Name = "Ask (buy) color", GroupName = "Color", Order = 100)]
	public Color AskColor
	{
		get => _askColor;
		set => _askColor = value;
	}

	[Display(Name = "Bid (sell) color", GroupName = "Color", Order = 110)]
	public Color BidColor
	{
		get => _bidColor;
		set => _bidColor = value;
	}

	[Display(Name = "Paint bars by delta", GroupName = "Bars", Order = 120)]
	public bool PaintBars { get; set; } = true;

	[Display(Name = "Buy bar color", GroupName = "Bars", Order = 130)]
	public Color BuyBarColor
	{
		get => _buyBarColor;
		set => _buyBarColor = value;
	}

	[Display(Name = "Sell bar color", GroupName = "Bars", Order = 140)]
	public Color SellBarColor
	{
		get => _sellBarColor;
		set => _sellBarColor = value;
	}

	public DeepTradesOrderFlow()
	{
		_delta = (ValueDataSeries)DataSeries[0];
		_delta.VisualType = VisualMode.Line;
		_delta.Color = Color.Transparent;
		_delta.IsHidden = true;

		_barColors = new PaintbarsDataSeries("Bar colors") { IsHidden = true };
		DataSeries.Add(_barColors);
	}

	protected override void OnCalculate(int bar, decimal value)
	{
		if (bar == 0)
			ResetDrawings();

		var candle = GetCandle(bar);

		_delta[bar] = candle.Delta;

		if (PaintBars)
		{
			_barColors[bar] = candle.Delta > 0 ? _buyBarColor
				: candle.Delta < 0 ? _sellBarColor
				: null;
		}
		else
		{
			_barColors[bar] = null;
		}

		ClearMarks(bar);

		var levels = candle.GetAllPriceLevels()
			.Where(l => l.Volume > 0)
			.OrderBy(l => l.Price)
			.ToList();

		if (levels.Count == 0)
			return;

		_barStats[bar] = VolumeStats.FromLevels(levels);

		var threshold = GetThreshold(levels, bar);

		var marks = levels
			.Where(l => l.Volume >= threshold)
			.OrderByDescending(l => l.Volume)
			.ThenBy(l => l.Price)
			.Take(MaxMarksPerBar)
			.ToList();

		if (marks.Count == 0)
			return;

		var tickSize = GetTickSize(levels);

		foreach (var level in marks)
		{
			var isBuy = level.Ask >= level.Bid;
			var color = WithOpacity(
				isBuy ? _askColor : _bidColor,
				GetOpacity(level.Volume, threshold));

			if (ShowText)
				AddLabel(bar, level.Price, level.Volume, color, tickSize);

			if (ShowLevels)
				AddLevel(bar, level.Price, color);
		}
	}

	private decimal GetThreshold(List<PriceVolumeInfo> levels, int bar)
	{
		// The threshold comes from the levels of several bars, not only the current one,
		// so a big trade inside one bar still stands out against the recent volume.
		var first = Math.Max(0, bar - Math.Max(1, BarsForAverage));
		var stats = VolumeStats.Empty;

		for (var i = first; i < bar; i++)
		{
			if (_barStats.TryGetValue(i, out var barStats))
				stats += barStats;
		}

		if (stats.Count == 0)
			stats = VolumeStats.FromLevels(levels);

		var mean = stats.Mean;
		var std = stats.StdDev;

		var threshold = (decimal)(mean + std * (double)StdDevMultiplier);

		return Math.Max(threshold, MinSize);
	}

	private readonly struct VolumeStats
	{
		public static readonly VolumeStats Empty = new(0d, 0d, 0);

		private readonly double _sum;
		private readonly double _sumSquares;

		private VolumeStats(double sum, double sumSquares, int count)
		{
			_sum = sum;
			_sumSquares = sumSquares;
			Count = count;
		}

		public int Count { get; }

		public double Mean => Count == 0 ? 0d : _sum / Count;

		public double StdDev
		{
			get
			{
				if (Count == 0)
					return 0d;

				var mean = Mean;
				var variance = Math.Max(0d, _sumSquares / Count - mean * mean);

				return Math.Sqrt(variance);
			}
		}

		public static VolumeStats FromLevels(List<PriceVolumeInfo> levels)
		{
			var sum = 0d;
			var sumSquares = 0d;

			foreach (var level in levels)
			{
				var volume = (double)level.Volume;
				sum += volume;
				sumSquares += volume * volume;
			}

			return new VolumeStats(sum, sumSquares, levels.Count);
		}

		public static VolumeStats operator +(VolumeStats a, VolumeStats b) =>
			new(a._sum + b._sum, a._sumSquares + b._sumSquares, a.Count + b.Count);
	}

	private int GetOpacity(decimal volume, decimal threshold)
	{
		var min = Math.Clamp(MinOpacity, 0, 255);
		var max = Math.Clamp(MaxOpacity, 0, 255);

		if (max < min)
			(max, min) = (min, max);

		var span = MaxSize - threshold;

		if (span <= 0)
			return max;

		var ratio = Math.Clamp((double)((volume - threshold) / span), 0.0, 1.0);

		return (int)(min + ratio * (max - min));
	}

	private static Color WithOpacity(Color color, int opacity) =>
		Color.FromArgb(opacity, color);

	private static decimal GetTickSize(List<PriceVolumeInfo> levels)
	{
		var prices = levels
			.Select(l => l.Price)
			.Distinct()
			.OrderBy(p => p)
			.ToList();

		decimal min = 0m;

		for (var i = 1; i < prices.Count; i++)
		{
			var diff = prices[i] - prices[i - 1];

			if (diff > 0 && (min == 0m || diff < min))
				min = diff;
		}

		return min > 0m ? min : 0.01m;
	}

	private void AddLabel(int bar, decimal price, decimal volume, Color color, decimal tickSize)
	{
		var key = $"{Tag}-{bar}-{price}";

		var label = new DrawingText(tickSize)
		{
			Bar = bar,
			TextPrice = price,
			Text = FormatSize(volume),
			Textcolor = color,
			FontSize = Math.Max(1, TextSize),
			IsAbovePrice = false,
			Tag = Tag
		};

		Labels[key] = label;
		GetLabelList(bar).Add(key);
	}

	private void AddLevel(int bar, decimal price, Color color)
	{
		var pen = new UniversalPen(color, 2f);
		var line = new LineTillTouch(bar, price, pen, Math.Max(1, LevelLength));

		HorizontalLinesTillTouch.Add(line);
		GetLineList(bar).Add(line);
	}

	private List<string> GetLabelList(int bar)
	{
		if (!_markLabels.TryGetValue(bar, out var list))
		{
			list = new List<string>();
			_markLabels[bar] = list;
		}

		return list;
	}

	private List<LineTillTouch> GetLineList(int bar)
	{
		if (!_markLines.TryGetValue(bar, out var list))
		{
			list = new List<LineTillTouch>();
			_markLines[bar] = list;
		}

		return list;
	}

	private void ClearMarks(int bar)
	{
		if (_markLabels.TryGetValue(bar, out var keys))
		{
			foreach (var key in keys)
				Labels.Remove(key);

			keys.Clear();
		}

		if (_markLines.TryGetValue(bar, out var lines))
		{
			foreach (var line in lines)
				HorizontalLinesTillTouch.Remove(line);

			lines.Clear();
		}
	}

	private void ResetDrawings()
	{
		Labels.Clear();
		HorizontalLinesTillTouch.Clear();
		_markLabels.Clear();
		_markLines.Clear();
		_barStats.Clear();
	}

	private static string FormatSize(decimal volume) =>
		Math.Round(volume).ToString("0");

	public override string ToString() => "Deep Trades Order Flow";
}
