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
            string first = plan.NeighbourRoomIds(plan.StartRoomId).First();

            state.TryEnter(first);
            var visible = ProceduralMinimapPolicy.VisibleRoomIds(state);

            Assert.That(visible, Contains.Item(plan.StartRoomId));
            Assert.That(visible, Contains.Item(first));
            Assert.That(visible, Is.SupersetOf(plan.NeighbourRoomIds(first)));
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
            var expected = plan.Connections
                .Where(connection => visible.Contains(connection.FirstRoomId)
                    && visible.Contains(connection.SecondRoomId))
                .Select(connection => EdgeKey(connection.FirstRoomId, connection.SecondRoomId))
                .ToHashSet();
            Assert.That(actual, Is.EquivalentTo(expected));
            foreach (DungeonMinimapEdge edge in ProceduralMinimapPolicy.VisibleEdges(plan, state))
            {
                Assert.That(plan.AreConnected(edge.FirstRoomId, edge.SecondRoomId), Is.True);
                Assert.That(plan.ConnectionById(edge.ConnectionId), Is.Not.Null);
                Assert.That(ProceduralMinimapPolicy.VisibleRoomIds(state), Contains.Item(edge.FirstRoomId));
                Assert.That(ProceduralMinimapPolicy.VisibleRoomIds(state), Contains.Item(edge.SecondRoomId));
            }
        }

        [Test]
        public void Snapshot_UsesVisitedSilhouetteAndHidesAdjacentRoomShape()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            string adjacentId = state.AdjacentPreviewRoomIds.First();

            ProceduralMinimapSnapshot snapshot = ProceduralMinimapPolicy.BuildSnapshot(plan, state);
            DungeonMinimapRoom start = snapshot.Rooms.Single(room => room.RoomId == plan.StartRoomId);
            DungeonMinimapRoom adjacent = snapshot.Rooms.Single(room => room.RoomId == adjacentId);

            Assert.That(start.IsUnknown, Is.False);
            Assert.That(start.FootprintCells,
                Is.EquivalentTo(plan.Geometry.RoomById(plan.StartRoomId).BaseFloorCells));
            Assert.That(adjacent.IsUnknown, Is.True);
            Assert.That(adjacent.FootprintCells, Is.Empty);
            Assert.That(adjacent.IsBoss,
                Is.EqualTo(plan.RoomById(adjacentId).Kind == DungeonRoomKind.Boss));
        }

        [Test]
        public void Snapshot_VisibleConnectionKeepsItsEntireGeneratedCorridor()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);

            ProceduralMinimapSnapshot snapshot = ProceduralMinimapPolicy.BuildSnapshot(plan, state);
            foreach (DungeonMinimapCorridor corridor in snapshot.Corridors)
            {
                Assert.That(corridor.FloorCells,
                    Is.EquivalentTo(plan.Geometry.Corridors
                        .Single(candidate => candidate.ConnectionId == corridor.ConnectionId)
                        .FloorCells));
            }
        }

        [Test]
        public void Presenter_UnchangedRevisionDoesNotRebuildSilhouetteTexture()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            var gameObject = new GameObject("MinimapPresenterTest");
            try
            {
                var presenter = gameObject.AddComponent<ProceduralMinimapPresenter>();
                presenter.Configure(plan, state);
                int initialBuilds = presenter.TextureBuildCount;

                Assert.That(presenter.Refresh(), Is.False);
                Assert.That(presenter.TextureBuildCount, Is.EqualTo(initialBuilds));

                state.MarkCleared(plan.StartRoomId);
                Assert.That(presenter.Refresh(), Is.True);
                Assert.That(presenter.TextureBuildCount, Is.EqualTo(initialBuilds + 1));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void ReturningToStart_ReplacesPreviousRoomAdjacentPreview()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            string first = plan.NeighbourRoomIds(plan.StartRoomId).First();
            state.TryEnter(first);
            string firstOnlyPreview = plan.NeighbourRoomIds(first)
                .FirstOrDefault(id => id != plan.StartRoomId
                    && !plan.NeighbourRoomIds(plan.StartRoomId).Contains(id));

            Assert.That(state.TryEnter(plan.StartRoomId), Is.True);
            if (firstOnlyPreview != null)
            {
                Assert.That(ProceduralMinimapPolicy.VisibleRoomIds(state), Does.Not.Contain(firstOnlyPreview));
            }
        }

        [TestCase(1280f, 720f)]
        [TestCase(1920f, 1080f)]
        public void Layout_UsesReducedTopRightPanelAtTargetResolutions(float width, float height)
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();

            ProceduralMinimapLayout layout = ProceduralMinimapPresenter.CalculateLayout(plan, width, height);

            Assert.That(layout.CellSize, Is.GreaterThan(0f));
            Assert.That(layout.Panel.width, Is.EqualTo(434f));
            Assert.That(layout.Panel.height, Is.EqualTo(314f));
            Assert.That(layout.Panel.xMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(layout.Panel.yMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(layout.Panel.xMax, Is.LessThanOrEqualTo(width));
            Assert.That(layout.Panel.yMax, Is.LessThanOrEqualTo(height));
            Assert.That(width - layout.Panel.xMax, Is.EqualTo(20f));
            Assert.That(height - layout.Panel.yMax, Is.EqualTo(20f));
        }

        [Test]
        public void RenderBounds_FitVisibleSilhouettesAndConnectionsInsteadOfEntireHiddenDungeon()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            ProceduralMinimapSnapshot snapshot = ProceduralMinimapPolicy.BuildSnapshot(plan, state);

            DungeonCellRect bounds = ProceduralMinimapPresenter.CalculateRenderBounds(
                snapshot,
                plan.Geometry.WorldBounds);

            Assert.That(bounds.Width, Is.LessThan(plan.Geometry.WorldBounds.Width));
            Assert.That(bounds.Height, Is.LessThan(plan.Geometry.WorldBounds.Height));
            Assert.That(snapshot.Rooms.All(room => bounds.Contains(room.Anchor)), Is.True);
            Assert.That(snapshot.Corridors.SelectMany(corridor => corridor.FloorCells)
                .All(bounds.Contains), Is.True);
        }

        private static string EdgeKey(string first, string second) =>
            string.CompareOrdinal(first, second) < 0 ? $"{first}|{second}" : $"{second}|{first}";
    }
}
