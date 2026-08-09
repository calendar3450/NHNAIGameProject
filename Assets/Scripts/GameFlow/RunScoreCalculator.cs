using System;

namespace Game.GameFlow
{
    public readonly struct FloorTimeScore
    {
        public FloorTimeScore(FloorGrade grade, long gradeBaseScore, long timeBonusScore)
        {
            if (gradeBaseScore < 0L || timeBonusScore < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(gradeBaseScore));
            }

            Grade = grade;
            GradeBaseScore = gradeBaseScore;
            TimeBonusScore = timeBonusScore;
            TotalScore = RunScoreCalculator.SaturatingAdd(gradeBaseScore, timeBonusScore);
        }

        public FloorGrade Grade { get; }
        public long GradeBaseScore { get; }
        public long TimeBonusScore { get; }
        public long TotalScore { get; }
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
        public RunScoreBreakdown(
            long floorPriorityScore,
            long accumulatedTimeScore,
            KillScoreBreakdown killScore,
            long rawSubordinateScore,
            long appliedSubordinateScore,
            long finalScore)
        {
            FloorPriorityScore = floorPriorityScore;
            AccumulatedTimeScore = accumulatedTimeScore;
            KillScore = killScore;
            RawSubordinateScore = rawSubordinateScore;
            AppliedSubordinateScore = appliedSubordinateScore;
            FinalScore = finalScore;
        }

        public long FloorPriorityScore { get; }
        public long AccumulatedTimeScore { get; }
        public KillScoreBreakdown KillScore { get; }
        public long RawSubordinateScore { get; }
        public long AppliedSubordinateScore { get; }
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
            if (completionSeconds <= thresholds.SSeconds)
            {
                return CalculateGradeScore(FloorGrade.S, completionSeconds, 0d, thresholds.SSeconds);
            }

            if (completionSeconds <= thresholds.ASeconds)
            {
                return CalculateGradeScore(
                    FloorGrade.A,
                    completionSeconds,
                    thresholds.SSeconds,
                    thresholds.ASeconds);
            }

            if (completionSeconds <= thresholds.BSeconds)
            {
                return CalculateGradeScore(
                    FloorGrade.B,
                    completionSeconds,
                    thresholds.ASeconds,
                    thresholds.BSeconds);
            }

            if (completionSeconds <= thresholds.CSeconds)
            {
                return CalculateGradeScore(
                    FloorGrade.C,
                    completionSeconds,
                    thresholds.BSeconds,
                    thresholds.CSeconds);
            }

            return new FloorTimeScore(FloorGrade.None, 0L, 0L);
        }

        public KillScoreBreakdown CalculateKillScore(RunKillStatistics statistics)
        {
            long normal = SaturatingMultiply(statistics.NormalKills, _balance.NormalKillScore);
            long elitePerKill = SaturatingAdd(_balance.NormalKillScore, _balance.EliteKillBonus);
            long bossPerKill = SaturatingAdd(_balance.NormalKillScore, _balance.BossKillBonus);
            long elite = SaturatingMultiply(statistics.EliteKills, elitePerKill);
            long boss = SaturatingMultiply(statistics.BossKills, bossPerKill);
            return new KillScoreBreakdown(normal, elite, boss);
        }

        public RunScoreBreakdown CalculateRunScore(
            int completedFloorCount,
            long accumulatedTimeScore,
            KillScoreBreakdown killScore)
        {
            if (completedFloorCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(completedFloorCount));
            }

            if (accumulatedTimeScore < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(accumulatedTimeScore));
            }

            long floorPriorityScore = SaturatingMultiply(completedFloorCount, _balance.FloorPriorityUnit);
            long rawSubordinateScore = SaturatingAdd(accumulatedTimeScore, killScore.TotalScore);
            long appliedSubordinateScore = Math.Min(_balance.SubordinateScoreCap, rawSubordinateScore);
            long finalScore = SaturatingAdd(floorPriorityScore, appliedSubordinateScore);
            return new RunScoreBreakdown(
                floorPriorityScore,
                accumulatedTimeScore,
                killScore,
                rawSubordinateScore,
                appliedSubordinateScore,
                finalScore);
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

        private FloorTimeScore CalculateGradeScore(
            FloorGrade grade,
            double completionSeconds,
            double lowerBound,
            double upperBound)
        {
            double clampedTime = Math.Max(lowerBound, Math.Min(upperBound, completionSeconds));
            double interval = upperBound - lowerBound;
            double normalizedBonus = interval <= 0d
                ? 0d
                : (upperBound - clampedTime) / interval;
            long timeBonus = (long)Math.Floor(normalizedBonus * _balance.MaximumTimeBonus);
            timeBonus = Math.Max(0L, Math.Min(_balance.MaximumTimeBonus, timeBonus));
            return new FloorTimeScore(grade, _balance.GetGradeBaseScore(grade), timeBonus);
        }
    }
}
