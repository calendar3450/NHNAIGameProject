using System;

namespace Game.GameFlow
{
    public enum FloorGrade
    {
        None = 0,
        OverLimit = 1,
        C = 2,
        B = 3,
        A = 4,
        S = 5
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
            long clearScore,
            long sTimeScore,
            long aTimeScore,
            long bTimeScore,
            long cTimeScore,
            long overLimitTimeScore,
            long normalKillScore,
            long eliteKillScore,
            long bossKillScore,
            long floorScoreMultiplierStepPercent)
        {
            ValidateThresholds(authoredFloorThresholds);
            ValidateFiniteAtLeastOne(difficultyGrowthMultiplier, nameof(difficultyGrowthMultiplier));
            ValidateFiniteAtLeastOne(floorTimeExtensionMultiplier, nameof(floorTimeExtensionMultiplier));
            ValidateNonNegative(clearScore, nameof(clearScore));
            ValidateTimeScores(sTimeScore, aTimeScore, bTimeScore, cTimeScore, overLimitTimeScore);
            ValidateNonNegative(normalKillScore, nameof(normalKillScore));
            ValidateNonNegative(eliteKillScore, nameof(eliteKillScore));
            ValidateNonNegative(bossKillScore, nameof(bossKillScore));
            ValidateNonNegative(floorScoreMultiplierStepPercent, nameof(floorScoreMultiplierStepPercent));

            _authoredFloorThresholds = (FloorTimeThresholds[])authoredFloorThresholds.Clone();
            DifficultyGrowthMultiplier = difficultyGrowthMultiplier;
            FloorTimeExtensionMultiplier = floorTimeExtensionMultiplier;
            ClearScore = clearScore;
            STimeScore = sTimeScore;
            ATimeScore = aTimeScore;
            BTimeScore = bTimeScore;
            CTimeScore = cTimeScore;
            OverLimitTimeScore = overLimitTimeScore;
            NormalKillScore = normalKillScore;
            EliteKillScore = eliteKillScore;
            BossKillScore = bossKillScore;
            FloorScoreMultiplierStepPercent = floorScoreMultiplierStepPercent;
        }

        public double DifficultyGrowthMultiplier { get; }
        public double FloorTimeExtensionMultiplier { get; }
        public long ClearScore { get; }
        public long STimeScore { get; }
        public long ATimeScore { get; }
        public long BTimeScore { get; }
        public long CTimeScore { get; }
        public long OverLimitTimeScore { get; }
        public long NormalKillScore { get; }
        public long EliteKillScore { get; }
        public long BossKillScore { get; }
        public long FloorScoreMultiplierStepPercent { get; }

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

        public long GetTimeScore(FloorGrade grade)
        {
            switch (grade)
            {
                case FloorGrade.S:
                    return STimeScore;
                case FloorGrade.A:
                    return ATimeScore;
                case FloorGrade.B:
                    return BTimeScore;
                case FloorGrade.C:
                    return CTimeScore;
                case FloorGrade.OverLimit:
                    return OverLimitTimeScore;
                default:
                    return 0L;
            }
        }

        public static EndlessRunBalance CreateDefault()
        {
            return new EndlessRunBalance(
                new[]
                {
                    new FloorTimeThresholds(300d, 480d, 720d, 900d),
                    new FloorTimeThresholds(420d, 660d, 960d, 1200d),
                    new FloorTimeThresholds(540d, 840d, 1200d, 1620d)
                },
                DefaultDifficultyGrowthMultiplier,
                DefaultFloorTimeExtensionMultiplier,
                500L,
                250L,
                200L,
                150L,
                100L,
                50L,
                2L,
                6L,
                20L,
                5L);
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

        private static void ValidateTimeScores(
            long sScore,
            long aScore,
            long bScore,
            long cScore,
            long overLimitScore)
        {
            ValidateNonNegative(overLimitScore, nameof(overLimitScore));
            if (sScore <= aScore
                || aScore <= bScore
                || bScore <= cScore
                || cScore <= overLimitScore)
            {
                throw new ArgumentException("Time scores must be ordered S > A > B > C > over-limit.");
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
