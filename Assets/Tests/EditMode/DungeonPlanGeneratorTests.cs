using System.Collections.Generic;
using System.Linq;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure.Randomness;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class DungeonPlanGeneratorTests
    {
        private static readonly int[] SeedCorpus = { 1, 7, 42, 314159, 20260804, int.MaxValue };

        [Test]
        public void Generate_CreatesRequiredRolesReachabilityAndBossRoute()
        {
            DungeonFloorPlan plan = Generate(12345);

            Assert.That(plan.Rooms.Count, Is.InRange(15, 20));
            Assert.That(plan.Rooms.Count(room => room.Kind == DungeonRoomKind.Start), Is.EqualTo(1));
            Assert.That(plan.Rooms.Count(room => room.Kind == DungeonRoomKind.DirectCombat), Is.EqualTo(6));
            Assert.That(
                plan.Rooms.Count(room => room.Kind == DungeonRoomKind.BranchCombat),
                Is.EqualTo(plan.Rooms.Count - 9));
            Assert.That(plan.Rooms.Count(room => room.Kind == DungeonRoomKind.SafeChest), Is.EqualTo(1));
            Assert.That(plan.Rooms.Count(room => room.Kind == DungeonRoomKind.Boss), Is.EqualTo(1));
            Assert.That(plan.IsFullyReachableFromStart(), Is.True);
            Assert.That(plan.HasOnlySymmetricCardinalExits(), Is.True);
            Assert.That(plan.GetShortestGraphDistance(plan.StartRoomId, plan.BossRoomId), Is.EqualTo(7));
        }

        [Test]
        public void Generate_ConnectionAndDoorIdentity_IsUniqueAndSymmetric()
        {
            DungeonFloorPlan plan = Generate(20260804);

            Assert.That(plan.HasConsistentConnectionIdentity(), Is.True);
            Assert.That(
                plan.Connections.Select(connection => connection.Id).Distinct().Count(),
                Is.EqualTo(plan.Connections.Count));
            Assert.That(
                plan.Connections.SelectMany(connection =>
                        new[] { connection.FirstDoorId, connection.SecondDoorId })
                    .Distinct().Count(),
                Is.EqualTo(plan.Connections.Count * 2));

            foreach (DungeonConnectionPlan connection in plan.Connections)
            {
                DungeonRoomConnectionRef first = plan.RoomById(connection.FirstRoomId).Connections
                    .Single(endpoint => endpoint.ConnectionId == connection.Id);
                DungeonRoomConnectionRef second = plan.RoomById(connection.SecondRoomId).Connections
                    .Single(endpoint => endpoint.ConnectionId == connection.Id);

                Assert.That(first.DoorId, Is.EqualTo(connection.FirstDoorId));
                Assert.That(first.NeighbourRoomId, Is.EqualTo(connection.SecondRoomId));
                Assert.That(second.DoorId, Is.EqualTo(connection.SecondDoorId));
                Assert.That(second.NeighbourRoomId, Is.EqualTo(connection.FirstRoomId));
            }
        }

        [Test]
        public void Generate_WithSameSeed_ReplaysFullGeometrySnapshot()
        {
            string first = Generate(777).ToSnapshot();
            string second = Generate(777).ToSnapshot();

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void Generate_PreservesSeedAndReplaysInitialCombatPlacements()
        {
            const int seed = 65;
            DungeonFloorPlan plan = Generate(seed);
            NormalEnemyEncounterTuning tuning = NormalEnemyEncounterTuning.CreateDefault();

            Assert.That(plan.GenerationSeed, Is.EqualTo(seed));
            Assert.That(plan.StructuralVariantSeed, Is.EqualTo(seed));
            foreach (DungeonRoomPlan roomPlan in plan.Rooms.Where(room =>
                         room.Kind == DungeonRoomKind.DirectCombat
                         || room.Kind == DungeonRoomKind.BranchCombat))
            {
                DungeonRoomGeometryPlan room = plan.Geometry.RoomById(roomPlan.Id);
                RoomEncounterPlan encounter = NormalEnemyEncounterPolicy.CreatePlan(
                    room.WalkableCells.Count,
                    roomPlan.EncounterBand,
                    tuning);

                Assert.That(TryPlaceInitial(plan, room, encounter.InitialEnemyCount, tuning, out var first), Is.True);
                Assert.That(TryPlaceInitial(plan, room, encounter.InitialEnemyCount, tuning, out var replay), Is.True);
                CollectionAssert.AreEqual(first, replay, roomPlan.Id);
            }
        }

        [Test]
        public void Generate_SeedCorpus_CoversFifteenAndTwentyRoomBounds()
        {
            var observedRoomCounts = new HashSet<int>();
            var observedCompositeShapes = new HashSet<DungeonRoomShapeKind>();
            var observedCompositeSizes = new HashSet<string>();
            bool observedTwoDoorsOnSameWall = false;

            for (int seed = 0; seed < 72; seed++)
            {
                DungeonFloorPlan plan = Generate(seed);
                observedRoomCounts.Add(plan.Rooms.Count);

                Assert.That(plan.Rooms.Count, Is.InRange(15, 20), $"seed={seed}");
                Assert.That(
                    plan.Rooms.Count(room => room.Kind == DungeonRoomKind.BranchCombat),
                    Is.EqualTo(plan.Rooms.Count - 9),
                    $"seed={seed}");

                DungeonRoomGeometryPlan[] combatRooms = plan.Geometry.Rooms
                    .Where(room =>
                    {
                        DungeonRoomKind kind = plan.RoomById(room.RoomId).Kind;
                        return kind == DungeonRoomKind.DirectCombat || kind == DungeonRoomKind.BranchCombat;
                    })
                    .ToArray();
                DungeonRoomPlan[] combatRoomPlans = plan.Rooms.Where(room =>
                    room.Kind == DungeonRoomKind.DirectCombat
                    || room.Kind == DungeonRoomKind.BranchCombat).ToArray();
                foreach (IGrouping<int, DungeonRoomPlan> distanceLayer in combatRoomPlans.GroupBy(room =>
                             plan.GetShortestGraphDistance(plan.StartRoomId, room.Id)))
                {
                    Assert.That(
                        distanceLayer.Select(room => room.EncounterBand).Distinct().Count(),
                        Is.EqualTo(1),
                        $"seed={seed}; distance={distanceLayer.Key}");
                }

                AssertBandRatio(combatRoomPlans, NormalEnemyEncounterBand.Early, 0.3d, seed);
                AssertBandRatio(combatRoomPlans, NormalEnemyEncounterBand.Mid, 0.4d, seed);
                AssertBandRatio(combatRoomPlans, NormalEnemyEncounterBand.Late, 0.3d, seed);
                observedCompositeShapes.UnionWith(combatRooms.Select(room => room.ShapeKind));
                observedCompositeSizes.UnionWith(combatRooms.Select(room =>
                    $"{room.Bounds.Width}x{room.Bounds.Height}"));
                Assert.That(
                    combatRooms.Count(room => room.ShapeKind != DungeonRoomShapeKind.Rectangle),
                    Is.GreaterThanOrEqualTo((int)System.Math.Ceiling(combatRooms.Length * 0.8f)),
                    $"seed={seed}");
                Assert.That(
                    combatRooms.Count(room => room.ShapeKind == DungeonRoomShapeKind.AsymmetricFourRegion),
                    Is.LessThanOrEqualTo(3),
                    $"seed={seed}");

                foreach (DungeonRoomGeometryPlan room in plan.Geometry.Rooms)
                {
                    Assert.That(room.Doors.Count, Is.LessThanOrEqualTo(6), $"seed={seed}; room={room.RoomId}");
                    foreach (IGrouping<CardinalDirection, DungeonDoorGeometryPlan> wall in room.Doors
                                 .GroupBy(door => door.Direction))
                    {
                        Assert.That(wall.Count(), Is.LessThanOrEqualTo(2),
                            $"seed={seed}; room={room.RoomId}; wall={wall.Key}");
                        observedTwoDoorsOnSameWall |= wall.Count() == 2;
                        if (wall.Count() == 2)
                        {
                            Assert.That(
                                wall.Select(door => plan.ConnectionById(door.ConnectionId).OtherRoomId(room.RoomId))
                                    .Distinct().Count(),
                                Is.EqualTo(2),
                                $"seed={seed}; room={room.RoomId}; wall={wall.Key}");
                        }
                    }
                }

                foreach (DungeonCorridorPlan corridor in plan.Geometry.Corridors)
                {
                    Assert.That(corridor.Width, Is.InRange(2, 4),
                        $"seed={seed}; connection={corridor.ConnectionId}");
                    Assert.That(corridor.Length, Is.InRange(2, 20),
                        $"seed={seed}; connection={corridor.ConnectionId}");
                }
            }

            Assert.That(observedRoomCounts, Is.SupersetOf(Enumerable.Range(15, 6)));
            Assert.That(
                observedCompositeShapes,
                Is.SupersetOf(new[]
                {
                    DungeonRoomShapeKind.Bent,
                    DungeonRoomShapeKind.Stepped,
                    DungeonRoomShapeKind.NarrowNeck,
                    DungeonRoomShapeKind.CShaped,
                    DungeonRoomShapeKind.AsymmetricFourRegion
                }));
            Assert.That(observedTwoDoorsOnSameWall, Is.True);
            Assert.That(observedCompositeSizes.Count, Is.GreaterThanOrEqualTo(8));
        }

        [Test]
        public void Generate_SeedCorpus_ProducesValidBalancedStructuralVariation()
        {
            var snapshots = new HashSet<string>();

            foreach (int seed in SeedCorpus)
            {
                DungeonFloorPlan plan = Generate(seed);
                Assert.That(DungeonPlanValidator.TryValidate(plan, out string error), Is.True, $"seed={seed}: {error}");

                DungeonCellRect bounds = plan.Geometry.WorldBounds;
                float ratio = bounds.Width / (float)bounds.Height;
                Assert.That(ratio, Is.InRange(1f / 1.4f, 1.4f), $"seed={seed}");

                DungeonCellRect start = plan.Geometry.RoomById(plan.StartRoomId).Bounds;
                DungeonCellRect boss = plan.Geometry.RoomById(plan.BossRoomId).Bounds;
                Assert.That(start.XMin, Is.EqualTo(plan.Geometry.Rooms.Min(room => room.Bounds.XMin)));
                Assert.That(start.YMin, Is.EqualTo(plan.Geometry.Rooms.Min(room => room.Bounds.YMin)));
                Assert.That(boss.XMax, Is.EqualTo(plan.Geometry.Rooms.Max(room => room.Bounds.XMax)));
                Assert.That(boss.YMax, Is.EqualTo(plan.Geometry.Rooms.Max(room => room.Bounds.YMax)));
                snapshots.Add(plan.ToSnapshot());
            }

            Assert.That(snapshots.Count, Is.GreaterThan(1));
        }

        private static void AssertBandRatio(
            IEnumerable<DungeonRoomPlan> rooms,
            NormalEnemyEncounterBand band,
            double targetRatio,
            int seed)
        {
            DungeonRoomPlan[] roomArray = rooms.ToArray();
            int count = roomArray.Count(room => room.EncounterBand == band);
            Assert.That(
                System.Math.Abs(count - roomArray.Length * targetRatio),
                Is.LessThanOrEqualTo(1d),
                $"seed={seed}; band={band}; count={count}; total={roomArray.Length}");
        }

        private static DungeonFloorPlan Generate(int seed)
        {
            return new DungeonPlanGenerator(new SessionRandomProvider(seed), seed).Generate();
        }

        private static bool TryPlaceInitial(
            DungeonFloorPlan plan,
            DungeonRoomGeometryPlan room,
            int waveSize,
            NormalEnemyEncounterTuning tuning,
            out IReadOnlyList<DungeonCell> placements) =>
            EnemySpawnPlacementPolicy.TryPlaceWave(
                room.WalkableCells,
                room.StaticWallAndPitCells,
                room.DoorEntranceCells,
                room.InteractionCells,
                null,
                System.Array.Empty<DungeonCell>(),
                waveSize,
                plan.GenerationSeed,
                room.RoomId,
                0,
                tuning,
                out placements,
                out _);
    }
}
