using Color = System.Drawing.Color;

namespace SessionIntelligence.Chart;

/// <summary>Everything the chart projection draws, as the user configured it.</summary>
public sealed class ChartOptions
{
	public bool ShowOvernight { get; set; } = true;
	public bool ShowInitialBalance { get; set; } = true;
	public bool ShowOpeningRange { get; set; } = true;
	public bool ShowPreviousRth { get; set; } = true;
	public bool ShowMidpoints { get; set; }
	public bool ShowLabels { get; set; } = true;

	public Color OvernightColor { get; set; } = Color.FromArgb(120, 140, 170);
	public Color InitialBalanceColor { get; set; } = Color.FromArgb(70, 130, 200);
	public Color OpeningRangeColor { get; set; } = Color.FromArgb(150, 110, 190);
	public Color PreviousColor { get; set; } = Color.FromArgb(110, 115, 125);
	public Color LabelBackground { get; set; } = Color.FromArgb(235, 22, 26, 34);
	public Color LabelTextColor { get; set; } = Color.FromArgb(225, 230, 238);

	public int FillOpacity { get; set; } = 18;
	public float LineWidth { get; set; } = 1f;
	public float LabelFontSize { get; set; } = 7.5f;
}
