using System.Globalization;
using AIScenarios.Market;
using SessionIntelligence.Core;

namespace AIScenarios.Context;

/// <summary>
/// Turns the linked Core snapshot into a MarketReading (Fase 3). It does not
/// change the Core, does not create levels and does not fill gaps with guesses:
/// a missing value leaves its field UNDETERMINED and adds a flag to Missing.
/// </summary>
public static class ContextInterpreter
{
	public static MarketReading Interpret(
		SessionSnapshot? snapshot,
		SessionSpec spec,
		DataQualityReport? quality = null,
		OvnInventoryInput? ovnInput = null,
		OvnClassificationOptions? ovnOptions = null)
	{
		ArgumentNullException.ThrowIfNull(spec);

		if (snapshot is null || !snapshot.HasData)
			return Empty(snapshot);

		var missing = new List<string>();
		var inventory = OvnInventoryClassifier.Classify(snapshot, spec, ovnInput, ovnOptions);
		var rthStarted = snapshot.SessionsValid && snapshot.RthOpen is not null && snapshot.Rth.IsFormed;

		if (!snapshot.SessionsValid)
			missing.Add("SESIONES_INVALIDAS");

		if (!rthStarted)
			missing.Add("RTH_NO_INICIADA");

		if (!snapshot.Overnight.IsFormed)
			missing.Add("SIN_OVN");
		else if (!snapshot.Overnight.IsComplete)
			missing.Add("OVN_INCOMPLETO");

		if (snapshot.Poc is null || snapshot.ValueAreaHigh is null || snapshot.ValueAreaLow is null)
			missing.Add("SIN_PERFIL_OVN");

		if (!snapshot.PreviousRth.IsFormed)
			missing.Add("SIN_RTH_PREVIA");

		if (!snapshot.SessionsValid)
		{
			return Build(
				snapshot, inventory, missing, MarketReadingStatus.InsufficientData,
				"SESIONES INVÁLIDAS", MarketRegime.Undetermined, "SESIONES INVÁLIDAS",
				TemporalAlignment.Undetermined, "SESIONES INVÁLIDAS",
				ValueAreaLocation.Undetermined, "NONE", null, null, null,
				Array.Empty<LevelPosition>(), Array.Empty<ReadingFact>(),
				structureReliable: false, immediateReliable: snapshot.ImmediateReliable, quality);
		}

		if (!rthStarted)
		{
			var waitingValue = ResolveValueArea(snapshot, rthStarted: false);
			var waitingFacts = new List<ReadingFact>();

			if (snapshot.Overnight.IsFormed)
			{
				waitingFacts.Add(new ReadingFact
				{
					RuleId = "R-01",
					Code = "OVN_RANGO",
					Value = snapshot.Overnight.Size.ToString("0.##", CultureInfo.InvariantCulture)
				});
			}

			waitingFacts.Add(new ReadingFact
			{
				RuleId = "C-02",
				Code = "OVN_INVENTARIO",
				Value = inventory.Code
			});

			waitingFacts.Add(new ReadingFact
			{
				RuleId = "S-05",
				Code = "FASE",
				Value = snapshot.PhaseLabel
			});

			return Build(
				snapshot, inventory, missing, MarketReadingStatus.WaitingRth,
				"ESPERANDO RTH", MarketRegime.Undetermined, "ESPERANDO RTH",
				TemporalAlignment.Undetermined, "ESPERANDO RTH",
				waitingValue.Location, waitingValue.Source, waitingValue.High,
				waitingValue.Low, waitingValue.Poc,
				BuildLevels(snapshot, includeRthLevels: false), waitingFacts,
				structureReliable: false, immediateReliable: snapshot.ImmediateReliable, quality);
		}

		// ---- 30-minute structure ----
		var structureReliable = snapshot.OpeningContextReliable;

		if (!structureReliable)
			missing.Add("ESTRUCTURA_NO_FIABLE");

		var regime = MarketRegime.Undetermined;
		var regimeReason = snapshot.MarketPhase switch
		{
			MarketPhase.TrendUp => "C-04 TENDENCIA ALCISTA",
			MarketPhase.TrendDown => "C-04 TENDENCIA BAJISTA",
			MarketPhase.Balance => "C-04 BALANCE",
			_ => "C-04 SIN FASE"
		};

		if (structureReliable)
		{
			regime = snapshot.MarketPhase switch
			{
				MarketPhase.TrendUp => MarketRegime.TrendUp,
				MarketPhase.TrendDown => MarketRegime.TrendDown,
				MarketPhase.Balance => MarketRegime.Balance,
				_ => MarketRegime.Undetermined
			};
		}
		else
		{
			regimeReason = "ESTRUCTURA NO FIABLE";
		}

		// ---- lower time frame alignment ----
		var immediateReliable = snapshot.ImmediateReliable;

		if (!immediateReliable)
			missing.Add("5M_NO_FIABLE");

		var alignment = TemporalAlignment.Undetermined;
		var alignmentReason = "SIN DATOS 5M";

		if (!immediateReliable)
		{
			alignmentReason = "5M NO FIABLE";
		}
		else if (regime == MarketRegime.Undetermined)
		{
			alignmentReason = "RÉGIMEN SIN DIRECCIÓN";
		}
		else if (regime == MarketRegime.Balance)
		{
			alignmentReason = "RÉGIMEN BALANCE SIN DIRECCIÓN";
		}
		else
		{
			var lower = snapshot.ImmediateDirection != OtfDirection.None
				? snapshot.ImmediateDirection
				: snapshot.ImmediateImpulse;

			if (lower == OtfDirection.None)
			{
				alignmentReason = "5M SIN DIRECCIÓN";
			}
			else if (regime == MarketRegime.TrendUp)
			{
				alignment = lower == OtfDirection.Up
					? TemporalAlignment.Aligned
					: TemporalAlignment.Contradiction;
				alignmentReason = lower == OtfDirection.Up ? "30M ALCISTA + 5M ALCISTA" : "30M ALCISTA + 5M BAJISTA";
			}
			else
			{
				alignment = lower == OtfDirection.Down
					? TemporalAlignment.Aligned
					: TemporalAlignment.Contradiction;
				alignmentReason = lower == OtfDirection.Down ? "30M BAJISTA + 5M BAJISTA" : "30M BAJISTA + 5M ALCISTA";
			}
		}

		if (inventory.Inventory == OvnInventory.Undetermined)
			missing.Add("OVN_INDETERMINADO");

		var value = ResolveValueArea(snapshot, rthStarted: true);
		var facts = BuildFacts(snapshot, regime, alignment, value.Location, inventory);

		return Build(
			snapshot, inventory, missing, MarketReadingStatus.Ready, string.Empty,
			regime, regimeReason, alignment, alignmentReason,
			value.Location, value.Source, value.High, value.Low, value.Poc,
			BuildLevels(snapshot, includeRthLevels: true), facts,
			structureReliable, immediateReliable, quality);
	}

	// -------------------------------------------------------------- builders

	private static MarketReading Empty(SessionSnapshot? snapshot) => new()
	{
		Status = MarketReadingStatus.InsufficientData,
		WaitReason = "SIN DATOS",
		NewYorkTime = snapshot?.NewYorkTime ?? default,
		LastBarIndex = snapshot?.LastBarIndex ?? 0,
		LastClose = snapshot?.LastClose ?? 0m,
		Regime = MarketRegime.Undetermined,
		RegimeReason = "SIN DATOS",
		OpeningType = "UNKNOWN",
		OpeningLocation = "UNKNOWN",
		GapDirection = "NONE",
		DayType = "Unknown",
		OvernightInventory = new OvnInventoryReading
		{
			Inventory = OvnInventory.Undetermined,
			Note = "SIN DATOS"
		},
		Alignment = TemporalAlignment.Undetermined,
		AlignmentReason = "SIN DATOS",
		Missing = ["NO_DATA"],
		RuleIds = ["C-01", "C-02", "C-03", "C-04", "S-05"],
		StructureReliable = false,
		ImmediateReliable = false
	};

	private static MarketReading Build(
		SessionSnapshot snapshot,
		OvnInventoryReading inventory,
		List<string> missing,
		MarketReadingStatus status,
		string waitReason,
		MarketRegime regime,
		string regimeReason,
		TemporalAlignment alignment,
		string alignmentReason,
		ValueAreaLocation valueLocation,
		string valueSource,
		decimal? valueHigh,
		decimal? valueLow,
		decimal? valuePoc,
		IReadOnlyList<LevelPosition> levels,
		IReadOnlyList<ReadingFact> facts,
		bool structureReliable,
		bool immediateReliable,
		DataQualityReport? quality)
	{
		var ruleIds = new List<string>();

		foreach (var fact in facts)
		{
			if (!string.IsNullOrEmpty(fact.RuleId) && !ruleIds.Contains(fact.RuleId, StringComparer.Ordinal))
				ruleIds.Add(fact.RuleId);
		}

		foreach (var level in levels)
		{
			if (!string.IsNullOrEmpty(level.RuleId) && !ruleIds.Contains(level.RuleId, StringComparer.Ordinal))
				ruleIds.Add(level.RuleId);
		}

		foreach (var ruleId in inventory.RuleIds)
		{
			if (!ruleIds.Contains(ruleId, StringComparer.Ordinal))
				ruleIds.Add(ruleId);
		}

		if (quality is not null && !quality.SessionsValid && !ruleIds.Contains("S-05", StringComparer.Ordinal))
			ruleIds.Add("S-05");

		return new MarketReading
		{
			Status = status,
			WaitReason = waitReason,
			NewYorkTime = snapshot.NewYorkTime,
			LastBarIndex = snapshot.LastBarIndex,
			LastClose = snapshot.LastClose,
			Regime = regime,
			RegimeReason = regimeReason,
			OpeningType = OpeningTypeCode(snapshot.OpeningType),
			OpeningLocation = OpeningLocationCode(snapshot.Opening),
			GapDirection = GapCode(snapshot.Gap.Direction),
			GapValid = snapshot.Gap.IsValid,
			HalfGap = snapshot.Gap.IsValid ? snapshot.Gap.HalfGap : null,
			DayType = snapshot.DayType.ToString(),
			NormalVariation = snapshot.NormalVariation,
			NormalDay = snapshot.NormalDay,
			OvernightInventory = inventory,
			Alignment = alignment,
			AlignmentReason = alignmentReason,
			ValueLocation = valueLocation,
			ValueLocationSource = valueSource,
			ValueAreaHigh = valueHigh,
			ValueAreaLow = valueLow,
			ValueAreaPoc = valuePoc,
			Levels = levels,
			Missing = missing,
			RuleIds = ruleIds,
			Facts = facts,
			StructureReliable = structureReliable,
			ImmediateReliable = immediateReliable
		};
	}

	private static IReadOnlyList<ReadingFact> BuildFacts(
		SessionSnapshot snapshot,
		MarketRegime regime,
		TemporalAlignment alignment,
		ValueAreaLocation valueLocation,
		OvnInventoryReading inventory) =>
	[
		new ReadingFact { RuleId = "C-01", Code = "UBICACION_APERTURA", Value = OpeningLocationCode(snapshot.Opening) },
		new ReadingFact { RuleId = "C-02", Code = "OVN_INVENTARIO", Value = inventory.Code },
		new ReadingFact { RuleId = "C-03", Code = "TIPO_APERTURA", Value = OpeningTypeCode(snapshot.OpeningType) },
		new ReadingFact { RuleId = "C-04", Code = "FASE", Value = regime.ToString() },
		new ReadingFact { RuleId = "C-07", Code = "OTF", Value = snapshot.OtfDirection + " x" + snapshot.OtfCount.ToString(CultureInfo.InvariantCulture) },
		new ReadingFact { RuleId = "C-08", Code = "NORMAL_VARIATION", Value = snapshot.NormalVariation },
		new ReadingFact { RuleId = "C-09", Code = "DIA_NORMAL", Value = snapshot.NormalDay },
		new ReadingFact { RuleId = "R-07", Code = "UBICACION_VALOR", Value = valueLocation.ToString() },
		new ReadingFact { RuleId = "S-05", Code = "FASE_SESION", Value = snapshot.PhaseLabel },
		new ReadingFact { RuleId = "G-01", Code = "GAP", Value = GapCode(snapshot.Gap.Direction) }
	];

	/// <summary>
	/// Value area used for the location reading: RTH when it exists, otherwise
	/// the overnight profile. The source is always explicit.
	/// </summary>
	private static (ValueAreaLocation Location, string Source, decimal? High, decimal? Low, decimal? Poc) ResolveValueArea(
		SessionSnapshot snapshot,
		bool rthStarted)
	{
		if (rthStarted && snapshot.RthValueAreaAvailable)
		{
			return (
				Locate(snapshot.LastClose, snapshot.RthValueAreaHigh!.Value, snapshot.RthValueAreaLow!.Value),
				"RTH",
				snapshot.RthValueAreaHigh,
				snapshot.RthValueAreaLow,
				snapshot.RthPoc);
		}

		if (snapshot.Poc is { } poc && snapshot.ValueAreaHigh is { } vah && snapshot.ValueAreaLow is { } val && vah > val)
		{
			return (Locate(snapshot.LastClose, vah, val), "OVN", vah, val, poc);
		}

		return (ValueAreaLocation.Undetermined, "NONE", null, null, null);
	}

	private static ValueAreaLocation Locate(decimal price, decimal high, decimal low)
	{
		if (price > high)
			return ValueAreaLocation.AboveValue;

		if (price < low)
			return ValueAreaLocation.BelowValue;

		return ValueAreaLocation.InsideValue;
	}

	private static IReadOnlyList<LevelPosition> BuildLevels(SessionSnapshot snapshot, bool includeRthLevels)
	{
		var levels = new List<LevelPosition>();
		var last = snapshot.LastClose;

		void Add(string name, string ruleId, decimal price)
		{
			if (price <= 0m || last <= 0m)
				return;

			levels.Add(new LevelPosition
			{
				Name = name,
				RuleId = ruleId,
				Price = price,
				PriceRelation = last > price
					? PriceRelation.Above
					: last < price
						? PriceRelation.Below
						: PriceRelation.At
			});
		}

		void AddRange(SessionRange range, string highName, string lowName, string ruleId)
		{
			if (!range.IsFormed)
				return;

			Add(highName, ruleId, range.High);
			Add(lowName, ruleId, range.Low);
		}

		AddRange(snapshot.Overnight, "ONH", "ONL", "R-01");
		AddRange(snapshot.PreviousRth, "PH", "PL", "R-04");

		if (snapshot.PreviousClose is { } previousClose)
			Add("PC", "R-04", previousClose);

		if (snapshot.Poc is { } poc)
		{
			Add("OVN-POC", "R-08", poc);

			if (snapshot.ValueAreaHigh is { } vah)
				Add("OVN-VAH", "R-08", vah);

			if (snapshot.ValueAreaLow is { } val)
				Add("OVN-VAL", "R-08", val);
		}

		if (snapshot.Gap.IsValid)
			Add("HG", "G-05", snapshot.Gap.HalfGap);

		if (snapshot.PreviousPoc is { } previousPoc)
			Add("P-POC", "R-09b", previousPoc);

		if (snapshot.PreviousValueAreaHigh is { } previousVah)
			Add("P-VAH", "R-09b", previousVah);

		if (snapshot.PreviousValueAreaLow is { } previousVal)
			Add("P-VAL", "R-09b", previousVal);

		if (!includeRthLevels)
			return levels;

		AddRange(snapshot.OpeningRange, "ORBH", "ORBL", "R-02");
		AddRange(snapshot.InitialBalance, "IBH", "IBL", "R-03");

		if (snapshot.RthPoc is { } rthPoc)
		{
			Add("RTH-POC", "R-09", rthPoc);

			if (snapshot.RthValueAreaHigh is { } rthVah)
				Add("RTH-VAH", "R-09", rthVah);

			if (snapshot.RthValueAreaLow is { } rthVal)
				Add("RTH-VAL", "R-09", rthVal);
		}

		return levels;
	}

	// -------------------------------------------------------------- mappings

	public static string OpeningTypeCode(OpeningType type) => type switch
	{
		OpeningType.OpenDriveUp => "OPEN_DRIVE_UP",
		OpeningType.OpenDriveDown => "OPEN_DRIVE_DOWN",
		OpeningType.OrrUp => "ORR_UP",
		OpeningType.OrrDown => "ORR_DOWN",
		OpeningType.OpenAuction => "OPEN_AUCTION",
		_ => "UNKNOWN"
	};

	public static string OpeningLocationCode(OpeningLocation location) => location switch
	{
		OpeningLocation.Inside => "INSIDE_PREV",
		OpeningLocation.AboveRange => "ABOVE_PREV",
		OpeningLocation.BelowRange => "BELOW_PREV",
		_ => "UNKNOWN"
	};

	public static string GapCode(GapDirection direction) => direction switch
	{
		GapDirection.Up => "UP",
		GapDirection.Down => "DOWN",
		_ => "NONE"
	};
}
