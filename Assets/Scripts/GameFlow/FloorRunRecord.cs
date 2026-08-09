using System;

namespace Game.GameFlow
{
    public sealed class FloorRunRecord
    {
        public FloorRunRecord(
            int floor,
            double completionSeconds,
            FloorGrade grade,
            long gradeBaseScore,
            long timeBonusScore)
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

            if (gradeBaseScore < 0L || timeBonusScore < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(gradeBaseScore), "Floor score components cannot be negative.");
            }

            if (grade == FloorGrade.None && (gradeBaseScore != 0L || timeBonusScore != 0L))
            {
                throw new ArgumentException("An ungraded completed floor must have zero time score.", nameof(grade));
            }

            Floor = floor;
            CompletionSeconds = completionSeconds;
            Grade = grade;
            GradeBaseScore = gradeBaseScore;
            TimeBonusScore = timeBonusScore;
            TotalTimeScore = RunScoreCalculator.SaturatingAdd(gradeBaseScore, timeBonusScore);
        }

        public int Floor { get; }
        public double CompletionSeconds { get; }
        public FloorGrade Grade { get; }
        public long GradeBaseScore { get; }
        public long TimeBonusScore { get; }
        public long TotalTimeScore { get; }
    }
}
