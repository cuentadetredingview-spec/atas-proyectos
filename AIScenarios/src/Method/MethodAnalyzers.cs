using System.Globalization;
using SessionIntelligence.Core;

namespace AIScenarios.Method;

/// <summary>Reference level used by Weak High/Low (docs/06 manual).</summary>
public sealed class MethodReferenceLevel
{
	public string Name { get; init; } = string.Empty;
	public string RuleId { get; init; } = string.Empty;
	public decimal Price { get; init; }
}

/// <summary>
/// Opening excess (docs/05 §2.3, R-12/C-08): real space between the first and
/// second 30m RTH candles in the opening direction. It is mutually exclusive
/// with Poor High/Low: zero ticks is Poor and never excess. Informative only.
/// </summary>
public static class ExcessAnalyzer
{
	public static ExcessReading Analyze(
		IReadOnlyList<Candle30>? completed,
		OpeningType openingType,
		decimal tickSize,
		MethodOptions? options)
	{
		var opt = (options ?? new MethodOptions()).Normalized();

		if (completed is null || completed.Count < 2)
			return Undetermined("SIN VELAS 30M SUFICIENTES");

		if (tickSize <= 0m)
			return Undetermined("SIN TICK SIZE");

		var first = completed.FirstOrDefault(c => c.Index == 0);
		var second = completed.FirstOrDefault(c => c.Index == 1);

		if (first.Index != 0 || second.Index != 1)
			return Undetermined("SIN VELAS 30M DE APERTURA");

		var bullish = openingType is OpeningType.OpenDriveUp or OpeningType.OrrUp;
		var bearish = openingType is OpeningType.OpenDriveDown or OpeningType.OrrDown;

		if (!bullish && !bearish)
			return Undetermined("APERTURA SIN DIRECCIÓN (C-03)");

		var firstExtreme = bullish ? first.High : first.Low;
		var secondExtreme = bullish ? second.Low : second.High;
		var space = bullish
			? Math.Max(0m, second.Low - first.High)
			: Math.Max(0m, first.Low - second.High);
		var ticks = Ticks(space, tickSize);
		var direction = bullish ? ExcessDirection.Bullish : ExcessDirection.Bearish;
		var poorTolerance = opt.PoorToleranceTicks;

		if (space <= 0m)
		{
			return new ExcessReading
			{
				Status = MethodStatus.NotDetected,
				Direction = direction,
				SpacePoints = 0m,
				SpaceTicks = 0m,
				FirstExtreme = firstExtreme,
				SecondExtreme = secondExtreme,
				Note = "SIN EXCESO: EXTREMOS IGUALES (POOR HIGH/LOW)"
			};
		}

		if (ticks <= poorTolerance)
		{
			return new ExcessReading
			{
				Status = MethodStatus.NotDetected,
				Direction = direction,
				SpacePoints = space,
				SpaceTicks = ticks,
				FirstExtreme = firstExtreme,
				SecondExtreme = secondExtreme,
				Note = $"SIN EXCESO: ESPACIO DENTRO DE TOLERANCIA POOR ({poorTolerance} TICKS)"
			};
		}

		if (ticks < opt.ExcessMinTicks)
		{
			return new ExcessReading
			{
				Status = MethodStatus.NotDetected,
				Direction = direction,
				SpacePoints = space,
				SpaceTicks = ticks,
				FirstExtreme = firstExtreme,
				SecondExtreme = secondExtreme,
				Note = $"SIN EXCESO: {Format(ticks)} TICKS MENOR A EXCESS MIN TICKS ({opt.ExcessMinTicks})"
			};
		}

		return new ExcessReading
		{
			Status = MethodStatus.Detected,
			Direction = direction,
			SpacePoints = space,
			SpaceTicks = ticks,
			FirstExtreme = firstExtreme,
			SecondExtreme = secondExtreme,
			Note = $"EXCESO {(bullish ? "ALCISTA" : "BAJISTA")} {Format(space)} PTS ({Format(ticks)} TICKS)"
		};
	}

	private static ExcessReading Undetermined(string note) => new()
	{
		Status = MethodStatus.Undetermined,
		Note = note
	};

	internal static decimal Ticks(decimal points, decimal tickSize) =>
		tickSize > 0m ? points / tickSize : 0m;

	internal static string Format(decimal value) =>
		value.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>
/// Poor High/Low (docs/05 §2.3): two or more consecutive 30m candles with
/// equal highs or lows inside a tolerance of 0-2 ticks. Informative only.
/// </summary>
public static class PoorHighLowAnalyzer
{
	public static PoorHighLowReading Analyze(
		IReadOnlyList<Candle30>? completed,
		decimal tickSize,
		MethodOptions? options)
	{
		var opt = (options ?? new MethodOptions()).Normalized();

		if (completed is null || completed.Count == 0)
			return Undetermined("SIN VELAS 30M RTH");

		if (tickSize <= 0m)
			return Undetermined("SIN TICK SIZE");

		var ordered = completed.OrderBy(c => c.Index).ToList();
		var tolerance = opt.PoorToleranceTicks * tickSize;
		var high = FindRun(ordered, c => c.High, tolerance, opt.PoorToleranceTicks, "POOR HIGH");
		var low = FindRun(ordered, c => c.Low, tolerance, opt.PoorToleranceTicks, "POOR LOW");
		var detected = high.Detected || low.Detected;

		return new PoorHighLowReading
		{
			Status = detected
				? MethodStatus.Detected
				: ordered.Count < 2 ? MethodStatus.Undetermined : MethodStatus.NotDetected,
			High = high,
			Low = low,
			Note = detected
				? string.Join("; ", new[] { high.Note, low.Note }.Where(n => n.Length > 0))
				: ordered.Count < 2 ? "SIN VELAS 30M SUFICIENTES" : "SIN POOR HIGH/LOW"
		};
	}

	private static PoorExtremeReading FindRun(
		IReadOnlyList<Candle30> ordered,
		Func<Candle30, decimal> selector,
		decimal tolerance,
		int toleranceTicks,
		string label)
	{
		PoorExtremeReading? best = null;
		var start = 0;
		var runCount = 1;

		for (var i = 0; i < ordered.Count; i++)
		{
			if (i > 0)
			{
				var consecutive = ordered[i].Index == ordered[i - 1].Index + 1;
				var equal = Math.Abs(selector(ordered[i]) - selector(ordered[i - 1])) <= tolerance;

				if (consecutive && equal)
				{
					runCount++;
				}
				else
				{
					start = i;
					runCount = 1;
				}
			}

			if (runCount >= 2)
			{
				var value = selector(ordered[i]);
				best = new PoorExtremeReading
				{
					Detected = true,
					Price = value,
					CandleCount = runCount,
					StartIndex = ordered[start].Index,
					EndIndex = ordered[i].Index,
					ToleranceTicks = toleranceTicks,
					Note = $"{label} {ExcessAnalyzer.Format(value)} ({runCount} VELAS, TOL {toleranceTicks} TICKS)"
				};
			}
		}

		return best ?? new PoorExtremeReading { ToleranceTicks = toleranceTicks };
	}

	private static PoorHighLowReading Undetermined(string note) => new()
	{
		Status = MethodStatus.Undetermined,
		Note = note
	};
}

/// <summary>
/// Weak High/Low (docs/05 §2.5 and docs/06 manual): exact mechanical reaction
/// at an obvious reference (POC, ONH/ONL, PH/PL, VAH/VAL, Half GAP), or
/// stagnation inside 1-2 points of a reference for 1-3 hours or 2-4 attempts.
/// Informative only.
/// </summary>
public static class WeakHighLowAnalyzer
{
	public static WeakHighLowReading Analyze(
		IReadOnlyList<Candle30>? completed,
		IReadOnlyList<MethodReferenceLevel>? references,
		decimal tickSize,
		MethodOptions? options)
	{
		var opt = (options ?? new MethodOptions()).Normalized();

		if (completed is null || completed.Count == 0)
			return Undetermined("SIN VELAS 30M RTH");

		if (tickSize <= 0m)
			return Undetermined("SIN TICK SIZE");

		var validReferences = (references ?? Array.Empty<MethodReferenceLevel>())
			.Where(r => r.Price > 0m)
			.ToList();

		if (validReferences.Count == 0)
			return Undetermined("SIN REFERENCIAS");

		var ordered = completed.OrderBy(c => c.Index).ToList();
		var tolerance = opt.WeakTouchToleranceTicks * tickSize;
		WeakExtremeReading? high = null;
		WeakExtremeReading? low = null;

		foreach (var candle in ordered)
		{
			foreach (var reference in validReferences)
			{
				var highDistance = Math.Abs(candle.High - reference.Price);
				var lowDistance = Math.Abs(candle.Low - reference.Price);

				if (highDistance <= tolerance && candle.Close < reference.Price)
				{
					var candidate = new WeakExtremeReading
					{
						Detected = true,
						Mode = WeakExtremeMode.ReferenceReaction,
						LevelName = reference.Name,
						LevelPrice = reference.Price,
						Price = candle.High,
						CandleIndex = candle.Index,
						DistanceTicks = ExcessAnalyzer.Ticks(highDistance, tickSize),
						Note = $"WEAK HIGH POR REACCIÓN EN {reference.Name} ({ExcessAnalyzer.Format(reference.Price)}) C= {candle.Index}"
					};

					if (IsMoreRecent(high, candidate))
						high = candidate;
				}

				if (lowDistance <= tolerance && candle.Close > reference.Price)
				{
					var candidate = new WeakExtremeReading
					{
						Detected = true,
						Mode = WeakExtremeMode.ReferenceReaction,
						LevelName = reference.Name,
						LevelPrice = reference.Price,
						Price = candle.Low,
						CandleIndex = candle.Index,
						DistanceTicks = ExcessAnalyzer.Ticks(lowDistance, tickSize),
						Note = $"WEAK LOW POR REACCIÓN EN {reference.Name} ({ExcessAnalyzer.Format(reference.Price)}) C= {candle.Index}"
					};

					if (IsMoreRecent(low, candidate))
						low = candidate;
				}
			}
		}

		foreach (var reference in validReferences)
		{
			var start = 0;

			for (var i = 0; i < ordered.Count; i++)
			{
				var candle = ordered[i];
				var inside = candle.High <= reference.Price + opt.WeakStagnationDistancePoints
					&& candle.Low >= reference.Price - opt.WeakStagnationDistancePoints;

				if (!inside)
				{
					start = i + 1;
					continue;
				}

				if (i > start && candle.Index != ordered[i - 1].Index + 1)
					start = i;

				var count = i - start + 1;

				if (count < 2)
					continue;

				var durationHours = count * MarketContextEngine.CandleMinutes / 60m;
				var attempts = 0;
				var runHigh = decimal.MinValue;
				var runLow = decimal.MaxValue;

				for (var j = start; j <= i; j++)
				{
					var inner = ordered[j];
					runHigh = Math.Max(runHigh, inner.High);
					runLow = Math.Min(runLow, inner.Low);

					if (inner.High >= reference.Price - tolerance && inner.Low <= reference.Price + tolerance)
						attempts++;
				}

				if (durationHours < opt.WeakStagnationMinHours && attempts < opt.WeakStagnationAttempts)
					continue;

				var midpoint = (runHigh + runLow) / 2m;
				var isHigh = reference.Price >= midpoint;
				var price = isHigh ? runHigh : runLow;
				var candidate = new WeakExtremeReading
				{
					Detected = true,
					Mode = WeakExtremeMode.Stagnation,
					LevelName = reference.Name,
					LevelPrice = reference.Price,
					Price = price,
					CandleIndex = candle.Index,
					DistanceTicks = ExcessAnalyzer.Ticks(Math.Abs(price - reference.Price), tickSize),
					Note = $"WEAK {(isHigh ? "HIGH" : "LOW")} POR ESTANCAMIENTO EN {reference.Name} ({ExcessAnalyzer.Format(reference.Price)}) {count} VELAS / {ExcessAnalyzer.Format(durationHours)} H / {attempts} INTENTOS"
				};

				if (isHigh)
				{
					if (IsMoreRecent(high, candidate))
						high = candidate;
				}
				else
				{
					if (IsMoreRecent(low, candidate))
						low = candidate;
				}
			}
		}

		var detected = (high?.Detected ?? false) || (low?.Detected ?? false);

		return new WeakHighLowReading
		{
			Status = detected ? MethodStatus.Detected : MethodStatus.NotDetected,
			High = high ?? new WeakExtremeReading(),
			Low = low ?? new WeakExtremeReading(),
			Note = detected
				? string.Join("; ", new[] { high?.Note, low?.Note }.Where(n => !string.IsNullOrEmpty(n)))
				: "SIN WEAK HIGH/LOW"
		};
	}

	private static bool IsMoreRecent(WeakExtremeReading? current, WeakExtremeReading candidate)
	{
		if (current is null || !current.Detected)
			return true;

		if (candidate.CandleIndex != current.CandleIndex)
			return candidate.CandleIndex > current.CandleIndex;

		if (candidate.Mode != current.Mode)
			return candidate.Mode == WeakExtremeMode.ReferenceReaction;

		if (candidate.DistanceTicks != current.DistanceTicks)
			return candidate.DistanceTicks < current.DistanceTicks;

		return string.CompareOrdinal(candidate.LevelName, current.LevelName) < 0;
	}

	private static WeakHighLowReading Undetermined(string note) => new()
	{
		Status = MethodStatus.Undetermined,
		Note = note
	};
}

/// <summary>
/// Rule of 50 % (docs/05 §2.5): two or three consecutive 30m candles that
/// return at least 50 % of their range. It evaluates the forming candle while
/// it is open (also in the first 30m candle and in the closing liquidation)
/// and falls back to closed candles when the chart has no intraday data.
/// Informative only.
/// </summary>
public static class ReturnsHalfAnalyzer
{
	public static ReturnsHalfReading Analyze(
		IReadOnlyList<Candle30>? completed,
		Candle30? forming,
		bool hasIntradayBars,
		MethodOptions? options)
	{
		var opt = (options ?? new MethodOptions()).Normalized();
		var required = opt.ReturnsHalfRun;
		var closed = completed ?? Array.Empty<Candle30>();
		var useIntraday = hasIntradayBars && forming is not null;

		if (closed.Count == 0 && !useIntraday)
			return Undetermined("SIN VELAS 30M RTH");

		var sequence = new List<Candle30>(closed);

		if (useIntraday && forming is { } current)
			sequence.Add(current);

		var run = 0;

		for (var i = sequence.Count - 1; i >= 0; i--)
		{
			if (ReturnsHalf(sequence[i]))
				run++;
			else
				break;
		}

		var detected = run >= required;
		var criterion = useIntraday
			? ReturnsHalfReading.IntradayCriterion
			: ReturnsHalfReading.ClosedFallbackCriterion;

		return new ReturnsHalfReading
		{
			Status = detected ? MethodStatus.Detected : MethodStatus.NotDetected,
			Detected = detected,
			RunCount = run,
			RequiredRun = required,
			Criterion = criterion,
			Note = detected
				? $"REGLA 50 %: {run} VELAS SEGUIDAS ({criterion})"
				: $"SIN REGLA 50 %: {run} DE {required} VELAS ({criterion})"
		};
	}

	/// <summary>Same formula as MarketContextEngine.ReturnsHalf and SessionEngine.</summary>
	public static bool ReturnsHalf(Candle30 candle)
	{
		var range = candle.High - candle.Low;

		if (range <= 0m)
			return false;

		var returned = candle.Close >= candle.Open
			? (candle.High - candle.Close) * 2m
			: (candle.Close - candle.Low) * 2m;

		return returned >= range;
	}

	private static ReturnsHalfReading Undetermined(string note) => new()
	{
		Status = MethodStatus.Undetermined,
		Note = note
	};
}

/// <summary>
/// Builds the informative reading of the AI SCENARIOS Method layer. It reads
/// the Core snapshot and the 30m RTH candles built by RthCandleTracker, and
/// never writes to the Core or changes a scenario state.
/// </summary>
public static class MethodEngine
{
	public const string Source = "AIScenarios.Method.MethodEngine";

	public static MethodReading Build(
		SessionSnapshot? snapshot,
		SessionSpec? spec,
		MethodCandleSet? candles,
		decimal tickSize,
		MethodOptions? options = null)
	{
		if (snapshot is null || !snapshot.HasData)
			return MethodReading.Undetermined("SIN DATOS");

		if (candles is null || !candles.HasRthData)
		{
			var hasCandles = candles is not null && (candles.Completed.Count > 0 || candles.Forming is not null);
			var reason = !string.IsNullOrWhiteSpace(candles?.UnavailableReason)
				? candles!.UnavailableReason
				: candles is not null && !candles.IsInRth && hasCandles
					? "FUERA DE RTH: ESPERANDO APERTURA"
					: "SIN VELAS 30M RTH";

			return MethodReading.Undetermined(reason);
		}

		var opt = (options ?? new MethodOptions()).Normalized();
		var completed = candles.Completed ?? Array.Empty<Candle30>();

		return new MethodReading
		{
			Excess = ExcessAnalyzer.Analyze(completed, snapshot.OpeningType, tickSize, opt),
			PoorHighLow = PoorHighLowAnalyzer.Analyze(completed, tickSize, opt),
			WeakHighLow = WeakHighLowAnalyzer.Analyze(completed, BuildReferences(snapshot), tickSize, opt),
			ReturnsHalf = ReturnsHalfAnalyzer.Analyze(completed, candles.Forming, candles.HasIntradayBars, opt)
		};
	}

	/// <summary>Obvious reference levels available in the Core snapshot.</summary>
	public static IReadOnlyList<MethodReferenceLevel> BuildReferences(SessionSnapshot snapshot)
	{
		var list = new List<MethodReferenceLevel>();

		if (snapshot.Overnight.IsFormed)
		{
			Add("ONH", "R-01", snapshot.Overnight.High);
			Add("ONL", "R-01", snapshot.Overnight.Low);
		}

		if (snapshot.PreviousRth.IsFormed)
		{
			Add("PH", "R-04", snapshot.PreviousRth.High);
			Add("PL", "R-04", snapshot.PreviousRth.Low);
		}

		Add("POC", "R-08", snapshot.Poc);
		Add("VAH", "R-08", snapshot.ValueAreaHigh);
		Add("VAL", "R-08", snapshot.ValueAreaLow);
		Add("RTH-POC", "R-09", snapshot.RthPoc);
		Add("RTH-VAH", "R-09", snapshot.RthValueAreaHigh);
		Add("RTH-VAL", "R-09", snapshot.RthValueAreaLow);
		Add("PREV-POC", "R-09b", snapshot.PreviousPoc);
		Add("PREV-VAH", "R-09b", snapshot.PreviousValueAreaHigh);
		Add("PREV-VAL", "R-09b", snapshot.PreviousValueAreaLow);

		if (snapshot.Gap.IsValid)
			Add("HALF-GAP", "G-05", snapshot.Gap.HalfGap);

		return list;

		void Add(string name, string ruleId, decimal? price)
		{
			if (price is { } value && value > 0m)
			{
				list.Add(new MethodReferenceLevel
				{
					Name = name,
					RuleId = ruleId,
					Price = value
				});
			}
		}
	}
}
