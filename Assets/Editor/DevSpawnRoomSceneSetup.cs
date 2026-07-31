using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.Enemies;
using Game.GameFlow;
using Game.Infrastructure.Pooling;
using Game.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// 몹 스폰 구조(EnemySpawnPoint) 검증용 최소 씬을 자동 구성한다 (TECH 27.2 — Editor Script 방식).
    /// 씬 구성: 시작 공간 + 전투방 1개 — 미리 배치된 포탑 1 + 스폰 지점 2(포탑·혼불 프리팹).
    /// 방 입장 시 문이 닫히며 스폰 지점에서 적이 소환되고, 전멸 시 문이 열린다.
    /// 선행 조건: 메뉴 1(데이터 에셋)과 메뉴 2(탄환 프리팹 생성 포함)를 먼저 실행한다.
    /// 멱등: 적 프리팹은 있으면 재사용하고, 씬은 매번 새로 만든다.
    /// </summary>
    public static class DevSpawnRoomSceneSetup
    {
        private const string WeaponAssetPath = "Assets/ScriptableObjects/Weapons/Weapon_Basic.asset";
        private const string EnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Normal1.asset";
        private const string WispEnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Wisp1.asset";
        private const string PlayerProjectilePrefabPath = "Assets/Prefabs/Projectiles/PlayerProjectile.prefab";
        private const string EnemyProjectilePrefabPath = "Assets/Prefabs/Projectiles/EnemyProjectile.prefab";
        private const string TurretPrefabPath = "Assets/Prefabs/Enemies/Enemy_Normal1.prefab";
        private const string WispPrefabPath = "Assets/Prefabs/Enemies/Enemy_Wisp1.prefab";
        private const string InputAssetPath = "Assets/Settings/Input/GameControls.inputactions";
        private const string SolidRectSpritePath = "Assets/Art/Sprites/Environment/dev_solid_rect.png";
        private const string ScenePath = "Assets/Scenes/Development/Dev_SpawnRoom.unity";

        // 배치: 시작 공간 x[-16,0) / 구분벽 x=0 (중앙 y±2.1 통로) / 전투방 x(0,24], 공통 y[-8,8]
        private const float RoomHalfHeight = 8f;
        private const float WallThickness = 1f;

        [MenuItem("Game/Setup/11. Create Dev_SpawnRoom Scene", false, 1011)]
        public static void CreateSpawnRoomScene()
        {
            // 파일 존재만 미리 검사 (로드는 NewScene 이후에 — DevActionEnemySceneSetup 주석 참고)
            if (AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<EnemyData>(WispEnemyAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(PlayerProjectilePrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(EnemyProjectilePrefabPath) == null)
            {
                Debug.LogError("[DevSpawnRoomSceneSetup] 선행 에셋이 없습니다. 'Game/Setup/1'과 'Game/Setup/2'를 먼저 실행하세요.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ── 씬 전환이 끝난 뒤에 에셋을 로드/생성한다 ──
            var weaponData = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponAssetPath);
            var enemyData = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyAssetPath);
            var wispData = AssetDatabase.LoadAssetAtPath<EnemyData>(WispEnemyAssetPath);
            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            Projectile playerProjectilePrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(PlayerProjectilePrefabPath).GetComponent<Projectile>();
            Projectile enemyProjectilePrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(EnemyProjectilePrefabPath).GetComponent<Projectile>();
            EnemyController turretPrefab = EnsureEnemyPrefab(TurretPrefabPath, enemyData, new Color(0.95f, 0.4f, 0.35f));
            EnemyController wispPrefab = EnsureEnemyPrefab(WispPrefabPath, wispData, new Color(0.35f, 0.85f, 0.75f));

            if (weaponData == null || enemyData == null || wispData == null || inputAsset == null ||
                playerProjectilePrefab == null || enemyProjectilePrefab == null ||
                turretPrefab == null || wispPrefab == null)
            {
                Debug.LogError("[DevSpawnRoomSceneSetup] 에셋 로드 실패 — 씬 구성을 중단합니다.");
                return;
            }

            // 카메라 + 2D 전역 조명
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 8f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
            var cameraController = cameraGo.AddComponent<ActionCameraController>();

            var lightGo = new GameObject("Global Light 2D");
            var light2D = lightGo.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
            light2D.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Global;

            // TECH 6절 계층
            var systemsRoot = new GameObject("SystemsRoot");
            var worldRoot = new GameObject("WorldRoot");
            var battleRoot = new GameObject("BattleRoot");
            var playerRoot = CreateChild(battleRoot, "PlayerRoot");
            var enemyRoot = CreateChild(battleRoot, "EnemyRoot");
            var poolRoot = CreateChild(battleRoot, "PoolRoot");

            // 지형: 시작 공간 + 전투방 + 문
            GameObject door = CreateDungeonGeometry(worldRoot);

            // 탄환 풀
            ProjectilePool playerPool = CreatePool(poolRoot, "PlayerProjectilePool", playerProjectilePrefab, 50, 300);
            ProjectilePool enemyPool = CreatePool(poolRoot, "EnemyProjectilePool", enemyProjectilePrefab, 150, 300);

            // 플레이어 — 시작 공간 중앙
            GameObject player = CreateChild(playerRoot, "Player");
            player.transform.position = new Vector3(-8f, 0f, 0f);
            var playerBody = player.AddComponent<Rigidbody2D>();
            playerBody.gravityScale = 0f;
            playerBody.freezeRotation = true;
            var playerCollider = player.AddComponent<CircleCollider2D>();
            playerCollider.radius = 0.3f;
            AddSprite(player, Color.white, 0.6f);
            var playerController = player.AddComponent<PlayerActionController>();
            player.AddComponent<CombatantBinder>();
            SetPrivateField(playerController, "_inputActions", inputAsset);
            SetPrivateField(cameraController, "_player", playerController);

            // 전투방 — 미리 배치된 포탑 1 + 스폰 지점 2 (혼용 예시)
            EnemyController preplaced = CreatePreplacedEnemy(enemyRoot, "Enemy_Normal1_Preplaced", new Vector2(18f, 4f), enemyData, new Color(0.95f, 0.4f, 0.35f));

            GameObject roomGo = CreateChild(worldRoot, "SpawnRoom");
            roomGo.transform.position = new Vector3(12f, 0f, 0f);
            var roomTrigger = roomGo.AddComponent<BoxCollider2D>();
            roomTrigger.isTrigger = true;
            roomTrigger.size = new Vector2(20f, 12f);
            var room = roomGo.AddComponent<Room>();

            EnemySpawnPoint spawnA = CreateSpawnPoint(roomGo, "SpawnPoint_Turret", new Vector2(16f, -4f), turretPrefab);
            EnemySpawnPoint spawnB = CreateSpawnPoint(roomGo, "SpawnPoint_Wisp", new Vector2(8f, 3f), wispPrefab);
            SetPrivateField(room, "_enemies", new[] { preplaced });
            SetPrivateField(room, "_spawnPoints", new[] { spawnA, spawnB });
            SetPrivateField(room, "_doors", new[] { door });

            // 전투 조립자 (HUD 없는 최소 구성 — _hud는 선택 참조)
            GameObject battleControllerGo = CreateChild(systemsRoot, "ActionBattleController");
            var battleController = battleControllerGo.AddComponent<ActionBattleController>();
            SetPrivateField(battleController, "_player", playerController);
            SetPrivateField(battleController, "_rooms", new[] { room });
            SetPrivateField(battleController, "_weaponData", weaponData);
            SetPrivateField(battleController, "_playerProjectilePool", playerPool);
            SetPrivateField(battleController, "_enemyProjectilePool", enemyPool);

            EnsureFolder("Assets/Scenes/Development");
            EditorSceneManager.SaveScene(scene, ScenePath);

            bool wiringValid = CheckField(playerController, "_inputActions")
                & CheckField(cameraController, "_player")
                & CheckField(preplaced, "_data")
                & CheckField(room, "_enemies")
                & CheckField(room, "_spawnPoints")
                & CheckField(room, "_doors")
                & CheckField(spawnA, "_enemyPrefab")
                & CheckField(spawnB, "_enemyPrefab")
                & CheckField(battleController, "_player")
                & CheckField(battleController, "_rooms")
                & CheckField(battleController, "_weaponData")
                & CheckField(battleController, "_playerProjectilePool")
                & CheckField(battleController, "_enemyProjectilePool");
            if (wiringValid)
            {
                Debug.Log($"[DevSpawnRoomSceneSetup] {ScenePath} 생성 완료 — Play 후 방 진입 시 스폰 지점 2곳에서 적이 소환되는지 확인하세요.");
            }
            else
            {
                Debug.LogError("[DevSpawnRoomSceneSetup] 참조 연결 검증 실패 — 위 오류를 확인하세요.");
            }
        }

        /// <summary>
        /// 스폰용 적 프리팹을 보장한다: EnemyController(_data) + CombatantBinder + 콜라이더
        /// (+이동형이면 Rigidbody2D). DevActionEnemySceneSetup.CreateEnemy와 같은 구성.
        /// </summary>
        private static EnemyController EnsureEnemyPrefab(string path, EnemyData data, Color color)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing.GetComponent<EnemyController>();
            }

            EnsureFolder("Assets/Prefabs/Enemies");

            var temp = new GameObject("EnemyPrefabTemp");
            if (data.MovePattern != MovePatternType.Stationary)
            {
                var body = temp.AddComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                body.freezeRotation = true;
            }

            var collider = temp.AddComponent<CircleCollider2D>();
            collider.radius = 0.4f;
            AddSprite(temp, color, 0.8f);
            var controller = temp.AddComponent<EnemyController>();
            temp.AddComponent<CombatantBinder>();
            SetPrivateField(controller, "_data", data);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
            Object.DestroyImmediate(temp);
            return prefab.GetComponent<EnemyController>();
        }

        /// <summary>방 자식으로 스폰 지점을 만들고 적 프리팹을 연결한다.</summary>
        private static EnemySpawnPoint CreateSpawnPoint(GameObject room, string name, Vector2 position, EnemyController enemyPrefab)
        {
            GameObject go = CreateChild(room, name);
            go.transform.position = position;
            var spawnPoint = go.AddComponent<EnemySpawnPoint>();
            SetPrivateField(spawnPoint, "_enemyPrefab", enemyPrefab);
            return spawnPoint;
        }

        private static EnemyController CreatePreplacedEnemy(GameObject parent, string name, Vector2 position, EnemyData data, Color color)
        {
            GameObject enemy = CreateChild(parent, name);
            enemy.transform.position = position;

            if (data.MovePattern != MovePatternType.Stationary)
            {
                var body = enemy.AddComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                body.freezeRotation = true;
            }

            var collider = enemy.AddComponent<CircleCollider2D>();
            collider.radius = 0.4f;
            AddSprite(enemy, color, 0.8f);
            var controller = enemy.AddComponent<EnemyController>();
            enemy.AddComponent<CombatantBinder>();
            SetPrivateField(controller, "_data", data);
            return controller;
        }

        /// <summary>시작 공간 + 전투방 + 구분벽 지형을 만들고 문 오브젝트를 반환한다 (문은 열린 상태로 시작).</summary>
        private static GameObject CreateDungeonGeometry(GameObject worldRoot)
        {
            var floorColor = new Color(0.13f, 0.14f, 0.18f);
            var wallColor = new Color(0.35f, 0.37f, 0.45f);
            var doorColor = new Color(0.75f, 0.45f, 0.25f);
            float wallY = RoomHalfHeight + WallThickness / 2f;   // 8.5

            // 바닥
            CreateSpriteRect(worldRoot, "Floor_Start", new Vector2(-8f, 0f), new Vector2(17f, 17f), floorColor, sortingOrder: -10);
            CreateSpriteRect(worldRoot, "Floor_SpawnRoom", new Vector2(12f, 0f), new Vector2(25f, 17f), floorColor, sortingOrder: -10);

            // 외곽 벽 (x -16.5 ~ 24.5)
            GameObject wallsRoot = CreateChild(worldRoot, "WallsRoot");
            CreateWall(wallsRoot, "Wall_Top", new Vector2(4f, wallY), new Vector2(43f, WallThickness), wallColor);
            CreateWall(wallsRoot, "Wall_Bottom", new Vector2(4f, -wallY), new Vector2(43f, WallThickness), wallColor);
            CreateWall(wallsRoot, "Wall_Left", new Vector2(-16.5f, 0f), new Vector2(WallThickness, 18f), wallColor);
            CreateWall(wallsRoot, "Wall_Right", new Vector2(24.5f, 0f), new Vector2(WallThickness, 18f), wallColor);

            // 방 구분벽 (x=0, 중앙 y±2.1 통로)
            CreateWall(wallsRoot, "Divider_Upper", new Vector2(0f, 5.3f), new Vector2(WallThickness, 6.4f), wallColor);
            CreateWall(wallsRoot, "Divider_Lower", new Vector2(0f, -5.3f), new Vector2(WallThickness, 6.4f), wallColor);

            // 문 — 방이 잠길 때 활성화된다
            GameObject door = CreateWall(wallsRoot, "Door_SpawnRoom", new Vector2(0f, 0f), new Vector2(WallThickness, 4.2f), doorColor);
            door.SetActive(false);
            return door;
        }

        private static GameObject CreateWall(GameObject parent, string name, Vector2 center, Vector2 size, Color color)
        {
            GameObject wall = CreateSpriteRect(parent, name, center, size, color, sortingOrder: -5);
            var collider = wall.AddComponent<BoxCollider2D>();
            // The transform scales the sprite to its requested world size, so the
            // collider must retain the sprite's local size to match that world size.
            collider.size = wall.GetComponent<SpriteRenderer>().sprite.bounds.size;
            return wall;
        }

        private static GameObject CreateSpriteRect(GameObject parent, string name, Vector2 center, Vector2 size, Color color, int sortingOrder)
        {
            GameObject go = CreateChild(parent, name);
            go.transform.position = center;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SolidRectSpritePath);
            if (renderer.sprite == null)
            {
                throw new System.InvalidOperationException(
                    $"Required solid rectangle sprite is missing: {SolidRectSpritePath}");
            }

            renderer.drawMode = SpriteDrawMode.Simple;
            Vector2 spriteSize = renderer.sprite.bounds.size;
            go.transform.localScale = new Vector3(size.x / spriteSize.x, size.y / spriteSize.y, 1f);
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            return go;
        }

        private static ProjectilePool CreatePool(GameObject parent, string name, Projectile prefab, int initialSize, int maxSize)
        {
            GameObject go = CreateChild(parent, name);
            var pool = go.AddComponent<ProjectilePool>();
            SetPrivateField(pool, "_prefab", prefab);
            SetPrivateField(pool, "_initialSize", initialSize);
            SetPrivateField(pool, "_maxSize", maxSize);
            return pool;
        }

        private static void AddSprite(GameObject go, Color color, float scale)
        {
            // 스프라이트는 자식 View에 두고 View만 스케일한다 — 부모 스케일이 콜라이더 반경을 왜곡하지 않게.
            var view = new GameObject("View");
            view.transform.SetParent(go.transform, worldPositionStays: false);
            var renderer = view.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            renderer.color = color;
            float viewScale = scale * 3f;   // Knob(32px)이 작아 확대
            view.transform.localScale = new Vector3(viewScale, viewScale, 1f);
        }

        private static GameObject CreateChild(GameObject parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent.transform, worldPositionStays: true);
            return child;
        }

        private static bool CheckField(Component component, string fieldName)
        {
            FieldInfo field = GetField(component, fieldName);
            object value = field?.GetValue(component);
            bool assigned = value is Object unityObject ? unityObject != null : value != null;
            if (!assigned)
            {
                Debug.LogError($"[DevSpawnRoomSceneSetup] {component.GetType().Name}.{fieldName} 연결 실패", component);
            }

            return assigned;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            string leaf = path.Substring(slash + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        /// <summary>
        /// [SerializeField] private 필드에 직접 대입하고 dirty 표시한다.
        /// SerializedObject 방식은 씬 전환 직후 에셋 참조가 조용히 null로 저장되는 문제가 있어 사용하지 않는다.
        /// </summary>
        private static void SetPrivateField(Component component, string fieldName, object value)
        {
            FieldInfo field = GetField(component, fieldName);
            if (field == null)
            {
                Debug.LogError($"[DevSpawnRoomSceneSetup] {component.GetType().Name}에 {fieldName} 필드가 없습니다", component);
                return;
            }

            field.SetValue(component, value);
            EditorUtility.SetDirty(component);
        }

        private static FieldInfo GetField(Component component, string fieldName)
        {
            System.Type type = component.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null)
                {
                    return field;
                }

                type = type.BaseType;
            }

            return null;
        }
    }
}
