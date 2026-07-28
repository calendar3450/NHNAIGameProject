using System.Linq;
using System.Reflection;
using Game.ActionMode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Game.EditorTools
{
    /// <summary>
    /// 사원 타일 시트(temple_wall/floor_sheet)로 열려 있는 씬에 타일맵을 구성한다.
    /// Dev_ActionEnemy 던전 지형(방 3개, DevActionEnemySceneSetup 좌표)을 감지하면 그 위에 깔고
    /// 기존 단색 바닥·벽 렌더러는 끈다 (콜라이더는 유지 — 게임플레이 불변).
    /// 던전이 없는 씬이면 원점에 데모용 방 하나를 만든다. 멱등 — 재실행 시 기존 타일맵을 재구성한다.
    /// </summary>
    public static class TempleTilemapSceneSetup
    {
        private const string EnvDir = "Assets/Art/Sprites/Environment";
        private const string TileDir = "Assets/Art/Tiles/Temple";
        private const string RootName = "TempleTilemapRoot";

        [MenuItem("Tools/Pixel Art/Build Temple Tilemap In Scene")]
        public static void Build()
        {
            Tile[] wallTiles = EnsureTiles("temple_wall_sheet.png", "temple_wall");
            Tile[] floorTiles = EnsureTiles("temple_floor_sheet.png", "temple_floor");
            Tile[] pitTiles = EnsureTiles("temple_pit_sheet.png", "temple_pit");
            if (wallTiles == null || floorTiles == null || pitTiles == null)
            {
                return;   // EnsureTiles가 이미 오류 대화상자를 띄웠다
            }

            var existing = GameObject.Find(RootName);
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            var root = new GameObject(RootName);
            root.AddComponent<Grid>();
            Tilemap floorMap = CreateLayer(root.transform, "FloorTilemap", -9);
            Tilemap pitMap = CreateLayer(root.transform, "PitTilemap", -8);   // 바닥 위, 벽 아래
            Tilemap wallMap = CreateLayer(root.transform, "WallTilemap", -4);

            var random = new System.Random(20260726);   // 고정 시드 — 재실행해도 같은 배치
            bool devDungeon = GameObject.Find("Floor_Room1") != null;
            if (devDungeon)
            {
                // 던전 전 구역 바닥 + 외곽 벽 (DevActionEnemySceneSetup 좌표계, 방 4개)
                FillFloor(floorMap, floorTiles, random, -21, 146, -13, 12);
                FillWallRow(wallMap, wallTiles, random, -21, 146, 12, allowBroken: true);
                FillWallRow(wallMap, wallTiles, random, -21, 146, -13, allowBroken: false);
                FillWallColumn(wallMap, wallTiles, random, -21, -12, 11);
                FillWallColumn(wallMap, wallTiles, random, 146, -12, 11);

                // 방 구분벽 — 중앙 통로(y -2..1)는 비워 둔다 (문 사각형이 그대로 보이도록)
                foreach (int x in new[] { 21, 63, 105 })
                {
                    FillWallColumn(wallMap, wallTiles, random, x, 2, 11);
                    FillWallColumn(wallMap, wallTiles, random, x, -12, -3);
                }

                PaintPits(pitMap, pitTiles, random);
                DisableFlatGeometryRenderers();
                SnapDividersAndDressDoors();
            }
            else
            {
                FillFloor(floorMap, floorTiles, random, -6, 5, -4, 3);
                FillWallRow(wallMap, wallTiles, random, -7, 6, 4, allowBroken: true);
                FillWallRow(wallMap, wallTiles, random, -7, 6, -5, allowBroken: false);
                FillWallColumn(wallMap, wallTiles, random, -7, -4, 3);
                FillWallColumn(wallMap, wallTiles, random, 6, -4, 3);
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorGUIUtility.PingObject(root);
            Debug.Log("[TempleTilemapSceneSetup] 사원 타일맵 구성 완료 — " +
                (devDungeon ? "던전 지형에 적용, 단색 지형 렌더러는 끔" : "데모 방 생성"), root);
        }

        private static Tilemap CreateLayer(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, worldPositionStays: false);
            var tilemap = go.AddComponent<Tilemap>();
            var renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = sortingOrder;
            return tilemap;
        }

        // 바닥 변형 가중치: 판석 6, 크랙 2, 이끼 2, 잔해 1, 모래 1 + 2% 확률 문양 각인
        private static readonly int[] FloorPool = { 0, 0, 0, 0, 0, 0, 1, 1, 2, 2, 3, 4 };

        // 가로 벽줄 가중치: 온전 6, 크랙 2, 이끼 2, 무너짐 1 (무너진 타일의 투명 상단은 허공을 보여준다)
        private static readonly int[] WallPool = { 0, 0, 0, 0, 0, 0, 1, 1, 2, 2, 3 };

        // 세로 벽 기둥 가중치: 무너짐 제외 — 투명 부분으로 바닥이 비쳐 문 옆에 '틈'처럼 보인다
        private static readonly int[] WallPoolSolid = { 0, 0, 0, 0, 0, 0, 1, 1, 2, 2 };

        private static void FillFloor(Tilemap map, Tile[] tiles, System.Random random, int x0, int x1, int y0, int y1)
        {
            for (int x = x0; x <= x1; x++)
            {
                for (int y = y0; y <= y1; y++)
                {
                    int index = random.NextDouble() < 0.02 ? 5 : FloorPool[random.Next(FloorPool.Length)];
                    map.SetTile(new Vector3Int(x, y, 0), tiles[index]);
                }
            }
        }

        private static void FillWallRow(
            Tilemap map, Tile[] tiles, System.Random random, int x0, int x1, int y, bool allowBroken)
        {
            int[] pool = allowBroken ? WallPool : WallPoolSolid;
            for (int x = x0; x <= x1; x++)
            {
                map.SetTile(new Vector3Int(x, y, 0), tiles[pool[random.Next(pool.Length)]]);
            }
        }

        private static void FillWallColumn(Tilemap map, Tile[] tiles, System.Random random, int x, int y0, int y1)
        {
            for (int y = y0; y <= y1; y++)
            {
                map.SetTile(new Vector3Int(x, y, 0), tiles[WallPoolSolid[random.Next(WallPoolSolid.Length)]]);
            }
        }

        /// <summary>
        /// 씬의 모든 낙하 구멍(HazardPit) 콜라이더 범위에 허공 타일을 깐다.
        /// 구멍은 정수 좌표·짝수 크기로 배치되므로 셀 경계와 정확히 맞는다.
        /// 구멍의 단색 자리표시 렌더러는 타일이 대신하므로 끈다.
        /// </summary>
        private static void PaintPits(Tilemap pitMap, Tile[] pitTiles, System.Random random)
        {
            HazardPit[] pits = Object.FindObjectsByType<HazardPit>(FindObjectsSortMode.None);
            foreach (HazardPit pit in pits)
            {
                var area = pit.GetComponent<BoxCollider2D>();
                Vector2 center = (Vector2)pit.transform.position + area.offset;
                Vector2 half = Vector2.Scale(area.size, pit.transform.lossyScale) * 0.5f;
                int x0 = Mathf.RoundToInt(center.x - half.x);
                int x1 = Mathf.RoundToInt(center.x + half.x) - 1;
                int y0 = Mathf.RoundToInt(center.y - half.y);
                int y1 = Mathf.RoundToInt(center.y + half.y) - 1;

                for (int x = x0; x <= x1; x++)
                {
                    for (int y = y0; y <= y1; y++)
                    {
                        pitMap.SetTile(new Vector3Int(x, y, 0), pitTiles[random.Next(pitTiles.Length)]);
                    }
                }

                if (pit.TryGetComponent(out SpriteRenderer flatRenderer))
                {
                    flatRenderer.enabled = false;
                }
            }
        }

        /// <summary>단색 지형의 렌더러만 끈다 — 콜라이더·문 개폐 로직은 그대로.</summary>
        private static void DisableFlatGeometryRenderers()
        {
            foreach (string name in new[] { "Floor_Room1", "Floor_Room2", "Floor_Room3", "Floor_Room4" })
            {
                var go = GameObject.Find(name);
                if (go != null && go.TryGetComponent(out SpriteRenderer renderer))
                {
                    renderer.enabled = false;
                }
            }

            var wallsRoot = GameObject.Find("WallsRoot");
            if (wallsRoot == null)
            {
                return;
            }

            foreach (Transform child in wallsRoot.transform)
            {
                // 문(Door_*)은 잠금 연출로 켜졌다 꺼졌다 하므로 남겨둔다
                if (child.name.StartsWith("Door_"))
                {
                    continue;
                }

                if (child.TryGetComponent(out SpriteRenderer renderer))
                {
                    renderer.enabled = false;
                }
            }
        }

        /// <summary>
        /// 구분벽·문 콜라이더를 타일 격자에 스냅한다 — 원래 x중심 21/63(범위 20.5~21.5)이라
        /// 셀 x=21(범위 21~22)에 그려진 벽 타일과 0.5유닛 어긋나 히트박스가 보이는 벽과 달랐다.
        /// +0.5 이동으로 콜라이더와 타일을 일치시키고, 문에는 석판 비주얼 + 닫힘 연출을 붙인다.
        /// 이미 스냅된 경우(x가 .5 단위) 건너뛰므로 멱등이다.
        /// </summary>
        private static void SnapDividersAndDressDoors()
        {
            var wallsRoot = GameObject.Find("WallsRoot");
            if (wallsRoot == null)
            {
                return;
            }

            string doorPath = EnvDir + "/temple_door.png";
            AssetDatabase.ImportAsset(doorPath);
            var doorSprite = AssetDatabase.LoadAssetAtPath<Sprite>(doorPath);

            foreach (Transform child in wallsRoot.transform)
            {
                bool isDivider = child.name.StartsWith("Divider");
                bool isDoor = child.name.StartsWith("Door_");
                if (!isDivider && !isDoor)
                {
                    continue;
                }

                // 절대 좌표로 강제 정규화 — 이전 실행/수동 이동 등 어떤 상태였어도 셀 중심으로 수렴한다.
                // 통로 x: Room1|2 경계는 21.5(셀 21), Room2|3 경계는 63.5(셀 63),
                // Room3|4 경계는 105.5(셀 105). y는 원 설계값 유지.
                Vector3 position = child.position;
                float snappedX = position.x < 40f ? 21.5f : (position.x < 82f ? 63.5f : 105.5f);
                float snappedY = isDoor ? 0f : (position.y > 0f ? 7.3f : -7.3f);
                child.position = new Vector3(snappedX, snappedY, position.z);

                if (isDoor && doorSprite != null)
                {
                    DressDoor(child.gameObject, doorSprite);
                }
            }
        }

        private static void DressDoor(GameObject door, Sprite doorSprite)
        {
            if (door.TryGetComponent(out SpriteRenderer flatRenderer))
            {
                flatRenderer.enabled = false;   // 주황 사각형 대신 석판 비주얼을 쓴다
            }

            Transform existing = door.transform.Find("DoorVisual");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            var visual = new GameObject("DoorVisual");
            visual.transform.SetParent(door.transform, worldPositionStays: false);
            // Door_Room uses transform scale to size its collision-only rectangle.
            // Cancel that inherited world scale so the 1x6 temple door Sprite keeps
            // its authored world size instead of becoming 2.5x63 units.
            Vector3 parentScale = door.transform.lossyScale;
            visual.transform.localScale = new Vector3(
                SafeReciprocal(parentScale.x),
                SafeReciprocal(parentScale.y),
                SafeReciprocal(parentScale.z));
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = doorSprite;
            renderer.sortingOrder = -6;   // 바닥(-9) 위, 벽(-4) 아래 — 내려오는 동안 벽 뒤에 숨는다

            // 컴포넌트를 새로 만들어 직렬화 값(_slideDistance 등)이 항상 최신 기본값을 따르게 한다
            var stale = door.GetComponent<DoorCloseVisual>();
            if (stale != null)
            {
                Object.DestroyImmediate(stale);
            }

            var closeVisual = door.AddComponent<DoorCloseVisual>();
            FieldInfo field = typeof(DoorCloseVisual).GetField("_visual", BindingFlags.Instance | BindingFlags.NonPublic);
            field?.SetValue(closeVisual, visual.transform);
            EditorUtility.SetDirty(door);
        }

        private static float SafeReciprocal(float value)
        {
            return Mathf.Approximately(value, 0f) ? 1f : 1f / Mathf.Abs(value);
        }

        /// <summary>시트의 슬라이스 스프라이트들로 Tile 에셋을 만들거나 갱신한다.</summary>
        private static Tile[] EnsureTiles(string fileName, string baseName)
        {
            string path = EnvDir + "/" + fileName;
            AssetDatabase.ImportAsset(path);   // 슬라이스 보장 (PixelArtSpriteImporter)
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(s => s.name, System.StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (sprites.Length == 0)
            {
                EditorUtility.DisplayDialog(
                    "Temple Tilemap",
                    path + " 에서 슬라이스된 스프라이트를 찾지 못했습니다. 임포트 후 다시 실행해 주세요.",
                    "확인");
                return null;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Art/Tiles"))
            {
                AssetDatabase.CreateFolder("Assets/Art", "Tiles");
            }

            if (!AssetDatabase.IsValidFolder(TileDir))
            {
                AssetDatabase.CreateFolder("Assets/Art/Tiles", "Temple");
            }

            var tiles = new Tile[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                string tilePath = $"{TileDir}/{baseName}_{i}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    AssetDatabase.CreateAsset(tile, tilePath);
                }

                tile.sprite = sprites[i];
                tile.colliderType = Tile.ColliderType.None;   // 충돌은 기존 BoxCollider2D가 담당
                EditorUtility.SetDirty(tile);
                tiles[i] = tile;
            }

            AssetDatabase.SaveAssets();
            return tiles;
        }
    }
}
