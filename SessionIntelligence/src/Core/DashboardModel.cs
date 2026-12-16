namespace SessionIntelligence.Core;

/// <summary>Which dashboard blocks the user wants.</summary>
public sealed class DashboardOptions
{
	public bool ShowStatus { get; set; } = true;
	public bool ShowRanges { get; set; } = true;
	public bool ShowContext { get; set; } = true;
	public bool ShowProbabilities { get; set; } = true;
	public bool ShowTargets { get; set; } = true;
	public bool ShowProjections { get; set; } = true;
}

public sealed class DashboardRow
{
	public DashboardRow(
		string label,
		string value,
		string extra = "",
		DashboardTone tone = DashboardTone.Normal,
		bool header = false,
		bool badge = false,
		string badgeText = "",
		DashboardTone badgeTone = DashboardTone.Normal,
		double? barFrom = null,
		double? barTo = null,
		string target = "",
		string note = "")
	{
		Label = label;
		Value = value;
		Extra = extra;
		Tone = tone;
		IsHeader = header;
		ValueIsBadge = badge;
		BadgeText = badgeText;
		BadgeTone = badgeTone;
		BarFrom = barFrom;
		BarTo = barTo;
		Target = target;
		Note = note;
	}

	/// <summary>Left column.</summary>
	public string Label { get; }

	/// <summary>Right-aligned middle column.</summary>
	public string Value { get; }

	/// <summary>Right-aligned secondary column, used for size, fill and probability.</summary>
	public string Extra { get; }

	/// <summary>Right-aligned target column, used by the projections block.</summary>
	public string Target { get; }

	/// <summary>Small muted line under the label, for a discard reason or a note.</summary>
	public string Note { get; }

	public bool HasNote => !string.IsNullOrEmpty(Note);

	public DashboardTone Tone { get; }

	/// <summary>Column header or group label: drawn muted, with no value.</summary>
	public bool IsHeader { get; }

	/// <summary>Draw <see cref="Value"/> as a state badge instead of plain text.</summary>
	public bool ValueIsBadge { get; }

	/// <summary>Right-most state badge, for example ALCANZADO or PENDIENTE.</summary>
	public string BadgeText { get; }

	public DashboardTone BadgeTone { get; }

	/// <summary>Probability bar start, 0..1. Null when the row has no bar.</summary>
	public double? BarFrom { get; }

	/// <summary>Probability bar end, 0..1.</summary>
	public double? BarTo { get; }

	public bool HasBar => BarFrom is not null && BarTo is not null;
}

public sealed class DashboardSection
{
	public DashboardSection(string title)
	{
		Title = title;
	}

	public string Title { get; }

	public List<DashboardRow> Rows { get; } = new();

	public DashboardSection Add(
		string label,
		string value,
		string extra = "",
		DashboardTone tone = DashboardTone.Normal,
		bool header = false,
		bool badge = false,
		string badgeText = "",
		DashboardTone badgeTone = DashboardTone.Normal,
		double? barFrom = null,
		double? barTo = null,
		string target = "",
		string note = "")
	{
		Rows.Add(new DashboardRow(
			label,
			value,
			extra,
			tone,
			header,
			badge,
			badgeText,
			badgeTone,
			barFrom,
			barTo,
			target,
			note));

		return this;
	}
}
