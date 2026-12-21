using System.Globalization;
using AIScenarios.Context;
using AIScenarios.Scenarios;
using SessionIntelligence.Core;

namespace AIScenarios.Entries;

/// <summary>
/// PROVISIONAL parameters of the projected entry zone. They are AI SCENARIOS
/// settings, not course figures: the course does not give a numeric entry rule
/// (R-10) or a structural invalidation rule (M-02) yet.
/// </summary>
public sealed class EntryOptions
{
	public const int DefaultEntryZoneTicks = 4;
	public const int MinEntryZoneTicks = 0;
	public const int MaxEntryZoneTicks = 20;

	public int EntryZoneTicks { get; set; } = DefaultEntryZoneTicks;

	public EntryOptions Normalized() => new()
	{
		EntryZoneTicks = Math.Clamp(EntryZoneTicks, MinEntryZoneTicks, MaxEntryZoneTicks)
	};
}

/// <summary>
/// A projected entry plan for one active scenario: entry zone anchored to the
/// origin level of the projection (ONH/ONL, PH/PL, IBH/IBL, ...), the next
/// unreached Core target beyond that level and the nearest observed structural
/// level against the idea as stop. It is a projection, not a confirmed entry:
/// R-10 and M-02 still have no rule.
/// </summary>
public sealed class TradeSetup
{
	public string ScenarioId { get; init; } = string.Empty;
	public ScenarioDirection Direction { get; init; }
	public string DirectionCode { get; init; } = string.Empty;
	public string StateCode { get; init; } = string.Empty;
	public string SourceRuleId { get; init; } = string.Empty;
	public string EventName { get; init; } = string.Empty;
	public string ScenarioName { get; init; } = string.Empty;
	public string EntryLevelName { get; init; } = string.Empty;
	public string TargetName { get; init; } = string.Empty;

	public decimal EntryZoneLow { get; init; }
	public decimal EntryZoneHigh { get; init; }
	public decimal Entry { get; init; }

	public decimal Target { get; init; }
	public decimal Stop { get; init; }
	public string StopLevelName { get; init; } = string.Empty;
	public string StopRuleId { get; init; } = string.Empty;

	public decimal RiskPoints { get; init; }
	public decimal RewardPoints { get; init; }
	public decimal? RewardRisk { get; init; }

	/// <summary>True when the setup direction matches the 30-minute regime.</summary>
	public bool AlignedWithRegime { get; init; }

	public string Source { get; init; } = EntryProjector.Source;
	public string Note { get; init; } = string.Empty;
	public IReadOnlyList<string> RuleIds { get; init; } = Array.Empty<string>();

	public bool IsLong => Direction == ScenarioDirection.Long;

	public bool IsComplete =>
		EntryZoneLow > 0m && EntryZoneHigh >= EntryZoneLow && Entry > 0m
		&& Target > 0m && Stop > 0m && RiskPoints > 0m && RewardPoints > 0m;
}

/// <summary>All projected setups of one snapshot plus the one chosen for the chart.</summary>
public sealed class EntryPlan
{
	public IReadOnlyList<TradeSetup> Setups { get; init; } = Array.Empty<TradeSetup>();
	public TradeSetup? Primary { get; init; }
	public string NoSetupReason { get; init; } = string.Empty;
}

/// <summary>
/// EntryProjector (Fase 5, chart-first). It reads the deterministic scenarios
/// and the market reading built from the linked Core and projects three prices:
///   - entry zone: origin level of the scenario (ONH/ONL, PH/PL, IBH/IBL, ...)
///     +/- EntryZoneTicks (PROVISIONAL, configurable). It does not move with
///     every bar because it is not tied to the last close;
///   - target: the nearest unreached Core target beyond the entry zone in the
///     scenario direction. When the origin level is the last Core target in
///     that direction (for example P-18 PH/PL), the target is the symmetric
///     extension of the range defined by the nearest Core level on the
///     opposite side, marked as derived (PROVISIONAL);
///   - stop: the nearest observed structural level of MarketReading on the
///     opposite side of the entry zone (never an arbitrary distance).
/// Target and stop are not altered to force a reward/risk ratio. Completed,
/// discarded, undetermined or preview-only scenarios get no projection.
/// </summary>
public static class EntryProjector
{
	public const string Source = "AIScenarios.Entries.EntryProjector";

	public const string Note =
		"PROVISIONAL: entrada proyectada en el nivel de origen del escenario; objetivo en el siguiente objetivo del Core o, si no existe, en la extensión simétrica del rango opuesto; stop en el nivel observado más cercano en contra; R-10 y M-02 sin regla. No es una entrada confirmada.";

	public const string DerivedTargetNote =
		"Objetivo derivado: extensión simétrica del rango definido por el nivel opuesto del Core; no es un nivel del Core.";

	public static EntryPlan Build(
		SessionSnapshot? snapshot,
		IReadOnlyList<Scenario>? scenarios,
		MarketReading? reading = null,
		decimal tickSize = 0.25m,
		EntryOptions? options = null,
		IReadOnlyList<TargetLevel>? coreTargets = null)
	{
		// Clear old projection fields before any early exit so a reused list
		// never carries a stale target/zone/stop into the contract.
		if (scenarios is not null)
		{
			foreach (var existing in scenarios)
				ClearProjection(existing);
		}

		if (snapshot is null || !snapshot.HasData || snapshot.LastClose <= 0m)
			return new EntryPlan { NoSetupReason = "SIN DATOS" };

		if (scenarios is null || scenarios.Count == 0)
			return new EntryPlan { NoSetupReason = "SIN ESCENARIOS" };

		var chosen = (options ?? new EntryOptions()).Normalized();
		var effectiveTick = tickSize > 0m ? tickSize : 0.25m;
		var buffer = effectiveTick * chosen.EntryZoneTicks;
		var levels = reading?.Levels ?? Array.Empty<LevelPosition>();
		var regime = reading?.Regime ?? MarketRegime.Undetermined;
		var setups = new List<TradeSetup>();
		var hadActive = false;
		var missingStop = false;

		foreach (var scenario in scenarios)
		{
			// Only a scenario backed by an active Core event projects an entry.
			// Pre-RTH previews (DETECTED) and terminal scenarios stay without levels.
			if (!scenario.IsProjectable)
				continue;

			if (scenario.Direction is not (ScenarioDirection.Long or ScenarioDirection.Short))
				continue;

			hadActive = true;

			// The zone is anchored to the level that created the projection, so
			// it stays still while the bars advance.
			var entry = scenario.LevelPrice;

			if (entry <= 0m)
				continue;

			var entryLow = entry - buffer;
			var entryHigh = entry + buffer;

			if (entryLow <= 0m)
				continue;

			var isLong = scenario.Direction == ScenarioDirection.Long;
			var target = FindTarget(scenario, entry, entryLow, entryHigh, isLong, coreTargets);

			if (target is null)
				continue;

			var stopLevel = FindStop(levels, entryLow, entryHigh, isLong);

			if (stopLevel is null)
			{
				missingStop = true;

				continue;
			}

			var stop = stopLevel.Price;
			var risk = Math.Abs(entry - stop);
			var reward = Math.Abs(target.Value.Price - entry);

			if (risk <= 0m || reward <= 0m)
			{
				missingStop = true;

				continue;
			}

			// Fill the reserved scenario fields only with a complete projection.
			scenario.EntryZoneLow = entryLow;
			scenario.EntryZoneHigh = entryHigh;
			scenario.Entry = entry;
			scenario.Stop = stop;
			scenario.ProjectedTargetName = target.Value.Name;
			scenario.ProjectedTarget = target.Value.Price;

			var aligned = (regime == MarketRegime.TrendUp && isLong)
				|| (regime == MarketRegime.TrendDown && !isLong);

			setups.Add(new TradeSetup
			{
				ScenarioId = scenario.Id,
				Direction = scenario.Direction,
				DirectionCode = scenario.DirectionCode,
				StateCode = scenario.StateCode,
				SourceRuleId = scenario.SourceRuleId,
				EventName = scenario.EventName,
				ScenarioName = scenario.ScenarioName,
				EntryLevelName = scenario.LevelName,
				TargetName = target.Value.Name,
				EntryZoneLow = entryLow,
				EntryZoneHigh = entryHigh,
				Entry = entry,
				Target = target.Value.Price,
				Stop = stop,
				StopLevelName = stopLevel.Name,
				StopRuleId = stopLevel.RuleId,
				RiskPoints = risk,
				RewardPoints = reward,
				RewardRisk = reward / risk,
				AlignedWithRegime = aligned,
				Note = target.Value.Derived ? Note + " " + DerivedTargetNote : Note,
				RuleIds = scenario.RuleIds
			});
		}

		if (setups.Count == 0)
		{
			var reason = !hadActive
				? "SIN PROYECCIÓN ACTIVA"
				: missingStop
					? "SIN NIVEL ESTRUCTURAL PARA EL STOP"
					: "SIN OBJETIVO VÁLIDO EN LA DIRECCIÓN DEL ESCENARIO";

			return new EntryPlan { NoSetupReason = reason };
		}

		// Deterministic chart selection: live active scenario first, then aligned
		// with the 30-minute regime, then calculated reward/risk, nearest target
		// and stable scenario id. It does not modify any price.
		var primary = setups
			.OrderBy(setup => StateOrder(setup.StateCode))
			.ThenByDescending(setup => setup.AlignedWithRegime)
			.ThenByDescending(setup => setup.RewardRisk ?? -1m)
			.ThenBy(setup => Math.Abs(setup.Target - setup.Entry))
			.ThenBy(setup => setup.ScenarioId, StringComparer.Ordinal)
			.First();

		return new EntryPlan { Setups = setups, Primary = primary };
	}

	/// <summary>
	/// Nearest unreached Core target beyond the entry zone in the scenario
	/// direction. Scenario targets are a fallback when no Core target list is
	/// given. The origin level itself is never used as target.
	/// When no Core target exists beyond the zone, the target is the symmetric
	/// extension of the nearest Core level on the opposite side (the range that
	/// contains the origin level), marked as derived and PROVISIONAL.
	/// </summary>
	private static (string Name, decimal Price, bool Derived)? FindTarget(
		Scenario scenario,
		decimal entry,
		decimal entryLow,
		decimal entryHigh,
		bool isLong,
		IReadOnlyList<TargetLevel>? coreTargets)
	{
		var candidates = new List<(string Name, decimal Price)>();

		void Add(string name, decimal price)
		{
			if (price <= 0m || string.IsNullOrEmpty(name))
				return;

			if (isLong ? price <= entryHigh : price >= entryLow)
				return;

			if (candidates.Any(candidate => candidate.Price == price))
				return;

			candidates.Add((name, price));
		}

		if (coreTargets is not null)
		{
			foreach (var target in coreTargets)
			{
				if (target.State == TargetState.Reached)
					continue;

				Add(target.Name, target.Price);
			}
		}

		foreach (var target in scenario.Targets)
		{
			if (!target.Reached)
				Add(target.Name, target.Price);
		}

		if (candidates.Count > 0)
		{
			var best = candidates
				.OrderBy(candidate => Math.Abs(candidate.Price - entry))
				.ThenBy(candidate => candidate.Name, StringComparer.Ordinal)
				.ThenBy(candidate => candidate.Price)
				.First();

			return (best.Name, best.Price, false);
		}

		// No Core target beyond the origin level: mirror the nearest Core level
		// on the opposite side of the zone. Only existing Core prices are used.
		decimal? opposite = null;

		void AddOpposite(decimal price)
		{
			if (price <= 0m)
				return;

			if (isLong ? price >= entryLow : price <= entryHigh)
				return;

			if (opposite is null || (isLong ? price > opposite.Value : price < opposite.Value))
				opposite = price;
		}

		if (coreTargets is not null)
		{
			foreach (var target in coreTargets)
			{
				if (target.State == TargetState.Reached)
					continue;

				AddOpposite(target.Price);
			}
		}

		foreach (var target in scenario.Targets)
		{
			if (!target.Reached)
				AddOpposite(target.Price);
		}

		if (opposite is null)
			return null;

		var range = Math.Abs(entry - opposite.Value);
		var derivedPrice = isLong ? entry + range : entry - range;

		if (range <= 0m || derivedPrice <= 0m)
			return null;

		var name = string.IsNullOrEmpty(scenario.LevelName)
			? (isLong ? "EXT. RANGO +" : "EXT. RANGO -") + " " + PriceText(range)
			: scenario.LevelName + (isLong ? " + RANGO" : " - RANGO");

		return (name, derivedPrice, true);
	}

	private static LevelPosition? FindStop(
		IReadOnlyList<LevelPosition> levels,
		decimal entryLow,
		decimal entryHigh,
		bool isLong)
	{
		LevelPosition? best = null;

		foreach (var level in levels)
		{
			if (level.Price <= 0m || string.IsNullOrEmpty(level.Name))
				continue;

			if (isLong)
			{
				// Stop below the entry zone: nearest level under it.
				if (level.Price >= entryLow)
					continue;

				if (best is null || level.Price > best.Price
					|| (level.Price == best.Price && string.CompareOrdinal(level.Name, best.Name) < 0))
					best = level;
			}
			else
			{
				// Stop above the entry zone: nearest level over it.
				if (level.Price <= entryHigh)
					continue;

				if (best is null || level.Price < best.Price
					|| (level.Price == best.Price && string.CompareOrdinal(level.Name, best.Name) < 0))
					best = level;
			}
		}

		return best;
	}

	private static void ClearProjection(Scenario scenario)
	{
		scenario.EntryZoneLow = null;
		scenario.EntryZoneHigh = null;
		scenario.Entry = null;
		scenario.Stop = null;
		scenario.ProjectedTargetName = null;
		scenario.ProjectedTarget = null;
	}

	private static int StateOrder(string stateCode) => stateCode switch
	{
		"ENTRY ACTIVE" => 0,
		"CONFIRMED" => 1,
		"WAITING CONFIRMATION" => 2,
		_ => 3
	};

	public static string PriceText(decimal price) => price.ToString("0.##", CultureInfo.InvariantCulture);
}
