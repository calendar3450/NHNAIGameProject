using System.Collections.Generic;
using System.Linq;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure.Randomness;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class RoomExplorationStateTests
    {
        [Test]
        public void Enter_MovesCurrentAndKeepsOnlyActualEntriesVisited()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            string neighbour = plan.NeighbourRoomIds(plan.StartRoomId).First();
            string previewOnly = plan.NeighbourRoomIds(neighbour).First(id => id != plan.StartRoomId);

            Assert.That(state.AdjacentPreviewRoomIds, Contains.Item(neighbour));
            Assert.That(state.VisitedRoomIds, Does.Not.Contain(neighbour));

            Assert.That(state.TryEnter(neighbour), Is.True);
            Assert.That(state.CurrentRoomId, Is.EqualTo(neighbour));
            Assert.That(state.VisitedRoomIds, Contains.Item(plan.StartRoomId));
            Assert.That(state.VisitedRoomIds, Contains.Item(neighbour));
            Assert.That(state.AdjacentPreviewRoomIds, Contains.Item(previewOnly));
        }

        [Test]
        public void InitialAndEnteredRooms_RevealExactFootprintAndBoundary()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            DungeonRoomGeometryPlan start = plan.Geometry.RoomById(plan.StartRoomId);
            string neighbourId = plan.NeighbourRoomIds(plan.StartRoomId).First();
            DungeonRoomGeometryPlan neighbour = plan.Geometry.RoomById(neighbourId);
            int initialRevision = state.Revision;

            Assert.That(start.BaseFloorCells.All(state.HardRevealedCells.Contains), Is.True);
            Assert.That(start.BoundaryWallCells.All(state.HardRevealedCells.Contains), Is.True);
            Assert.That(neighbour.BaseFloorCells.Any(state.HardRevealedCells.Contains), Is.False);

            Assert.That(state.TryEnter(neighbourId), Is.True);
            Assert.That(state.Revision, Is.GreaterThan(initialRevision));
            Assert.That(neighbour.BaseFloorCells.All(state.HardRevealedCells.Contains), Is.True);
            Assert.That(neighbour.BoundaryWallCells.All(state.HardRevealedCells.Contains), Is.True);
        }

        [Test]
        public void RevealCorridorSegment_RasterizesSkippedCellsAndDoesNotReviseTwice()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            DungeonCorridorPlan corridor = plan.Geometry.Corridors
                .First(candidate => candidate.FirstRoomId == plan.StartRoomId
                    || candidate.SecondRoomId == plan.StartRoomId);
            bool horizontal = corridor.DirectionFromFirst == CardinalDirection.East
                || corridor.DirectionFromFirst == CardinalDirection.West;
            IGrouping<int, DungeonCell> row = corridor.FloorCells
                .GroupBy(cell => horizontal ? cell.Y : cell.X)
                .Where(group => group.Count() >= 3)
                .OrderByDescending(group => group.Count())
                .First();
            DungeonCell from = row.OrderBy(cell => horizontal ? cell.X : cell.Y).First();
            DungeonCell to = row.OrderBy(cell => horizontal ? cell.X : cell.Y).Last();

            Assert.That(state.RevealCorridorSegment(from, to), Is.True);
            foreach (DungeonCell cell in row)
            {
                Assert.That(state.HardRevealedCells, Contains.Item(cell));
            }

            int revision = state.Revision;
            Assert.That(state.RevealCorridorSegment(to, from), Is.False);
            Assert.That(state.Revision, Is.EqualTo(revision));
        }

        [Test]
        public void TryEnter_NonAdjacentRoom_IsRejectedWithoutMutation()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(7), 7).Generate();
            var state = new RoomExplorationState(plan);

            Assert.That(state.TryEnter(plan.BossRoomId), Is.False);
            Assert.That(state.CurrentRoomId, Is.EqualTo(plan.StartRoomId));
            Assert.That(state.VisitedRoomIds, Is.EquivalentTo(new[] { plan.StartRoomId }));
        }

        [Test]
        public void MarkCleared_PersistsAfterLeavingRoom()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(1), 1).Generate();
            var state = new RoomExplorationState(plan);
            string neighbour = plan.NeighbourRoomIds(plan.StartRoomId).First();

            state.MarkCleared(plan.StartRoomId);
            state.TryEnter(neighbour);

            Assert.That(state.ClearedRoomIds, Contains.Item(plan.StartRoomId));
        }
    }
}
