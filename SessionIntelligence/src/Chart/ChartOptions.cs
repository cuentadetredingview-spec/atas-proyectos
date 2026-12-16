using Color = System.Drawing.Color;

namespace SessionIntelligence.Chart;

/// <summary>Everything the chart projection draws, as the user configured it.</summary>
public sealed class ChartOptions
{
	public bool ShowOvernight { get; set; } = true;
	public bool ShowInitialBalance { get; set; } = true;
	public bool ShowOpeningRange { get; set; } = true;
	public bool ShowPreviousRth { get; set; } = true;
	public bool ShowValueArea { get; set; } = true;
	public bool ShowGap { get; set; } = true;
	public bool ShowTargets { get; set; } = true;
	public bool ShowMidpoints { get; set; }
	public bool ShowLabels { get; set; } = true;
	public bool ShowProjections { get; set; } = true;

	/// <summary>Draw the opposite-side / non-operational IB extensions as references.</summary>
	public bool ShowReferenceExtensions { get; set; }

	// Institutional palette, dark and low saturation (see docs/04).
	public Color OvernightColor { get; set; } = Color.FromArgb(135, 146, 165);
	public Color InitialBalanceColor { get; set; } = Color.FromArgb(101, 155, 255);
	public Color OpeningRangeColor { get; set; } = Color.FromArgb(154, 136, 214);
	public Color PreviousColor { get; set; } = Color.FromArgb(107, 118, 134);
	public Color ValueAreaColor { get; set; } = Color.FromArgb(229, 184, 92);
	public Color GapColor { get; set; } = Color.FromArgb(90, 169, 160);
	public Color TargetColor { get; set; } = Color.FromArgb(229, 184, 92);
	public Color TargetReachedColor { get; set; } = Color.FromArgb(107, 118, 134);
	public Color ProjectionBullColor { get; set; } = Color.FromArgb(32, 201, 151);
	public Color ProjectionBearColor { get; set; } = Color.FromArgb(240, 91, 112);
	public Color ProjectionSecondaryColor { get; set; } = Color.FromArgb(101, 155, 255);
	public Color ProjectionReachedColor { get; set; } = Color.FromArgb(135, 146, 165);
	public Color LabelBackground { get; set; } = Color.FromArgb(232, 17, 21, 29);
	public Color LabelTextColor { get; set; } = Color.FromArgb(232, 237, 245);

	public int FillOpacity { get; set; } = 14;

	/// <summary>Overnight shading is lighter so it does not compete with candles or projections.</summary>
	public int OvernightFillOpacity { get; set; } = 6;

	public float LineWidth { get; set; } = 1f;
	public float LabelFontSize { get; set; } = 8f;
}
