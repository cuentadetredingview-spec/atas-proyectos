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
/// A projected entry plan for one active scenario: entry zone around the last
/// price, the Core target and the nearest observed structural level against the
/// idea as stop. It is a projection, not a confirmed entry: R-10 and M-02 still
/// have no rule.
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
///   - entry zone: last close +/- EntryZoneTicks (PROVISIONAL, configurable);
///   - target: the unreached Core target of the active scenario;
///   - stop: the nearest observed structural level of MarketReading on the
///     opposite side of the entry zone (never an arbitrary distance).
/// Target and stop are not altered to force a reward/risk ratio. Completed,
/// discarded, undetermined or preview-only scenarios get no projection.
/// </summary>
public static class EntryProjector
{
	public const string Source = "AIScenarios.Entries.EntryProjector";

	public const string Note =
		"PROVISIONAL: entrada proyectada alrededor del último precio; stop en el nivel observado más cercano en contra; R-10 y M-02 sin regla. No es una entrada confirmada.";

	public static EntryPlan Build(
		SessionSnapshot? snapshot,
		IReadOnlyList<Scenario>? scenarios,
		MarketReading? reading = null,
		decimal tickSize = 0.25m,
		EntryOptions? options = null)
	{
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
			if (scenario.State is not (ScenarioState.WaitingConfirmation or ScenarioState.Confirmed
				or ScenarioState.EntryActive))
				continue;

			if (scenario.Direction is not (ScenarioDirection.Long or ScenarioDirection.Short))
				continue;

			hadActive = true;

			var target = TargetOf(scenario);

			if (target <= 0m)
				continue;

			var entry = snapshot.LastClose;
			var entryLow = entry - buffer;
			var entryHigh = entry + buffer;

			if (entryLow <= 0m)
				continue;

			var isLong = scenario.Direction == ScenarioDirection.Long;

			if (isLong ? target <= entryHigh : target >= entryLow)
				continue;

			var stopLevel = FindStop(levels, entryLow, entryHigh, isLong);

			if (stopLevel is null)
			{
				missingStop = true;

				continue;
			}

			var stop = stopLevel.Price;
			var risk = Math.Abs(entry - stop);
			var reward = Math.Abs(target - entry);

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
				TargetName = scenario.Targets.FirstOrDefault(item => !item.Reached && item.Price == target)?.Name
					?? scenario.LevelName,
				EntryZoneLow = entryLow,
				EntryZoneHigh = entryHigh,
				Entry = entry,
				Target = target,
				Stop = stop,
				StopLevelName = stopLevel.Name,
				StopRuleId = stopLevel.RuleId,
				RiskPoints = risk,
				RewardPoints = reward,
				RewardRisk = reward / risk,
				AlignedWithRegime = aligned,
				Note = Note,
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

	public static decimal TargetOf(Scenario scenario)
	{
		foreach (var target in scenario.Targets)
		{
			if (!target.Reached && target.Price > 0m)
				return target.Price;
		}

		return scenario.LevelPrice > 0m ? scenario.LevelPrice : 0m;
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

	private static int StateOrder(string stateCode) => stateCode switch
	{
		"ENTRY ACTIVE" => 0,
		"CONFIRMED" => 1,
		"WAITING CONFIRMATION" => 2,
		_ => 3
	};

	public static string PriceText(decimal price) => price.ToString("0.##", CultureInfo.InvariantCulture);
}
