using System.Linq;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure.Randomness;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class DungeonGenerationCalibrationTests
    {
        public static string LastReport { get; private set; }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        [TestCase(12)]
        [TestCase(13)]
        [TestCase(14)]
        [TestCase(15)]
        [Category("Calibration")]
        [Explicit("Long-running holdout calibration; run manually after generation-budget changes.")]
        public void Holdout64Batch_RecordsPrimaryAttemptsAndFallbackRate(int batchIndex)
        {
            const int seedOffset = 100000;
            var attemptHistogram = new int[DungeonPlanGenerator.MaxCandidateAttempts + 1];
            int fallbackCount = 0;
            double elapsedMilliseconds = 0d;
            double slowestMilliseconds = 0d;

            for (int index = 0; index < 64; index++)
            {
                int seed = seedOffset + batchIndex * 64 + index;
                var generator = new DungeonPlanGenerator(new SessionRandomProvider(seed), seed);
                generator.Generate();
                elapsedMilliseconds += generator.LastElapsedMilliseconds;
                slowestMilliseconds = System.Math.Max(
                    slowestMilliseconds,
                    generator.LastElapsedMilliseconds);

                Assert.That(generator.LastAttemptCount, Is.InRange(1, DungeonPlanGenerator.MaxCandidateAttempts));
                attemptHistogram[generator.LastAttemptCount]++;
                if (generator.UsedFallback)
                {
                    fallbackCount++;
                }
            }

            LastReport = $"batch={batchIndex}; holdout=64; fallback={fallbackCount}; attempts="
                + string.Join(",", attemptHistogram
                    .Select((count, attempts) => new { count, attempts })
                    .Where(entry => entry.count > 0)
                    .Select(entry => $"{entry.attempts}:{entry.count}"))
                + $"; elapsedMs={elapsedMilliseconds:0.###}; slowestMs={slowestMilliseconds:0.###}";
            TestContext.Progress.WriteLine(LastReport);
        }
    }
}
