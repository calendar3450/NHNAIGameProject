using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure.Randomness;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class DungeonLayoutValidatorTests
    {
        [TestCase(DungeonRoomShapeKind.Bent)]
        [TestCase(DungeonRoomShapeKind.Stepped)]
        [TestCase(DungeonRoomShapeKind.NarrowNeck)]
        [TestCase(DungeonRoomShapeKind.CShaped)]
        [TestCase(DungeonRoomShapeKind.AsymmetricFourRegion)]
        public void RoomShapeGenerator_CompositeSilhouettes_AreConnectedAndWithinAreaContract(
            DungeonRoomShapeKind kind)
        {
            var bounds = new DungeonCellRect(0, 0, 36, 32);

            IReadOnlyCollection<DungeonCell> cells = DungeonRoomShapeGenerator.Generate(kind, bounds);

            Assert.That(cells.Count, Is.InRange(700, 1000), kind.ToString());
            Assert.That(cells.Count, Is.LessThan(bounds.Width * bounds.Height), kind.ToString());
            Assert.That(DungeonCellRect.Encapsulate(cells), Is.EqualTo(bounds), kind.ToString());
            Assert.That(IsConnected(cells), Is.True, kind.ToString());
        }

        [Test]
        public void RoomShapeGenerator_UnsupportedShape_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DungeonRoomShapeGenerator.Generate(
                (DungeonRoomShapeKind)999,
                new DungeonCellRect(0, 0, 36, 32)));
        }

        [TestCase(1)]
        [TestCase(42)]
        [TestCase(20260804)]
        public void GeneratedPlan_AllRequiredAnchorsHavePitFreeWalkablePaths(int seed)
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(
                new SessionRandomProvider(seed),
                seed).Generate();

            Assert.That(DungeonLayoutValidator.TryValidate(plan, out string error), Is.True, error);
            foreach (DungeonRoomGeometryPlan room in plan.Geometry.Rooms)
            {
                Assert.That(plan.Geometry.IsWalkable(room.CenterAnchor), Is.True, room.RoomId);
                Assert.That(room.InitialSpawnAnchors.All(plan.Geometry.IsWalkable), Is.True, room.RoomId);
                Assert.That(room.ReinforcementSpawnAnchors.All(plan.Geometry.IsWalkable), Is.True, room.RoomId);
                if (room.ChestAnchor.HasValue)
                {
                    Assert.That(plan.Geometry.IsWalkable(room.ChestAnchor.Value), Is.True, room.RoomId);
                }

                foreach (DungeonCellRect pit in room.Pits)
                {
                    Assert.That(pit.Cells.Any(plan.Geometry.IsWalkable), Is.False, room.RoomId);
                }
            }
        }

        [Test]
        public void GeneratedPlan_EveryGraphEdgeHasExactlyOneCorridorAndNonEdgesHaveNone()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(
                new SessionRandomProvider(314159),
                314159).Generate();

            Assert.That(plan.Geometry.Corridors, Has.Count.EqualTo(plan.Connections.Count));

            foreach (DungeonCorridorPlan corridor in plan.Geometry.Corridors)
            {
                Assert.That(plan.ConnectionById(corridor.ConnectionId), Is.Not.Null);
                Assert.That(plan.AreConnected(corridor.FirstRoomId, corridor.SecondRoomId), Is.True);
                Assert.That(corridor.FloorCells, Is.Not.Empty);
                Assert.That(corridor.FloorCells.All(plan.Geometry.IsWalkable), Is.True);
            }
        }

        [Test]
        public void TryValidate_NullPlan_ReturnsDiagnostic()
        {
            Assert.That(DungeonLayoutValidator.TryValidate(null, out string error), Is.False);
            Assert.That(error, Does.Contain("plan"));
        }

        [Test]
        public void TryValidate_DisconnectedCorridor_ReturnsDiagnostic()
        {
            DungeonFloorPlan valid = Generate(42);
            var corridors = valid.Geometry.Corridors.ToList();
            DungeonCorridorPlan original = corridors[0];
            corridors[0] = new DungeonCorridorPlan(
                original.FirstRoomId,
                original.SecondRoomId,
                original.DirectionFromFirst,
                original.FloorCells.Select(cell => cell.Offset(0, 10)));

            DungeonFloorPlan malformed = ReplaceGeometry(valid, new DungeonFloorGeometryPlan(
                valid.Geometry.Rooms,
                corridors));

            Assert.That(DungeonLayoutValidator.TryValidate(malformed, out string error), Is.False);
            Assert.That(error, Does.Contain("Corridor"));
        }

        [Test]
        public void TryValidate_DoorDirectionDoesNotMatchSocketBoundary_ReturnsDiagnostic()
        {
            DungeonFloorPlan valid = Generate(65);
            DungeonRoomGeometryPlan targetRoom = valid.Geometry.Rooms.First(room => room.Doors.Count == 1);
            DungeonDoorGeometryPlan originalDoor = targetRoom.Doors.Single();
            var relabelledDoor = new DungeonDoorGeometryPlan(
                originalDoor.DoorId,
                originalDoor.ConnectionId,
                Opposite(originalDoor.Direction),
                originalDoor.Socket);
            DungeonRoomGeometryPlan replacement = ReplaceRoomDoors(
                targetRoom,
                new[] { relabelledDoor });
            DungeonFloorPlan malformed = ReplaceGeometry(valid, new DungeonFloorGeometryPlan(
                valid.Geometry.Rooms.Select(room => room == targetRoom ? replacement : room),
                valid.Geometry.Corridors));

            Assert.That(DungeonLayoutValidator.TryValidate(malformed, out string error), Is.False);
            Assert.That(error, Does.Contain(targetRoom.RoomId));
            Assert.That(error, Does.Contain("door socket"));
        }

        [Test]
        public void TryValidate_CorridorTouchesForeignRoomWithoutOverlap_ReturnsDiagnostic()
        {
            DungeonFloorPlan valid = Generate(65);
            DungeonCorridorPlan corridor = valid.Geometry.Corridors.First();
            DungeonRoomGeometryPlan foreignRoom = valid.Geometry.Rooms.First(room =>
                room.RoomId != corridor.FirstRoomId && room.RoomId != corridor.SecondRoomId);
            DungeonCell contact = FindExteriorContactCell(valid, foreignRoom, null);

            DungeonFloorPlan malformed = AddCorridorCell(valid, corridor, contact);

            Assert.That(DungeonLayoutValidator.TryValidate(malformed, out string error), Is.False);
            Assert.That(error, Does.Contain(corridor.ConnectionId));
            Assert.That(error, Does.Contain(foreignRoom.RoomId));
        }

        [Test]
        public void TryValidate_EndpointCorridorTouchesRoomAwayFromPairedSocket_ReturnsDiagnostic()
        {
            DungeonFloorPlan valid = Generate(65);
            DungeonCorridorPlan corridor = valid.Geometry.Corridors.First();
            DungeonRoomGeometryPlan endpointRoom = valid.Geometry.RoomById(corridor.FirstRoomId);
            DungeonCellRect pairedSocket = endpointRoom.Doors
                .Single(door => door.DoorId == corridor.FirstDoorId).Socket;
            DungeonCell contact = FindExteriorContactCell(valid, endpointRoom, pairedSocket);

            DungeonFloorPlan malformed = AddCorridorCell(valid, corridor, contact);

            Assert.That(DungeonLayoutValidator.TryValidate(malformed, out string error), Is.False);
            Assert.That(error, Does.Contain(corridor.ConnectionId));
            Assert.That(error, Does.Contain(endpointRoom.RoomId));
        }

        [Test]
        public void TryValidate_DifferentCorridorsAreCardinallyAdjacentWithoutOverlap_ReturnsDiagnostic()
        {
            DungeonFloorPlan valid = Generate(65);
            DungeonCorridorPlan owner = valid.Geometry.Corridors[0];
            DungeonCorridorPlan adjacent = valid.Geometry.Corridors[1];
            DungeonCell contact = adjacent.FloorCells
                .SelectMany(CardinalNeighbours)
                .First(cell => !valid.Geometry.IsFloorCell(cell)
                    && valid.Geometry.Rooms.All(room => !room.Bounds.Contains(cell)));

            DungeonFloorPlan malformed = AddCorridorCell(valid, owner, contact);

            Assert.That(DungeonLayoutValidator.TryValidate(malformed, out string error), Is.False);
            Assert.That(error, Does.Contain(owner.ConnectionId));
            Assert.That(error, Does.Contain(adjacent.ConnectionId));
        }

        [Test]
        public void TryValidate_PitOnRequiredAnchor_ReturnsDiagnostic()
        {
            DungeonFloorPlan valid = Generate(7);
            DungeonRoomGeometryPlan target = valid.Geometry.Rooms.First();
            var rooms = valid.Geometry.Rooms.Select(room => room == target
                ? new DungeonRoomGeometryPlan(
                    room.RoomId,
                    room.Bounds,
                    room.DoorSockets,
                    room.InteriorWalls,
                    room.Pits.Concat(new[]
                    {
                        new DungeonCellRect(room.CenterAnchor.X, room.CenterAnchor.Y, 1, 1)
                    }),
                    room.CenterAnchor,
                    room.InitialSpawnAnchors,
                    room.ReinforcementSpawnAnchors,
                    room.ChestAnchor)
                : room).ToArray();

            DungeonFloorPlan malformed = ReplaceGeometry(valid, new DungeonFloorGeometryPlan(
                rooms,
                valid.Geometry.Corridors));

            Assert.That(DungeonLayoutValidator.TryValidate(malformed, out string error), Is.False);
            Assert.That(error, Does.Contain("anchor"));
        }

        [Test]
        public void GeneratedPlan_DoorEntranceUnionAndInitialWavePassEnhancedValidation()
        {
            DungeonFloorPlan plan = Generate(65);

            foreach (DungeonRoomGeometryPlan room in plan.Geometry.Rooms)
            {
                CollectionAssert.AreEquivalent(
                    room.Doors.SelectMany(door => door.Socket.Cells),
                    room.DoorEntranceCells,
                    room.RoomId);
            }

            Assert.That(DungeonLayoutValidator.TryValidate(
                plan,
                DungeonEncounterValidationFixtures.CreateTuning(),
                DungeonEncounterValidationFixtures.CreateProfiles(),
                out string error), Is.True, error);
        }

        [Test]
        public void TryValidate_WhenSpacingMakesInitialWaveImpossible_ReturnsPlacementDiagnostic()
        {
            DungeonFloorPlan plan = Generate(65);

            bool success = DungeonLayoutValidator.TryValidate(
                plan,
                DungeonEncounterValidationFixtures.CreateTuning(enemyCenterSpacingCells: 1000),
                out string error);

            Assert.That(success, Is.False);
            Assert.That(error, Does.Contain("initial-placement-invalid"));
            Assert.That(error, Does.Contain("seed="));
            Assert.That(error, Does.Contain("room="));
            Assert.That(error, Does.Contain("required="));
            Assert.That(error, Does.Contain("compatible="));
        }

        [Test]
        public void TryValidate_WhenCompositionProfilesAreImpossible_FailsClosed()
        {
            DungeonFloorPlan plan = Generate(65);
            var profiles = new[]
            {
                new EnemyCompositionProfile(
                    "early.no-projectile",
                    NormalEnemyEncounterBand.Early,
                    isStationary: false,
                    canFireProjectile: false)
            };

            bool success = DungeonLayoutValidator.TryValidate(
                plan,
                DungeonEncounterValidationFixtures.CreateTuning(),
                profiles,
                out string error);

            Assert.That(success, Is.False);
            Assert.That(error, Does.Contain("encounter-composition-invalid"));
            Assert.That(error, Does.Contain("stage=composition"));
        }

        private static DungeonFloorPlan Generate(int seed) => new DungeonPlanGenerator(
            new SessionRandomProvider(seed),
            seed).Generate();

        private static DungeonFloorPlan AddCorridorCell(
            DungeonFloorPlan source,
            DungeonCorridorPlan target,
            DungeonCell cell)
        {
            DungeonCorridorPlan replacement = new DungeonCorridorPlan(
                target.ConnectionId,
                target.FirstRoomId,
                target.FirstDoorId,
                target.SecondRoomId,
                target.SecondDoorId,
                target.DirectionFromFirst,
                target.FloorCells.Append(cell),
                target.Width,
                target.Length);
            DungeonCorridorPlan[] corridors = source.Geometry.Corridors
                .Select(corridor => corridor == target ? replacement : corridor)
                .ToArray();
            return ReplaceGeometry(source, new DungeonFloorGeometryPlan(source.Geometry.Rooms, corridors));
        }

        private static DungeonRoomGeometryPlan ReplaceRoomDoors(
            DungeonRoomGeometryPlan source,
            IEnumerable<DungeonDoorGeometryPlan> doors) =>
            new DungeonRoomGeometryPlan(
                source.RoomId,
                source.Bounds,
                source.ShapeKind,
                source.BaseFloorCells,
                doors,
                source.InteriorWalls,
                source.Pits,
                source.CenterAnchor,
                source.InitialSpawnAnchors,
                source.ReinforcementSpawnAnchors,
                source.ChestAnchor,
                source.BossExitAnchor,
                source.ReservedApproachCells);

        private static DungeonCell FindExteriorContactCell(
            DungeonFloorPlan plan,
            DungeonRoomGeometryPlan room,
            DungeonCellRect? excludedSocket) =>
            room.BaseFloorCells
                .SelectMany(CardinalNeighbours)
                .First(cell => !room.Bounds.Contains(cell)
                    && !plan.Geometry.IsFloorCell(cell)
                    && plan.Geometry.Rooms.All(candidate => !candidate.Bounds.Contains(cell))
                    && (!excludedSocket.HasValue
                        || CardinalNeighbours(cell).All(neighbour =>
                            !excludedSocket.Value.Contains(neighbour))));

        private static IEnumerable<DungeonCell> CardinalNeighbours(DungeonCell cell)
        {
            yield return cell.Offset(1, 0);
            yield return cell.Offset(-1, 0);
            yield return cell.Offset(0, 1);
            yield return cell.Offset(0, -1);
        }

        private static CardinalDirection Opposite(CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.North: return CardinalDirection.South;
                case CardinalDirection.East: return CardinalDirection.West;
                case CardinalDirection.South: return CardinalDirection.North;
                case CardinalDirection.West: return CardinalDirection.East;
                default: throw new ArgumentOutOfRangeException(nameof(direction));
            }
        }

        private static bool IsConnected(IReadOnlyCollection<DungeonCell> cells)
        {
            var available = cells.ToHashSet();
            var visited = new HashSet<DungeonCell>();
            var queue = new Queue<DungeonCell>();
            DungeonCell start = available.First();
            visited.Add(start);
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                DungeonCell cell = queue.Dequeue();
                foreach (DungeonCell neighbour in new[]
                         {
                             cell.Offset(1, 0), cell.Offset(-1, 0),
                             cell.Offset(0, 1), cell.Offset(0, -1)
                         })
                {
                    if (available.Contains(neighbour) && visited.Add(neighbour))
                    {
                        queue.Enqueue(neighbour);
                    }
                }
            }

            return visited.Count == available.Count;
        }

        private static DungeonFloorPlan ReplaceGeometry(
            DungeonFloorPlan source,
            DungeonFloorGeometryPlan geometry) =>
            (DungeonFloorPlan)Activator.CreateInstance(
                typeof(DungeonFloorPlan),
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new object[]
                {
                    source.Rooms,
                    source.Connections,
                    source.StartRoomId,
                    source.BossRoomId,
                    geometry
                },
                null);
    }
}
