using System;
using System.Collections.Generic;
using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class EnemyWaveCompositionPolicyTests
    {
        private static readonly NormalEnemyEncounterTuning Tuning =
            NormalEnemyEncounterTuning.CreateDefault();

        [Test]
        public void CandidateInputOrder_DoesNotChangeComposition()
        {
            List<EnemyCompositionProfile> profiles = CreateFullPool();
            List<EnemyCompositionProfile> reversed = new List<EnemyCompositionProfile>(profiles);
            reversed.Reverse();

            IReadOnlyList<EnemyWaveComposition> first = Compose(
                profiles,
                NormalEnemyEncounterBand.Late,
                new[] { 10 },
                new[] { 123UL });
            IReadOnlyList<EnemyWaveComposition> second = Compose(
                reversed,
                NormalEnemyEncounterBand.Late,
                new[] { 10 },
                new[] { 123UL });

            Assert.That(Ids(second[0]), Is.EqualTo(Ids(first[0])));
        }

        [TestCase(NormalEnemyEncounterBand.Early, 8, 0, 0)]
        [TestCase(NormalEnemyEncounterBand.Mid, 8, 2, 0)]
        [TestCase(NormalEnemyEncounterBand.Late, 4, 0, 1)]
        [TestCase(NormalEnemyEncounterBand.Late, 10, 2, 2)]
        public void UpperPoolQuota_IsAppliedToEveryWave(
            NormalEnemyEncounterBand encounterBand,
            int waveSize,
            int expectedMid,
            int expectedLate)
        {
            EnemyWaveComposition wave = Compose(
                CreateFullPool(),
                encounterBand,
                new[] { waveSize },
                new[] { 7UL })[0];

            Assert.That(CountBand(wave, NormalEnemyEncounterBand.Mid), Is.EqualTo(expectedMid));
            Assert.That(CountBand(wave, NormalEnemyEncounterBand.Late), Is.EqualTo(expectedLate));
        }

        [TestCase(3, 2)]
        [TestCase(6, 3)]
        public void EveryWave_SatisfiesProjectileStationaryAndDiversityConstraints(
            int waveSize,
            int minimumTypes)
        {
            IReadOnlyList<EnemyWaveComposition> waves = Compose(
                CreateFullPool(),
                NormalEnemyEncounterBand.Early,
                new[] { waveSize, waveSize },
                new[] { 11UL, 12UL });

            for (int waveIndex = 0; waveIndex < waves.Count; waveIndex++)
            {
                Assert.That(HasProjectile(waves[waveIndex]), Is.True);
                Assert.That(
                    CountStationary(waves[waveIndex]),
                    Is.LessThanOrEqualTo(waveSize / 3));
                Assert.That(CountDistinct(waves[waveIndex]), Is.GreaterThanOrEqualTo(minimumTypes));
            }
        }

        [Test]
        public void SameProgressPool_DoesNotRepeatBeforeEveryIdIsUsed()
        {
            IReadOnlyList<EnemyWaveComposition> waves = Compose(
                CreateThreeEarlyProjectileProfiles(),
                NormalEnemyEncounterBand.Early,
                new[] { 2, 1 },
                new[] { 21UL, 22UL });
            var ids = new List<string>();
            ids.AddRange(Ids(waves[0]));
            ids.AddRange(Ids(waves[1]));

            Assert.That(new HashSet<string>(ids, StringComparer.Ordinal).Count, Is.EqualTo(3));
            Assert.That(ids[0], Is.Not.EqualTo(ids[2]), "A-B-A reuse is forbidden before pool exhaustion.");
        }

        [Test]
        public void ExhaustedPool_IsDeterministicallyReshuffledForNextCycle()
        {
            IReadOnlyList<EnemyWaveComposition> first = Compose(
                CreateThreeEarlyProjectileProfiles(),
                NormalEnemyEncounterBand.Early,
                new[] { 3, 3 },
                new[] { 31UL, 32UL });
            IReadOnlyList<EnemyWaveComposition> second = Compose(
                CreateThreeEarlyProjectileProfiles(),
                NormalEnemyEncounterBand.Early,
                new[] { 3, 3 },
                new[] { 31UL, 32UL });

            Assert.That(new HashSet<string>(Ids(first[0])).Count, Is.EqualTo(3));
            Assert.That(new HashSet<string>(Ids(first[1])).Count, Is.EqualTo(3));
            Assert.That(Ids(second[0]), Is.EqualTo(Ids(first[0])));
            Assert.That(Ids(second[1]), Is.EqualTo(Ids(first[1])));
        }

        [Test]
        public void IneligibleStationary_IsDeferredAndEligibleMobileUseStaysBalanced()
        {
            var profiles = new[]
            {
                new EnemyCompositionProfile("early.mobile.a", NormalEnemyEncounterBand.Early, false, true),
                new EnemyCompositionProfile("early.mobile.b", NormalEnemyEncounterBand.Early, false, true),
                new EnemyCompositionProfile("early.stationary", NormalEnemyEncounterBand.Early, true, true)
            };

            IReadOnlyList<EnemyWaveComposition> waves = Compose(
                profiles,
                NormalEnemyEncounterBand.Early,
                new[] { 2, 1 },
                new[] { 41UL, 42UL });

            Assert.That(CountStationary(waves[0]), Is.Zero);
            Assert.That(CountStationary(waves[1]), Is.Zero);
            Assert.That(
                new HashSet<string>(Ids(waves[0]), StringComparer.Ordinal),
                Does.Contain(waves[1].Enemies[0].Id));
        }

        [Test]
        public void EmptyRequiredPool_FailsExplicitly()
        {
            Assert.Throws<InvalidOperationException>(
                () => Compose(
                    CreateThreeEarlyProjectileProfiles(),
                    NormalEnemyEncounterBand.Mid,
                    new[] { 6 },
                    new[] { 1UL }));
        }

        [Test]
        public void PoolWithoutProjectile_FailsExplicitly()
        {
            var profiles = new[]
            {
                new EnemyCompositionProfile("early.a", NormalEnemyEncounterBand.Early, false, false),
                new EnemyCompositionProfile("early.b", NormalEnemyEncounterBand.Early, false, false),
                new EnemyCompositionProfile("early.c", NormalEnemyEncounterBand.Early, false, false)
            };

            Assert.Throws<InvalidOperationException>(
                () => Compose(
                    profiles,
                    NormalEnemyEncounterBand.Early,
                    new[] { 3 },
                    new[] { 1UL }));
        }

        [Test]
        public void MaximumTwentyFourEnemyImpossiblePool_FailsDuringFeasibilityCheck()
        {
            var profiles = new[]
            {
                new EnemyCompositionProfile("early.a", NormalEnemyEncounterBand.Early, false, false),
                new EnemyCompositionProfile("early.b", NormalEnemyEncounterBand.Early, false, false),
                new EnemyCompositionProfile("early.c", NormalEnemyEncounterBand.Early, false, false),
                new EnemyCompositionProfile("early.d", NormalEnemyEncounterBand.Early, false, false)
            };

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => Compose(
                    profiles,
                    NormalEnemyEncounterBand.Early,
                    new[] { 24 },
                    new[] { 987UL }));

            Assert.That(
                exception.Message,
                Does.Contain("no requested pool contains a projectile-capable enemy"));
            Assert.That(exception.Message, Does.Not.Contain("bounded deterministic search"));
        }

        [Test]
        public void MaximumTwentyFourEnemyValidPool_ComposesWithinBoundedSearch()
        {
            EnemyWaveComposition wave = Compose(
                CreateFullPool(),
                NormalEnemyEncounterBand.Late,
                new[] { 24 },
                new[] { 988UL })[0];

            Assert.That(wave.Enemies.Count, Is.EqualTo(24));
            Assert.That(HasProjectile(wave), Is.True);
            Assert.That(CountDistinct(wave), Is.GreaterThanOrEqualTo(3));
            Assert.That(CountStationary(wave), Is.LessThanOrEqualTo(8));
            Assert.That(CountBand(wave, NormalEnemyEncounterBand.Mid), Is.EqualTo(4));
            Assert.That(CountBand(wave, NormalEnemyEncounterBand.Late), Is.EqualTo(5));
        }

        [Test]
        public void ActualSizedPools_ComposeAllFifteenEncounterPlansDeterministically()
        {
            int[] representativeCells = { 775, 776, 820, 848, 882 };
            NormalEnemyEncounterBand[] bands =
            {
                NormalEnemyEncounterBand.Early,
                NormalEnemyEncounterBand.Mid,
                NormalEnemyEncounterBand.Late
            };
            List<EnemyCompositionProfile> profiles = CreateActualSizedPool();

            for (int sizeIndex = 0; sizeIndex < representativeCells.Length; sizeIndex++)
            {
                for (int bandIndex = 0; bandIndex < bands.Length; bandIndex++)
                {
                    NormalEnemyEncounterBand band = bands[bandIndex];
                    RoomEncounterPlan plan = NormalEnemyEncounterPolicy.CreatePlan(
                        representativeCells[sizeIndex],
                        band,
                        Tuning);
                    ulong[] seeds = CreateWaveSeeds(plan.WaveEnemyCounts.Count, sizeIndex, bandIndex);

                    IReadOnlyList<EnemyWaveComposition> first;
                    try
                    {
                        first = Compose(profiles, band, plan.WaveEnemyCounts, seeds);
                    }
                    catch (Exception exception)
                    {
                        Assert.Fail(
                            $"Failed actual-sized plan: cells={representativeCells[sizeIndex]}, "
                            + $"band={band}, waves=[{string.Join(",", plan.WaveEnemyCounts)}]. "
                            + exception.Message);
                        throw;
                    }
                    IReadOnlyList<EnemyWaveComposition> second = Compose(
                        profiles,
                        band,
                        plan.WaveEnemyCounts,
                        seeds);

                    Assert.That(first.Count, Is.EqualTo(plan.WaveEnemyCounts.Count));
                    for (int waveIndex = 0; waveIndex < first.Count; waveIndex++)
                    {
                        EnemyWaveComposition wave = first[waveIndex];
                        int waveSize = plan.WaveEnemyCounts[waveIndex];
                        Assert.That(wave.Enemies.Count, Is.EqualTo(waveSize));
                        Assert.That(HasProjectile(wave), Is.True);
                        Assert.That(
                            CountStationary(wave),
                            Is.LessThanOrEqualTo(waveSize / Tuning.StationaryCapDivisor));
                        Assert.That(
                            CountDistinct(wave),
                            Is.GreaterThanOrEqualTo(Tuning.GetMinimumDistinctTypes(waveSize)));
                        AssertUpperBandQuota(wave, band, waveSize);
                        Assert.That(Ids(second[waveIndex]), Is.EqualTo(Ids(wave)));
                    }
                }
            }
        }

        [Test]
        public void StationaryOnlyPool_FailsWhenWaveCapCannotBeMet()
        {
            var profiles = new[]
            {
                new EnemyCompositionProfile("early.a", NormalEnemyEncounterBand.Early, true, true),
                new EnemyCompositionProfile("early.b", NormalEnemyEncounterBand.Early, true, true),
                new EnemyCompositionProfile("early.c", NormalEnemyEncounterBand.Early, true, true)
            };

            Assert.Throws<InvalidOperationException>(
                () => Compose(
                    profiles,
                    NormalEnemyEncounterBand.Early,
                    new[] { 3 },
                    new[] { 1UL }));
        }

        [Test]
        public void StationaryHeavyPool_PreservesHardCapAndUsesLeastUsedMobile()
        {
            var profiles = new[]
            {
                new EnemyCompositionProfile("early.mobile", NormalEnemyEncounterBand.Early, false, true),
                new EnemyCompositionProfile("early.stationary.a", NormalEnemyEncounterBand.Early, true, true),
                new EnemyCompositionProfile("early.stationary.b", NormalEnemyEncounterBand.Early, true, true)
            };

            EnemyWaveComposition wave = Compose(
                profiles,
                NormalEnemyEncounterBand.Early,
                new[] { 3 },
                new[] { 51UL })[0];

            Assert.That(wave.Enemies.Count, Is.EqualTo(3));
            Assert.That(CountStationary(wave), Is.EqualTo(1));
            Assert.That(CountDistinct(wave), Is.EqualTo(2));
            Assert.That(HasProjectile(wave), Is.True);
        }

        [Test]
        public void MidTwelveEnemyConflict_PreservesHardRulesAndBalancesEligibleRepeats()
        {
            IReadOnlyList<EnemyWaveComposition> waves = Compose(
                CreateActualSizedPool(),
                NormalEnemyEncounterBand.Mid,
                new[] { 8, 4 },
                new[] { 1010UL, 1011UL });

            Assert.That(CountStationary(waves[0]), Is.LessThanOrEqualTo(2));
            Assert.That(CountStationary(waves[1]), Is.LessThanOrEqualTo(1));
            Assert.That(HasProjectile(waves[0]), Is.True);
            Assert.That(HasProjectile(waves[1]), Is.True);
            Assert.That(CountDistinct(waves[0]), Is.GreaterThanOrEqualTo(3));
            Assert.That(CountDistinct(waves[1]), Is.GreaterThanOrEqualTo(2));

            var midMobileCounts = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                { "mid.mobile.fire", 0 },
                { "mid.mobile.melee", 0 }
            };
            foreach (EnemyWaveComposition wave in waves)
            {
                foreach (EnemyCompositionProfile enemy in wave.Enemies)
                {
                    if (midMobileCounts.ContainsKey(enemy.Id))
                    {
                        midMobileCounts[enemy.Id]++;
                    }
                }
            }

            Assert.That(
                Math.Abs(midMobileCounts["mid.mobile.fire"] - midMobileCounts["mid.mobile.melee"]),
                Is.LessThanOrEqualTo(1));
        }

        private static IReadOnlyList<EnemyWaveComposition> Compose(
            IReadOnlyList<EnemyCompositionProfile> profiles,
            NormalEnemyEncounterBand band,
            IReadOnlyList<int> waveCounts,
            IReadOnlyList<ulong> seeds)
        {
            return EnemyWaveCompositionPolicy.ComposeEncounter(
                profiles,
                band,
                waveCounts,
                seeds,
                Tuning);
        }

        private static List<EnemyCompositionProfile> CreateFullPool()
        {
            return new List<EnemyCompositionProfile>
            {
                new EnemyCompositionProfile("early.fire.a", NormalEnemyEncounterBand.Early, false, true),
                new EnemyCompositionProfile("early.fire.b", NormalEnemyEncounterBand.Early, false, true),
                new EnemyCompositionProfile("early.melee", NormalEnemyEncounterBand.Early, false, false),
                new EnemyCompositionProfile("early.stationary", NormalEnemyEncounterBand.Early, true, true),
                new EnemyCompositionProfile("mid.fire.a", NormalEnemyEncounterBand.Mid, false, true),
                new EnemyCompositionProfile("mid.fire.b", NormalEnemyEncounterBand.Mid, false, true),
                new EnemyCompositionProfile("mid.stationary", NormalEnemyEncounterBand.Mid, true, true),
                new EnemyCompositionProfile("late.fire.a", NormalEnemyEncounterBand.Late, false, true),
                new EnemyCompositionProfile("late.fire.b", NormalEnemyEncounterBand.Late, false, true),
                new EnemyCompositionProfile("late.stationary", NormalEnemyEncounterBand.Late, true, true)
            };
        }

        private static List<EnemyCompositionProfile> CreateThreeEarlyProjectileProfiles()
        {
            return new List<EnemyCompositionProfile>
            {
                new EnemyCompositionProfile("early.a", NormalEnemyEncounterBand.Early, false, true),
                new EnemyCompositionProfile("early.b", NormalEnemyEncounterBand.Early, false, true),
                new EnemyCompositionProfile("early.c", NormalEnemyEncounterBand.Early, false, true)
            };
        }

        private static List<EnemyCompositionProfile> CreateActualSizedPool()
        {
            return new List<EnemyCompositionProfile>
            {
                new EnemyCompositionProfile("early.mobile.fire", NormalEnemyEncounterBand.Early, false, true),
                new EnemyCompositionProfile("early.mobile.melee", NormalEnemyEncounterBand.Early, false, false),
                new EnemyCompositionProfile("early.stationary.fire", NormalEnemyEncounterBand.Early, true, true),
                new EnemyCompositionProfile("mid.mobile.fire", NormalEnemyEncounterBand.Mid, false, true),
                new EnemyCompositionProfile("mid.mobile.melee", NormalEnemyEncounterBand.Mid, false, false),
                new EnemyCompositionProfile("mid.stationary.fire", NormalEnemyEncounterBand.Mid, true, true),
                new EnemyCompositionProfile("late.mobile.fire", NormalEnemyEncounterBand.Late, false, true),
                new EnemyCompositionProfile("late.mobile.melee", NormalEnemyEncounterBand.Late, false, false),
                new EnemyCompositionProfile("late.stationary.fire", NormalEnemyEncounterBand.Late, true, true),
                new EnemyCompositionProfile("late.stationary.melee", NormalEnemyEncounterBand.Late, true, false)
            };
        }

        private static ulong[] CreateWaveSeeds(int waveCount, int sizeIndex, int bandIndex)
        {
            var seeds = new ulong[waveCount];
            for (int waveIndex = 0; waveIndex < waveCount; waveIndex++)
            {
                seeds[waveIndex] = unchecked(
                    (ulong)(1000 + (sizeIndex * 100) + (bandIndex * 10) + waveIndex));
            }

            return seeds;
        }

        private static void AssertUpperBandQuota(
            EnemyWaveComposition wave,
            NormalEnemyEncounterBand encounterBand,
            int waveSize)
        {
            int expectedMid = 0;
            int expectedLate = 0;
            if (encounterBand == NormalEnemyEncounterBand.Mid)
            {
                expectedMid = Math.Max(
                    Tuning.MidUpperPoolMinimum,
                    (int)Math.Floor(waveSize * Tuning.MidUpperPoolRatio));
            }
            else if (encounterBand == NormalEnemyEncounterBand.Late)
            {
                int upper = waveSize <= Tuning.LateSmallWaveThreshold
                    ? Tuning.SmallWaveUpperPoolMinimum
                    : Math.Max(
                        Tuning.LateUpperPoolMinimum,
                        (int)Math.Floor(waveSize * Tuning.LateUpperPoolRatio));
                expectedLate = (upper + 1) / 2;
                expectedMid = upper / 2;
            }

            Assert.That(CountBand(wave, NormalEnemyEncounterBand.Mid), Is.EqualTo(expectedMid));
            Assert.That(CountBand(wave, NormalEnemyEncounterBand.Late), Is.EqualTo(expectedLate));
        }

        private static string[] Ids(EnemyWaveComposition wave)
        {
            var ids = new string[wave.Enemies.Count];
            for (int index = 0; index < ids.Length; index++)
            {
                ids[index] = wave.Enemies[index].Id;
            }

            return ids;
        }

        private static int CountBand(EnemyWaveComposition wave, NormalEnemyEncounterBand band)
        {
            int count = 0;
            for (int index = 0; index < wave.Enemies.Count; index++)
            {
                count += wave.Enemies[index].Band == band ? 1 : 0;
            }

            return count;
        }

        private static bool HasProjectile(EnemyWaveComposition wave)
        {
            for (int index = 0; index < wave.Enemies.Count; index++)
            {
                if (wave.Enemies[index].CanFireProjectile)
                {
                    return true;
                }
            }

            return false;
        }

        private static int CountStationary(EnemyWaveComposition wave)
        {
            int count = 0;
            for (int index = 0; index < wave.Enemies.Count; index++)
            {
                count += wave.Enemies[index].IsStationary ? 1 : 0;
            }

            return count;
        }

        private static int CountDistinct(EnemyWaveComposition wave)
        {
            return new HashSet<string>(Ids(wave), StringComparer.Ordinal).Count;
        }
    }
}
