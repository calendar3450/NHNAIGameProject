using System;
using System.Threading;

namespace Game.Infrastructure.Randomness
{
    /// <summary>
    /// Owns an independent pseudo-random stream for one gameplay session.
    /// Default construction uses a process-local monotonic seed so consecutive
    /// sessions never restart from the same seed.
    /// </summary>
    public sealed class SessionRandomProvider : IRandomProvider
    {
        private static int _seedSequence = Environment.TickCount;

        private readonly Random _random;

        public SessionRandomProvider()
            : this(Interlocked.Increment(ref _seedSequence))
        {
        }

        /// <summary>
        /// Allows deterministic replay and tests when a seed is supplied explicitly.
        /// </summary>
        public SessionRandomProvider(int seed)
        {
            Seed = seed;
            _random = new Random(seed);
        }

        public int Seed { get; }

        public int Range(int minInclusive, int maxExclusive)
        {
            return _random.Next(minInclusive, maxExclusive);
        }

        public float Value => (float)_random.NextDouble();
    }
}
