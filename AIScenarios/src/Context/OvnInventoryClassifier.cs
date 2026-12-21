using System.Globalization;
using SessionIntelligence.Core;

namespace AIScenarios.Context;

/// <summary>Overnight inventory reading of AI SCENARIOS (docs/05 §2.4).</summary>
public enum OvnInventory
{
	Undetermined,
	Balance,
	ImbalanceBullish,
	ImbalanceBearish
}

/// <summary>Overnight open and close, read from the chart bars by the caller.</summary>
public sealed class OvnInventoryInput
{
	public decimal? OvernightOpen { get; init; }
	public decimal? OvernightClose { get; init; }
}

/// <summary>
/// PROVISIONAL tolerances of the combined OVN inventory criterion. The course
/// gives the criteria but no numbers for "almost the same level", "near an
/// extreme" or "D profile"; these values belong to AI SCENARIOS and are
/// configurable. They never change the linked Core.
/// </summary>
public sealed class OvnClassificationOptions
{
	public const decimal DefaultOpenCloseTolerancePoints = 10m;
	public const decimal DefaultCloseExtremeTolerancePoints = 10m;
	public const decimal DefaultPocMidTolerancePoints = 10m;

	public decimal OpenCloseTolerancePoints { get; set; } = DefaultOpenCloseTolerancePoints;
	public decimal CloseExtremeTolerancePoints { get; set; } = DefaultCloseExtremeTolerancePoints;
	public decimal PocMidTolerancePoints { get; set; } = DefaultPocMidTolerancePoints;
}

/// <summary>Result of the AI SCENARIOS OVN classifier. Never changes the Core shape.</summary>
public sealed class OvnInventoryReading
{
	public OvnInventory Inventory { get; init; }
	public string Source => OvnInventoryClassifier.Source;
	public string Note { get; init; } = string.Empty;
	public IReadOnlyList<string> RuleIds { get; init; } = ["C-02", "AMB-04"];

	public bool IsDetermined => Inventory != OvnInventory.Undetermined;

	public string Code => Inventory switch
	{
		OvnInventory.Balance => "BALANCE",
		OvnInventory.ImbalanceBullish => "IMBALANCE_BULLISH",
		OvnInventory.ImbalanceBearish => "IMBALANCE_BEARISH",
		_ => "UNDETERMINED"
	};

	public string Label => Inventory switch
	{
		OvnInventory.Balance => "BALANCE",
		OvnInventory.ImbalanceBullish => "DESEQUILIBRIO ALCISTA",
		OvnInventory.ImbalanceBearish => "DESEQUILIBRIO BAJISTA",
		_ => "INDETERMINADO"
	};
}

/// <summary>
/// Classifies the overnight inventory with the combined criterion confirmed for
/// AI SCENARIOS (docs/05 §2.4):
///   Balance     = open and close almost at the same level, D profile,
///                 overnight range 80-120 points (maximum 130).
///   Imbalance   = close near ONH (bullish) or ONL (bearish) and not a D profile.
/// It is a separate reading: it never overwrites SessionSnapshot.OvernightShape.
/// If a needed value is missing the result is UNDETERMINED with its reason.
/// </summary>
public static class OvnInventoryClassifier
{
	public const string Source = "AIScenarios.Context.OvnInventoryClassifier";

	public static OvnInventoryReading Classify(
		SessionSnapshot? snapshot,
		SessionSpec spec,
		OvnInventoryInput? input = null,
		OvnClassificationOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(spec);

		var chosen = options ?? new OvnClassificationOptions();

		if (snapshot is null || !snapshot.HasData)
			return Undetermined("SIN DATOS");

		var overnight = snapshot.Overnight;

		if (!overnight.IsFormed || overnight.High <= overnight.Low)
			return Undetermined("SIN OVN FORMADO");

		if (!overnight.IsComplete)
			return Undetermined("OVN EN CURSO");

		if (input?.OvernightOpen is not { } open || input.OvernightClose is not { } close
			|| open <= 0m || close <= 0m)
		{
			return Undetermined("SIN APERTURA/CIERRE DEL OVN");
		}

		if (snapshot.Poc is not { } poc || snapshot.ValueAreaHigh is not { } vah
			|| snapshot.ValueAreaLow is not { } val || vah <= val)
		{
			return Undetermined("SIN PERFIL OVN");
		}

		var range = overnight.Size;
		var rangeMin = spec.OvernightNormalMin;
		var rangeMax = spec.OvernightNormalMax;
		var rangeExceptional = spec.OvernightExceptional;

		var rangeInBand = range >= rangeMin && range <= rangeExceptional;
		var openCloseDistance = Math.Abs(close - open);
		var openCloseNear = openCloseDistance <= chosen.OpenCloseTolerancePoints;
		var distanceToHigh = overnight.High - close;
		var distanceToLow = close - overnight.Low;
		var nearHigh = distanceToHigh >= 0m && distanceToHigh <= chosen.CloseExtremeTolerancePoints;
		var nearLow = distanceToLow >= 0m && distanceToLow <= chosen.CloseExtremeTolerancePoints;
		var midpoint = overnight.Midpoint;
		var profileIsD = midpoint >= val && midpoint <= vah
			&& Math.Abs(poc - midpoint) <= chosen.PocMidTolerancePoints;

		if (rangeInBand && openCloseNear && profileIsD)
		{
			var band = range <= rangeMax
				? string.Create(CultureInfo.InvariantCulture, $"RANGO {range:0.##} PTS EN {rangeMin:0.##}–{rangeMax:0.##}")
				: string.Create(CultureInfo.InvariantCulture, $"RANGO {range:0.##} PTS SOBRE {rangeMax:0.##} (MÁXIMO {rangeExceptional:0.##})");

			return new OvnInventoryReading
			{
				Inventory = OvnInventory.Balance,
				Note = "BALANCE: APERTURA≈CIERRE, PERFIL D, " + band + " (PROVISIONAL)"
			};
		}

		if (!profileIsD && nearHigh && !nearLow)
		{
			return new OvnInventoryReading
			{
				Inventory = OvnInventory.ImbalanceBullish,
				Note = "DESEQUILIBRIO ALCISTA: CIERRE CERCA DE ONH, PERFIL NO D (PROVISIONAL)"
			};
		}

		if (!profileIsD && nearLow && !nearHigh)
		{
			return new OvnInventoryReading
			{
				Inventory = OvnInventory.ImbalanceBearish,
				Note = "DESEQUILIBRIO BAJISTA: CIERRE CERCA DE ONL, PERFIL NO D (PROVISIONAL)"
			};
		}

		if (!rangeInBand)
		{
			return Undetermined(string.Create(
				CultureInfo.InvariantCulture,
				$"RANGO {range:0.##} PTS FUERA DE {rangeMin:0.##}–{rangeExceptional:0.##}"));
		}

		if (!profileIsD && !nearHigh && !nearLow)
			return Undetermined("PERFIL NO D SIN CIERRE CERCA DE EXTREMO");

		if (profileIsD && !openCloseNear && !nearHigh && !nearLow)
			return Undetermined("PERFIL D SIN APERTURA≈CIERRE NI CIERRE EN EXTREMO");

		return Undetermined("CRITERIO COMBINADO NO CONCLUYENTE");
	}

	private static OvnInventoryReading Undetermined(string note) => new()
	{
		Inventory = OvnInventory.Undetermined,
		Note = note
	};
}
