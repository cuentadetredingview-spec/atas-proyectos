using System.Globalization;
using AIScenarios.Context;
using AIScenarios.Entries;
using AIScenarios.Market;
using AIScenarios.Method;
using AIScenarios.Scenarios;
using SessionIntelligence.Core;

namespace AIScenarios.Events;

/// <summary>
/// Builds the read-only event contract from the rule outputs that already exist:
/// the linked Core snapshot, the AI SCENARIOS spec, the data quality report and
/// the separate order flow layer. It never invents levels, probabilities or
/// scenarios; missing data stays null or empty.
/// </summary>
public static class EventContractBuilder
{
	private static readonly string[] NewYorkIds = ["Eastern Standard Time", "America/New_York"];

	public const string ProbabilityEngineSource = "SessionIntelligence.Core.ProbabilityEngine";
	public const string P09Source = "estimado / pendiente de Sesión 3 Parte 2";

	/// <summary>
	/// Deterministic id: same New York bar time and same sequence give the same id.
	/// </summary>
	public static string BuildEventId(DateTime newYorkTime, int sequence) =>
		newYorkTime == default
			? string.Create(CultureInfo.InvariantCulture, $"evt-00000000-000000-{sequence:D4}")
			: string.Create(CultureInfo.InvariantCulture, $"evt-{newYorkTime:yyyyMMdd-HHmmss}-{sequence:D4}");

	public static EventEnvelope Build(
		SessionSnapshot snapshot,
		SessionSpec spec,
		DataQualityReport quality,
		OrderFlowBar? orderFlow,
		EventTrigger trigger,
		int sequence,
		int barIndex,
		string instrument = "NQ",
		EventTimeframes? timeframes = null,
		decimal? cumulativeDelta = null,
		IReadOnlyList<EventFact>? facts = null,
		OvnInventoryInput? ovnInput = null,
		OvnClassificationOptions? ovnOptions = null,
		IReadOnlyList<Scenario>? scenarios = null,
		MethodReading? method = null)
	{
		ArgumentNullException.ThrowIfNull(snapshot);
		ArgumentNullException.ThrowIfNull(spec);
		ArgumentNullException.ThrowIfNull(quality);
		ArgumentNullException.ThrowIfNull(trigger);

		if (!EventTriggerTypes.IsKnown(trigger.Type))
			throw new ArgumentException($"Unknown trigger type '{trigger.Type}'.", nameof(trigger));

		var ruleIds = new List<string>();

		foreach (var ruleId in trigger.RuleIds ?? Array.Empty<string>())
		{
			if (!string.IsNullOrWhiteSpace(ruleId) && !ruleIds.Contains(ruleId, StringComparer.Ordinal))
				ruleIds.Add(ruleId);
		}

		var factList = facts ?? Array.Empty<EventFact>();

		foreach (var fact in factList)
		{
			if (!string.IsNullOrWhiteSpace(fact.RuleId) && !ruleIds.Contains(fact.RuleId, StringComparer.Ordinal))
				ruleIds.Add(fact.RuleId);
		}

		// Fase 3: the reading and the scenario engine are deterministic and use
		// only the Core outputs. The contract never invents a scenario or level.
		var reading = ContextInterpreter.Interpret(snapshot, spec, quality, ovnInput, ovnOptions);
		IReadOnlyList<Scenario> scenarioList;
		EntryPlan entryPlan;

		var coreTargets = ScenarioEngine.BuildTargets(snapshot, 0.25m);

		if (scenarios is not null)
		{
			scenarioList = scenarios;
			entryPlan = EntryProjector.Build(snapshot, scenarioList, reading, 0.25m, null, coreTargets);
		}
		else
		{
			var projections = ProjectionEngine.Build(snapshot, coreTargets, spec);
			var report = ScenarioEngine.Build(snapshot, spec, reading, coreTargets, projections, method);
			scenarioList = report.Scenarios;
			entryPlan = report.EntryPlan;
		}

		return new EventEnvelope
		{
			SchemaVersion = EventContractVersions.Event,
			EventId = BuildEventId(snapshot.NewYorkTime, sequence),
			Sequence = sequence,
			OccurredAtUtc = FormatUtc(snapshot.NewYorkTime),
			NewYorkTime = FormatNewYork(snapshot.NewYorkTime),
			Instrument = string.IsNullOrWhiteSpace(instrument) ? "NQ" : instrument,
			Timeframes = timeframes ?? new EventTimeframes(),
			BarIndex = barIndex,
			Trigger = new EventTrigger
			{
				Type = trigger.Type,
				RuleIds = trigger.RuleIds ?? Array.Empty<string>(),
				Summary = trigger.Summary ?? string.Empty
			},
			DataQuality = BuildDataQuality(quality),
			Context = BuildContext(snapshot, spec, factList, reading),
			Probabilities = BuildProbabilities(snapshot, spec),
			Scenarios = ScenarioContractJson.ToElements(scenarioList),
			Entries = new EventEntries
			{
				LevelA = EntryContractJson.ToElements(entryPlan.Setups),
				LevelB = null,
				NoTradeReason = EventContractText.NoTradeReason
			},
			OrderFlowMetrics = BuildOrderFlow(orderFlow, cumulativeDelta),
			Traceability = new EventTraceability
			{
				SnapshotBar = barIndex,
				RuleIds = ruleIds,
				FieldSources = BuildFieldSources()
			}
		};
	}

	// ------------------------------------------------------------- sections

	private static EventDataQuality BuildDataQuality(DataQualityReport quality) => new()
	{
		Status = quality.Status switch
		{
			DataQualityStatus.Ok => "OK",
			DataQualityStatus.Warning => "WARNING",
			_ => "UNAVAILABLE"
		},
		Flags = quality.Flags ?? Array.Empty<string>(),
		SessionsValid = quality.SessionsValid,
		StructureReliable = quality.StructureReliable,
		HasVolumeProfile = quality.HasVolumeProfile,
		OrderFlowAvailable = quality.OrderFlowAvailable
	};

	private static EventContext BuildContext(
		SessionSnapshot snapshot,
		SessionSpec spec,
		IReadOnlyList<EventFact> facts,
		MarketReading reading) => new()
	{
		Phase = PhaseName(snapshot.MarketPhase),
		Opening = new EventOpening
		{
			Type = OpeningTypeName(snapshot.OpeningType),
			Location = OpeningLocationName(snapshot.Opening)
		},
		Overnight = new EventOvernight
		{
			High = snapshot.Overnight.IsFormed ? Price(snapshot.Overnight.High) : null,
			Low = snapshot.Overnight.IsFormed ? Price(snapshot.Overnight.Low) : null,
			Poc = Price(snapshot.Poc),
			Vah = Price(snapshot.ValueAreaHigh),
			Val = Price(snapshot.ValueAreaLow),
			SizePoints = snapshot.Overnight.IsFormed ? Price(snapshot.Overnight.Size) : null,
			// Fase 3 classifier: explicit code and source. Without an overnight it
			// stays null; with missing inputs the code is UNDETERMINED.
			Inventory = snapshot.Overnight.IsFormed ? reading.OvernightInventory.Code : null,
			InventorySource = snapshot.Overnight.IsFormed ? OvnInventoryClassifier.Source : null
		},
		Ranges = new EventRanges
		{
			Ib = new EventRange
			{
				High = snapshot.InitialBalance.IsFormed ? Price(snapshot.InitialBalance.High) : null,
				Low = snapshot.InitialBalance.IsFormed ? Price(snapshot.InitialBalance.Low) : null,
				SizePoints = snapshot.InitialBalance.IsFormed ? Price(snapshot.InitialBalance.Size) : null
			},
			Orb = new EventRange
			{
				High = snapshot.OpeningRange.IsFormed ? Price(snapshot.OpeningRange.High) : null,
				Low = snapshot.OpeningRange.IsFormed ? Price(snapshot.OpeningRange.Low) : null,
				SizePoints = snapshot.OpeningRange.IsFormed ? Price(snapshot.OpeningRange.Size) : null
			},
			PreviousRth = new EventPreviousRange
			{
				High = snapshot.PreviousRth.IsFormed ? Price(snapshot.PreviousRth.High) : null,
				Low = snapshot.PreviousRth.IsFormed ? Price(snapshot.PreviousRth.Low) : null,
				Close = Price(snapshot.PreviousClose)
			},
			Rth = new EventRthRange
			{
				High = snapshot.Rth.IsFormed ? Price(snapshot.Rth.High) : null,
				Low = snapshot.Rth.IsFormed ? Price(snapshot.Rth.Low) : null
			}
		},
		Gap = new EventGap
		{
			Direction = GapDirectionName(snapshot.Gap.Direction),
			SizePoints = snapshot.Gap.IsValid ? Price(snapshot.Gap.Size) : null,
			HalfGap = snapshot.Gap.IsValid ? Price(snapshot.Gap.HalfGap) : null,
			FilledFraction = snapshot.Gap.IsValid
				? snapshot.Gap.FilledFraction.ToString("G17", CultureInfo.InvariantCulture)
				: null
		},
		ValueArea = new EventValueArea
		{
			Percent = spec.ValueAreaPercent,
			Source = "AIScenariosSpec"
		},
		Facts = facts.Select(fact => new EventFact { RuleId = fact.RuleId, Value = fact.Value }).ToList()
	};

	private static IReadOnlyList<EventProbability> BuildProbabilities(SessionSnapshot snapshot, SessionSpec spec)
	{
		var stats = ProbabilityEngine.Build(snapshot, spec);
		var probabilities = new List<EventProbability>(stats.Count);

		foreach (var stat in stats)
		{
			if (string.Equals(stat.Id, "P-09", StringComparison.Ordinal))
			{
				probabilities.Add(new EventProbability
				{
					Id = stat.Id,
					Event = stat.Event,
					Text = stat.Value,
					Official = false,
					Condition = null,
					State = stat.State ?? string.Empty,
					Source = P09Source,
					RuleIds = new[] { stat.Id, "AMB-05" }
				});

				continue;
			}

			// The linked Core exposes the text and state, but not an official
			// marker or a condition text. They stay null instead of being guessed.
			probabilities.Add(new EventProbability
			{
				Id = stat.Id,
				Event = stat.Event,
				Text = stat.Value,
				Official = null,
				Condition = null,
				State = stat.State ?? string.Empty,
				Source = ProbabilityEngineSource,
				RuleIds = new[] { stat.Id }
			});
		}

		return probabilities;
	}

	private static EventOrderFlowMetrics BuildOrderFlow(OrderFlowBar? orderFlow, decimal? cumulativeDelta)
	{
		if (orderFlow is null || !orderFlow.IsAvailable)
		{
			return new EventOrderFlowMetrics
			{
				InformativeOnly = true,
				BarDelta = null,
				CumulativeDelta = null,
				BidVolume = null,
				AskVolume = null,
				Note = EventContractText.OrderFlowNote
			};
		}

		return new EventOrderFlowMetrics
		{
			InformativeOnly = true,
			BarDelta = orderFlow.HasBarOrderFlow ? Price(orderFlow.Delta) : null,
			CumulativeDelta = Price(cumulativeDelta),
			BidVolume = orderFlow.HasBarOrderFlow ? Price(orderFlow.Bid) : null,
			AskVolume = orderFlow.HasBarOrderFlow ? Price(orderFlow.Ask) : null,
			Note = EventContractText.OrderFlowNote
		};
	}

	private static IReadOnlyDictionary<string, string> BuildFieldSources()
	{
		var sources = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["context.gap.direction"] = "SessionSnapshot.Gap.Direction",
			["context.gap.filledFraction"] = "SessionSnapshot.Gap.FilledFraction",
			["context.gap.halfGap"] = "SessionSnapshot.Gap.HalfGap",
			["context.gap.sizePoints"] = "SessionSnapshot.Gap.Size",
			["context.opening.location"] = "SessionSnapshot.Opening",
			["context.opening.type"] = "SessionSnapshot.OpeningType",
			["context.overnight.high"] = "SessionSnapshot.Overnight.High",
			["context.overnight.inventory"] = OvnInventoryClassifier.Source,
			["context.overnight.low"] = "SessionSnapshot.Overnight.Low",
			["context.overnight.poc"] = "SessionSnapshot.Poc",
			["context.overnight.sizePoints"] = "SessionSnapshot.Overnight.Size",
			["context.overnight.vah"] = "SessionSnapshot.ValueAreaHigh",
			["context.overnight.val"] = "SessionSnapshot.ValueAreaLow",
			["context.phase"] = "SessionSnapshot.MarketPhase",
			["context.ranges.ib.high"] = "SessionSnapshot.InitialBalance.High",
			["context.ranges.ib.low"] = "SessionSnapshot.InitialBalance.Low",
			["context.ranges.ib.sizePoints"] = "SessionSnapshot.InitialBalance.Size",
			["context.ranges.orb.high"] = "SessionSnapshot.OpeningRange.High",
			["context.ranges.orb.low"] = "SessionSnapshot.OpeningRange.Low",
			["context.ranges.orb.sizePoints"] = "SessionSnapshot.OpeningRange.Size",
			["context.ranges.previousRth.close"] = "SessionSnapshot.PreviousClose",
			["context.ranges.previousRth.high"] = "SessionSnapshot.PreviousRth.High",
			["context.ranges.previousRth.low"] = "SessionSnapshot.PreviousRth.Low",
			["context.ranges.rth.high"] = "SessionSnapshot.Rth.High",
			["context.ranges.rth.low"] = "SessionSnapshot.Rth.Low",
			["context.valueArea.percent"] = "SessionSpec.ValueAreaPercent",
			["dataQuality"] = "AIScenarios.Market.DataQualityReport",
			["orderFlowMetrics"] = "AIScenarios.Market.OrderFlowBar",
			["entries.levelA"] = EntryContractJson.Source,
			["probabilities"] = "SessionIntelligence.Core.ProbabilityEngine.Build",
			["scenarios"] = ScenarioContractJson.Source,
			["scenarios.entryZone"] = EntryContractJson.Source,
			["scenarios.entry"] = EntryContractJson.Source,
			["scenarios.projectedTarget"] = EntryContractJson.Source,
			["scenarios.informativeConditions"] = MethodEngine.Source,
			["scenarios.stop"] = EntryContractJson.Source
		};

		return sources;
	}

	// -------------------------------------------------------------- mappings

	private static string PhaseName(MarketPhase phase) => phase switch
	{
		MarketPhase.TrendUp => "TREND_UP",
		MarketPhase.TrendDown => "TREND_DOWN",
		MarketPhase.Balance => "BALANCE",
		_ => "UNDETERMINED"
	};

	private static string OpeningTypeName(OpeningType type) => type switch
	{
		OpeningType.OpenDriveUp => "OPEN_DRIVE_UP",
		OpeningType.OpenDriveDown => "OPEN_DRIVE_DOWN",
		OpeningType.OrrUp => "ORR_UP",
		OpeningType.OrrDown => "ORR_DOWN",
		OpeningType.OpenAuction => "OPEN_AUCTION",
		_ => "UNKNOWN"
	};

	private static string OpeningLocationName(OpeningLocation location) => location switch
	{
		OpeningLocation.Inside => "INSIDE_PREV",
		OpeningLocation.AboveRange => "ABOVE_PREV",
		OpeningLocation.BelowRange => "BELOW_PREV",
		_ => "UNKNOWN"
	};

	private static string GapDirectionName(GapDirection direction) => direction switch
	{
		GapDirection.Up => "UP",
		GapDirection.Down => "DOWN",
		_ => "NONE"
	};

	private static string? Price(decimal? value) =>
		value?.ToString(CultureInfo.InvariantCulture);

	private static string? FormatUtc(DateTime newYorkTime)
	{
		if (newYorkTime == default)
			return null;

		var utc = TimeZoneInfo.ConvertTimeToUtc(
			DateTime.SpecifyKind(newYorkTime, DateTimeKind.Unspecified),
			ResolveNewYork());

		return utc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
	}

	private static string? FormatNewYork(DateTime newYorkTime)
	{
		if (newYorkTime == default)
			return null;

		var offset = ResolveNewYork().GetUtcOffset(
			DateTime.SpecifyKind(newYorkTime, DateTimeKind.Unspecified));

		return new DateTimeOffset(newYorkTime, offset)
			.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
	}

	private static TimeZoneInfo ResolveNewYork()
	{
		foreach (var id in NewYorkIds)
		{
			try
			{
				return TimeZoneInfo.FindSystemTimeZoneById(id);
			}
			catch (TimeZoneNotFoundException)
			{
			}
			catch (InvalidTimeZoneException)
			{
			}
		}

		return TimeZoneInfo.Utc;
	}
}
