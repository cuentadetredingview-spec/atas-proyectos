using System.Globalization;
using System.Text;
using AIScenarios.Context;
using AIScenarios.Entries;
using AIScenarios.Market;
using AIScenarios.Method;
using SessionIntelligence.Core;

namespace AIScenarios.Scenarios;

/// <summary>
/// Deterministic scenario engine (Fase 3, with the first Fase 4 families).
/// It builds one scenario per Core projection and, before the RTH open, one
/// preview scenario for each P-14/P-18 level that the Core will project.
/// It never invents prices, probabilities or rules:
///   - levels and targets come from the Core projections;
///   - course figures keep their catalog text and are marked as reference;
///   - the entry confirmation (R-10) has no threshold, so it stays UNKNOWN;
///   - structural invalidation (M-02) has no rule, so it stays SIN REGLA;
///   - no scenario reaches CONFIRMED or ENTRY ACTIVE until Fase 5 rules exist.
/// </summary>
public static class ScenarioEngine
{
	public const string FamilyStatistical = "STATISTICAL_PROJECTION";
	public const string EntryConfirmationRuleId = "R-10";
	public const string InvalidationRuleId = "M-02";
	public const string CourseReferenceSource = "CATALOGO DEL CURSO (referencia del curso; no es señal de entrada)";
	public const string NoProbabilitySource = "SIN PROBABILIDAD";
	public const string InvalidationReason = "Regla de invalidación estructural (M-02) pendiente de material del curso.";
	public const string NoEntryRuleNote = "SIN REGLA: el curso no da un umbral numérico de aceptación (docs/05 §2.6).";

	// Catalog figures the Core uses for the pre-open P-14/P-18 preview. They are
	// course references, not a calculation of this engine.
	public const string P14Probability = "97 %";
	public const string P18Probability = "76 %";

	/// <summary>Builds the reading, targets and projections of the Core, then the scenarios.</summary>
	public static ScenarioReport Build(
		SessionSnapshot snapshot,
		SessionSpec spec,
		DataQualityReport? quality = null,
		OvnInventoryInput? ovnInput = null,
		OvnClassificationOptions? ovnOptions = null,
		decimal tickSize = 0.25m,
		MethodReading? method = null,
		EntryOptions? entryOptions = null)
	{
		ArgumentNullException.ThrowIfNull(snapshot);
		ArgumentNullException.ThrowIfNull(spec);

		var reading = ContextInterpreter.Interpret(snapshot, spec, quality, ovnInput, ovnOptions);
		var targets = BuildTargets(snapshot, tickSize);
		var projections = ProjectionEngine.Build(snapshot, targets, spec);

		return Build(snapshot, spec, reading, targets, projections, method, tickSize, entryOptions);
	}

	/// <summary>Builds the scenarios from outputs already computed by the Core.</summary>
	public static ScenarioReport Build(
		SessionSnapshot snapshot,
		SessionSpec spec,
		MarketReading reading,
		IReadOnlyList<TargetLevel> targets,
		IReadOnlyList<Projection> projections,
		MethodReading? method = null,
		decimal tickSize = 0.25m,
		EntryOptions? entryOptions = null)
	{
		ArgumentNullException.ThrowIfNull(snapshot);
		ArgumentNullException.ThrowIfNull(spec);
		ArgumentNullException.ThrowIfNull(reading);
		ArgumentNullException.ThrowIfNull(targets);
		ArgumentNullException.ThrowIfNull(projections);

		var methodReading = method ?? MethodReading.Empty;

		if (!snapshot.HasData)
		{
			return new ScenarioReport
			{
				Reading = reading,
				Method = methodReading,
				WaitReason = "SIN DATOS",
				Summary = "SIN DATOS: el gráfico aún no tiene barras para calcular la sesión.",
				RuleIds = ["S-05", "C-04"]
			};
		}

		if (!snapshot.SessionsValid)
		{
			return new ScenarioReport
			{
				Reading = reading,
				Method = methodReading,
				WaitReason = "SESIONES INVÁLIDAS",
				Summary = "INDETERMINADO: las ventanas de sesión configuradas no son válidas.",
				RuleIds = ["S-05"]
			};
		}

		var rthStarted = snapshot.RthOpen is not null && snapshot.Rth.IsFormed;
		var scenarios = new List<Scenario>();
		var ids = new HashSet<string>(StringComparer.Ordinal);

		if (!rthStarted)
		{
			AddPreviews(snapshot, spec, reading, methodReading, scenarios, ids);

			if (scenarios.Count == 0)
			{
				return new ScenarioReport
				{
					Reading = reading,
					Method = methodReading,
					WaitReason = "ESPERANDO RTH",
					Summary = "ESPERANDO RTH (09:30 NY): sin OVN completo ni RTH previa para vista previa P-14/P-18.",
					RuleIds = ["S-05", "P-14", "P-18"]
				};
			}

			var previewPlan = EntryProjector.Build(snapshot, scenarios, reading, tickSize, entryOptions, targets);

			return Compose(reading, methodReading, scenarios, string.Empty, previewPlan);
		}

		foreach (var projection in projections)
			scenarios.Add(FromProjection(snapshot, reading, methodReading, projection, ids));

		if (scenarios.Count == 0)
		{
			return new ScenarioReport
			{
				Reading = reading,
				Method = methodReading,
				WaitReason = "SIN PROYECCIONES",
				Summary = "SIN PROYECCIONES: el Core no crea proyecciones con los datos actuales.",
				RuleIds = ["S-05", "P-14", "P-16", "P-18", "P-22"]
			};
		}

		var entryPlan = EntryProjector.Build(snapshot, scenarios, reading, tickSize, entryOptions, targets);

		return Compose(reading, methodReading, scenarios, string.Empty, entryPlan);
	}

	/// <summary>Targets used by the Core projection engine, same order as the panel.</summary>
	public static List<TargetLevel> BuildTargets(SessionSnapshot snapshot, decimal tickSize)
	{
		var targets = TargetEngine.Build(
			Array.Empty<ManualTargetSpec>(),
			snapshot.LastClose,
			tickSize,
			snapshot.RthOpen,
			snapshot.Rth.IsFormed ? snapshot.Rth.High : null,
			snapshot.Rth.IsFormed ? snapshot.Rth.Low : null,
			TargetAnchor.RthOpen);

		targets.AddRange(TargetEngine.BuildLevels(snapshot, tickSize, targets));
		targets.AddRange(TargetEngine.BuildExtensions(snapshot, tickSize, ExtensionAnchor.BrokenExtreme, targets));

		return targets;
	}

	// ------------------------------------------------------------- previews

	private static void AddPreviews(
		SessionSnapshot snapshot,
		SessionSpec spec,
		MarketReading reading,
		MethodReading method,
		List<Scenario> scenarios,
		HashSet<string> ids)
	{
		var last = snapshot.LastClose;

		if (last <= 0m)
			return;

		if (snapshot.Overnight.IsFormed && snapshot.Overnight.IsComplete)
		{
			AddPreview(snapshot, spec, reading, method, scenarios, ids,
				"P-14", "RTH ABIERTO", "EXT. OVN", "ONH", snapshot.Overnight.High, P14Probability);
			AddPreview(snapshot, spec, reading, method, scenarios, ids,
				"P-14", "RTH ABIERTO", "EXT. OVN", "ONL", snapshot.Overnight.Low, P14Probability);
		}

		if (snapshot.PreviousRth.IsFormed)
		{
			AddPreview(snapshot, spec, reading, method, scenarios, ids,
				"P-18", "RTH ABIERTO", "PH/PL", "PH", snapshot.PreviousRth.High, P18Probability);
			AddPreview(snapshot, spec, reading, method, scenarios, ids,
				"P-18", "RTH ABIERTO", "PH/PL", "PL", snapshot.PreviousRth.Low, P18Probability);
		}
	}

	private static void AddPreview(
		SessionSnapshot snapshot,
		SessionSpec spec,
		MarketReading reading,
		MethodReading method,
		List<Scenario> scenarios,
		HashSet<string> ids,
		string sourceId,
		string eventName,
		string scenarioName,
		string target,
		decimal price,
		string probability)
	{
		if (price <= 0m)
			return;

		var direction = DirectionTo(snapshot.LastClose, price);
		var id = BuildId(snapshot, sourceId, target, direction, ids);
		var priceText = PriceText(price);

		var needed = new List<ScenarioCondition>
		{
			new()
			{
				RuleId = "S-05",
				Code = "RTH_ABIERTO",
				Kind = ScenarioConditionKind.Needed,
				Status = ScenarioConditionStatus.NotMet,
				Observed = "ESPERANDO RTH (09:30 NY)"
			},
			new()
			{
				RuleId = sourceId,
				Code = "EVENTO_CATALOGO",
				Kind = ScenarioConditionKind.Needed,
				Status = ScenarioConditionStatus.NotMet,
				Observed = "SE ACTIVA AL ABRIR RTH"
			}
		};

		scenarios.Add(new Scenario
		{
			Id = id,
			Family = FamilyStatistical,
			Direction = direction,
			State = ScenarioState.Detected,
			SourceRuleId = sourceId,
			EventName = eventName,
			ScenarioName = scenarioName,
			LevelName = target,
			LevelPrice = price,
			ProbabilityText = probability,
			ProbabilityIsReference = true,
			ProbabilitySource = CourseReferenceSource,
			OriginContext = OriginContext(reading, sourceId),
			NeededConditions = needed,
			Confirmations = EntryConfirmations(),
			InformativeConditions = InformativeConditions(method),
			Targets = [new ScenarioTarget { Name = target, Price = price, Reached = false, RuleId = sourceId }],
			Invalidation = MissingInvalidation(),
			LastReason = string.Create(
				CultureInfo.InvariantCulture,
				$"{sourceId} DETECTADO: esperando apertura RTH (S-05 PENDIENTE). Objetivo {target} {priceText} ({probability}, referencia del curso). Confirmación de entrada: SIN REGLA (R-10). Invalidación: SIN REGLA (M-02)."),
			UpdatedAt = snapshot.NewYorkTime,
			UpdatedBar = snapshot.LastBarIndex,
			RuleIds = RuleIds(sourceId, reading, method),
			Evidence = PreviewEvidence(snapshot, sourceId, target, price, reading, probability)
		});
	}

	// --------------------------------------------------------- projections

	private static Scenario FromProjection(
		SessionSnapshot snapshot,
		MarketReading reading,
		MethodReading method,
		Projection projection,
		HashSet<string> ids)
	{
		var direction = DirectionTo(snapshot.LastClose, projection.Price);
		var state = projection.State switch
		{
			ProjectionState.Active => ScenarioState.WaitingConfirmation,
			ProjectionState.Reached => ScenarioState.Completed,
			ProjectionState.Invalidated => ScenarioState.Invalidated,
			ProjectionState.Discarded => ScenarioState.Discarded,
			_ => ScenarioState.Undetermined
		};
		var sourceId = projection.SourceId;
		var target = projection.Target;
		var price = projection.Price;
		var priceText = PriceText(price);
		var id = BuildId(snapshot, sourceId, target, direction, ids);
		var probability = projection.HasProbability ? projection.Probability : null;

		var eventCondition = new ScenarioCondition
		{
			RuleId = sourceId,
			Code = "EVENTO_CATALOGO",
			Kind = ScenarioConditionKind.Needed,
			Status = projection.State switch
			{
				ProjectionState.Active or ProjectionState.Reached => ScenarioConditionStatus.Met,
				ProjectionState.Discarded => ScenarioConditionStatus.NotMet,
				_ => ScenarioConditionStatus.Unknown
			},
			Observed = projection.StateLabel,
			Note = projection.Note
		};

		var needed = new List<ScenarioCondition>
		{
			new()
			{
				RuleId = "S-05",
				Code = "RTH_ABIERTO",
				Kind = ScenarioConditionKind.Needed,
				Status = ScenarioConditionStatus.Met,
				Observed = "RTH EN CURSO"
			},
			eventCondition
		};

		var targets = new List<ScenarioTarget>
		{
			new()
			{
				Name = target,
				Price = price,
				Reached = projection.IsReached,
				RuleId = sourceId
			}
		};

		return new Scenario
		{
			Id = id,
			Family = FamilyStatistical,
			Direction = direction,
			State = state,
			SourceRuleId = sourceId,
			EventName = projection.Event,
			ScenarioName = projection.Scenario,
			LevelName = target,
			LevelPrice = price,
			ProbabilityText = probability,
			ProbabilityIsReference = probability is not null,
			ProbabilitySource = probability is not null ? CourseReferenceSource : NoProbabilitySource,
			OriginContext = OriginContext(reading, sourceId),
			NeededConditions = needed,
			Confirmations = EntryConfirmations(),
			InformativeConditions = InformativeConditions(method),
			Targets = targets,
			Invalidation = MissingInvalidation(),
			LastReason = BuildReason(projection, state, probability, priceText),
			UpdatedAt = snapshot.NewYorkTime,
			UpdatedBar = snapshot.LastBarIndex,
			RuleIds = RuleIds(sourceId, reading, method),
			Evidence = ProjectionEvidence(projection, reading)
		};
	}

	private static string BuildReason(Projection projection, ScenarioState state, string? probability, string priceText)
	{
		var sourceId = projection.SourceId;
		var target = projection.Target;
		var figure = probability is null ? "SIN PROBABILIDAD" : probability + ", referencia del curso";

		return state switch
		{
			ScenarioState.WaitingConfirmation => string.Create(
				CultureInfo.InvariantCulture,
				$"{sourceId} {target} {priceText}: EVENTO {projection.Event} ACTIVO EN EL CORE (S-05 CUMPLE, {sourceId} CUMPLE). Objetivo {target} {priceText} ({figure}). Confirmación de entrada: SIN REGLA (R-10). Invalidación: SIN REGLA (M-02)."),
			ScenarioState.Completed => string.Create(
				CultureInfo.InvariantCulture,
				$"{sourceId} {target} {priceText}: COMPLETADO, EL CORE MARCA EL OBJETIVO ALCANZADO (S-05 CUMPLE, {sourceId} CUMPLE). Confirmación de entrada: SIN REGLA (R-10). Invalidación: SIN REGLA (M-02)."),
			ScenarioState.Discarded => string.Create(
				CultureInfo.InvariantCulture,
				$"{sourceId} {target} {priceText}: DESCARTADO POR EL CORE: {(string.IsNullOrEmpty(projection.Note) ? "FILTRO DOCUMENTADO NO CUMPLE" : projection.Note)}. Confirmación de entrada: SIN REGLA (R-10). Invalidación: SIN REGLA (M-02)."),
			ScenarioState.Undetermined => string.Create(
				CultureInfo.InvariantCulture,
				$"{sourceId} {target} {priceText}: INDETERMINADO: {(string.IsNullOrEmpty(projection.Note) ? "DATOS INSUFICIENTES" : projection.Note)}. Confirmación de entrada: SIN REGLA (R-10). Invalidación: SIN REGLA (M-02)."),
			ScenarioState.Invalidated => string.Create(
				CultureInfo.InvariantCulture,
				$"{sourceId} {target} {priceText}: INVALIDADO POR EL CORE: {(string.IsNullOrEmpty(projection.Note) ? "REGLA DEL CORE" : projection.Note)}. Invalidación estructural: SIN REGLA (M-02)."),
			_ => string.Create(
				CultureInfo.InvariantCulture,
				$"{sourceId} {target} {priceText}: {StateCode(state)}.")
		};
	}

	// -------------------------------------------------------------- helpers

	private static IReadOnlyList<ScenarioCondition> EntryConfirmations() =>
	[
		new ScenarioCondition
		{
			RuleId = EntryConfirmationRuleId,
			Code = "CONFIRMACION_ENTRADA",
			Kind = ScenarioConditionKind.Confirmation,
			Status = ScenarioConditionStatus.Unknown,
			Observed = "SIN REGLA",
			Note = NoEntryRuleNote
		}
	];

	private static ScenarioInvalidation MissingInvalidation() => new()
	{
		RuleId = InvalidationRuleId,
		IsDefined = false,
		Status = "SIN REGLA",
		Reason = InvalidationReason,
		Level = null
	};

	private static IReadOnlyList<string> OriginContext(MarketReading reading, string sourceId)
	{
		var ids = new List<string> { sourceId };

		foreach (var ruleId in reading.RuleIds)
		{
			if (!ids.Contains(ruleId, StringComparer.Ordinal))
				ids.Add(ruleId);
		}

		return ids;
	}

	private static IReadOnlyList<string> RuleIds(string sourceId, MarketReading reading, MethodReading method)
	{
		var ids = new List<string> { sourceId, "S-05", EntryConfirmationRuleId, InvalidationRuleId };

		foreach (var ruleId in reading.RuleIds)
		{
			if (!ids.Contains(ruleId, StringComparer.Ordinal))
				ids.Add(ruleId);
		}

		foreach (var ruleId in method.RuleIds)
		{
			if (!ids.Contains(ruleId, StringComparer.Ordinal))
				ids.Add(ruleId);
		}

		return ids;
	}

	/// <summary>
	/// Informative conditions of the Method layer (R-12, C-06). They are kept
	/// apart from NeededConditions and Confirmations and never change State.
	/// </summary>
	public static IReadOnlyList<ScenarioCondition> InformativeConditions(MethodReading method) =>
	[
		new ScenarioCondition
		{
			RuleId = "R-12",
			Code = "EXCESO_APERTURA",
			Kind = ScenarioConditionKind.Informative,
			Status = ToConditionStatus(method.Excess.Status),
			Observed = method.Excess.Status == MethodStatus.Detected
				? string.Create(CultureInfo.InvariantCulture, $"{method.Excess.Label} {method.Excess.SpacePoints:0.##} PTS ({method.Excess.SpaceTicks:0.##} TICKS)")
				: method.Excess.Label,
			Note = method.Excess.Note
		},
		new ScenarioCondition
		{
			RuleId = "R-12",
			Code = "POOR_HIGH_LOW",
			Kind = ScenarioConditionKind.Informative,
			Status = ToConditionStatus(method.PoorHighLow.Status),
			Observed = method.PoorHighLow.Label,
			Note = method.PoorHighLow.Note
		},
		new ScenarioCondition
		{
			RuleId = "R-12",
			Code = "WEAK_HIGH_LOW",
			Kind = ScenarioConditionKind.Informative,
			Status = ToConditionStatus(method.WeakHighLow.Status),
			Observed = method.WeakHighLow.Label,
			Note = method.WeakHighLow.Note
		},
		new ScenarioCondition
		{
			RuleId = "C-06",
			Code = "REGLA_50",
			Kind = ScenarioConditionKind.Informative,
			Status = ToConditionStatus(method.ReturnsHalf.Status),
			Observed = method.ReturnsHalf.Status == MethodStatus.Detected
				? string.Create(CultureInfo.InvariantCulture, $"{method.ReturnsHalf.Label} {method.ReturnsHalf.RunCount} VELAS ({method.ReturnsHalf.CriterionLabel})")
				: method.ReturnsHalf.Label,
			Note = method.ReturnsHalf.Note
		}
	];

	private static ScenarioConditionStatus ToConditionStatus(MethodStatus status) => status switch
	{
		MethodStatus.Detected => ScenarioConditionStatus.Met,
		MethodStatus.NotDetected => ScenarioConditionStatus.NotMet,
		_ => ScenarioConditionStatus.Unknown
	};

	private static IReadOnlyList<ScenarioEvidence> PreviewEvidence(
		SessionSnapshot snapshot,
		string sourceId,
		string target,
		decimal price,
		MarketReading reading,
		string probability) =>
	[
		new ScenarioEvidence { RuleId = "S-05", Code = "FASE_SESION", Value = snapshot.PhaseLabel },
		new ScenarioEvidence { RuleId = sourceId, Code = "NIVEL", Value = target },
		new ScenarioEvidence { RuleId = sourceId, Code = "PRECIO_NIVEL", Value = PriceText(price) },
		new ScenarioEvidence { RuleId = sourceId, Code = "PROBABILIDAD_REFERENCIA", Value = probability },
		new ScenarioEvidence { RuleId = "C-02", Code = "OVN_INVENTARIO", Value = reading.OvernightInventory.Code },
		new ScenarioEvidence { RuleId = "R-10", Code = "CONFIRMACION_ENTRADA", Value = "SIN REGLA" },
		new ScenarioEvidence { RuleId = "M-02", Code = "INVALIDACION", Value = "SIN REGLA" }
	];

	private static IReadOnlyList<ScenarioEvidence> ProjectionEvidence(Projection projection, MarketReading reading) =>
	[
		new ScenarioEvidence { RuleId = projection.SourceId, Code = "ESTADO_CORE", Value = projection.StateLabel },
		new ScenarioEvidence { RuleId = projection.SourceId, Code = "NIVEL", Value = projection.Target },
		new ScenarioEvidence { RuleId = projection.SourceId, Code = "PRECIO_NIVEL", Value = PriceText(projection.Price) },
		new ScenarioEvidence
		{
			RuleId = projection.SourceId,
			Code = "PROBABILIDAD_REFERENCIA",
			Value = projection.HasProbability ? projection.Probability : "SIN PROBABILIDAD"
		},
		new ScenarioEvidence { RuleId = "C-01", Code = "UBICACION_APERTURA", Value = reading.OpeningLocation },
		new ScenarioEvidence { RuleId = "C-02", Code = "OVN_INVENTARIO", Value = reading.OvernightInventory.Code },
		new ScenarioEvidence { RuleId = "R-10", Code = "CONFIRMACION_ENTRADA", Value = "SIN REGLA" },
		new ScenarioEvidence { RuleId = "M-02", Code = "INVALIDACION", Value = "SIN REGLA" }
	];

	private static ScenarioReport Compose(
		MarketReading reading,
		MethodReading method,
		List<Scenario> scenarios,
		string waitReason,
		EntryPlan entryPlan)
	{
		var ruleIds = new List<string>();

		foreach (var scenario in scenarios)
		{
			foreach (var ruleId in scenario.RuleIds)
			{
				if (!ruleIds.Contains(ruleId, StringComparer.Ordinal))
					ruleIds.Add(ruleId);
			}
		}

		var report = new ScenarioReport
		{
			Reading = reading,
			Method = method,
			Scenarios = scenarios,
			EntryPlan = entryPlan,
			WaitReason = waitReason,
			RuleIds = ruleIds
		};

		var summary = string.Create(
			CultureInfo.InvariantCulture,
			$"{report.ActiveCount} activos/detectados, {report.CompletedCount} completados, {report.DiscardedCount} descartados, {report.UndeterminedCount} indeterminados.");

		return new ScenarioReport
		{
			Reading = reading,
			Method = method,
			Scenarios = scenarios,
			EntryPlan = entryPlan,
			WaitReason = waitReason,
			Summary = summary,
			RuleIds = ruleIds
		};
	}

	private static ScenarioDirection DirectionTo(decimal lastClose, decimal price) =>
		price > lastClose ? ScenarioDirection.Long : price < lastClose ? ScenarioDirection.Short : ScenarioDirection.Neutral;

	private static string BuildId(
		SessionSnapshot snapshot,
		string sourceId,
		string target,
		ScenarioDirection direction,
		HashSet<string> ids)
	{
		var session = snapshot.RthDate?.ToString("yyyyMMdd", CultureInfo.InvariantCulture)
			?? (snapshot.NewYorkTime == default
				? "00000000"
				: snapshot.NewYorkTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
		var baseId = $"scn-{session}-{sourceId}-{Token(target)}-{DirectionCode(direction)}";
		var id = baseId;
		var suffix = 2;

		while (!ids.Add(id))
		{
			id = baseId + "-" + suffix.ToString(CultureInfo.InvariantCulture);
			suffix++;
		}

		return id;
	}

	private static string Token(string text)
	{
		var builder = new StringBuilder(text.Length);

		foreach (var character in text)
		{
			if (char.IsLetterOrDigit(character))
				builder.Append(char.ToUpperInvariant(character));
			else if (character is ' ' or '-' or '_')
				builder.Append('-');
		}

		var token = builder.ToString().Trim('-');

		return token.Length == 0 ? "NIVEL" : token;
	}

	public static string DirectionCode(ScenarioDirection direction) => direction switch
	{
		ScenarioDirection.Long => "LONG",
		ScenarioDirection.Short => "SHORT",
		_ => "NEUTRAL"
	};

	public static string StateCode(ScenarioState state) => state switch
	{
		ScenarioState.Detected => "DETECTED",
		ScenarioState.Developing => "DEVELOPING",
		ScenarioState.WaitingConfirmation => "WAITING CONFIRMATION",
		ScenarioState.Confirmed => "CONFIRMED",
		ScenarioState.EntryActive => "ENTRY ACTIVE",
		ScenarioState.Completed => "COMPLETED",
		ScenarioState.Invalidated => "INVALIDATED",
		ScenarioState.Expired => "EXPIRED",
		ScenarioState.Undetermined => "UNDETERMINED",
		_ => "DISCARDED"
	};

	public static string PriceText(decimal price) => price.ToString("0.##", CultureInfo.InvariantCulture);
}
