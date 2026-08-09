using System;

namespace Game.GameFlow
{
    public sealed class FloorRunRecord
    {
        internal FloorRunRecord(
            int floor,
            bool isCompleted,
            double completionSeconds,
            FloorGrade grade,
            RunKillStatistics killStatistics,
            long clearScore,
            KillScoreBreakdown killScore,
            long timeScore,
            long multiplierPercent,
            long finalScore)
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

            if (grade < FloorGrade.None || grade > FloorGrade.S)
            {
                throw new ArgumentOutOfRangeException(nameof(grade));
            }

            if (clearScore < 0L || timeScore < 0L || multiplierPercent < 100L || finalScore < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(clearScore));
            }

            if (isCompleted && grade == FloorGrade.None)
            {
                throw new ArgumentException("A completed floor requires a time grade.", nameof(grade));
            }

            if (!isCompleted && (grade != FloorGrade.None || clearScore != 0L || timeScore != 0L))
            {
                throw new ArgumentException("An incomplete floor cannot award clear or time score.", nameof(isCompleted));
            }

            Floor = floor;
            IsCompleted = isCompleted;
            CompletionSeconds = completionSeconds;
            Grade = grade;
            KillStatistics = killStatistics;
            ClearScore = clearScore;
            KillScore = killScore;
            TimeScore = timeScore;
            RawScore = RunScoreCalculator.SaturatingAdd(
                RunScoreCalculator.SaturatingAdd(clearScore, killScore.TotalScore),
                timeScore);
            MultiplierPercent = multiplierPercent;
            FinalScore = finalScore;
        }

        public int Floor { get; }
        public bool IsCompleted { get; }
        public double CompletionSeconds { get; }
        public FloorGrade Grade { get; }
        public RunKillStatistics KillStatistics { get; }
        public long ClearScore { get; }
        public KillScoreBreakdown KillScore { get; }
        public long TimeScore { get; }
        public long RawScore { get; }
        public long MultiplierPercent { get; }
        public long FinalScore { get; }
        public double Multiplier => MultiplierPercent / 100d;
    }
}
