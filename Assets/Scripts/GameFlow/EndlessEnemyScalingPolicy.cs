using System;

namespace Game.GameFlow
{
    public sealed class EndlessEnemyScalingPolicy
    {
        private readonly double _growthMultiplier;
        private int _cachedFloor;
        private double _cachedMultiplier;

        public EndlessEnemyScalingPolicy(EndlessRunBalance balance)
        {
            if (balance == null)
            {
                throw new ArgumentNullException(nameof(balance));
            }

            _growthMultiplier = balance.DifficultyGrowthMultiplier;
        }

        public double GetMultiplier(int floor)
        {
            if (floor <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(floor), "Floor must be positive.");
            }

            if (floor == _cachedFloor)
            {
                return _cachedMultiplier;
            }

            double multiplier = Math.Pow(_growthMultiplier, floor - 1);
            _cachedFloor = floor;
            _cachedMultiplier = double.IsNaN(multiplier) || double.IsInfinity(multiplier)
                ? double.MaxValue
                : multiplier;
            return _cachedMultiplier;
        }

        public int ScaleMaximumHealth(int baseMaximumHealth, int floor)
        {
            if (baseMaximumHealth < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(baseMaximumHealth));
            }

            return ScaleToInt(baseMaximumHealth, floor, minimum: 1);
        }

        public int ScaleDirectDamage(int baseDamage, int floor)
        {
            if (baseDamage < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(baseDamage));
            }

            return ScaleToInt(baseDamage, floor, minimum: 0);
        }

        private int ScaleToInt(int baseValue, int floor, int minimum)
        {
            double scaled = baseValue * GetMultiplier(floor);
            if (double.IsNaN(scaled))
            {
                throw new ArithmeticException("Enemy scaling produced an invalid numeric result.");
            }

            if (double.IsInfinity(scaled) || scaled >= int.MaxValue)
            {
                return int.MaxValue;
            }

            double rounded = Math.Round(scaled, MidpointRounding.ToEven);
            if (rounded <= minimum)
            {
                return minimum;
            }

            return (int)rounded;
        }
    }
}
