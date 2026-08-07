using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Tests.EditMode
{
    public sealed class ProceduralMinimapPolicyTests
    {
        [Test]
        public void VisibleRooms_AreVisitedRoomsAndEveryVisitedRoomsDirectNeighbours()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            string first = plan.NeighbourRoomIds(plan.StartRoomId).First();

            state.TryEnter(first);
            var visible = ProceduralMinimapPolicy.VisibleRoomIds(plan, state);
            var expected = state.VisitedRoomIds
                .Concat(state.VisitedRoomIds.SelectMany(plan.NeighbourRoomIds))
                .ToHashSet(StringComparer.Ordinal);

            Assert.That(visible, Contains.Item(plan.StartRoomId));
            Assert.That(visible, Contains.Item(first));
            Assert.That(visible, Is.SupersetOf(plan.NeighbourRoomIds(first)));
            Assert.That(visible, Is.EquivalentTo(expected));
        }

        [Test]
        public void VisibleEdges_ContainOnlyActualGraphEdgesWithVisibleEndpoints()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(314159), 314159).Generate();
            var state = new RoomExplorationState(plan);

            var visible = ProceduralMinimapPolicy.VisibleRoomIds(plan, state);
            IReadOnlyList<DungeonMinimapEdge> edges = ProceduralMinimapPolicy.VisibleEdges(plan, state);
            var actual = edges
                .Select(edge => EdgeKey(edge.FirstRoomId, edge.SecondRoomId))
                .ToHashSet();
            var expected = plan.Connections
                .Where(connection => visible.Contains(connection.FirstRoomId)
                    && visible.Contains(connection.SecondRoomId)
                    && (state.VisitedRoomIds.Contains(connection.FirstRoomId)
                        || state.VisitedRoomIds.Contains(connection.SecondRoomId)))
                .Select(connection => EdgeKey(connection.FirstRoomId, connection.SecondRoomId))
                .ToHashSet();
            Assert.That(actual, Is.EquivalentTo(expected));
            foreach (DungeonMinimapEdge edge in edges)
            {
                Assert.That(plan.AreConnected(edge.FirstRoomId, edge.SecondRoomId), Is.True);
                Assert.That(plan.ConnectionById(edge.ConnectionId), Is.Not.Null);
                Assert.That(visible, Contains.Item(edge.FirstRoomId));
                Assert.That(visible, Contains.Item(edge.SecondRoomId));
                Assert.That(state.VisitedRoomIds.Contains(edge.FirstRoomId)
                    || state.VisitedRoomIds.Contains(edge.SecondRoomId), Is.True);
            }
        }

        [Test]
        public void VisibleEdges_HideConnectionsWhoseEndpointsAreBothPreviewRooms()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(
                new SessionRandomProvider(42), 42).Generate();
            DungeonConnectionPlan previewConnection = plan.Connections.FirstOrDefault(connection =>
                connection.FirstRoomId != plan.StartRoomId
                && connection.SecondRoomId != plan.StartRoomId
                && plan.NeighbourRoomIds(connection.FirstRoomId).Count() > 1
                && plan.NeighbourRoomIds(connection.SecondRoomId).Count() > 1);

            Assert.That(previewConnection, Is.Not.Null,
                "Seed 42 must contain an internal edge whose endpoints can both remain preview rooms.");
            var state = new RoomExplorationState(plan);
            foreach (DungeonRoomPlan room in plan.Rooms.Where(room =>
                         room.Id != previewConnection.FirstRoomId
                         && room.Id != previewConnection.SecondRoomId))
            {
                state.MarkCleared(room.Id);
            }

            HashSet<string> visible = ProceduralMinimapPolicy.VisibleRoomIds(plan, state);
            Assert.That(visible, Contains.Item(previewConnection.FirstRoomId));
            Assert.That(visible, Contains.Item(previewConnection.SecondRoomId));
            Assert.That(state.VisitedRoomIds, Does.Not.Contain(previewConnection.FirstRoomId));
            Assert.That(state.VisitedRoomIds, Does.Not.Contain(previewConnection.SecondRoomId));
            Assert.That(
                ProceduralMinimapPolicy.VisibleEdges(plan, state)
                    .Select(edge => edge.ConnectionId),
                Does.Not.Contain(previewConnection.Id));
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
        public void ReturningToStart_PreservesPreviousVisitedRoomsFrontier()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            string first = plan.NeighbourRoomIds(plan.StartRoomId).First();
            state.TryEnter(first);
            string firstOnlyPreview = plan.NeighbourRoomIds(first)
                .FirstOrDefault(id => id != plan.StartRoomId
                    && !plan.NeighbourRoomIds(plan.StartRoomId).Contains(id));

            Assert.That(state.TryEnter(plan.StartRoomId), Is.True);
            Assert.That(firstOnlyPreview, Is.Not.Null, "Seed 42 must retain a past-branch frontier room.");
            Assert.That(ProceduralMinimapPolicy.VisibleRoomIds(plan, state), Contains.Item(firstOnlyPreview));
        }

        [Test]
        public void Presenter_FrozenSerializedAndPublicUiInterfaceRemainTextBased()
        {
            Type presenterType = typeof(ProceduralMinimapPresenter);
            AssertFieldType(presenterType, "_canvasGroup", typeof(CanvasGroup));
            AssertFieldType(presenterType, "_mapImage", typeof(RawImage));
            AssertFieldType(presenterType, "_content", typeof(RectTransform));
            AssertFieldType(presenterType, "_markerRoot", typeof(RectTransform));
            AssertFieldType(presenterType, "_markerTemplate", typeof(Text));
            AssertFieldType(presenterType, "_playerMarker", typeof(Text));
            Assert.That(presenterType.GetMethod(
                    "ConfigureUi",
                    new[]
                    {
                        typeof(CanvasGroup), typeof(RawImage), typeof(RectTransform),
                        typeof(RectTransform), typeof(Text), typeof(Text)
                    }),
                Is.Not.Null);
        }

        [Test]
        public void Presenter_ActiveRoomHidesMinimapUntilBattleControllerClearsIt()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var state = new RoomExplorationState(plan);
            var presenterObject = new GameObject("MinimapPresenterTest");
            var battleObject = new GameObject("BattleControllerTest");
            var roomObject = new GameObject("ActiveRoomTest");
            try
            {
                var presenter = presenterObject.AddComponent<ProceduralMinimapPresenter>();
                var battle = battleObject.AddComponent<ActionBattleController>();
                var activeRoom = roomObject.AddComponent<Room>();
                presenter.Configure(plan, state, battle);
                Assert.That(presenter.IsVisibleForCurrentMode, Is.True);

                SetPrivateField(battle, "_activeRoom", activeRoom);
                Assert.That(presenter.IsVisibleForCurrentMode, Is.False);

                battle.AbortActiveRoomForFloorRegeneration();
                Assert.That(presenter.IsVisibleForCurrentMode, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(roomObject);
                UnityEngine.Object.DestroyImmediate(battleObject);
                UnityEngine.Object.DestroyImmediate(presenterObject);
            }
        }

        [Test]
        public void Presenter_ReusedUnknownMarkerClearsStaleSemanticImages()
        {
            var markerObject = new GameObject(
                "UnknownRoomMarker",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Text));
            try
            {
                Text marker = markerObject.GetComponent<Text>();
                Image boss = CreateMarkerImage(marker.transform, "BossRoomIcon");
                Image safeChest = CreateMarkerImage(marker.transform, "SafeChestRoomIcon");

                ApplyUnknownMarker(marker, DungeonRoomKind.Boss);
                Assert.That(marker.text, Is.Empty);
                Assert.That(boss.gameObject.activeSelf, Is.True);
                Assert.That(safeChest.gameObject.activeSelf, Is.False);

                ApplyUnknownMarker(marker, DungeonRoomKind.SafeChest);
                Assert.That(marker.text, Is.Empty);
                Assert.That(boss.gameObject.activeSelf, Is.False);
                Assert.That(safeChest.gameObject.activeSelf, Is.True);

                ApplyUnknownMarker(marker, DungeonRoomKind.BranchCombat);
                Assert.That(marker.text, Is.EqualTo("?"));
                Assert.That(boss.gameObject.activeSelf, Is.False);
                Assert.That(safeChest.gameObject.activeSelf, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(markerObject);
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

        private static void AssertFieldType(Type type, string fieldName, Type expectedType)
        {
            FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            Assert.That(field.FieldType, Is.EqualTo(expectedType), fieldName);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(target, value);
        }

        private static Image CreateMarkerImage(Transform parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.transform.SetParent(parent, false);
            return child.GetComponent<Image>();
        }

        private static void ApplyUnknownMarker(Text marker, DungeonRoomKind kind)
        {
            MethodInfo method = typeof(ProceduralMinimapPresenter).GetMethod(
                "ApplyUnknownRoomMarker",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(null, new object[] { marker, kind });
        }
    }
}
