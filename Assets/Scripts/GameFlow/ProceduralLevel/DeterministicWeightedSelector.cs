using System;
using System.Collections.Generic;

namespace Game.GameFlow.ProceduralLevel
{
    public static class DeterministicWeightedSelector
    {
        public static int SelectIndex(
            int seed,
            int x,
            int y,
            int salt,
            IReadOnlyList<int> weights)
        {
            int totalWeight = ValidateAndTotal(weights);
            return SelectIndexPrevalidated(seed, x, y, salt, weights, totalWeight);
        }

        internal static int SelectIndexPrevalidated(
            int seed,
            int x,
            int y,
            int salt,
            IReadOnlyList<int> weights,
            int totalWeight)
        {
            uint hash = Mix(seed, x, y, salt);
            int sample = (int)(((ulong)hash * (uint)totalWeight) >> 32);
            int cumulative = 0;
            for (int index = 0; index < weights.Count; index++)
            {
                cumulative += weights[index];
                if (sample < cumulative)
                {
                    return index;
                }
            }

            return weights.Count - 1;
        }

        public static int ValidateAndTotal(IReadOnlyList<int> weights)
        {
            if (weights == null || weights.Count == 0)
            {
                throw new InvalidOperationException("Weighted selection requires at least one weight.");
            }

            long total = 0;
            for (int index = 0; index < weights.Count; index++)
            {
                int weight = weights[index];
                if (weight < 0)
                {
                    throw new InvalidOperationException("Weighted selection does not allow negative weights.");
                }

                total += weight;
                if (total > int.MaxValue)
                {
                    throw new InvalidOperationException("Weighted selection total exceeds Int32 range.");
                }
            }

            if (total == 0)
            {
                throw new InvalidOperationException("Weighted selection total must be greater than zero.");
            }

            return (int)total;
        }

        private static uint Mix(int seed, int x, int y, int salt)
        {
            uint hash = unchecked((uint)seed);
            hash = Combine(hash, unchecked((uint)x));
            hash = Combine(hash, unchecked((uint)y));
            hash = Combine(hash, unchecked((uint)salt));
            hash ^= hash >> 16;
            hash *= 0x7FEB352Du;
            hash ^= hash >> 15;
            hash *= 0x846CA68Bu;
            hash ^= hash >> 16;
            return hash;
        }

        private static uint Combine(uint hash, uint value) =>
            hash ^ (value + 0x9E3779B9u + (hash << 6) + (hash >> 2));
    }
}
