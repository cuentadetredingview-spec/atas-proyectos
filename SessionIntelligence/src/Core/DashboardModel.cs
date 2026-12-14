namespace SessionIntelligence.Core;

/// <summary>Which dashboard blocks the user wants.</summary>
public sealed class DashboardOptions
{
	public bool ShowStatus { get; set; } = true;
	public bool ShowRanges { get; set; } = true;
	public bool ShowContext { get; set; } = true;
	public bool ShowProbabilities { get; set; } = true;
	public bool ShowTargets { get; set; } = true;
}

public sealed class DashboardRow
{
	public DashboardRow(string label, string value, string extra = "", DashboardTone tone = DashboardTone.Normal)
	{
		Label = label;
		Value = value;
		Extra = extra;
		Tone = tone;
	}

	/// <summary>Left column.</summary>
	public string Label { get; }

	/// <summary>Right-aligned middle column.</summary>
	public string Value { get; }

	/// <summary>Right-aligned last column, used for size and percent.</summary>
	public string Extra { get; }

	public DashboardTone Tone { get; }
}

public sealed class DashboardSection
{
	public DashboardSection(string title)
	{
		Title = title;
	}

	public string Title { get; }

	public List<DashboardRow> Rows { get; } = new();

	public DashboardSection Add(string label, string value, string extra = "", DashboardTone tone = DashboardTone.Normal)
	{
		Rows.Add(new DashboardRow(label, value, extra, tone));

		return this;
	}
}
