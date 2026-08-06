using System;
using System.Collections.Generic;
using System.Linq;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class EnemySpawnPlacementPolicyTests
    {
        private static readonly DungeonCell[] Empty = Array.Empty<DungeonCell>();

        [Test]
        public void TryPlaceWave_CompositeExclusions_LeavesOnlyFullySafeCandidate()
        {
            DungeonCell[] candidates =
            {
                Cell(1), Cell(11), Cell(24), Cell(32), Cell(44), Cell(51), Cell(60)
            };

            bool success = TryPlace(
                candidates,
                wallsAndPits: new[] { Cell(0), Cell(10) },
                doors: new[] { Cell(20) },
                interactions: new[] { Cell(30) },
                player: Cell(40),
                occupiedEnemies: new[] { Cell(50) },
                waveSize: 1,
                seed: 7,
                out IReadOnlyList<DungeonCell> placements,
                out _);

            Assert.That(success, Is.True);
            CollectionAssert.AreEqual(new[] { Cell(60) }, placements);
        }

        [TestCase("wall", 1, false, TestName = "Wall_ClearanceBoundaryInside")]
        [TestCase("wall", 2, true, TestName = "Wall_ClearanceBoundaryOutside")]
        [TestCase("door", 4, false, TestName = "Door_ClearanceBoundaryInside")]
        [TestCase("door", 5, true, TestName = "Door_ClearanceBoundaryOutside")]
        [TestCase("interaction", 2, false, TestName = "Interaction_ClearanceBoundaryInside")]
        [TestCase("interaction", 3, true, TestName = "Interaction_ClearanceBoundaryOutside")]
        public void TryPlaceWave_StaticClearanceBoundaries(
            string exclusionKind,
            int distance,
            bool expectedSuccess)
        {
            DungeonCell[] walls = exclusionKind == "wall" ? new[] { Cell(0) } : Empty;
            DungeonCell[] doors = exclusionKind == "door" ? new[] { Cell(0) } : Empty;
            DungeonCell[] interactions = exclusionKind == "interaction" ? new[] { Cell(0) } : Empty;

            bool success = TryPlace(
                new[] { Cell(distance) },
                walls,
                doors,
                interactions,
                null,
                Empty,
                1,
                1,
                out _,
                out _);

            Assert.That(success, Is.EqualTo(expectedSuccess));
        }

        [Test]
        public void TryPlaceWave_AllDoorEntrancesAreUnioned()
        {
            bool success = TryPlace(
                new[] { Cell(4), Cell(10), Cell(16) },
                Empty,
                new[] { Cell(0), Cell(20) },
                Empty,
                null,
                Empty,
                1,
                11,
                out IReadOnlyList<DungeonCell> placements,
                out _);

            Assert.That(success, Is.True);
            CollectionAssert.AreEqual(new[] { Cell(10) }, placements);
        }

        [TestCase("player", 4, false)]
        [TestCase("player", 5, true)]
        [TestCase("enemy", 1, false)]
        [TestCase("enemy", 2, true)]
        public void TryPlaceWave_DynamicClearanceBoundaries(
            string exclusionKind,
            int distance,
            bool expectedSuccess)
        {
            DungeonCell? player = exclusionKind == "player" ? Cell(0) : (DungeonCell?)null;
            DungeonCell[] enemies = exclusionKind == "enemy" ? new[] { Cell(0) } : Empty;

            bool success = TryPlace(
                new[] { Cell(distance) },
                Empty,
                Empty,
                Empty,
                player,
                enemies,
                1,
                13,
                out _,
                out _);

            Assert.That(success, Is.EqualTo(expectedSuccess));
        }

        [Test]
        public void TryPlaceWave_CandidateCountSufficientButSpacingImpossible_FailsAtomically()
        {
            bool success = TryPlace(
                new[] { Cell(0), Cell(1) },
                Empty,
                Empty,
                Empty,
                null,
                Empty,
                2,
                17,
                out IReadOnlyList<DungeonCell> placements,
                out EnemySpawnPlacementFailure failure);

            Assert.That(success, Is.False);
            Assert.That(placements, Is.Empty);
            Assert.That(failure.ValidCandidateCount, Is.EqualTo(2));
            Assert.That(failure.CompatiblePlacementCount, Is.EqualTo(1));
            Assert.That(failure.Stage, Is.EqualTo("compatible-spacing"));
        }

        [Test]
        public void TryPlaceWave_SameSeedReplaysAndCandidateOrderDoesNotMatter()
        {
            DungeonCell[] forward = { Cell(0), Cell(5), Cell(10), Cell(15), Cell(20) };
            DungeonCell[] reverse = forward.Reverse().ToArray();

            Assert.That(TryPlace(forward, Empty, Empty, Empty, null, Empty, 3, 99, out var first, out _), Is.True);
            Assert.That(TryPlace(forward, Empty, Empty, Empty, null, Empty, 3, 99, out var replay, out _), Is.True);
            Assert.That(TryPlace(reverse, Empty, Empty, Empty, null, Empty, 3, 99, out var reordered, out _), Is.True);

            CollectionAssert.AreEqual(first, replay);
            CollectionAssert.AreEqual(first, reordered);
        }

        [Test]
        public void PlacementRequest_SnapshotsMutableCandidateInputs()
        {
            var candidates = new List<DungeonCell> { Cell(0), Cell(5) };
            var request = new EnemySpawnPlacementRequest(
                candidates,
                Empty,
                Empty,
                Empty,
                null,
                Empty,
                1,
                23,
                "Room-A",
                0,
                NormalEnemyEncounterTuning.CreateDefault());
            candidates.Clear();

            Assert.That(EnemySpawnPlacementPolicy.TryPlaceWave(
                request,
                out IReadOnlyList<DungeonCell> placements,
                out _), Is.True);
            Assert.That(placements, Has.Count.EqualTo(1));
        }

        [Test]
        public void TryPlaceWave_ZeroAndOneCandidate_AreExplicit()
        {
            Assert.That(TryPlace(Empty, Empty, Empty, Empty, null, Empty, 1, 0, out var none, out var failure), Is.False);
            Assert.That(none, Is.Empty);
            Assert.That(failure.ValidCandidateCount, Is.Zero);

            Assert.That(TryPlace(new[] { Cell(7) }, Empty, Empty, Empty, null, Empty, 1, 0, out var one, out _), Is.True);
            CollectionAssert.AreEqual(new[] { Cell(7) }, one);

            Assert.That(TryPlace(Empty, Empty, Empty, Empty, null, Empty, 0, 0, out var zeroWave, out _), Is.True);
            Assert.That(zeroWave, Is.Empty);
        }

        [Test]
        public void TryPlaceWave_FourThousandNinetySixSeeds_FirstChoiceIsBalanced()
        {
            DungeonCell[] candidates =
            {
                new DungeonCell(-10, -10), new DungeonCell(10, -10),
                new DungeonCell(-10, 10), new DungeonCell(10, 10)
            };
            var counts = candidates.ToDictionary(cell => cell, _ => 0);

            for (int seed = 0; seed < 4096; seed++)
            {
                Assert.That(TryPlace(candidates, Empty, Empty, Empty, null, Empty, 1, seed, out var result, out _), Is.True);
                counts[result[0]]++;
            }

            const double expected = 4096d / 4d;
            foreach (DungeonCell candidate in candidates)
            {
                Assert.That(counts[candidate], Is.InRange(expected * 0.75d, expected * 1.25d), candidate.ToString());
            }

            int[] quadrants =
            {
                counts[candidates[0]], counts[candidates[1]], counts[candidates[2]], counts[candidates[3]]
            };
            foreach (int count in quadrants)
            {
                Assert.That(count, Is.InRange(expected * 0.85d, expected * 1.15d));
            }
        }

        private static bool TryPlace(
            IEnumerable<DungeonCell> walkable,
            IEnumerable<DungeonCell> wallsAndPits,
            IEnumerable<DungeonCell> doors,
            IEnumerable<DungeonCell> interactions,
            DungeonCell? player,
            IEnumerable<DungeonCell> occupiedEnemies,
            int waveSize,
            long seed,
            out IReadOnlyList<DungeonCell> placements,
            out EnemySpawnPlacementFailure failure) =>
            EnemySpawnPlacementPolicy.TryPlaceWave(
                walkable,
                wallsAndPits,
                doors,
                interactions,
                player,
                occupiedEnemies,
                waveSize,
                seed,
                "Room-A",
                0,
                NormalEnemyEncounterTuning.CreateDefault(),
                out placements,
                out failure);

        private static DungeonCell Cell(int x) => new DungeonCell(x, 0);
    }
}
