using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.Enemies;
using Game.GameFlow;
using Game.Infrastructure;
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
    /// 씬 구성: 방 2개 — 시작방(비어 있음)과 전투방(적 2, 입장 시 문 폐쇄 → 섬멸 시 개방, COMBAT_RULES 3.1).
    /// 사용 순서: 메뉴 1 → 메뉴 2. 두 메뉴 모두 멱등(이미 있으면 건너뜀/갱신)이다.
    /// 주의: 에셋 로드는 반드시 NewScene 이후에 한다 — Single 모드 씬 전환이
    /// 참조 없는 로드 에셋을 해제해 이후 대입이 조용히 null이 되는 문제가 있었다.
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
        private const string KoreanFontTtfPath = "Assets/Art/Fonts/NanumGothic-Regular.ttf";
        private const string KoreanFontAssetPath = "Assets/Art/Fonts/NanumGothic SDF.asset";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        // 방 배치: Room1 내부 x[-20,20] / 구분벽 x=21 (문 y±2.1) / Room2 내부 x[22,62], 공통 y[-12,12]
        private const float RoomHalfHeight = 12f;
        private const float WallThickness = 1f;

        [MenuItem("Game/Setup/1. Create M2 Data Assets")]
        public static void CreateDataAssets()
        {
            EnsureKoreanFontAsset();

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
            // 파일 존재만 미리 검사 (로드는 NewScene 이후에)
            if (AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyAssetPath) == null)
            {
                Debug.LogError("[DevActionEnemySceneSetup] 데이터 에셋이 없습니다. 먼저 'Game/Setup/1. Create M2 Data Assets'를 실행하세요.");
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
            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            Projectile playerProjectilePrefab = EnsureProjectilePrefab(PlayerProjectilePrefabPath, new Color(1f, 0.9f, 0.3f));
            Projectile enemyProjectilePrefab = EnsureProjectilePrefab(EnemyProjectilePrefabPath, new Color(1f, 0.35f, 0.3f));

            if (weaponData == null || enemyData == null || inputAsset == null ||
                playerProjectilePrefab == null || enemyProjectilePrefab == null)
            {
                Debug.LogError("[DevActionEnemySceneSetup] 에셋 로드 실패 — 씬 구성을 중단합니다.");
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
            var uiRoot = new GameObject("UIRoot");

            // 던전 지형: 방 2개 + 문
            GameObject door = CreateDungeonGeometry(worldRoot);

            // 탄환 풀 (TECH 17.2: 플레이어 50, 적 150)
            ProjectilePool playerPool = CreatePool(poolRoot, "PlayerProjectilePool", playerProjectilePrefab, 50, 300);
            ProjectilePool enemyPool = CreatePool(poolRoot, "EnemyProjectilePool", enemyProjectilePrefab, 150, 300);

            // 플레이어 — Room1(시작방) 중앙
            GameObject player = CreateChild(playerRoot, "Player");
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

            // Room2(전투방) 적 2마리 — 고정 포탑형
            EnemyController enemyA = CreateEnemy(enemyRoot, "Enemy_Normal1_A", new Vector2(48f, 4f), enemyData);
            EnemyController enemyB = CreateEnemy(enemyRoot, "Enemy_Normal1_B", new Vector2(48f, -4f), enemyData);

            // Room2 컴포넌트: 입장 트리거(내부보다 작게 — 문을 완전히 지나야 발동) + 적·문 연결
            GameObject room2Go = CreateChild(worldRoot, "Room2");
            room2Go.transform.position = new Vector3(42f, 0f, 0f);
            var room2Trigger = room2Go.AddComponent<BoxCollider2D>();
            room2Trigger.isTrigger = true;
            room2Trigger.size = new Vector2(36f, 20f);
            var room2 = room2Go.AddComponent<Room>();
            SetPrivateField(room2, "_enemies", new[] { enemyA, enemyB });
            SetPrivateField(room2, "_doors", new[] { door });

            // HUD + 모드 전환 UI
            ActionHudPresenter hud = CreateHud(uiRoot);
            GameObject hudCanvas = hud.gameObject;
            TMP_Text hintText = CreateHudText(hudCanvas, "ModeHintText", new Vector2(0.5f, 0f), new Vector2(0f, 60f), TextAlignmentOptions.Bottom, "");
            GameObject cardModePanel = CreateCardModePanel(hudCanvas);

            // 전투 조립자
            GameObject battleControllerGo = CreateChild(systemsRoot, "ActionBattleController");
            var battleController = battleControllerGo.AddComponent<ActionBattleController>();
            SetPrivateField(battleController, "_player", playerController);
            SetPrivateField(battleController, "_rooms", new[] { room2 });
            SetPrivateField(battleController, "_weaponData", weaponData);
            SetPrivateField(battleController, "_playerProjectilePool", playerPool);
            SetPrivateField(battleController, "_enemyProjectilePool", enemyPool);
            SetPrivateField(battleController, "_hud", hud);

            // 시간 배율 + 모드 전환
            GameObject timeScaleGo = CreateChild(systemsRoot, "TimeScaleController");
            var timeScale = timeScaleGo.AddComponent<TimeScaleController>();

            GameObject modeControllerGo = CreateChild(systemsRoot, "BattleModeController");
            var modeController = modeControllerGo.AddComponent<BattleModeController>();
            SetPrivateField(modeController, "_battle", battleController);
            SetPrivateField(modeController, "_player", playerController);
            SetPrivateField(modeController, "_cameraController", cameraController);
            SetPrivateField(modeController, "_inputActions", inputAsset);
            SetPrivateField(modeController, "_timeScale", timeScale);
            SetPrivateField(modeController, "_cardModePanel", cardModePanel);
            SetPrivateField(modeController, "_hintText", hintText);
            // 개발용 씬은 대기 5초 — 실제 규칙 20초는 통합 씬에서 사용 (COMBAT_RULES 16)
            SetPrivateField(modeController, "_actionSecondsBeforeCardMode", 5f);

            EnsureFolder("Assets/Scenes/Development");
            EditorSceneManager.SaveScene(scene, ScenePath);

            bool wiringValid = VerifyWiring(playerController, enemyA, room2, battleController, playerPool, enemyPool, cameraController)
                & CheckField(modeController, "_battle")
                & CheckField(modeController, "_inputActions")
                & CheckField(modeController, "_timeScale")
                & CheckField(modeController, "_cardModePanel")
                & CheckField(modeController, "_hintText");
            if (wiringValid)
            {
                Debug.Log($"[DevActionEnemySceneSetup] {ScenePath} 생성 완료 — Play로 검증하세요 (전투 시작 5초 후 TAB → 적 클릭 → 카드 화면 → TAB 복귀)");
            }
            else
            {
                Debug.LogError("[DevActionEnemySceneSetup] 참조 연결 검증 실패 — 위 오류를 확인하세요.");
            }
        }

        /// <summary>방 2개 + 구분벽 + 문 지형을 만들고 문 오브젝트를 반환한다 (문은 열린 상태로 시작).</summary>
        private static GameObject CreateDungeonGeometry(GameObject worldRoot)
        {
            var floorColor = new Color(0.13f, 0.14f, 0.18f);
            var wallColor = new Color(0.35f, 0.37f, 0.45f);
            var doorColor = new Color(0.75f, 0.45f, 0.25f);
            float wallY = RoomHalfHeight + WallThickness / 2f;   // 12.5

            // 바닥
            CreateSpriteRect(worldRoot, "Floor_Room1", new Vector2(0f, 0f), new Vector2(42f, 25f), floorColor, sortingOrder: -10);
            CreateSpriteRect(worldRoot, "Floor_Room2", new Vector2(42f, 0f), new Vector2(41f, 25f), floorColor, sortingOrder: -10);

            // 외곽 벽
            GameObject wallsRoot = CreateChild(worldRoot, "WallsRoot");
            CreateWall(wallsRoot, "Wall_Top", new Vector2(21f, wallY), new Vector2(85f, WallThickness), wallColor);
            CreateWall(wallsRoot, "Wall_Bottom", new Vector2(21f, -wallY), new Vector2(85f, WallThickness), wallColor);
            CreateWall(wallsRoot, "Wall_Left", new Vector2(-20.5f, 0f), new Vector2(WallThickness, 26f), wallColor);
            CreateWall(wallsRoot, "Wall_Right", new Vector2(62.5f, 0f), new Vector2(WallThickness, 26f), wallColor);

            // 방 구분벽 (x=21, 중앙 y±2.1 통로)
            CreateWall(wallsRoot, "Divider_Upper", new Vector2(21f, 7.3f), new Vector2(WallThickness, 10.4f), wallColor);
            CreateWall(wallsRoot, "Divider_Lower", new Vector2(21f, -7.3f), new Vector2(WallThickness, 10.4f), wallColor);

            // 문 — Room2가 잠길 때 활성화된다
            GameObject door = CreateWall(wallsRoot, "Door_Room2", new Vector2(21f, 0f), new Vector2(WallThickness, 4.2f), doorColor);
            door.SetActive(false);
            return door;
        }

        private static GameObject CreateWall(GameObject parent, string name, Vector2 center, Vector2 size, Color color)
        {
            GameObject wall = CreateSpriteRect(parent, name, center, size, color, sortingOrder: -5);
            var collider = wall.AddComponent<BoxCollider2D>();
            collider.size = size;
            return wall;
        }

        private static GameObject CreateSpriteRect(GameObject parent, string name, Vector2 center, Vector2 size, Color color, int sortingOrder)
        {
            GameObject go = CreateChild(parent, name);
            go.transform.position = center;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = size;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            return go;
        }

        private static EnemyController CreateEnemy(GameObject parent, string name, Vector2 position, EnemyData data)
        {
            GameObject enemy = CreateChild(parent, name);
            enemy.transform.position = position;
            var collider = enemy.AddComponent<CircleCollider2D>();
            collider.radius = 0.4f;
            AddSprite(enemy, new Color(0.95f, 0.4f, 0.35f), 0.8f);
            var controller = enemy.AddComponent<EnemyController>();
            enemy.AddComponent<CombatantBinder>();
            SetPrivateField(controller, "_data", data);
            return controller;
        }

        private static bool VerifyWiring(
            PlayerActionController player, EnemyController enemy, Room room, ActionBattleController battle,
            ProjectilePool playerPool, ProjectilePool enemyPool, ActionCameraController cameraController)
        {
            bool valid = true;
            valid &= CheckField(player, "_inputActions");
            valid &= CheckField(cameraController, "_player");
            valid &= CheckField(enemy, "_data");
            valid &= CheckField(room, "_enemies");
            valid &= CheckField(room, "_doors");
            valid &= CheckField(battle, "_player");
            valid &= CheckField(battle, "_rooms");
            valid &= CheckField(battle, "_weaponData");
            valid &= CheckField(battle, "_playerProjectilePool");
            valid &= CheckField(battle, "_enemyProjectilePool");
            valid &= CheckField(playerPool, "_prefab");
            valid &= CheckField(enemyPool, "_prefab");
            return valid;
        }

        private static bool CheckField(Component component, string fieldName)
        {
            FieldInfo field = GetField(component, fieldName);
            object value = field?.GetValue(component);
            bool assigned = value is Object unityObject ? unityObject != null : value != null;
            if (!assigned)
            {
                Debug.LogError($"[DevActionEnemySceneSetup] {component.GetType().Name}.{fieldName} 연결 실패", component);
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
            SetPrivateField(pool, "_prefab", prefab);
            SetPrivateField(pool, "_initialSize", initialSize);
            SetPrivateField(pool, "_maxSize", maxSize);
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
            SetPrivateField(presenter, "_healthText", healthText);
            SetPrivateField(presenter, "_ammoText", ammoText);
            return presenter;
        }

        /// <summary>
        /// 한글 TMP 폰트 에셋 생성 (나눔고딕, OFL 라이선스 — Assets/Art/Fonts/OFL.txt).
        /// 동적 아틀라스라 사용된 글자만 런타임에 렌더링되며 WebGL에서도 동작한다.
        /// 생성 후 TMP 기본 폰트로 설정해 모든 텍스트가 한글을 지원하게 한다.
        /// </summary>
        private static TMP_FontAsset EnsureKoreanFontAsset()
        {
            var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontAssetPath);
            if (fontAsset == null)
            {
                var sourceFont = AssetDatabase.LoadAssetAtPath<Font>(KoreanFontTtfPath);
                if (sourceFont == null)
                {
                    Debug.LogWarning($"[DevActionEnemySceneSetup] {KoreanFontTtfPath} 없음 — 한글 폰트 생성을 건너뜁니다.");
                    return null;
                }

                fontAsset = TMP_FontAsset.CreateFontAsset(
                    sourceFont, 50, 6,
                    UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                    1024, 1024,
                    AtlasPopulationMode.Dynamic);
                fontAsset.name = "NanumGothic SDF";
                fontAsset.isMultiAtlasTexturesEnabled = true;

                AssetDatabase.CreateAsset(fontAsset, KoreanFontAssetPath);
                fontAsset.material.name = fontAsset.name + " Material";
                fontAsset.atlasTexture.name = fontAsset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
                AssetDatabase.SaveAssets();
                Debug.Log("[DevActionEnemySceneSetup] NanumGothic SDF 폰트 에셋 생성 완료");
            }

            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (settings != null)
            {
                var serialized = new SerializedObject(settings);
                serialized.FindProperty("m_defaultFontAsset").objectReferenceValue = fontAsset;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }

            return fontAsset;
        }

        /// <summary>카드 모드 자리 표시 패널 — M3에서 실제 카드 UI(CardHUD)로 교체된다.</summary>
        private static GameObject CreateCardModePanel(GameObject canvasGo)
        {
            GameObject panel = CreateChild(canvasGo, "CardModePanel");
            var image = panel.AddComponent<UnityEngine.UI.Image>();
            image.color = new Color(0.05f, 0.05f, 0.12f, 0.92f);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TMP_Text label = CreateHudText(panel, "CardModeLabel", new Vector2(0.5f, 0.5f), Vector2.zero, TextAlignmentOptions.Center,
                "카드 모드\n\n(카드 전투는 M3에서 구현됩니다)\n\nTAB — 액션 모드 복귀");
            label.rectTransform.sizeDelta = new Vector2(800f, 400f);
            label.fontSize = 40f;

            panel.SetActive(false);
            return panel;
        }

        private static TMP_Text CreateHudText(GameObject parent, string name, Vector2 anchor, Vector2 offset, TextAlignmentOptions alignment, string initialText)
        {
            GameObject go = CreateChild(parent, name);
            var text = go.AddComponent<TextMeshProUGUI>();
            var koreanFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontAssetPath);
            if (koreanFont != null)
            {
                text.font = koreanFont;   // 한글 지원 폰트 명시 지정
            }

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

        /// <summary>
        /// [SerializeField] private 필드에 직접 대입하고 dirty 표시한다.
        /// SerializedObject 방식은 씬 전환 직후 에셋 참조가 조용히 null로 저장되는 문제가 있어 사용하지 않는다.
        /// </summary>
        private static void SetPrivateField(Component component, string fieldName, object value)
        {
            FieldInfo field = GetField(component, fieldName);
            if (field == null)
            {
                Debug.LogError($"[DevActionEnemySceneSetup] {component.GetType().Name}에 {fieldName} 필드가 없습니다", component);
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
