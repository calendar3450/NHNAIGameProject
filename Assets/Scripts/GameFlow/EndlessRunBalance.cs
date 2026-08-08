using System;

namespace Game.GameFlow
{
    public enum FloorGrade
    {
        None = 0,
        C = 1,
        B = 2,
        A = 3,
        S = 4
    }

    public readonly struct FloorTimeThresholds : IEquatable<FloorTimeThresholds>
    {
        public FloorTimeThresholds(double sSeconds, double aSeconds, double bSeconds, double cSeconds)
        {
            SSeconds = sSeconds;
            ASeconds = aSeconds;
            BSeconds = bSeconds;
            CSeconds = cSeconds;
        }

        public double SSeconds { get; }
        public double ASeconds { get; }
        public double BSeconds { get; }
        public double CSeconds { get; }

        public bool Equals(FloorTimeThresholds other)
        {
            return SSeconds.Equals(other.SSeconds)
                && ASeconds.Equals(other.ASeconds)
                && BSeconds.Equals(other.BSeconds)
                && CSeconds.Equals(other.CSeconds);
        }

        public override bool Equals(object obj)
        {
            return obj is FloorTimeThresholds other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hashCode = SSeconds.GetHashCode();
                hashCode = (hashCode * 397) ^ ASeconds.GetHashCode();
                hashCode = (hashCode * 397) ^ BSeconds.GetHashCode();
                hashCode = (hashCode * 397) ^ CSeconds.GetHashCode();
                return hashCode;
            }
        }

        public static bool operator ==(FloorTimeThresholds left, FloorTimeThresholds right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(FloorTimeThresholds left, FloorTimeThresholds right)
        {
            return !left.Equals(right);
        }
    }

    public sealed class EndlessRunBalance
    {
        public const double DefaultDifficultyGrowthMultiplier = 1.1d;
        public const double DefaultFloorTimeExtensionMultiplier = 1.1d;

        private readonly FloorTimeThresholds[] _authoredFloorThresholds;

        public EndlessRunBalance(
            FloorTimeThresholds[] authoredFloorThresholds,
            double difficultyGrowthMultiplier,
            double floorTimeExtensionMultiplier,
            long sGradeBaseScore,
            long aGradeBaseScore,
            long bGradeBaseScore,
            long cGradeBaseScore,
            long maximumTimeBonus,
            long normalKillScore,
            long eliteKillBonus,
            long bossKillBonus,
            long floorPriorityUnit,
            long subordinateScoreCap)
        {
            ValidateThresholds(authoredFloorThresholds);
            ValidateFiniteAtLeastOne(difficultyGrowthMultiplier, nameof(difficultyGrowthMultiplier));
            ValidateFiniteAtLeastOne(floorTimeExtensionMultiplier, nameof(floorTimeExtensionMultiplier));
            ValidateGradeScores(
                sGradeBaseScore,
                aGradeBaseScore,
                bGradeBaseScore,
                cGradeBaseScore,
                maximumTimeBonus);
            ValidateNonNegative(normalKillScore, nameof(normalKillScore));
            ValidateNonNegative(eliteKillBonus, nameof(eliteKillBonus));
            ValidateNonNegative(bossKillBonus, nameof(bossKillBonus));

            if (floorPriorityUnit <= 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(floorPriorityUnit), "Floor priority unit must be positive.");
            }

            if (subordinateScoreCap < 0L || subordinateScoreCap >= floorPriorityUnit)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(subordinateScoreCap),
                    "Subordinate score cap must be non-negative and lower than the floor priority unit.");
            }

            _authoredFloorThresholds = (FloorTimeThresholds[])authoredFloorThresholds.Clone();
            DifficultyGrowthMultiplier = difficultyGrowthMultiplier;
            FloorTimeExtensionMultiplier = floorTimeExtensionMultiplier;
            SGradeBaseScore = sGradeBaseScore;
            AGradeBaseScore = aGradeBaseScore;
            BGradeBaseScore = bGradeBaseScore;
            CGradeBaseScore = cGradeBaseScore;
            MaximumTimeBonus = maximumTimeBonus;
            NormalKillScore = normalKillScore;
            EliteKillBonus = eliteKillBonus;
            BossKillBonus = bossKillBonus;
            FloorPriorityUnit = floorPriorityUnit;
            SubordinateScoreCap = subordinateScoreCap;
        }

        public double DifficultyGrowthMultiplier { get; }
        public double FloorTimeExtensionMultiplier { get; }
        public long SGradeBaseScore { get; }
        public long AGradeBaseScore { get; }
        public long BGradeBaseScore { get; }
        public long CGradeBaseScore { get; }
        public long MaximumTimeBonus { get; }
        public long NormalKillScore { get; }
        public long EliteKillBonus { get; }
        public long BossKillBonus { get; }
        public long FloorPriorityUnit { get; }
        public long SubordinateScoreCap { get; }

        public FloorTimeThresholds GetFloorTimeThresholds(int floor)
        {
            if (floor <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(floor), "Floor must be positive.");
            }

            if (floor <= _authoredFloorThresholds.Length)
            {
                return _authoredFloorThresholds[floor - 1];
            }

            FloorTimeThresholds source = _authoredFloorThresholds[_authoredFloorThresholds.Length - 1];
            double multiplier = CalculateFiniteExtensionMultiplier(
                floor - _authoredFloorThresholds.Length,
                source.CSeconds);
            return new FloorTimeThresholds(
                ScaleAndRoundThreshold(source.SSeconds, multiplier),
                ScaleAndRoundThreshold(source.ASeconds, multiplier),
                ScaleAndRoundThreshold(source.BSeconds, multiplier),
                ScaleAndRoundThreshold(source.CSeconds, multiplier));
        }

        public long GetGradeBaseScore(FloorGrade grade)
        {
            switch (grade)
            {
                case FloorGrade.S:
                    return SGradeBaseScore;
                case FloorGrade.A:
                    return AGradeBaseScore;
                case FloorGrade.B:
                    return BGradeBaseScore;
                case FloorGrade.C:
                    return CGradeBaseScore;
                default:
                    return 0L;
            }
        }

        public static EndlessRunBalance CreateDefault()
        {
            return new EndlessRunBalance(
                new[]
                {
                    new FloorTimeThresholds(180d, 240d, 300d, 420d),
                    new FloorTimeThresholds(240d, 330d, 420d, 540d),
                    new FloorTimeThresholds(300d, 420d, 540d, 720d)
                },
                DefaultDifficultyGrowthMultiplier,
                DefaultFloorTimeExtensionMultiplier,
                10000L,
                7500L,
                5000L,
                2500L,
                2499L,
                100L,
                400L,
                1900L,
                1000000L,
                999999L);
        }

        private static void ValidateThresholds(FloorTimeThresholds[] thresholds)
        {
            if (thresholds == null || thresholds.Length != 3)
            {
                throw new ArgumentException("Exactly three authored floor threshold rows are required.", nameof(thresholds));
            }

            for (int index = 0; index < thresholds.Length; index++)
            {
                FloorTimeThresholds row = thresholds[index];
                if (!IsFinitePositive(row.SSeconds)
                    || !IsFinitePositive(row.ASeconds)
                    || !IsFinitePositive(row.BSeconds)
                    || !IsFinitePositive(row.CSeconds)
                    || row.SSeconds >= row.ASeconds
                    || row.ASeconds >= row.BSeconds
                    || row.BSeconds >= row.CSeconds)
                {
                    throw new ArgumentException(
                        $"Floor {index + 1} thresholds must be finite, positive, and ordered S < A < B < C.",
                        nameof(thresholds));
                }
            }
        }

        private static void ValidateGradeScores(
            long sScore,
            long aScore,
            long bScore,
            long cScore,
            long maximumTimeBonus)
        {
            ValidateNonNegative(cScore, nameof(cScore));
            if (sScore <= aScore || aScore <= bScore || bScore <= cScore)
            {
                throw new ArgumentException("Grade base scores must be ordered S > A > B > C.");
            }

            if (maximumTimeBonus < 0L
                || maximumTimeBonus > sScore - aScore
                || maximumTimeBonus > aScore - bScore
                || maximumTimeBonus > bScore - cScore)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumTimeBonus),
                    "Maximum time bonus cannot exceed an adjacent grade base-score gap.");
            }
        }

        private double CalculateFiniteExtensionMultiplier(int exponent, double saturationBase)
        {
            double multiplier = Math.Pow(FloorTimeExtensionMultiplier, exponent);
            if (double.IsNaN(multiplier) || double.IsInfinity(multiplier))
            {
                return double.MaxValue / saturationBase;
            }

            return Math.Min(multiplier, double.MaxValue / saturationBase);
        }

        private static double ScaleAndRoundThreshold(double sourceSeconds, double multiplier)
        {
            double scaled = sourceSeconds * multiplier;
            if (double.IsNaN(scaled) || double.IsInfinity(scaled))
            {
                return double.MaxValue;
            }

            return Math.Round(scaled, MidpointRounding.ToEven);
        }

        private static void ValidateFiniteAtLeastOne(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 1d)
            {
                throw new ArgumentOutOfRangeException(parameterName, "Multiplier must be finite and at least one.");
            }
        }

        private static void ValidateNonNegative(long value, string parameterName)
        {
            if (value < 0L)
            {
                throw new ArgumentOutOfRangeException(parameterName, "Score values cannot be negative.");
            }
        }

        private static bool IsFinitePositive(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value > 0d;
        }
    }
}
