using System.Collections.Generic;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure.Randomness;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class ProceduralFloorPacingTests
    {
        [Test]
        public void DirectCardSelections_FromTenCardDeck_ReachSixteen()
        {
            Assert.That(ProceduralFloorPacing.CardCountAfterSelections(10, 6), Is.EqualTo(16));
        }

        [Test]
        public void EighteenCards_RequiresTwoOptionalCardSelectionsAfterDirectRoute()
        {
            Assert.That(
                ProceduralFloorPacing.RequiredOptionalCardSelections(10, 18, 6),
                Is.EqualTo(2));
        }

        [Test]
        public void GunAndSkipRewards_DoNotIncreaseCardCount()
        {
            Assert.That(
                ProceduralFloorPacing.CardCountAfterRewards(
                    startingCards: 10,
                    cardSelections: 6,
                    gunSelections: 3,
                    skippedRewards: 4),
                Is.EqualTo(16));
        }

        [Test]
        public void AssignBands_GroupsDistanceLayersAndMatchesThreeFourThreeWithinOneRoom()
        {
            DungeonDistanceBandResult result = DungeonDistanceBandPolicy.Assign(new[]
            {
                Sample("A1", 1), Sample("A2", 1),
                Sample("B1", 2), Sample("B2", 2),
                Sample("C1", 3), Sample("C2", 3), Sample("C3", 3),
                Sample("D1", 4), Sample("D2", 4),
                Sample("E1", 5), Sample("E2", 5), Sample("E3", 5)
            });

            Assert.That(result.BandByRoomId["A1"], Is.EqualTo(NormalEnemyEncounterBand.Early));
            Assert.That(result.BandByRoomId["B2"], Is.EqualTo(NormalEnemyEncounterBand.Early));
            Assert.That(result.BandByRoomId["C1"], Is.EqualTo(NormalEnemyEncounterBand.Mid));
            Assert.That(result.BandByRoomId["D2"], Is.EqualTo(NormalEnemyEncounterBand.Mid));
            Assert.That(result.BandByRoomId["E3"], Is.EqualTo(NormalEnemyEncounterBand.Late));
            Assert.That(result.EarlyCount, Is.EqualTo(4));
            Assert.That(result.MidCount, Is.EqualTo(5));
            Assert.That(result.LateCount, Is.EqualTo(3));
        }

        [Test]
        public void AssignBands_IsIndependentOfInputAndVisitOrder()
        {
            DungeonDistanceRoom[] forward =
            {
                Sample("A", 1), Sample("B", 1), Sample("C", 2), Sample("D", 2),
                Sample("E", 3), Sample("F", 3), Sample("G", 3), Sample("H", 4),
                Sample("I", 4), Sample("J", 5), Sample("K", 5), Sample("L", 5)
            };
            var reverse = new List<DungeonDistanceRoom>(forward);
            reverse.Reverse();

            DungeonDistanceBandResult first = DungeonDistanceBandPolicy.Assign(forward);
            DungeonDistanceBandResult second = DungeonDistanceBandPolicy.Assign(reverse);

            CollectionAssert.AreEquivalent(first.BandByRoomId, second.BandByRoomId);
        }

        [Test]
        public void AssignBands_WhenDistanceLayersCannotMeetTolerance_RejectsGraph()
        {
            var samples = new List<DungeonDistanceRoom>();
            for (int index = 0; index < 5; index++) samples.Add(Sample($"Near{index}", 1));
            for (int index = 0; index < 5; index++) samples.Add(Sample($"Mid{index}", 2));
            for (int index = 0; index < 2; index++) samples.Add(Sample($"Far{index}", 3));

            var exception = Assert.Throws<System.InvalidOperationException>(
                () => DungeonDistanceBandPolicy.Assign(samples));

            StringAssert.Contains("distance-band-distribution", exception.Message);
        }

        [Test]
        public void Generate_ZeroPrimaryBudget_UsesDeterministicSafeFallback()
        {
            const int seed = 20260804;
            NormalEnemyEncounterTuning tuning = DungeonEncounterValidationFixtures.CreateTuning();
            IReadOnlyList<EnemyCompositionProfile> profiles =
                DungeonEncounterValidationFixtures.CreateProfiles();
            var generator = new DungeonPlanGenerator(
                new SessionRandomProvider(seed),
                seed,
                new DungeonGenerationSettings(primaryAttemptBudget: 0),
                new DungeonSafeLayoutProvider(),
                tuning,
                profiles);

            DungeonFloorPlan first = generator.Generate();
            DungeonFloorPlan second = new DungeonPlanGenerator(
                new SessionRandomProvider(seed),
                seed,
                new DungeonGenerationSettings(primaryAttemptBudget: 0),
                new DungeonSafeLayoutProvider(),
                tuning,
                profiles).Generate();

            Assert.That(first.GenerationSource, Is.EqualTo(DungeonGenerationSource.SafeFallback));
            Assert.That(generator.LastAttemptCount, Is.Zero);
            Assert.That(generator.UsedFallback, Is.True);
            Assert.That(second.ToSnapshot(), Is.EqualTo(first.ToSnapshot()));
            Assert.That(DungeonPlanValidator.TryValidate(
                first,
                tuning,
                profiles,
                out string error), Is.True, error);
        }

        [Test]
        public void SafeProvider_AllVariantsValidateAndDifferentSeedsRetainVariety()
        {
            var provider = new DungeonSafeLayoutProvider();
            var snapshots = new HashSet<string>();
            var generationSeeds = new HashSet<int>();
            var structuralSeeds = new HashSet<int>();
            NormalEnemyEncounterTuning tuning = DungeonEncounterValidationFixtures.CreateTuning();
            IReadOnlyList<EnemyCompositionProfile> profiles =
                DungeonEncounterValidationFixtures.CreateProfiles();

            Assert.That(DungeonSafeLayoutProvider.PrevalidatedVariantCount, Is.EqualTo(16));

            for (int seed = 0; seed < DungeonSafeLayoutProvider.PrevalidatedVariantCount; seed++)
            {
                DungeonFloorPlan plan = provider.Create(seed, tuning, profiles);

                Assert.That(plan.GenerationSource, Is.EqualTo(DungeonGenerationSource.SafeFallback));
                Assert.That(plan.GenerationSeed, Is.EqualTo(seed));
                Assert.That(DungeonPlanValidator.TryValidate(
                    plan,
                    tuning,
                    profiles,
                    out string error), Is.True, $"seed={seed}: {error}");
                snapshots.Add(plan.ToSnapshot());
                generationSeeds.Add(plan.GenerationSeed);
                structuralSeeds.Add(plan.StructuralVariantSeed);
            }

            Assert.That(snapshots.Count, Is.EqualTo(16));
            Assert.That(generationSeeds.Count, Is.EqualTo(16));
            Assert.That(structuralSeeds.Count, Is.EqualTo(16));
        }

        [TestCase(int.MinValue)]
        [TestCase(-1)]
        [TestCase(int.MaxValue)]
        public void SafeProvider_PreservesRequestedEncounterSeed(int requestedSeed)
        {
            DungeonFloorPlan plan = new DungeonSafeLayoutProvider().Create(
                requestedSeed,
                DungeonEncounterValidationFixtures.CreateTuning(),
                DungeonEncounterValidationFixtures.CreateProfiles());

            Assert.That(plan.GenerationSeed, Is.EqualTo(requestedSeed));
        }

        [Test]
        public void SafeProvider_SeedsWithSameVariantIndexShareOnlyStructuralSeed()
        {
            var provider = new DungeonSafeLayoutProvider();
            NormalEnemyEncounterTuning tuning = DungeonEncounterValidationFixtures.CreateTuning();
            IReadOnlyList<EnemyCompositionProfile> profiles =
                DungeonEncounterValidationFixtures.CreateProfiles();

            DungeonFloorPlan first = provider.Create(0, tuning, profiles);
            DungeonFloorPlan wrapped = provider.Create(
                DungeonSafeLayoutProvider.PrevalidatedVariantCount,
                tuning,
                profiles);

            Assert.That(wrapped.StructuralVariantSeed, Is.EqualTo(first.StructuralVariantSeed));
            Assert.That(wrapped.GenerationSeed, Is.Not.EqualTo(first.GenerationSeed));
            Assert.That(StructuralSnapshot(wrapped), Is.EqualTo(StructuralSnapshot(first)));
        }

        [Test]
        public void SafeProvider_ImpossibleProfilesFailClosed()
        {
            var impossible = new[]
            {
                new EnemyCompositionProfile(
                    "early.no-projectile",
                    NormalEnemyEncounterBand.Early,
                    isStationary: false,
                    canFireProjectile: false)
            };

            var exception = Assert.Throws<System.InvalidOperationException>(() =>
                new DungeonSafeLayoutProvider().Create(
                    0,
                    DungeonEncounterValidationFixtures.CreateTuning(),
                    impossible));

            Assert.That(exception.Message, Does.Contain("safe-layout-invalid"));
            Assert.That(exception.Message, Does.Contain("composition"));
        }

        [Test]
        public void SafeProvider_ImpossiblePlacementTuningFailsClosed()
        {
            var exception = Assert.Throws<System.InvalidOperationException>(() =>
                new DungeonSafeLayoutProvider().Create(
                    0,
                    DungeonEncounterValidationFixtures.CreateTuning(enemyCenterSpacingCells: 1000),
                    DungeonEncounterValidationFixtures.CreateProfiles()));

            Assert.That(exception.Message, Does.Contain("safe-layout-invalid"));
            Assert.That(exception.Message, Does.Contain("initial-placement-invalid"));
        }

        private static string StructuralSnapshot(DungeonFloorPlan plan)
        {
            var parts = new List<string>();
            foreach (DungeonRoomGeometryPlan room in plan.Geometry.Rooms)
            {
                parts.Add($"{room.RoomId}|{room.Bounds}|{room.ShapeKind}|{room.WalkableCells.Count}");
            }

            return string.Join(";", parts);
        }

        private static DungeonDistanceRoom Sample(string roomId, int distance) =>
            new DungeonDistanceRoom(roomId, distance);
    }

    internal static class DungeonEncounterValidationFixtures
    {
        public static IReadOnlyList<EnemyCompositionProfile> CreateProfiles()
        {
            var profiles = new List<EnemyCompositionProfile>();
            AddBand(profiles, NormalEnemyEncounterBand.Early, "early");
            AddBand(profiles, NormalEnemyEncounterBand.Mid, "mid");
            AddBand(profiles, NormalEnemyEncounterBand.Late, "late");
            return profiles.AsReadOnly();
        }

        public static NormalEnemyEncounterTuning CreateTuning(int enemyCenterSpacingCells = 2)
        {
            NormalEnemyEncounterTuning defaults = NormalEnemyEncounterTuning.CreateDefault();
            return new NormalEnemyEncounterTuning(
                new[]
                {
                    defaults.GetWalkableCellUpperBoundary(0), defaults.GetWalkableCellUpperBoundary(1),
                    defaults.GetWalkableCellUpperBoundary(2), defaults.GetWalkableCellUpperBoundary(3)
                },
                new[] { 8, 11, 14, 9, 12, 16, 11, 14, 18, 12, 16, 21, 14, 18, 24 },
                defaults.OneReinforcementInitialRatio,
                defaults.OneReinforcementRatio,
                defaults.TwoReinforcementInitialRatio,
                defaults.TwoReinforcementFirstRatio,
                defaults.TwoReinforcementSecondRatio,
                defaults.ReinforcementAliveRatio,
                defaults.StationaryCapDivisor,
                defaults.MidUpperPoolRatio,
                defaults.MidUpperPoolMinimum,
                defaults.LateUpperPoolRatio,
                defaults.LateUpperPoolMinimum,
                defaults.LateSmallWaveThreshold,
                defaults.SmallWaveUpperPoolMinimum,
                defaults.FirstDiversityWaveSize,
                defaults.FirstDiversityMinimum,
                defaults.SecondDiversityWaveSize,
                defaults.SecondDiversityMinimum,
                defaults.WallAndPitClearanceCells,
                defaults.DoorApproachClearanceCells,
                defaults.InteractionClearanceCells,
                defaults.PlayerClearanceCells,
                enemyCenterSpacingCells,
                defaults.MaximumEnemyRadius,
                defaults.PendingPlacementRetrySeconds,
                defaults.IndicatorReferenceWidth,
                defaults.IndicatorReferenceHeight,
                defaults.IndicatorMarginPixels,
                defaults.IndicatorArmLengthPixels,
                defaults.IndicatorArmThicknessPixels,
                defaults.IndicatorOpeningDegrees,
                defaults.IndicatorColor,
                defaults.IndicatorOutlinePixels,
                defaults.IndicatorOutlineColor,
                defaults.IndicatorPoolCapacity);
        }

        private static void AddBand(
            ICollection<EnemyCompositionProfile> profiles,
            NormalEnemyEncounterBand band,
            string prefix)
        {
            for (int index = 0; index < 16; index++)
            {
                profiles.Add(new EnemyCompositionProfile(
                    $"{prefix}.{index:00}",
                    band,
                    isStationary: false,
                    canFireProjectile: true));
            }
        }
    }
}
