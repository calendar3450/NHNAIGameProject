using System.Collections.Generic;
using System.Linq;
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
        public void Generate_SeedCorpus_CoversFifteenAndTwentyRoomBounds()
        {
            var observedRoomCounts = new HashSet<int>();

            for (int seed = 0; seed < 64; seed++)
            {
                DungeonFloorPlan plan = Generate(seed);
                observedRoomCounts.Add(plan.Rooms.Count);

                Assert.That(plan.Rooms.Count, Is.InRange(15, 20), $"seed={seed}");
                Assert.That(
                    plan.Rooms.Count(room => room.Kind == DungeonRoomKind.BranchCombat),
                    Is.EqualTo(plan.Rooms.Count - 9),
                    $"seed={seed}");
            }

            Assert.That(observedRoomCounts, Does.Contain(15));
            Assert.That(observedRoomCounts, Does.Contain(20));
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
                Assert.That(ratio, Is.InRange(0.8f, 1.25f), $"seed={seed}");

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

        private static DungeonFloorPlan Generate(int seed)
        {
            return new DungeonPlanGenerator(new SessionRandomProvider(seed), seed).Generate();
        }
    }
}
