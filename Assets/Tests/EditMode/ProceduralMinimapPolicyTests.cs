using System.Linq;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class ProceduralMinimapPolicyTests
    {
        [Test]
        public void VisibleRooms_AreVisitedCurrentOrCurrentNeighboursOnly()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            string first = plan.RoomById(plan.StartRoomId).Exits.Values.First();

            state.TryEnter(first);
            var visible = ProceduralMinimapPolicy.VisibleRoomIds(state);

            Assert.That(visible, Contains.Item(plan.StartRoomId));
            Assert.That(visible, Contains.Item(first));
            Assert.That(visible, Is.SupersetOf(plan.RoomById(first).Exits.Values));
            Assert.That(
                visible,
                Is.EquivalentTo(state.VisitedRoomIds.Concat(state.AdjacentPreviewRoomIds)));
        }

        [Test]
        public void VisibleEdges_ContainOnlyActualGraphEdgesWithVisibleEndpoints()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(314159), 314159).Generate();
            var state = new RoomExplorationState(plan);

            var visible = ProceduralMinimapPolicy.VisibleRoomIds(state);
            var actual = ProceduralMinimapPolicy.VisibleEdges(plan, state)
                .Select(edge => EdgeKey(edge.FirstRoomId, edge.SecondRoomId))
                .ToHashSet();
            var expected = plan.Rooms
                .Where(room => visible.Contains(room.Id))
                .SelectMany(room => room.Exits.Values
                    .Where(visible.Contains)
                    .Select(neighbour => EdgeKey(room.Id, neighbour)))
                .ToHashSet();
            Assert.That(actual, Is.EquivalentTo(expected));
            foreach (DungeonMinimapEdge edge in ProceduralMinimapPolicy.VisibleEdges(plan, state))
            {
                Assert.That(plan.RoomById(edge.FirstRoomId).Exits.Values, Contains.Item(edge.SecondRoomId));
                Assert.That(ProceduralMinimapPolicy.VisibleRoomIds(state), Contains.Item(edge.FirstRoomId));
                Assert.That(ProceduralMinimapPolicy.VisibleRoomIds(state), Contains.Item(edge.SecondRoomId));
            }
        }

        [Test]
        public void ReturningToStart_ReplacesPreviousRoomAdjacentPreview()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            string first = plan.RoomById(plan.StartRoomId).Exits.Values.First();
            state.TryEnter(first);
            string firstOnlyPreview = plan.RoomById(first).Exits.Values
                .FirstOrDefault(id => id != plan.StartRoomId
                    && !plan.RoomById(plan.StartRoomId).Exits.Values.Contains(id));

            Assert.That(state.TryEnter(plan.StartRoomId), Is.True);
            if (firstOnlyPreview != null)
            {
                Assert.That(ProceduralMinimapPolicy.VisibleRoomIds(state), Does.Not.Contain(firstOnlyPreview));
            }
        }

        [TestCase(1280f, 720f)]
        [TestCase(1920f, 1080f)]
        public void Layout_IsLargeReadableAndContainedAtTargetResolutions(float width, float height)
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();

            ProceduralMinimapLayout layout = ProceduralMinimapPresenter.CalculateLayout(plan, width, height);

            Assert.That(layout.CellSize, Is.GreaterThanOrEqualTo(110f));
            Assert.That(layout.Panel.xMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(layout.Panel.yMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(layout.Panel.xMax, Is.LessThanOrEqualTo(width));
            Assert.That(layout.Panel.yMax, Is.LessThanOrEqualTo(height));
        }

        private static string EdgeKey(string first, string second) =>
            string.CompareOrdinal(first, second) < 0 ? $"{first}|{second}" : $"{second}|{first}";
    }
}
