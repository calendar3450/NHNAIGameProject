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
            var generator = new DungeonPlanGenerator(
                new SessionRandomProvider(seed),
                seed,
                new DungeonGenerationSettings(primaryAttemptBudget: 0),
                new DungeonSafeLayoutProvider());

            DungeonFloorPlan first = generator.Generate();
            DungeonFloorPlan second = new DungeonPlanGenerator(
                new SessionRandomProvider(seed),
                seed,
                new DungeonGenerationSettings(primaryAttemptBudget: 0),
                new DungeonSafeLayoutProvider()).Generate();

            Assert.That(first.GenerationSource, Is.EqualTo(DungeonGenerationSource.SafeFallback));
            Assert.That(generator.LastAttemptCount, Is.Zero);
            Assert.That(generator.UsedFallback, Is.True);
            Assert.That(second.ToSnapshot(), Is.EqualTo(first.ToSnapshot()));
            Assert.That(DungeonPlanValidator.TryValidate(first, out string error), Is.True, error);
        }

        [Test]
        public void SafeProvider_AllVariantsValidateAndDifferentSeedsRetainVariety()
        {
            var provider = new DungeonSafeLayoutProvider();
            var snapshots = new HashSet<string>();

            for (int seed = 0; seed < DungeonSafeLayoutProvider.PrevalidatedVariantCount; seed++)
            {
                DungeonFloorPlan plan = provider.Create(seed);

                Assert.That(plan.GenerationSource, Is.EqualTo(DungeonGenerationSource.SafeFallback));
                Assert.That(DungeonPlanValidator.TryValidate(plan, out string error), Is.True, $"seed={seed}: {error}");
                snapshots.Add(plan.ToSnapshot());
            }

            Assert.That(snapshots.Count, Is.GreaterThan(1));
        }

        private static DungeonDistanceRoom Sample(string roomId, int distance) =>
            new DungeonDistanceRoom(roomId, distance);
    }
}
