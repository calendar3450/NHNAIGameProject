using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.ActionMode;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;

namespace Game.Tests.PlayMode
{
    public sealed class ProceduralLevelGeometryPlayModeTests
    {
        private readonly List<Object> _createdAssets = new List<Object>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (Object created in _createdAssets)
            {
                if (created != null)
                {
                    Object.Destroy(created);
                }
            }

            _createdAssets.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Materialize_TilemapsAndPhysicsUsePlanCellsAndBounds()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            ProceduralLevelMaterializer materializer = CreateMaterializer();

            ProceduralLevelMaterialization result = materializer.Materialize(plan, 42);
            yield return null;

            Assert.That(
                ReadCells(result.FloorTilemap).SetEquals(plan.Geometry.FloorCells),
                Is.True,
                "Floor tilemap must match the plan cell set.");
            Assert.That(
                ReadCells(result.WallTilemap).SetEquals(plan.Geometry.WallCells),
                Is.True,
                "Wall tilemap must match the plan cell set.");
            Assert.That(
                ReadCells(result.PitTilemap).SetEquals(plan.Geometry.PitCells),
                Is.True,
                "Pit tilemap must match the plan cell set.");
            ProceduralWallVisualPlan visualPlan = new ProceduralWallVisualPolicy().Create(plan, 42);
            HashSet<DungeonCell> expectedUnderlay = visualPlan.Decisions.Values
                .Where(decision => decision.HasFloorUnderlay)
                .Select(decision => decision.Cell)
                .ToHashSet();
            Assert.That(expectedUnderlay, Is.Not.Empty,
                "Seed 42 must exercise collapsed-wall projection.");
            Assert.That(ReadCells(result.WallUnderlayTilemap).SetEquals(expectedUnderlay), Is.True);
            foreach (ProceduralWallVisualDecision decision in visualPlan.Decisions.Values)
            {
                Vector3Int tileCell = ProceduralGeometryProjection.TileCell(decision.Cell);
                TileBase tile = result.WallTilemap.GetTile(tileCell);
                Assert.That(tile.name, Is.EqualTo($"temple_wall_{(int)decision.Role}"));
                Matrix4x4 wallTransform = result.WallTilemap.GetTransformMatrix(tileCell);
                Assert.That(Vector3.Distance(
                        wallTransform.MultiplyVector(Vector3.right),
                        Vector3.right),
                    Is.LessThan(0.001f),
                    $"Wall local right must remain world right: {decision.Cell}");
                Assert.That(Vector3.Distance(
                        wallTransform.MultiplyVector(Vector3.up),
                        Vector3.up),
                    Is.LessThan(0.001f),
                    $"Wall local up must remain world up: {decision.Cell}");
                Assert.That(wallTransform.m03, Is.EqualTo(0f).Within(0.001f));
                Assert.That(wallTransform.m13, Is.EqualTo(-0.5f).Within(0.001f));
            }

            Assert.That(visualPlan.Decisions.Values
                    .Where(decision => decision.Role == ProceduralWallVisualRole.Collapsed)
                    .All(decision => decision.InwardDirection == CardinalDirection.North),
                Is.True,
                "Collapsed walls may appear only on the bottom course.");
            Assert.That(visualPlan.Decisions.Values
                    .Where(decision => decision.Role == ProceduralWallVisualRole.LargeHole)
                    .All(decision => decision.InwardDirection == CardinalDirection.South),
                Is.True,
                "Large holes may appear only on the top course.");
            var interiorWallCells = new HashSet<DungeonCell>(
                plan.Geometry.Rooms.SelectMany(room => room.InteriorWalls).SelectMany(rect => rect.Cells));
            Assert.That(interiorWallCells, Is.Not.Empty);
            Assert.That(interiorWallCells.All(cell =>
            {
                ProceduralWallVisualRole role = visualPlan.DecisionFor(cell).Role;
                return role == ProceduralWallVisualRole.Basic
                    || role == ProceduralWallVisualRole.Crack
                    || role == ProceduralWallVisualRole.Moss;
            }), Is.True);

            foreach (ProceduralWallVisualDecision collapsed in visualPlan.Decisions.Values
                         .Where(decision => decision.Role == ProceduralWallVisualRole.Collapsed))
            {

                Matrix4x4 underlayTransform = result.WallUnderlayTilemap.GetTransformMatrix(
                    ProceduralGeometryProjection.TileCell(collapsed.Cell));
                Assert.That(Vector3.Distance(
                        underlayTransform.MultiplyVector(Vector3.right),
                        Vector3.right),
                    Is.LessThan(0.001f),
                    $"Collapsed floor-underlay must remain world-aligned on the X axis: {collapsed.Cell}");
                Assert.That(Vector3.Distance(
                        underlayTransform.MultiplyVector(Vector3.up),
                        Vector3.up),
                    Is.LessThan(0.001f),
                    $"Collapsed floor-underlay must remain world-aligned on the Y axis: {collapsed.Cell}");
            }
            DungeonCell sampleFloor = plan.Geometry.FloorCells.First();
            Matrix4x4 floorTransform = result.FloorTilemap.GetTransformMatrix(
                ProceduralGeometryProjection.TileCell(sampleFloor));
            Assert.That(floorTransform.m03, Is.EqualTo(0f).Within(0.001f));
            Assert.That(floorTransform.m13, Is.EqualTo(-0.5f).Within(0.001f));
            Assert.That(result.Hazards, Has.Count.EqualTo(
                ProceduralGeometryProjection.MergeCellsToRectangles(plan.Geometry.PitCells).Count));
            DungeonCellRect world = plan.Geometry.WorldBounds;
            BoundsInt backdropBounds = result.BackdropTilemap.cellBounds;
            Assert.That(backdropBounds.xMin, Is.LessThanOrEqualTo(world.XMin - 24));
            Assert.That(backdropBounds.yMin, Is.LessThanOrEqualTo(world.YMin - 24));
            Assert.That(backdropBounds.xMax, Is.GreaterThanOrEqualTo(world.XMax + 24));
            Assert.That(backdropBounds.yMax, Is.GreaterThanOrEqualTo(world.YMax + 24));
            Assert.That(backdropBounds.size.x, Is.EqualTo(world.Width + 48));
            Assert.That(backdropBounds.size.y, Is.EqualTo(world.Height + 48));
            Assert.That(result.BackdropTilemap.tileAnchor, Is.EqualTo(new Vector3(0.5f, 0f, 0f)));
            Assert.That(result.BackdropTilemap.HasTile(
                new Vector3Int(world.XMin - 24, world.YMin - 24, 0)), Is.True);
            Assert.That(result.BackdropTilemap.HasTile(
                new Vector3Int(world.XMax + 23, world.YMax + 23, 0)), Is.True);
            Vector3Int backdropSample = new Vector3Int(world.XMin - 24, world.YMin - 24, 0);
            Assert.That(result.BackdropTilemap.GetTile(backdropSample).name, Is.EqualTo("temple_wall_0"));
            Assert.That(result.FogTilemap.GetTile(backdropSample).name, Is.EqualTo("temple_wall_0"));
            Matrix4x4 backdropTransform = result.BackdropTilemap.GetTransformMatrix(backdropSample);
            Assert.That(Vector3.Distance(
                backdropTransform.MultiplyVector(Vector3.right), Vector3.right), Is.LessThan(0.001f));
            Assert.That(Vector3.Distance(
                backdropTransform.MultiplyVector(Vector3.up), Vector3.up), Is.LessThan(0.001f));
            int floorOrder = result.FloorTilemap.GetComponent<TilemapRenderer>().sortingOrder;
            int underlayOrder = result.WallUnderlayTilemap.GetComponent<TilemapRenderer>().sortingOrder;
            int wallOrder = result.WallTilemap.GetComponent<TilemapRenderer>().sortingOrder;
            Assert.That(underlayOrder, Is.GreaterThan(floorOrder));
            Assert.That(underlayOrder, Is.LessThan(wallOrder));
            foreach (ProceduralRoomMaterialization room in result.Rooms.Values)
            {
                int fogOrder = room.FogTilemap.GetComponent<TilemapRenderer>().sortingOrder;
                Assert.That(fogOrder, Is.GreaterThan(floorOrder));
                Assert.That(fogOrder, Is.GreaterThan(wallOrder));
            }

            HashSet<string> expectedWallBounds = ProceduralGeometryProjection
                .MergeCellsToRectangles(plan.Geometry.WallCells)
                .Select(RectKey)
                .ToHashSet();
            HashSet<string> actualWallBounds = result.WallColliders
                .Select(collider => WorldRectKey(collider.bounds))
                .ToHashSet();
            CollectionAssert.AreEquivalent(expectedWallBounds, actualWallBounds);

            HashSet<string> expectedPitBounds = ProceduralGeometryProjection
                .MergeCellsToRectangles(plan.Geometry.PitCells)
                .Select(RectKey)
                .ToHashSet();
            HashSet<string> actualPitBounds = result.Hazards
                .Select(hazard => WorldRectKey(hazard.GetComponent<BoxCollider2D>().bounds))
                .ToHashSet();
            CollectionAssert.AreEquivalent(expectedPitBounds, actualPitBounds);

            foreach (DungeonRoomGeometryPlan room in plan.Geometry.Rooms)
            {
                foreach (DungeonDoorGeometryPlan door in room.Doors)
                {
                    Vector2 expectedDoorCenter = ProceduralGeometryProjection.ToWorldRect(door.Socket).Center
                        + DirectionVector(door.Direction);
                    Vector2 actualDoorCenter = result.Rooms[room.RoomId]
                        .DoorBlockers[door.DoorId].transform.position;
                    Assert.That(actualDoorCenter, Is.EqualTo(expectedDoorCenter),
                        $"{room.RoomId} {door.DoorId}");
                    BoxCollider2D doorCollider = result.Rooms[room.RoomId]
                        .DoorBlockers[door.DoorId].GetComponent<BoxCollider2D>();
                    Assert.That(doorCollider.size,
                        Is.EqualTo(ProceduralGeometryProjection.ToWorldRect(door.Socket).Size),
                        $"{room.RoomId} {door.DoorId} size");
                    SpriteRenderer doorRenderer = result.Rooms[room.RoomId]
                        .DoorBlockers[door.DoorId]
                        .GetComponentInChildren<SpriteRenderer>(true);
                    GameObject blocker = result.Rooms[room.RoomId].DoorBlockers[door.DoorId];
                    blocker.SetActive(true);
                    Physics2D.SyncTransforms();
                    Assert.That(Vector2.Distance(doorRenderer.bounds.size, doorCollider.bounds.size),
                        Is.LessThan(0.001f),
                        $"{room.RoomId} {door.DoorId} visual size");
                    blocker.SetActive(false);
                }
            }
        }

        [UnityTest]
        public IEnumerator Materialize_ConcaveAndThinInteriorBoundariesHaveSolidWalls()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            ProceduralLevelMaterialization result = CreateMaterializer().Materialize(plan, 42);
            yield return null;
            Physics2D.SyncTransforms();

            var materializedWallColliders = result.WallColliders
                .Cast<Collider2D>()
                .ToHashSet();
            DungeonRoomShapeKind[] requiredShapes =
            {
                DungeonRoomShapeKind.CShaped,
                DungeonRoomShapeKind.NarrowNeck
            };
            foreach (DungeonRoomShapeKind shape in requiredShapes)
            {
                DungeonRoomGeometryPlan[] rooms = plan.Geometry.Rooms
                    .Where(room => room.ShapeKind == shape)
                    .ToArray();
                Assert.That(rooms, Is.Not.Empty, $"Seed 42 must include a {shape} room.");

                foreach (DungeonRoomGeometryPlan room in rooms)
                {
                    DungeonCell[] interiorBoundaryCells = room.BoundaryWallCells
                        .Where(cell => room.Bounds.Contains(cell) && !plan.Geometry.IsWalkable(cell))
                        .OrderBy(cell => cell)
                        .ToArray();
                    Assert.That(interiorBoundaryCells, Is.Not.Empty,
                        $"{room.RoomId} must expose its {shape} interior boundary.");

                    foreach (DungeonCell cell in interiorBoundaryCells)
                    {
                        Assert.That(plan.Geometry.IsWallCell(cell), Is.True,
                            $"{room.RoomId} boundary {cell} must remain a planned wall.");
                        Assert.That(result.WallTilemap.HasTile(ProceduralGeometryProjection.TileCell(cell)), Is.True,
                            $"{room.RoomId} boundary {cell} must have a wall tile.");
                        Collider2D solidWall = Physics2D
                            .OverlapPointAll(ProceduralGeometryProjection.CellCenter(cell))
                            .FirstOrDefault(collider => materializedWallColliders.Contains(collider)
                                && collider.enabled
                                && collider.gameObject.activeInHierarchy
                                && !collider.isTrigger);
                        Assert.That(solidWall, Is.Not.Null,
                            $"{room.RoomId} boundary {cell} must be blocked by an active solid wall collider.");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator Materialize_Twice_DisablesAndRemovesPreviousRoot()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(7), 7).Generate();
            ProceduralLevelMaterializer materializer = CreateMaterializer();

            GameObject first = materializer.Materialize(plan, 7).Root;
            GameObject second = materializer.Materialize(plan, 7).Root;
            Assert.That(first.activeSelf, Is.False);
            Assert.That(second.activeSelf, Is.True);

            yield return null;
            Assert.That(first == null, Is.True);
        }

        [UnityTest]
        public IEnumerator Materialize_SamePlanAndSeed_RepeatsWallAndUnderlaySnapshot()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            ProceduralLevelMaterializer materializer = CreateMaterializer();

            ProceduralLevelMaterialization first = materializer.Prepare(plan, 42);
            ProceduralLevelMaterialization second = materializer.Prepare(plan, 42);

            Assert.That(TilemapSnapshot(second.WallTilemap), Is.EqualTo(TilemapSnapshot(first.WallTilemap)));
            Assert.That(TilemapSnapshot(second.WallUnderlayTilemap),
                Is.EqualTo(TilemapSnapshot(first.WallUnderlayTilemap)));
            materializer.Discard(first);
            materializer.Discard(second);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PrepareFailure_KeepsCommittedFloorActive()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(7), 7).Generate();
            ProceduralLevelMaterializer materializer = CreateMaterializer();
            GameObject committed = materializer.Materialize(plan, 7).Root;
            materializer.ConfigureTheme(
                System.Array.Empty<TileBase>(),
                System.Array.Empty<int>(),
                System.Array.Empty<TileBase>(),
                System.Array.Empty<TileBase>(),
                null,
                null);

            Assert.Throws<System.InvalidOperationException>(() => materializer.Prepare(plan, 8));
            Assert.That(committed.activeSelf, Is.True);
            yield return null;
            Assert.That(committed, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator DoorCloseVisual_AllDirectionsStartOutsideAndFinishOnWallLine()
        {
            Vector2[] directions = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };
            var visuals = new List<Transform>();
            foreach (Vector2 direction in directions)
            {
                var root = new GameObject($"Door_{direction}");
                root.SetActive(false);
                root.transform.localScale = new Vector3(2f, 3f, 1f);
                _createdAssets.Add(root);
                var visual = new GameObject("DoorVisual");
                visual.transform.SetParent(root.transform, false);
                visuals.Add(visual.transform);
                DoorCloseVisual door = root.AddComponent<DoorCloseVisual>();
                door.Configure(visual.transform, direction);
                door.ConfigureTimeSource(new FixedDoorTimeSource(0.3f));

                root.SetActive(true);
                Vector2 worldOffset = visual.transform.position - root.transform.position;
                Assert.That(Vector2.Distance(worldOffset, direction * 6f), Is.LessThan(0.001f));
            }

            yield return null;
            foreach (Transform visual in visuals)
            {
                Assert.That(((Vector2)visual.localPosition).sqrMagnitude, Is.LessThan(0.001f));
            }
        }

        private ProceduralLevelMaterializer CreateMaterializer()
        {
            var host = new GameObject("MaterializerTestHost");
            _createdAssets.Add(host);
            var materializer = host.AddComponent<ProceduralLevelMaterializer>();
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0f), 1f);
            _createdAssets.Add(texture);
            _createdAssets.Add(sprite);
            Tile floorTile = CreateTile("floor", sprite);
            Tile pitTile = CreateTile("pit", sprite);
            TileBase[] wallTiles = Enumerable.Range(0, 6)
                .Select(index => (TileBase)CreateTile($"temple_wall_{index}", sprite))
                .ToArray();
            materializer.ConfigureTheme(
                new TileBase[] { floorTile },
                new[] { 1 },
                wallTiles,
                new TileBase[] { pitTile },
                sprite,
                sprite);
            return materializer;
        }

        private Tile CreateTile(string name, Sprite sprite)
        {
            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = name;
            tile.sprite = sprite;
            _createdAssets.Add(tile);
            return tile;
        }

        private sealed class FixedDoorTimeSource : IDoorCloseTimeSource
        {
            public FixedDoorTimeSource(float deltaTime) => DeltaTime = deltaTime;

            public float DeltaTime { get; }
        }

        private static Vector2 DirectionVector(CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.North: return Vector2.up;
                case CardinalDirection.East: return Vector2.right;
                case CardinalDirection.South: return Vector2.down;
                case CardinalDirection.West: return Vector2.left;
                default: throw new System.ArgumentOutOfRangeException(nameof(direction));
            }
        }

        private static string TilemapSnapshot(Tilemap tilemap)
        {
            return string.Join(
                "\n",
                ReadCells(tilemap)
                    .OrderBy(cell => cell)
                    .Select(cell =>
                    {
                        Vector3Int tileCell = ProceduralGeometryProjection.TileCell(cell);
                        Matrix4x4 transform = tilemap.GetTransformMatrix(tileCell);
                        return $"{cell}|{tilemap.GetTile(tileCell).name}|"
                            + $"{transform.m00:0.###},{transform.m01:0.###},{transform.m10:0.###},{transform.m11:0.###},"
                            + $"{transform.m03:0.###},{transform.m13:0.###}";
                    }));
        }

        private static HashSet<DungeonCell> ReadCells(Tilemap map)
        {
            var cells = new HashSet<DungeonCell>();
            foreach (Vector3Int position in map.cellBounds.allPositionsWithin)
            {
                if (map.HasTile(position))
                {
                    cells.Add(new DungeonCell(position.x, position.y));
                }
            }

            return cells;
        }

        private static string RectKey(DungeonCellRect rect) =>
            $"{rect.XMin + rect.Width * 0.5f:0.###}|{rect.YMin + rect.Height * 0.5f:0.###}|{rect.Width:0.###}|{rect.Height:0.###}";

        private static string WorldRectKey(Bounds bounds) =>
            $"{bounds.center.x:0.###}|{bounds.center.y:0.###}|{bounds.size.x:0.###}|{bounds.size.y:0.###}";
    }
}
