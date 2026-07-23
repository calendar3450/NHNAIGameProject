using Game.ActionMode;
using Game.Battle;
using Game.Enemies;
using Game.Infrastructure.Pooling;
using Game.UI;
using Game.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// M2 개발용 데이터 에셋과 Dev_ActionEnemy 씬을 자동 구성한다 (TECH 27.2 — Editor Script 방식).
    /// 사용 순서: 메뉴 1 → 메뉴 2. 두 메뉴 모두 멱등(이미 있으면 건너뜀/갱신)이다.
    /// </summary>
    public static class DevActionEnemySceneSetup
    {
        private const string WeaponAssetPath = "Assets/ScriptableObjects/Weapons/Weapon_Basic.asset";
        private const string EnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Normal1.asset";
        private const string ActionAssetPath = "Assets/ScriptableObjects/EnemyActions/EnemyAction_BasicShot.asset";
        private const string PatternAssetPath = "Assets/ScriptableObjects/BulletPatterns/Pattern_AimedShot.asset";
        private const string PlayerProjectilePrefabPath = "Assets/Prefabs/Projectiles/PlayerProjectile.prefab";
        private const string EnemyProjectilePrefabPath = "Assets/Prefabs/Projectiles/EnemyProjectile.prefab";
        private const string ScenePath = "Assets/Scenes/Development/Dev_ActionEnemy.unity";
        private const string InputAssetPath = "Assets/Settings/Input/GameControls.inputactions";

        [MenuItem("Game/Setup/1. Create M2 Data Assets")]
        public static void CreateDataAssets()
        {
            EnsureFolder("Assets/ScriptableObjects");
            EnsureFolder("Assets/ScriptableObjects/Weapons");
            EnsureFolder("Assets/ScriptableObjects/Enemies");
            EnsureFolder("Assets/ScriptableObjects/EnemyActions");
            EnsureFolder("Assets/ScriptableObjects/BulletPatterns");

            // CONTENT_DATA 7절: 탄막 패턴 1 — 조준 단발. 간격 2초·탄속 6은 임시 확정
            BulletPatternData pattern = LoadOrCreate<BulletPatternData>(PatternAssetPath, created =>
            {
                created.Id = "pattern-aimed-shot";
                created.ActionIntervalSeconds = 2f;
                created.IntraShotIntervalSeconds = 0.15f;
                created.ProjectileSpeed = 6f;
            });

            // CONTENT_DATA 5.3: 행동 Id 1 — 일반 공격 3×1
            EnemyActionData action = LoadOrCreate<EnemyActionData>(ActionAssetPath, created =>
            {
                created.Id = "enemy-action-basic-shot";
                created.IntentType = IntentType.Attack;
                created.DamagePerHit = 3;
                created.HitCount = 1;
                created.BulletPattern = pattern;
                created.SelectionWeight = 1f;
            });

            // CONTENT_DATA 5.2: 일반 적1 — 체력 30
            LoadOrCreate<EnemyData>(EnemyAssetPath, created =>
            {
                created.Id = "enemy-normal-1";
                created.DisplayName = "일반 적1";
                created.MaxHealth = 30;
                created.ActionList = new[] { action };
            });

            // CONTENT_DATA 4.2: 기본 총기 — 피해 5, 연사 3/s. 탄창 12·예비 999·재장전 1.2s는 임시 확정
            LoadOrCreate<WeaponData>(WeaponAssetPath, created =>
            {
                created.Id = "weapon-basic";
                created.DisplayName = "기본 총기";
                created.Damage = 5;
                created.FireRate = 3f;
                created.ProjectileSpeed = 10f;
                created.Spread = 0f;
                created.MagazineCapacity = 12;
                created.MaxReserveAmmo = 999;
                created.ReloadTime = 1.2f;
            });

            AssetDatabase.SaveAssets();
            Debug.Log("[DevActionEnemySceneSetup] M2 데이터 에셋 준비 완료");
        }

        [MenuItem("Game/Setup/2. Create Dev_ActionEnemy Scene")]
        public static void CreateDevScene()
        {
            var weaponData = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponAssetPath);
            var enemyData = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyAssetPath);
            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);

            if (weaponData == null || enemyData == null)
            {
                Debug.LogError("[DevActionEnemySceneSetup] 데이터 에셋이 없습니다. 먼저 'Game/Setup/1. Create M2 Data Assets'를 실행하세요.");
                return;
            }

            if (inputAsset == null)
            {
                Debug.LogError($"[DevActionEnemySceneSetup] {InputAssetPath} 를 찾을 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Projectile playerProjectilePrefab = EnsureProjectilePrefab(PlayerProjectilePrefabPath, new Color(1f, 0.9f, 0.3f));
            Projectile enemyProjectilePrefab = EnsureProjectilePrefab(EnemyProjectilePrefabPath, new Color(1f, 0.35f, 0.3f));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 카메라 + 2D 전역 조명
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 8f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.08f, 0.1f);

            var lightGo = new GameObject("Global Light 2D");
            var light2D = lightGo.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
            light2D.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Global;

            // TECH 6절 계층
            var systemsRoot = new GameObject("SystemsRoot");
            var battleRoot = new GameObject("BattleRoot");
            var playerRoot = CreateChild(battleRoot, "PlayerRoot");
            var enemyRoot = CreateChild(battleRoot, "EnemyRoot");
            var poolRoot = CreateChild(battleRoot, "PoolRoot");
            var uiRoot = new GameObject("UIRoot");

            // 탄환 풀 (TECH 17.2: 플레이어 50, 적 150)
            ProjectilePool playerPool = CreatePool(poolRoot, "PlayerProjectilePool", playerProjectilePrefab, 50, 300);
            ProjectilePool enemyPool = CreatePool(poolRoot, "EnemyProjectilePool", enemyProjectilePrefab, 150, 300);

            // 플레이어
            GameObject player = CreateChild(playerRoot, "Player");
            var playerBody = player.AddComponent<Rigidbody2D>();
            playerBody.gravityScale = 0f;
            playerBody.freezeRotation = true;
            var playerCollider = player.AddComponent<CircleCollider2D>();
            playerCollider.radius = 0.3f;
            AddSprite(player, Color.white, 0.6f);
            var playerController = player.AddComponent<PlayerActionController>();
            player.AddComponent<CombatantBinder>();
            SetSerializedReference(playerController, "_inputActions", inputAsset);

            // 적 (고정 포탑형)
            GameObject enemy = CreateChild(enemyRoot, "Enemy_Normal1");
            enemy.transform.position = new Vector3(4f, 0f, 0f);
            var enemyCollider = enemy.AddComponent<CircleCollider2D>();
            enemyCollider.radius = 0.4f;
            AddSprite(enemy, new Color(0.95f, 0.4f, 0.35f), 0.8f);
            var enemyController = enemy.AddComponent<EnemyController>();
            enemy.AddComponent<CombatantBinder>();
            SetSerializedReference(enemyController, "_data", enemyData);

            // HUD
            ActionHudPresenter hud = CreateHud(uiRoot);

            // 전투 조립자
            GameObject battleControllerGo = CreateChild(systemsRoot, "ActionBattleController");
            var battleController = battleControllerGo.AddComponent<ActionBattleController>();
            var serialized = new SerializedObject(battleController);
            serialized.FindProperty("_player").objectReferenceValue = playerController;
            SerializedProperty enemiesProperty = serialized.FindProperty("_enemies");
            enemiesProperty.arraySize = 1;
            enemiesProperty.GetArrayElementAtIndex(0).objectReferenceValue = enemyController;
            serialized.FindProperty("_weaponData").objectReferenceValue = weaponData;
            serialized.FindProperty("_playerProjectilePool").objectReferenceValue = playerPool;
            serialized.FindProperty("_enemyProjectilePool").objectReferenceValue = enemyPool;
            serialized.FindProperty("_hud").objectReferenceValue = hud;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EnsureFolder("Assets/Scenes/Development");
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[DevActionEnemySceneSetup] {ScenePath} 생성 완료 — Play로 검증하세요");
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

        private static T LoadOrCreate<T>(string path, System.Action<T> initialize) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
            {
                return existing;
            }

            var created = ScriptableObject.CreateInstance<T>();
            initialize(created);
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static Projectile EnsureProjectilePrefab(string path, Color color)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing.GetComponent<Projectile>();
            }

            EnsureFolder("Assets/Prefabs/Projectiles");

            var temp = new GameObject("ProjectileTemp");
            var body = temp.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            var collider = temp.AddComponent<CircleCollider2D>();
            collider.radius = 0.1f;
            collider.isTrigger = true;
            AddSprite(temp, color, 0.25f);
            temp.AddComponent<Projectile>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
            Object.DestroyImmediate(temp);
            return prefab.GetComponent<Projectile>();
        }

        private static ProjectilePool CreatePool(GameObject parent, string name, Projectile prefab, int initialSize, int maxSize)
        {
            GameObject go = CreateChild(parent, name);
            var pool = go.AddComponent<ProjectilePool>();
            var serialized = new SerializedObject(pool);
            serialized.FindProperty("_prefab").objectReferenceValue = prefab;
            serialized.FindProperty("_initialSize").intValue = initialSize;
            serialized.FindProperty("_maxSize").intValue = maxSize;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return pool;
        }

        private static ActionHudPresenter CreateHud(GameObject uiRoot)
        {
            GameObject canvasGo = CreateChild(uiRoot, "ActionHUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            TMP_Text healthText = CreateHudText(canvasGo, "HealthText", new Vector2(0f, 1f), new Vector2(20f, -20f), TextAlignmentOptions.TopLeft, "HP 100/100");
            TMP_Text ammoText = CreateHudText(canvasGo, "AmmoText", new Vector2(1f, 0f), new Vector2(-20f, 20f), TextAlignmentOptions.BottomRight, "12 / 999");

            var presenter = canvasGo.AddComponent<ActionHudPresenter>();
            var serialized = new SerializedObject(presenter);
            serialized.FindProperty("_healthText").objectReferenceValue = healthText;
            serialized.FindProperty("_ammoText").objectReferenceValue = ammoText;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return presenter;
        }

        private static TMP_Text CreateHudText(GameObject parent, string name, Vector2 anchor, Vector2 offset, TextAlignmentOptions alignment, string initialText)
        {
            GameObject go = CreateChild(parent, name);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.text = initialText;
            text.fontSize = 32f;
            text.alignment = alignment;

            var rect = text.rectTransform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = new Vector2(400f, 60f);
            return text;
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

        private static void SetSerializedReference(Component component, string propertyName, Object value)
        {
            var serialized = new SerializedObject(component);
            serialized.FindProperty(propertyName).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
