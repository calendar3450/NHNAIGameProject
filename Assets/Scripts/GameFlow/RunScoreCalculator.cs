using System;

namespace Game.GameFlow
{
    public readonly struct FloorTimeScore
    {
        public FloorTimeScore(FloorGrade grade, long score)
        {
            if (grade <= FloorGrade.None || grade > FloorGrade.S)
            {
                throw new ArgumentOutOfRangeException(nameof(grade));
            }

            if (score < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(score));
            }

            Grade = grade;
            Score = score;
        }

        public FloorGrade Grade { get; }
        public long Score { get; }
    }

    public readonly struct KillScoreBreakdown
    {
        public KillScoreBreakdown(long normalScore, long eliteScore, long bossScore)
        {
            if (normalScore < 0L || eliteScore < 0L || bossScore < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(normalScore));
            }

            NormalScore = normalScore;
            EliteScore = eliteScore;
            BossScore = bossScore;
            TotalScore = RunScoreCalculator.SaturatingAdd(
                RunScoreCalculator.SaturatingAdd(normalScore, eliteScore),
                bossScore);
        }

        public long NormalScore { get; }
        public long EliteScore { get; }
        public long BossScore { get; }
        public long TotalScore { get; }
    }

    public readonly struct RunScoreBreakdown
    {
        public RunScoreBreakdown(long completedFloorScore, long incompleteFloorScore)
        {
            if (completedFloorScore < 0L || incompleteFloorScore < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(completedFloorScore));
            }

            CompletedFloorScore = completedFloorScore;
            IncompleteFloorScore = incompleteFloorScore;
            FinalScore = RunScoreCalculator.SaturatingAdd(completedFloorScore, incompleteFloorScore);
        }

        public long CompletedFloorScore { get; }
        public long IncompleteFloorScore { get; }
        public long FinalScore { get; }
    }

    public sealed class RunScoreCalculator
    {
        private readonly EndlessRunBalance _balance;

        public RunScoreCalculator(EndlessRunBalance balance)
        {
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
        }

        public FloorTimeScore CalculateFloorTimeScore(int floor, double completionSeconds)
        {
            if (floor <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(floor));
            }

            if (double.IsNaN(completionSeconds)
                || double.IsInfinity(completionSeconds)
                || completionSeconds < 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(completionSeconds));
            }

            FloorTimeThresholds thresholds = _balance.GetFloorTimeThresholds(floor);
            FloorGrade grade = ResolveGrade(completionSeconds, thresholds);
            return new FloorTimeScore(grade, _balance.GetTimeScore(grade));
        }

        private static FloorGrade ResolveGrade(
            double completionSeconds,
            FloorTimeThresholds thresholds)
        {
            if (completionSeconds <= thresholds.SSeconds) return FloorGrade.S;
            if (completionSeconds <= thresholds.ASeconds) return FloorGrade.A;
            if (completionSeconds <= thresholds.BSeconds) return FloorGrade.B;
            if (completionSeconds <= thresholds.CSeconds) return FloorGrade.C;
            return FloorGrade.OverLimit;
        }

        public KillScoreBreakdown CalculateKillScore(RunKillStatistics statistics)
        {
            return new KillScoreBreakdown(
                SaturatingMultiply(statistics.NormalKills, _balance.NormalKillScore),
                SaturatingMultiply(statistics.EliteKills, _balance.EliteKillScore),
                SaturatingMultiply(statistics.BossKills, _balance.BossKillScore));
        }

        public FloorRunRecord CalculateCompletedFloorScore(
            int floor,
            double completionSeconds,
            RunKillStatistics statistics)
        {
            FloorTimeScore time = CalculateFloorTimeScore(floor, completionSeconds);
            KillScoreBreakdown kills = CalculateKillScore(statistics);
            long rawScore = SaturatingAdd(
                SaturatingAdd(_balance.ClearScore, kills.TotalScore),
                time.Score);
            long multiplierPercent = CalculateMultiplierPercent(floor);
            return new FloorRunRecord(
                floor,
                isCompleted: true,
                completionSeconds,
                time.Grade,
                statistics,
                _balance.ClearScore,
                kills,
                time.Score,
                multiplierPercent,
                CalculateFinalFloorScore(rawScore, multiplierPercent));
        }

        public FloorRunRecord CalculateIncompleteFloorScore(
            int floor,
            double elapsedSeconds,
            RunKillStatistics statistics)
        {
            if (floor <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(floor));
            }

            if (double.IsNaN(elapsedSeconds)
                || double.IsInfinity(elapsedSeconds)
                || elapsedSeconds < 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
            }

            KillScoreBreakdown kills = CalculateKillScore(statistics);
            long multiplierPercent = CalculateMultiplierPercent(floor);
            return new FloorRunRecord(
                floor,
                isCompleted: false,
                elapsedSeconds,
                FloorGrade.None,
                statistics,
                clearScore: 0L,
                kills,
                timeScore: 0L,
                multiplierPercent,
                CalculateFinalFloorScore(kills.TotalScore, multiplierPercent));
        }

        public long CalculateFinalFloorScore(int floor, long rawScore)
        {
            if (floor <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(floor));
            }

            if (rawScore < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(rawScore));
            }

            return CalculateFinalFloorScore(rawScore, CalculateMultiplierPercent(floor));
        }

        public long CalculateMultiplierPercent(int floor)
        {
            if (floor <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(floor));
            }

            return SaturatingAdd(100L, SaturatingMultiply(floor - 1L, _balance.FloorScoreMultiplierStepPercent));
        }

        internal static long SaturatingAdd(long left, long right)
        {
            if (left < 0L || right < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(left));
            }

            return left > long.MaxValue - right ? long.MaxValue : left + right;
        }

        internal static long SaturatingMultiply(long left, long right)
        {
            if (left < 0L || right < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(left));
            }

            if (left == 0L || right == 0L)
            {
                return 0L;
            }

            return left > long.MaxValue / right ? long.MaxValue : left * right;
        }

        private static long CalculateFinalFloorScore(long rawScore, long multiplierPercent)
        {
            long whole = SaturatingMultiply(rawScore / 100L, multiplierPercent);
            long fractionalNumerator = SaturatingMultiply(rawScore % 100L, multiplierPercent);
            long fractional = fractionalNumerator / 100L;
            if (fractionalNumerator % 100L >= 50L)
            {
                fractional = SaturatingAdd(fractional, 1L);
            }

            return SaturatingAdd(whole, fractional);
        }
    }
}
