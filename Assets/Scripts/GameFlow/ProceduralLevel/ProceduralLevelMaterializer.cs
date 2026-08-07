using System;
using System.Collections.Generic;
using System.Linq;
using Game.ActionMode;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Game.GameFlow.ProceduralLevel
{
    public sealed class ProceduralLevelMaterialization
    {
        internal ProceduralLevelMaterialization(
            GameObject root,
            Tilemap backdropTilemap,
            Tilemap floorTilemap,
            Tilemap wallUnderlayTilemap,
            Tilemap wallTilemap,
            Tilemap pitTilemap,
            Tilemap fogTilemap,
            IReadOnlyDictionary<string, ProceduralRoomMaterialization> rooms,
            IReadOnlyList<BoxCollider2D> wallColliders,
            IReadOnlyList<HazardPit> hazards)
        {
            Root = root;
            BackdropTilemap = backdropTilemap;
            FloorTilemap = floorTilemap;
            WallUnderlayTilemap = wallUnderlayTilemap;
            WallTilemap = wallTilemap;
            PitTilemap = pitTilemap;
            FogTilemap = fogTilemap;
            Rooms = rooms;
            WallColliders = wallColliders;
            Hazards = hazards;
        }

        public GameObject Root { get; }
        public Tilemap BackdropTilemap { get; }
        public Tilemap FloorTilemap { get; }
        public Tilemap WallUnderlayTilemap { get; }
        public Tilemap WallTilemap { get; }
        public Tilemap PitTilemap { get; }
        public Tilemap FogTilemap { get; }
        public IReadOnlyDictionary<string, ProceduralRoomMaterialization> Rooms { get; }
        public IReadOnlyList<BoxCollider2D> WallColliders { get; }
        public IReadOnlyList<HazardPit> Hazards { get; }
    }

    public sealed class ProceduralRoomMaterialization
    {
        internal ProceduralRoomMaterialization(
            string roomId,
            Tilemap fogTilemap,
            IReadOnlyList<DungeonCellRect> entryVolumeRects,
            IReadOnlyDictionary<string, GameObject> doorBlockers)
        {
            RoomId = roomId;
            FogTilemap = fogTilemap;
            EntryVolumeRects = entryVolumeRects;
            DoorBlockers = doorBlockers;
        }

        public string RoomId { get; }
        public Tilemap FogTilemap { get; }
        public IReadOnlyList<DungeonCellRect> EntryVolumeRects { get; }
        public IReadOnlyDictionary<string, GameObject> DoorBlockers { get; }
    }

    public sealed class ProceduralLevelMaterializer : MonoBehaviour
    {
        private const int BackdropPaddingCells = 24;

        [SerializeField] private ProceduralLevelTheme _theme = new ProceduralLevelTheme();

        private ProceduralLevelMaterialization _current;

        public Sprite PortalSprite => _theme.DoorSprite;

        public void ConfigureTheme(
            TileBase[] floorTiles,
            int[] floorTileWeights,
            TileBase[] wallTiles,
            TileBase[] pitTiles,
            Sprite doorSprite) =>
            _theme.Configure(floorTiles, floorTileWeights, wallTiles, pitTiles, doorSprite);

        public void ValidateConfiguration() => _theme.Validate();

        public ProceduralLevelMaterialization Materialize(DungeonFloorPlan plan, int seed)
        {
            ProceduralLevelMaterialization prepared = Prepare(plan, seed);
            Commit(prepared);
            return prepared;
        }

        public ProceduralLevelMaterialization Prepare(DungeonFloorPlan plan, int seed)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            _theme.Validate();
            var preparedRoot = new GameObject("GeneratedFloorGeometry");
            preparedRoot.transform.SetParent(transform, false);
            preparedRoot.SetActive(false);
            try
            {
                var grid = preparedRoot.AddComponent<Grid>();
                grid.cellSize = Vector3.one;

                Tilemap backdropMap = CreateTilemap("BackdropWallTilemap", grid.transform, -10);
                Tilemap floorMap = CreateTilemap("FloorTilemap", grid.transform, -9);
                Tilemap pitMap = CreateTilemap("PitTilemap", grid.transform, -8);
                Tilemap wallUnderlayMap = CreateTilemap("WallUnderlayTilemap", grid.transform, -5);
                Tilemap wallMap = CreateTilemap("WallTilemap", grid.transform, -4);
                Tilemap fogMap = CreateTilemap("FogTilemap", grid.transform, 5);
                PaintBackdrop(
                    backdropMap,
                    plan.Geometry.WorldBounds,
                    _theme.WallTileFor(ProceduralWallVisualRole.Basic));
                PaintBackdrop(
                    fogMap,
                    plan.Geometry.WorldBounds,
                    _theme.WallTileFor(ProceduralWallVisualRole.Basic));
                PaintWeighted(
                    floorMap,
                    plan.Geometry.FloorCells,
                    _theme.FloorTiles,
                    _theme.FloorTileWeights,
                    seed,
                    17);
                Paint(pitMap, plan.Geometry.PitCells, _theme.PitTiles, seed, 31);
                ProceduralWallVisualPlan wallVisualPlan = new ProceduralWallVisualPolicy().Create(plan, seed);
                PaintWallUnderlays(
                    wallUnderlayMap,
                    wallVisualPlan,
                    _theme.FloorTiles,
                    _theme.FloorTileWeights,
                    seed,
                    17);
                PaintWalls(
                    wallMap,
                    wallVisualPlan,
                    _theme);

                Transform physicsRoot = new GameObject("Physics").transform;
                physicsRoot.SetParent(preparedRoot.transform, false);
                var wallColliders = CreateWallColliders(plan.Geometry.WallCells, physicsRoot);
                var hazards = CreateHazards(plan.Geometry.PitCells, physicsRoot);
                var rooms = CreateRoomPresentation(plan, fogMap, preparedRoot.transform);

                return new ProceduralLevelMaterialization(
                    preparedRoot,
                    backdropMap,
                    floorMap,
                    wallUnderlayMap,
                    wallMap,
                    pitMap,
                    fogMap,
                    rooms,
                    wallColliders,
                    hazards);
            }
            catch
            {
                DestroyRoot(preparedRoot);
                throw;
            }
        }

        public void Commit(ProceduralLevelMaterialization prepared)
        {
            ProceduralLevelMaterialization previous = Swap(prepared);
            CompleteSwap(previous);
        }

        public ProceduralLevelMaterialization Swap(ProceduralLevelMaterialization prepared)
        {
            if (prepared == null)
            {
                throw new ArgumentNullException(nameof(prepared));
            }

            ProceduralLevelMaterialization previous = _current;
            if (previous?.Root != null)
            {
                previous.Root.SetActive(false);
            }

            _current = prepared;
            prepared.Root.SetActive(true);
            return previous;
        }

        public void CompleteSwap(ProceduralLevelMaterialization previous) => Discard(previous);

        public void RollbackSwap(
            ProceduralLevelMaterialization previous,
            ProceduralLevelMaterialization failed)
        {
            if (ReferenceEquals(_current, failed))
            {
                _current = previous;
            }

            DiscardDetached(failed);
            if (previous?.Root != null)
            {
                previous.Root.SetActive(true);
            }
        }

        public void Clear()
        {
            if (_current == null)
            {
                return;
            }

            ProceduralLevelMaterialization current = _current;
            _current = null;
            DiscardDetached(current);
        }

        public void Discard(ProceduralLevelMaterialization prepared)
        {
            if (prepared == null || ReferenceEquals(prepared, _current))
            {
                return;
            }

            DiscardDetached(prepared);
        }

        private static void DiscardDetached(ProceduralLevelMaterialization materialization)
        {
            if (materialization?.Root != null)
            {
                DestroyRoot(materialization.Root);
            }
        }

        private static void DestroyRoot(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            root.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(root);
            }
            else
            {
                DestroyImmediate(root);
            }
        }

        private IReadOnlyDictionary<string, ProceduralRoomMaterialization> CreateRoomPresentation(
            DungeonFloorPlan plan,
            Tilemap fog,
            Transform preparedRoot)
        {
            var result = new Dictionary<string, ProceduralRoomMaterialization>(StringComparer.Ordinal);
            foreach (DungeonRoomGeometryPlan room in plan.Geometry.Rooms)
            {
                IReadOnlyList<DungeonCellRect> entryVolumeRects = ProceduralGeometryProjection
                    .MergeCellsToRectangles(room.WalkableCells);

                var blockers = new Dictionary<string, GameObject>(StringComparer.Ordinal);
                DungeonRoomPlan roomPlan = plan.RoomById(room.RoomId);
                foreach (DungeonDoorGeometryPlan door in room.Doors)
                {
                    DungeonConnectionPlan connection = plan.ConnectionById(door.ConnectionId);
                    bool bossDoor = roomPlan.Kind == DungeonRoomKind.Boss
                        || plan.RoomById(connection.OtherRoomId(room.RoomId)).Kind == DungeonRoomKind.Boss;
                    blockers.Add(
                        door.DoorId,
                        CreateDoorBlocker(
                            preparedRoot,
                            room.RoomId,
                            door.DoorId,
                            door.Direction,
                            door.Socket,
                            bossDoor));
                }

                result.Add(
                    room.RoomId,
                    new ProceduralRoomMaterialization(room.RoomId, fog, entryVolumeRects, blockers));
            }

            return result;
        }

        private GameObject CreateDoorBlocker(
            Transform preparedRoot,
            string roomId,
            string doorId,
            CardinalDirection direction,
            DungeonCellRect rect,
            bool bossDoor)
        {
            DungeonCellRect physicalRect = OffsetDoorRect(rect, direction);
            DungeonWorldRect world = ProceduralGeometryProjection.ToWorldRect(physicalRect);
            var door = new GameObject($"{(bossDoor ? "BossDoor" : "Door")}_{roomId}_{doorId}");
            door.transform.SetParent(preparedRoot, false);
            door.transform.position = world.Center;
            var collider = door.AddComponent<BoxCollider2D>();
            collider.size = world.Size;

            var visual = new GameObject("DoorVisual");
            visual.transform.SetParent(door.transform, false);
            visual.transform.localRotation = direction == CardinalDirection.North || direction == CardinalDirection.South
                ? Quaternion.Euler(0f, 0f, 90f)
                : Quaternion.identity;
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = _theme.DoorSprite;
            renderer.sortingOrder = bossDoor ? 1 : -3;
            renderer.color = bossDoor ? new Color(1f, 0.3f, 0.18f) : Color.white;
            FitDoorVisual(visual.transform, renderer.sprite, world.Size, direction);
            door.AddComponent<DoorCloseVisual>().Configure(visual.transform, DirectionVector(direction));
            if (bossDoor)
            {
                var marker = new GameObject($"BossDoorMarker_{roomId}_{direction}");
                marker.transform.SetParent(preparedRoot, false);
                marker.transform.position = world.Center;
                marker.transform.rotation = visual.transform.rotation;
                var markerRenderer = marker.AddComponent<SpriteRenderer>();
                markerRenderer.sprite = _theme.DoorSprite;
                markerRenderer.sortingOrder = 1;
                markerRenderer.color = new Color(1f, 0.18f, 0.08f);
            }
            door.SetActive(false);
            return door;
        }

        private static void FitDoorVisual(
            Transform visual,
            Sprite sprite,
            Vector2 worldSize,
            CardinalDirection direction)
        {
            if (sprite == null)
            {
                return;
            }

            bool rotated = direction == CardinalDirection.North || direction == CardinalDirection.South;
            Vector2 localTarget = rotated
                ? new Vector2(worldSize.y, worldSize.x)
                : worldSize;
            Vector2 spriteSize = sprite.bounds.size;
            visual.localScale = new Vector3(
                spriteSize.x > 0f ? localTarget.x / spriteSize.x : 1f,
                spriteSize.y > 0f ? localTarget.y / spriteSize.y : 1f,
                1f);
        }

        private static DungeonCellRect OffsetDoorRect(
            DungeonCellRect rect,
            CardinalDirection direction)
        {
            Vector2Int offset = DirectionCellOffset(direction);
            return new DungeonCellRect(
                rect.XMin + offset.x,
                rect.YMin + offset.y,
                rect.Width,
                rect.Height);
        }

        private static Vector2 DirectionVector(CardinalDirection direction)
        {
            Vector2Int offset = DirectionCellOffset(direction);
            return new Vector2(offset.x, offset.y);
        }

        private static Vector2Int DirectionCellOffset(CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.North: return Vector2Int.up;
                case CardinalDirection.East: return Vector2Int.right;
                case CardinalDirection.South: return Vector2Int.down;
                case CardinalDirection.West: return Vector2Int.left;
                default: throw new ArgumentOutOfRangeException(nameof(direction));
            }
        }

        private static List<BoxCollider2D> CreateWallColliders(
            IEnumerable<DungeonCell> wallCells,
            Transform parent)
        {
            var colliders = new List<BoxCollider2D>();
            foreach (DungeonCellRect rect in ProceduralGeometryProjection.MergeCellsToRectangles(wallCells))
            {
                DungeonWorldRect world = ProceduralGeometryProjection.ToWorldRect(rect);
                var go = new GameObject($"Wall_{rect}");
                go.transform.SetParent(parent, false);
                go.transform.position = world.Center;
                var collider = go.AddComponent<BoxCollider2D>();
                collider.size = world.Size;
                colliders.Add(collider);
            }

            return colliders;
        }

        private static List<HazardPit> CreateHazards(
            IEnumerable<DungeonCell> pitCells,
            Transform parent)
        {
            var hazards = new List<HazardPit>();
            foreach (DungeonCellRect rect in ProceduralGeometryProjection.MergeCellsToRectangles(pitCells))
            {
                DungeonWorldRect world = ProceduralGeometryProjection.ToWorldRect(rect);
                var go = new GameObject($"HazardPit_{rect}");
                go.transform.SetParent(parent, false);
                go.transform.position = world.Center;
                var collider = go.AddComponent<BoxCollider2D>();
                collider.size = world.Size;
                collider.isTrigger = true;
                hazards.Add(go.AddComponent<HazardPit>());
            }

            return hazards;
        }

        private static Tilemap CreateTilemap(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tilemap = go.AddComponent<Tilemap>();
            var renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = sortingOrder;
            return tilemap;
        }

        private static void Paint(
            Tilemap tilemap,
            IEnumerable<DungeonCell> cells,
            TileBase[] tiles,
            int seed,
            int salt)
        {
            foreach (DungeonCell cell in cells)
            {
                int hash = unchecked(seed * 486187739 + cell.X * 73856093 + cell.Y * 19349663 + salt);
                int index = (hash & int.MaxValue) % tiles.Length;
                SetAlignedTile(tilemap, cell, tiles[index], Quaternion.identity);
            }
        }

        private static void PaintWeighted(
            Tilemap tilemap,
            IEnumerable<DungeonCell> cells,
            TileBase[] tiles,
            int[] weights,
            int seed,
            int salt)
        {
            int totalWeight = DeterministicWeightedSelector.ValidateAndTotal(weights);
            foreach (DungeonCell cell in cells)
            {
                int index = DeterministicWeightedSelector.SelectIndexPrevalidated(
                    seed,
                    cell.X,
                    cell.Y,
                    salt,
                    weights,
                    totalWeight);
                SetAlignedTile(tilemap, cell, tiles[index], Quaternion.identity);
            }
        }

        private static void PaintBackdrop(
            Tilemap tilemap,
            DungeonCellRect worldBounds,
            TileBase wallTile)
        {
            var backdropBounds = new DungeonCellRect(
                worldBounds.XMin - BackdropPaddingCells,
                worldBounds.YMin - BackdropPaddingCells,
                worldBounds.Width + BackdropPaddingCells * 2,
                worldBounds.Height + BackdropPaddingCells * 2);
            // Theme tiles use a bottom-center pivot. A matching tile anchor lets the
            // uniform backdrop use one native block fill instead of tens of thousands
            // of SetTile/SetTransformMatrix crossings during floor generation.
            tilemap.tileAnchor = new Vector3(0.5f, 0f, 0f);
            var bounds = new BoundsInt(
                backdropBounds.XMin,
                backdropBounds.YMin,
                0,
                backdropBounds.Width,
                backdropBounds.Height,
                1);
            var tiles = new TileBase[backdropBounds.Width * backdropBounds.Height];
            for (int index = 0; index < tiles.Length; index++)
            {
                tiles[index] = wallTile;
            }

            tilemap.SetTilesBlock(bounds, tiles);
        }

        private static void PaintWalls(
            Tilemap tilemap,
            ProceduralWallVisualPlan visualPlan,
            ProceduralLevelTheme theme)
        {
            foreach (ProceduralWallVisualDecision decision in visualPlan.Decisions.Values)
            {
                SetWallVisualTile(tilemap, decision, theme.WallTileFor(decision.Role));
            }
        }

        private static void PaintWallUnderlays(
            Tilemap tilemap,
            ProceduralWallVisualPlan visualPlan,
            TileBase[] tiles,
            int[] weights,
            int seed,
            int salt)
        {
            int totalWeight = DeterministicWeightedSelector.ValidateAndTotal(weights);
            foreach (ProceduralWallVisualDecision decision in visualPlan.Decisions.Values
                         .Where(value => value.HasFloorUnderlay))
            {
                int index = DeterministicWeightedSelector.SelectIndexPrevalidated(
                    seed,
                    decision.Cell.X,
                    decision.Cell.Y,
                    salt,
                    weights,
                    totalWeight);
                SetAlignedTile(tilemap, decision.Cell, tiles[index], Quaternion.identity);
            }
        }

        private static void SetWallVisualTile(
            Tilemap tilemap,
            ProceduralWallVisualDecision decision,
            TileBase tile)
        {
            Quaternion rotation = Quaternion.Euler(
                0f,
                0f,
                decision.QuarterTurnsCounterClockwise * 90f);
            bool isDirectionalOpening = decision.Role == ProceduralWallVisualRole.Collapsed
                || decision.Role == ProceduralWallVisualRole.LargeHole;
            bool reverseWallNormal = decision.Role != ProceduralWallVisualRole.Pillar
                && (decision.InwardDirection == CardinalDirection.South
                    || decision.InwardDirection == CardinalDirection.East);
            // Opposite-facing wall sides reverse the normal for every wall-course sprite.
            // Opening roles use the equivalent X reflection because their quarter-turn differs.
            Vector3 scale = !reverseWallNormal
                ? Vector3.one
                : isDirectionalOpening
                    ? new Vector3(-1f, 1f, 1f)
                    : new Vector3(1f, -1f, 1f);
            SetAlignedTile(tilemap, decision.Cell, tile, rotation, scale);
        }

        private static void SetAlignedTile(
            Tilemap tilemap,
            DungeonCell cell,
            TileBase tile,
            Quaternion rotation) =>
            SetAlignedTile(tilemap, cell, tile, rotation, Vector3.one);

        private static void SetAlignedTile(
            Tilemap tilemap,
            DungeonCell cell,
            TileBase tile,
            Quaternion rotation,
            Vector3 scale)
        {
            Vector3Int tileCell = ProceduralGeometryProjection.TileCell(cell);
            tilemap.SetTile(tileCell, tile);
            Vector3 spriteBoundsCenter = tile is Tile tileAsset && tileAsset.sprite != null
                ? tileAsset.sprite.bounds.center
                : Vector3.zero;
            Vector3 translation = -(rotation * Vector3.Scale(spriteBoundsCenter, scale));
            tilemap.SetTransformMatrix(
                tileCell,
                Matrix4x4.TRS(translation, rotation, scale));
        }
    }
}
