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
            string neighbour = plan.RoomById(plan.StartRoomId).Exits.Values.First();
            string previewOnly = plan.RoomById(neighbour).Exits.Values.First(id => id != plan.StartRoomId);

            Assert.That(state.AdjacentPreviewRoomIds, Contains.Item(neighbour));
            Assert.That(state.VisitedRoomIds, Does.Not.Contain(neighbour));

            Assert.That(state.TryEnter(neighbour), Is.True);
            Assert.That(state.CurrentRoomId, Is.EqualTo(neighbour));
            Assert.That(state.VisitedRoomIds, Contains.Item(plan.StartRoomId));
            Assert.That(state.VisitedRoomIds, Contains.Item(neighbour));
            Assert.That(state.AdjacentPreviewRoomIds, Contains.Item(previewOnly));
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
            string neighbour = plan.RoomById(plan.StartRoomId).Exits.Values.First();

            state.MarkCleared(plan.StartRoomId);
            state.TryEnter(neighbour);

            Assert.That(state.ClearedRoomIds, Contains.Item(plan.StartRoomId));
        }
    }
}
