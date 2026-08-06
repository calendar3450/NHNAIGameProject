using System.IO;
using System.Linq;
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
    /// 신규 일반 몹 6종의 콘텐츠 데이터를 일괄 생성한다 (탄막 패턴·행동·적 데이터·프리팹).
    /// 몹 구성: 청동 거상(밀집 부채꼴·가속탄) / 석조 현무(3중 원형 파동) / 저주받은 수행자(조준 단발)
    ///          / 결계 승려(공격 없음, 아군 방어도 지원) / 냉기 향로(둔화탄) / 발리스타 석상(저격 + 레이저 조준선).
    /// 프리팹은 EnemyController + CombatantBinder + 콜라이더(+이동형만 Rigidbody2D)
    /// + 자식 Visual(전용 EnemySpriteVisual 서브클래스, 슬라이스 시트 배선, sortingOrder 10) 구조다.
    /// 멱등: 에셋은 LoadOrCreate 후 매 실행 최신 튜닝으로 갱신, 프리팹은 같은 경로에 재저장(GUID 유지)한다.
    /// 선행 조건: 픽셀 아트 시트(Assets/Art/Sprites/Enemies/*_sheet.png)가 임포트되어 있어야 한다.
    /// 사용 순서: 메뉴 1(무기 에셋) → 메뉴 12(이 파일) → 메뉴 13(쇼케이스 씬).
    /// 모든 수치는 임시 확정 — 플레이 테스트 후 조정한다.
    /// </summary>
    public static class NewMobContentBuilder
    {
        private const string EnemiesSpriteDir = "Assets/Art/Sprites/Enemies";
        private const string ShadowSpritePath = "Assets/Art/Sprites/Soldier/shadow_blob.png";
        private const string PatternsFolder = "Assets/ScriptableObjects/BulletPatterns";
        private const string ActionsFolder = "Assets/ScriptableObjects/EnemyActions";
        private const string EnemiesFolder = "Assets/ScriptableObjects/Enemies";
        private const string PrefabsFolder = "Assets/Prefabs/Enemies";

        // 탄막 패턴 에셋
        private const string ColossusPatternPath = PatternsFolder + "/Pattern_ColossusBarrage.asset";
        private const string TortoisePatternPath = PatternsFolder + "/Pattern_TortoiseRipple.asset";
        private const string AcolytePatternPath = PatternsFolder + "/Pattern_AcolyteSniper.asset";
        private const string MonkPatternPath = PatternsFolder + "/Pattern_MonkWard.asset";
        private const string CenserPatternPath = PatternsFolder + "/Pattern_CenserChill.asset";
        private const string BallistaPatternPath = PatternsFolder + "/Pattern_BallistaSnipe.asset";

        // 행동 에셋
        private const string ColossusActionPath = ActionsFolder + "/EnemyAction_ColossusBarrage.asset";
        private const string TortoiseActionPath = ActionsFolder + "/EnemyAction_TortoiseRipple.asset";
        private const string AcolyteActionPath = ActionsFolder + "/EnemyAction_AcolyteSniper.asset";
        private const string MonkActionPath = ActionsFolder + "/EnemyAction_MonkWard.asset";
        private const string CenserActionPath = ActionsFolder + "/EnemyAction_CenserChill.asset";
        private const string BallistaActionPath = ActionsFolder + "/EnemyAction_BallistaSnipe.asset";

        // 적 데이터 에셋
        private const string ColossusEnemyPath = EnemiesFolder + "/Enemy_BronzeColossus.asset";
        private const string TortoiseEnemyPath = EnemiesFolder + "/Enemy_StoneTortoise.asset";
        private const string AcolyteEnemyPath = EnemiesFolder + "/Enemy_CursedAcolyte.asset";
        private const string MonkEnemyPath = EnemiesFolder + "/Enemy_BarrierMonk.asset";
        private const string CenserEnemyPath = EnemiesFolder + "/Enemy_ChillCenser.asset";
        private const string BallistaEnemyPath = EnemiesFolder + "/Enemy_BallistaStatue.asset";

        // 프리팹
        private const string ColossusPrefabPath = PrefabsFolder + "/Enemy_BronzeColossus.prefab";
        private const string TortoisePrefabPath = PrefabsFolder + "/Enemy_StoneTortoise.prefab";
        private const string AcolytePrefabPath = PrefabsFolder + "/Enemy_CursedAcolyte.prefab";
        private const string MonkPrefabPath = PrefabsFolder + "/Enemy_BarrierMonk.prefab";
        private const string CenserPrefabPath = PrefabsFolder + "/Enemy_ChillCenser.prefab";
        private const string BallistaPrefabPath = PrefabsFolder + "/Enemy_BallistaStatue.prefab";

        // 쇼케이스 씬 (메뉴 13)
        private const string WeaponAssetPath = "Assets/ScriptableObjects/Weapons/Weapon_Sniper.asset";
        private const string InputAssetPath = "Assets/Settings/Input/GameControls.inputactions";
        private const string PlayerProjectilePrefabPath = "Assets/Prefabs/Projectiles/PlayerProjectile.prefab";
        private const string EnemyProjectilePrefabPath = "Assets/Prefabs/Projectiles/EnemyProjectile.prefab";
        private const string SolidRectSpritePath = "Assets/Art/Sprites/Environment/dev_solid_rect.png";
        private const string ScenePath = "Assets/Scenes/Development/Dev_NewMobShowcase.unity";

        // 배치: 시작 공간 x[-16,0) / 구분벽 x=0 (중앙 y±2.1 통로) / 전투방 x(0,40], 공통 y[-10,10]
        private const float RoomHalfHeight = 10f;
        private const float WallThickness = 1f;

        [MenuItem("Game/Setup/12. Create New Mob Content", false, 1012)]
        public static void CreateNewMobContent()
        {
            // ── 선행 검사: 슬라이스된 시트 스프라이트 (하나라도 없으면 중단) ──
            bool spritesReady = true;
            spritesReady &= TryLoadMobFrames("bronze_colossus", out Sprite[] colossusIdle, out Sprite[] colossusFire);
            spritesReady &= TryLoadMobFrames("stone_tortoise", out Sprite[] tortoiseIdle, out Sprite[] tortoiseFire);
            spritesReady &= TryLoadMobFrames("cursed_acolyte", out Sprite[] acolyteIdle, out Sprite[] acolyteFire);
            spritesReady &= TryLoadMobFrames("barrier_monk", out Sprite[] monkIdle, out Sprite[] monkFire);
            spritesReady &= TryLoadMobFrames("chill_censer", out Sprite[] censerIdle, out Sprite[] censerFire);
            spritesReady &= TryLoadMobFrames("ballista_statue", out Sprite[] ballistaIdle, out Sprite[] ballistaFire);
            if (!spritesReady)
            {
                Debug.LogError("[NewMobContentBuilder] 시트 스프라이트가 준비되지 않았습니다 — " +
                    "Tools/PixelArt 스크립트로 시트를 생성·임포트한 뒤 다시 실행하세요.");
                return;
            }

            EnsureFolder(PatternsFolder);
            EnsureFolder(ActionsFolder);
            EnsureFolder(EnemiesFolder);
            EnsureFolder(PrefabsFolder);

            // ── 탄막 패턴 (수치는 임시 확정) ──

            // 청동 거상 — 밀집 부채꼴 9발 × 4연발. 느리게 시작해 1.2초에 걸쳐 최고 탄속으로 가속한다.
            BulletPatternData colossusPattern = Ensure<BulletPatternData>(ColossusPatternPath, pattern =>
            {
                pattern.Id = "pattern.colossus.barrage";
                pattern.Shape = BulletPatternShape.Fan;
                pattern.BulletsPerShot = 9;
                pattern.SpreadAngleDegrees = 70f;
                pattern.ShotsPerBurstOverride = 4;
                pattern.ActionIntervalSeconds = 4f;
                pattern.IntraShotIntervalSeconds = 0.35f;
                pattern.ProjectileSpeed = 7f;
                pattern.StartSpeedMultiplier = 0.3f;
                pattern.AccelerationSecondsToFull = 1.2f;
            });

            // 석조 현무 — 호수 파동형 전방위 20발 × 3중 파동. 잔잔히 퍼지다 점점 빨라진다.
            BulletPatternData tortoisePattern = Ensure<BulletPatternData>(TortoisePatternPath, pattern =>
            {
                pattern.Id = "pattern.tortoise.ripple";
                pattern.Shape = BulletPatternShape.Ring;
                pattern.BulletsPerShot = 20;
                pattern.ShotsPerBurstOverride = 3;
                pattern.ActionIntervalSeconds = 5f;
                pattern.IntraShotIntervalSeconds = 0.5f;
                pattern.ProjectileSpeed = 5.5f;
                pattern.StartSpeedMultiplier = 0.25f;
                pattern.AccelerationSecondsToFull = 1.6f;
            });

            // 저주받은 수행자 — 권총식 조준 단발.
            BulletPatternData acolytePattern = Ensure<BulletPatternData>(AcolytePatternPath, pattern =>
            {
                pattern.Id = "pattern.acolyte.sniper";
                pattern.Shape = BulletPatternShape.Aimed;
                pattern.ActionIntervalSeconds = 2f;
                pattern.ProjectileSpeed = 8f;
            });

            // 결계 승려 — 탄환을 쏘지 않는 지원 행동이지만, 패턴이 null이면 EnemyController가
            // 기본 2초 간격을 쓰므로 지원 주기(4초)를 담는 최소 패턴을 둔다.
            // Defend 의도 + BlockAmount > 0 이면 FireAtPlayer가 탄환 대신 아군 방어도를 부여하므로
            // Shape·탄속 필드는 실제로 사용되지 않는다.
            BulletPatternData monkPattern = Ensure<BulletPatternData>(MonkPatternPath, pattern =>
            {
                pattern.Id = "pattern.monk.ward";
                pattern.Shape = BulletPatternShape.Aimed;
                pattern.ActionIntervalSeconds = 4f;
            });

            // 냉기 향로 — 느린 냉기탄. 명중 시 둔화는 행동(SlowTurnsOnHit)이 담당한다.
            BulletPatternData censerPattern = Ensure<BulletPatternData>(CenserPatternPath, pattern =>
            {
                pattern.Id = "pattern.censer.chill";
                pattern.Shape = BulletPatternShape.Aimed;
                pattern.ActionIntervalSeconds = 2.5f;
                pattern.ProjectileSpeed = 5f;
            });

            // 발리스타 석상 — 저격형. 공속은 느리고 탄속은 매우 빠르다 (레이저 조준선으로 예고).
            BulletPatternData ballistaPattern = Ensure<BulletPatternData>(BallistaPatternPath, pattern =>
            {
                pattern.Id = "pattern.ballista.snipe";
                pattern.Shape = BulletPatternShape.Aimed;
                pattern.ActionIntervalSeconds = 4.5f;
                pattern.ProjectileSpeed = 20f;
            });

            // ── 행동 (카드 모드 의도 + 액션 모드 탄막 공용) ──

            EnemyActionData colossusAction = Ensure<EnemyActionData>(ColossusActionPath, action =>
            {
                action.Id = "action.colossus.barrage";
                action.IntentType = IntentType.Attack;
                action.DamagePerHit = 3;
                action.HitCount = 3;
                action.BulletPattern = colossusPattern;
                action.SelectionWeight = 1f;
            });

            EnemyActionData tortoiseAction = Ensure<EnemyActionData>(TortoiseActionPath, action =>
            {
                action.Id = "action.tortoise.ripple";
                action.IntentType = IntentType.Attack;
                action.DamagePerHit = 3;
                action.HitCount = 3;
                action.BulletPattern = tortoisePattern;
                action.SelectionWeight = 1f;
            });

            EnemyActionData acolyteAction = Ensure<EnemyActionData>(AcolyteActionPath, action =>
            {
                action.Id = "action.acolyte.sniper";
                action.IntentType = IntentType.Attack;
                action.DamagePerHit = 3;
                action.HitCount = 1;
                action.BulletPattern = acolytePattern;
                action.SelectionWeight = 1f;
            });

            // 방어 의도 지원 행동 — 발동 시 자신을 제외한 방 안의 살아있는 아군 전원에게 방어도 6을 부여한다
            // (EnemyController.TryResolveSupportBlockAction → AllyBlockSupport).
            EnemyActionData monkAction = Ensure<EnemyActionData>(MonkActionPath, action =>
            {
                action.Id = "action.monk.ward";
                action.IntentType = IntentType.Defend;
                action.DamagePerHit = 0;
                action.HitCount = 1;
                action.BlockAmount = 6;
                action.BulletPattern = monkPattern;
                action.SelectionWeight = 1f;
            });

            EnemyActionData censerAction = Ensure<EnemyActionData>(CenserActionPath, action =>
            {
                action.Id = "action.censer.chill";
                action.IntentType = IntentType.Attack;
                action.DamagePerHit = 2;
                action.HitCount = 1;
                action.SlowTurnsOnHit = 2;
                action.BulletPattern = censerPattern;
                action.SelectionWeight = 1f;
            });

            EnemyActionData ballistaAction = Ensure<EnemyActionData>(BallistaActionPath, action =>
            {
                action.Id = "action.ballista.snipe";
                action.IntentType = IntentType.Attack;
                action.DamagePerHit = 8;
                action.HitCount = 1;
                action.BulletPattern = ballistaPattern;
                action.SelectionWeight = 1f;
            });

            // ── 적 데이터 ──

            EnemyData colossusData = Ensure<EnemyData>(ColossusEnemyPath, data =>
            {
                data.Id = "enemy.colossus";
                data.DisplayName = "청동 거상";
                data.MaxHealth = 120;
                data.MoveSpeed = 0.8f;
                data.MovePattern = MovePatternType.Territory;
                data.ActionList = new[] { colossusAction };
            });

            EnemyData tortoiseData = Ensure<EnemyData>(TortoiseEnemyPath, data =>
            {
                data.Id = "enemy.tortoise";
                data.DisplayName = "석조 현무";
                data.MaxHealth = 120;
                data.MovePattern = MovePatternType.Stationary;
                data.ActionList = new[] { tortoiseAction };
            });

            EnemyData acolyteData = Ensure<EnemyData>(AcolyteEnemyPath, data =>
            {
                data.Id = "enemy.acolyte";
                data.DisplayName = "저주받은 수행자";
                data.MaxHealth = 25;
                data.MoveSpeed = 2f;
                data.MovePattern = MovePatternType.WanderChase;
                data.ActionList = new[] { acolyteAction };
            });

            EnemyData monkData = Ensure<EnemyData>(MonkEnemyPath, data =>
            {
                data.Id = "enemy.monk";
                data.DisplayName = "결계 승려";
                data.MaxHealth = 40;
                data.MoveSpeed = 1f;
                data.MovePattern = MovePatternType.Territory;
                data.ActionList = new[] { monkAction };
            });

            EnemyData censerData = Ensure<EnemyData>(CenserEnemyPath, data =>
            {
                data.Id = "enemy.censer";
                data.DisplayName = "냉기 향로";
                data.MaxHealth = 30;
                data.MoveSpeed = 1.2f;
                data.MovePattern = MovePatternType.Territory;
                data.ActionList = new[] { censerAction };
            });

            EnemyData ballistaData = Ensure<EnemyData>(BallistaEnemyPath, data =>
            {
                data.Id = "enemy.ballista";
                data.DisplayName = "발리스타 석상";
                data.MaxHealth = 45;
                data.MovePattern = MovePatternType.Stationary;
                data.ActionList = new[] { ballistaAction };
            });

            // ── 스폰용 프리팹 (콜라이더 반경·발사점 높이는 시트 크기 기준 임시 확정) ──

            BuildEnemyPrefab<BronzeColossusVisual>(
                ColossusPrefabPath, colossusData, colossusIdle, colossusFire,
                colliderRadius: 0.5f, firePointHeight: 0.15f, shadowScaleX: 1.25f, addLaserAimGuide: false);
            BuildEnemyPrefab<StoneTortoiseVisual>(
                TortoisePrefabPath, tortoiseData, tortoiseIdle, tortoiseFire,
                colliderRadius: 0.5f, firePointHeight: 0f, shadowScaleX: 1.25f, addLaserAimGuide: false);
            BuildEnemyPrefab<CursedAcolyteVisual>(
                AcolytePrefabPath, acolyteData, acolyteIdle, acolyteFire,
                colliderRadius: 0.4f, firePointHeight: 0.1f, shadowScaleX: 1f, addLaserAimGuide: false);
            BuildEnemyPrefab<BarrierMonkVisual>(
                MonkPrefabPath, monkData, monkIdle, monkFire,
                colliderRadius: 0.4f, firePointHeight: 0.1f, shadowScaleX: 1f, addLaserAimGuide: false);
            BuildEnemyPrefab<ChillCenserVisual>(
                CenserPrefabPath, censerData, censerIdle, censerFire,
                colliderRadius: 0.4f, firePointHeight: 0.1f, shadowScaleX: 1f, addLaserAimGuide: false);
            // 발리스타 석상만 발사 예고 레이저 조준선을 단다 (LaserAimGuide — AddComponent만으로 자체 구성).
            BuildEnemyPrefab<BallistaStatueVisual>(
                BallistaPrefabPath, ballistaData, ballistaIdle, ballistaFire,
                colliderRadius: 0.4f, firePointHeight: 0.1f, shadowScaleX: 1f, addLaserAimGuide: true);

            AssetDatabase.SaveAssets();
            Debug.Log("[NewMobContentBuilder] 신규 몹 6종 콘텐츠 생성 완료 — 패턴 6, 행동 6, 적 데이터 6, 프리팹 6. " +
                "'Game/Setup/13. Create New Mob Showcase Scene'으로 플레이 테스트하세요.");
        }

        [MenuItem("Game/Setup/13. Create New Mob Showcase Scene", false, 1013)]
        public static void CreateShowcaseScene()
        {
            // 파일 존재만 미리 검사 (로드는 NewScene 이후에 — DevActionEnemySceneSetup 주석 참고:
            // Single 모드 씬 전환이 참조 없는 로드 에셋을 해제해 이후 대입이 조용히 null이 되는 문제)
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ColossusPrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(TortoisePrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(AcolytePrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(MonkPrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(CenserPrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(BallistaPrefabPath) == null)
            {
                Debug.LogError("[NewMobContentBuilder] 신규 몹 프리팹이 없습니다. 먼저 'Game/Setup/12. Create New Mob Content'를 실행하세요.");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponAssetPath) == null)
            {
                Debug.LogError("[NewMobContentBuilder] 무기 에셋이 없습니다. 먼저 'Game/Setup/1. Create M2 Data Assets'를 실행하세요.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ── 씬 전환이 끝난 뒤에 에셋을 로드/생성한다 ──
            var weaponData = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponAssetPath);
            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            Projectile playerProjectilePrefab = EnsureProjectilePrefab(PlayerProjectilePrefabPath, new Color(1f, 0.9f, 0.3f));
            Projectile enemyProjectilePrefab = EnsureProjectilePrefab(EnemyProjectilePrefabPath, new Color(1f, 0.35f, 0.3f));
            EnemyController colossusPrefab = LoadEnemyPrefab(ColossusPrefabPath);
            EnemyController tortoisePrefab = LoadEnemyPrefab(TortoisePrefabPath);
            EnemyController acolytePrefab = LoadEnemyPrefab(AcolytePrefabPath);
            EnemyController monkPrefab = LoadEnemyPrefab(MonkPrefabPath);
            EnemyController censerPrefab = LoadEnemyPrefab(CenserPrefabPath);
            EnemyController ballistaPrefab = LoadEnemyPrefab(BallistaPrefabPath);

            if (weaponData == null || inputAsset == null ||
                playerProjectilePrefab == null || enemyProjectilePrefab == null ||
                colossusPrefab == null || tortoisePrefab == null || acolytePrefab == null ||
                monkPrefab == null || censerPrefab == null || ballistaPrefab == null)
            {
                Debug.LogError("[NewMobContentBuilder] 에셋 로드 실패 — 씬 구성을 중단합니다.");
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
            var poolRoot = CreateChild(battleRoot, "PoolRoot");

            // 지형: 시작 공간 + 전투방 + 문
            GameObject door = CreateDungeonGeometry(worldRoot);

            // 탄환 풀 — 현무(20발×3파동)·거상(9발×4연발) 동시 존재를 감안해 적 풀을 넉넉히 잡는다
            ProjectilePool playerPool = CreatePool(poolRoot, "PlayerProjectilePool", playerProjectilePrefab, 50, 300);
            ProjectilePool enemyPool = CreatePool(poolRoot, "EnemyProjectilePool", enemyProjectilePrefab, 200, 400);

            // 플레이어 — 시작 공간 중앙
            GameObject player = CreateChild(playerRoot, "Player");
            player.transform.position = new Vector3(-8f, 0f, 0f);
            var playerBody = player.AddComponent<Rigidbody2D>();
            playerBody.gravityScale = 0f;
            playerBody.freezeRotation = true;
            var playerCollider = player.AddComponent<CircleCollider2D>();
            playerCollider.radius = 0.3f;
            AddKnobSprite(player, Color.white, 0.6f);
            var playerController = player.AddComponent<PlayerActionController>();
            player.AddComponent<CombatantBinder>();
            SetPrivateField(playerController, "_inputActions", inputAsset);
            SetPrivateField(cameraController, "_player", playerController);

            // 전투방 — 신규 몹 6종을 스폰 지점으로만 배치해 프리팹 스폰 경로를 그대로 검증한다
            GameObject roomGo = CreateChild(worldRoot, "ShowcaseRoom");
            roomGo.transform.position = new Vector3(20f, 0f, 0f);
            var roomTrigger = roomGo.AddComponent<BoxCollider2D>();
            roomTrigger.isTrigger = true;
            roomTrigger.size = new Vector2(36f, 16f);
            var room = roomGo.AddComponent<Room>();

            EnemySpawnPoint[] spawnPoints =
            {
                CreateSpawnPoint(roomGo, "Spawn_BronzeColossus", new Vector2(32f, 5.5f), colossusPrefab),
                CreateSpawnPoint(roomGo, "Spawn_StoneTortoise", new Vector2(33f, -5.5f), tortoisePrefab),
                CreateSpawnPoint(roomGo, "Spawn_BallistaStatue", new Vector2(36f, 0f), ballistaPrefab),
                CreateSpawnPoint(roomGo, "Spawn_BarrierMonk", new Vector2(24f, 0f), monkPrefab),
                CreateSpawnPoint(roomGo, "Spawn_ChillCenser", new Vector2(12f, 6f), censerPrefab),
                CreateSpawnPoint(roomGo, "Spawn_CursedAcolyte", new Vector2(10f, -5f), acolytePrefab),
            };
            SetPrivateField(room, "_spawnPoints", spawnPoints);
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
                & CheckField(room, "_spawnPoints")
                & CheckField(room, "_doors")
                & CheckField(battleController, "_player")
                & CheckField(battleController, "_rooms")
                & CheckField(battleController, "_weaponData")
                & CheckField(battleController, "_playerProjectilePool")
                & CheckField(battleController, "_enemyProjectilePool");
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                wiringValid &= CheckField(spawnPoints[i], "_enemyPrefab");
            }

            if (wiringValid)
            {
                Debug.Log($"[NewMobContentBuilder] {ScenePath} 생성 완료 — Play 후 방 진입 시 신규 몹 6종이 스폰되는지 확인하세요.");
            }
            else
            {
                Debug.LogError("[NewMobContentBuilder] 참조 연결 검증 실패 — 위 오류를 확인하세요.");
            }
        }

        // ─────────────────────────── 프리팹 구성 ───────────────────────────

        /// <summary>
        /// 스폰용 적 프리팹을 구성한다: 루트(EnemyController + CombatantBinder + CircleCollider2D
        /// [+이동형만 Rigidbody2D] [+발리스타만 LaserAimGuide]) + 자식 Visual(전용 비주얼 컴포넌트,
        /// Body/Shadow/FirePoint). 같은 경로에 재저장하므로 GUID가 유지되어 씬 참조가 깨지지 않는다.
        /// </summary>
        private static void BuildEnemyPrefab<TVisual>(
            string path,
            EnemyData data,
            Sprite[] idleFrames,
            Sprite[] fireFrames,
            float colliderRadius,
            float firePointHeight,
            float shadowScaleX,
            bool addLaserAimGuide)
            where TVisual : EnemySpriteVisual
        {
            var temp = new GameObject(Path.GetFileNameWithoutExtension(path));

            // 이동형 적만 물리 이동용 Rigidbody2D — 고정형은 밀리지 않게 콜라이더만 둔다
            if (data.MovePattern != MovePatternType.Stationary)
            {
                var body = temp.AddComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                body.freezeRotation = true;
            }

            var collider = temp.AddComponent<CircleCollider2D>();
            collider.radius = colliderRadius;

            var controller = temp.AddComponent<EnemyController>();
            temp.AddComponent<CombatantBinder>();
            if (addLaserAimGuide)
            {
                temp.AddComponent<LaserAimGuide>();
            }

            // ── 자식 Visual: 전용 EnemySpriteVisual 서브클래스 + Body/Shadow/FirePoint ──
            var visualRoot = new GameObject("Visual");
            visualRoot.transform.SetParent(temp.transform, worldPositionStays: false);

            // 시트 피벗이 발밑(BottomCenter)이라 몸 중앙이 적 중심에 오도록 반 높이만큼 내린다
            float halfHeight = idleFrames[0].bounds.size.y * 0.5f;

            var body2 = new GameObject("Body");
            body2.transform.SetParent(visualRoot.transform, worldPositionStays: false);
            body2.transform.localPosition = new Vector3(0f, -halfHeight, 0f);
            var bodyRenderer = body2.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = idleFrames[0];
            bodyRenderer.sortingOrder = 10;   // EnemySpriteVisual._bodySortingOrder 기본값과 동일

            // 발밑 그림자 — 접지감. 몸통(10)보다 한 단계 아래.
            Sprite shadowSprite = LoadSingleSprite(ShadowSpritePath);
            if (shadowSprite != null)
            {
                var shadow = new GameObject("Shadow");
                shadow.transform.SetParent(visualRoot.transform, worldPositionStays: false);
                shadow.transform.localPosition = new Vector3(0f, -halfHeight + 0.02f, 0f);
                shadow.transform.localScale = new Vector3(shadowScaleX, 1f, 1f);
                var shadowRenderer = shadow.AddComponent<SpriteRenderer>();
                shadowRenderer.sprite = shadowSprite;
                shadowRenderer.sortingOrder = 9;
            }

            // 탄환 발사점 — 몸 중앙 기준 임시 높이 (거상: 가슴 코어 / 현무: 입 / 그 외: 상체)
            var firePointGo = new GameObject("FirePoint");
            firePointGo.transform.SetParent(visualRoot.transform, worldPositionStays: false);
            firePointGo.transform.localPosition = new Vector3(0f, firePointHeight, 0f);

            var visual = visualRoot.AddComponent<TVisual>();
            SetPrivateField(visual, "_bodyRenderer", bodyRenderer);
            SetPrivateField(visual, "_idleFrames", idleFrames);
            SetPrivateField(visual, "_fireFrames", fireFrames);

            SetPrivateField(controller, "_data", data);
            SetPrivateField(controller, "_firePoint", firePointGo.transform);

            PrefabUtility.SaveAsPrefabAsset(temp, path);
            Object.DestroyImmediate(temp);
        }

        // ─────────────────────────── 스프라이트 로드 ───────────────────────────

        /// <summary>몹 이름으로 idle/fire 시트의 슬라이스 프레임을 로드한다. 실패 시 오류 로그 후 false.</summary>
        private static bool TryLoadMobFrames(string mobName, out Sprite[] idle, out Sprite[] fire)
        {
            idle = LoadFrames($"{EnemiesSpriteDir}/{mobName}_idle_sheet.png");
            fire = LoadFrames($"{EnemiesSpriteDir}/{mobName}_fire_sheet.png");
            return idle != null && fire != null;
        }

        /// <summary>가로 스트립 시트에서 슬라이스된 프레임을 이름 순으로 로드한다 (PixelArtSpriteImporter가 슬라이스).</summary>
        private static Sprite[] LoadFrames(string path)
        {
            if (!File.Exists(path))
            {
                Debug.LogError($"[NewMobContentBuilder] 시트 파일이 없습니다: {path} — Tools/PixelArt 생성 스크립트를 먼저 실행하세요.");
                return null;
            }

            AssetDatabase.ImportAsset(path);   // 슬라이스 보장 (PixelArtSpriteImporter)
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(sprite => sprite.name, System.StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (frames.Length == 0)
            {
                Debug.LogError($"[NewMobContentBuilder] {path} 에서 슬라이스된 스프라이트를 찾지 못했습니다 — 임포트 후 다시 실행하세요.");
                return null;
            }

            return frames;
        }

        private static Sprite LoadSingleSprite(string path)
        {
            AssetDatabase.ImportAsset(path);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogWarning($"[NewMobContentBuilder] 그림자 스프라이트가 없어 건너뜁니다: {path}");
            }

            return sprite;
        }

        // ─────────────────────────── 쇼케이스 씬 헬퍼 (DevSpawnRoomSceneSetup 관례 복제) ───────────────────────────

        /// <summary>방 자식으로 스폰 지점을 만들고 적 프리팹을 연결한다.</summary>
        private static EnemySpawnPoint CreateSpawnPoint(GameObject room, string name, Vector2 position, EnemyController enemyPrefab)
        {
            GameObject go = CreateChild(room, name);
            go.transform.position = position;
            var spawnPoint = go.AddComponent<EnemySpawnPoint>();
            SetPrivateField(spawnPoint, "_enemyPrefab", enemyPrefab);
            return spawnPoint;
        }

        private static EnemyController LoadEnemyPrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return prefab != null ? prefab.GetComponent<EnemyController>() : null;
        }

        /// <summary>시작 공간 + 전투방 + 구분벽 지형을 만들고 문 오브젝트를 반환한다 (문은 열린 상태로 시작).</summary>
        private static GameObject CreateDungeonGeometry(GameObject worldRoot)
        {
            var floorColor = new Color(0.13f, 0.14f, 0.18f);
            var wallColor = new Color(0.35f, 0.37f, 0.45f);
            var doorColor = new Color(0.75f, 0.45f, 0.25f);
            float wallY = RoomHalfHeight + WallThickness / 2f;   // 10.5

            // 바닥
            CreateSpriteRect(worldRoot, "Floor_Start", new Vector2(-8f, 0f), new Vector2(17f, 21f), floorColor, sortingOrder: -10);
            CreateSpriteRect(worldRoot, "Floor_ShowcaseRoom", new Vector2(20f, 0f), new Vector2(41f, 21f), floorColor, sortingOrder: -10);

            // 외곽 벽 (x -16.5 ~ 40.5)
            GameObject wallsRoot = CreateChild(worldRoot, "WallsRoot");
            CreateWall(wallsRoot, "Wall_Top", new Vector2(12f, wallY), new Vector2(59f, WallThickness), wallColor);
            CreateWall(wallsRoot, "Wall_Bottom", new Vector2(12f, -wallY), new Vector2(59f, WallThickness), wallColor);
            CreateWall(wallsRoot, "Wall_Left", new Vector2(-16.5f, 0f), new Vector2(WallThickness, 22f), wallColor);
            CreateWall(wallsRoot, "Wall_Right", new Vector2(40.5f, 0f), new Vector2(WallThickness, 22f), wallColor);

            // 방 구분벽 (x=0, 중앙 y±2.1 통로)
            CreateWall(wallsRoot, "Divider_Upper", new Vector2(0f, 6.05f), new Vector2(WallThickness, 7.9f), wallColor);
            CreateWall(wallsRoot, "Divider_Lower", new Vector2(0f, -6.05f), new Vector2(WallThickness, 7.9f), wallColor);

            // 문 — 방이 잠길 때 활성화된다
            GameObject door = CreateWall(wallsRoot, "Door_ShowcaseRoom", new Vector2(0f, 0f), new Vector2(WallThickness, 4.2f), doorColor);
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
            collider.radius = 0.2f;
            collider.isTrigger = true;
            AddKnobSprite(temp, color, 0.5f);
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

        private static void AddKnobSprite(GameObject go, Color color, float scale)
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

        // ─────────────────────────── 공통 유틸 ───────────────────────────

        /// <summary>
        /// 에셋을 LoadOrCreate 하되, 기존 에셋도 매 실행 최신 튜닝으로 갱신한다
        /// (DevActionEnemySceneSetup의 '기존 에셋도 최신 구성으로 갱신' 관례).
        /// </summary>
        private static T Ensure<T>(string path, System.Action<T> configure) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
            {
                configure(existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            var created = ScriptableObject.CreateInstance<T>();
            configure(created);
            AssetDatabase.CreateAsset(created, path);
            return created;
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

        private static bool CheckField(Component component, string fieldName)
        {
            FieldInfo field = GetField(component.GetType(), fieldName);
            object value = field?.GetValue(component);
            bool assigned = value is Object unityObject ? unityObject != null : value != null;
            if (!assigned)
            {
                Debug.LogError($"[NewMobContentBuilder] {component.GetType().Name}.{fieldName} 연결 실패", component);
            }

            return assigned;
        }

        /// <summary>
        /// [SerializeField] private 필드에 직접 대입하고 dirty 표시한다.
        /// SerializedObject 방식은 씬 전환 직후 에셋 참조가 조용히 null로 저장되는 문제가 있어 사용하지 않는다
        /// (DevSpawnRoomSceneSetup 주석 참고). 베이스 클래스(EnemySpriteVisual 등) 필드까지 거슬러 올라가 찾는다.
        /// </summary>
        private static void SetPrivateField(Component component, string fieldName, object value)
        {
            FieldInfo field = GetField(component.GetType(), fieldName);
            if (field == null)
            {
                Debug.LogError($"[NewMobContentBuilder] {component.GetType().Name}에 {fieldName} 필드가 없습니다", component);
                return;
            }

            field.SetValue(component, value);
            EditorUtility.SetDirty(component);
        }

        private static FieldInfo GetField(System.Type type, string fieldName)
        {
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
