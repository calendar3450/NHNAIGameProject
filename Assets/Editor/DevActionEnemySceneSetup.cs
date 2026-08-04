using System.Collections.Generic;
using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using Game.Infrastructure;
using Game.Infrastructure.Pooling;
using Game.Rewards;
using Game.UI;
using Game.UI.Cards;
using Game.UI.Rewards;
using Game.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// M2 개발용 데이터 에셋과 Dev_ActionEnemy 씬을 자동 구성한다 (TECH 27.2 — Editor Script 방식).
    /// 씬 구성: 방 4개 — 시작방(비어 있음), 전투방1(포탑 2 + 영역형 1·부채꼴),
    /// 전투방2(수호 석상·회전 십자 + 성화 혼불·나선 2), 보스방(추적 보스·다중 패턴 + 석상 호위).
    /// 적은 씬에 미리 배치하지 않는다 — 방마다 EnemySpawnPoint를 두고, 방 입장(Room.Activate) 시
    /// 픽셀아트가 입혀진 프리팹(Assets/Prefabs/Enemies)에서 소환한다.
    /// 각 전투방은 입장 시 문 폐쇄 → 섬멸 시 개방 (COMBAT_RULES 3.1).
    /// 사용 순서: 메뉴 1 → 메뉴 2. 두 메뉴 모두 멱등(이미 있으면 건너뜀/갱신)이다.
    /// 주의: 에셋 로드는 반드시 NewScene 이후에 한다 — Single 모드 씬 전환이
    /// 참조 없는 로드 에셋을 해제해 이후 대입이 조용히 null이 되는 문제가 있었다.
    /// </summary>
    public static class DevActionEnemySceneSetup
    {
        private const string WeaponAssetPath = "Assets/ScriptableObjects/Weapons/Weapon_Basic.asset";
        private const string EnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Normal1.asset";
        private const string ChaserEnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Chaser1.asset";
        private const string TerritoryEnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Territory1.asset";
        private const string SentinelEnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Sentinel1.asset";
        private const string WispEnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Wisp1.asset";
        private const string ActionAssetPath = "Assets/ScriptableObjects/EnemyActions/EnemyAction_BasicShot.asset";
        private const string FanActionAssetPath = "Assets/ScriptableObjects/EnemyActions/EnemyAction_FanShot.asset";
        private const string RingActionAssetPath = "Assets/ScriptableObjects/EnemyActions/EnemyAction_RingShot.asset";
        private const string CrossActionAssetPath = "Assets/ScriptableObjects/EnemyActions/EnemyAction_CrossShot.asset";
        private const string SpiralActionAssetPath = "Assets/ScriptableObjects/EnemyActions/EnemyAction_SpiralShot.asset";
        private const string PatternAssetPath = "Assets/ScriptableObjects/BulletPatterns/Pattern_AimedShot.asset";
        private const string FanPatternAssetPath = "Assets/ScriptableObjects/BulletPatterns/Pattern_FanShot.asset";
        private const string RingPatternAssetPath = "Assets/ScriptableObjects/BulletPatterns/Pattern_RingShot.asset";
        private const string CrossPatternAssetPath = "Assets/ScriptableObjects/BulletPatterns/Pattern_CrossShot.asset";
        private const string SpiralPatternAssetPath = "Assets/ScriptableObjects/BulletPatterns/Pattern_SpiralShot.asset";
        private const string PlayerProjectilePrefabPath = "Assets/Prefabs/Projectiles/PlayerProjectile.prefab";
        private const string EnemyProjectilePrefabPath = "Assets/Prefabs/Projectiles/EnemyProjectile.prefab";
        private const string ScenePath = "Assets/Scenes/Development/Dev_ActionEnemy.unity";
        private const string InputAssetPath = "Assets/Settings/Input/GameControls.inputactions";
        private const string KoreanFontTtfPath = "Assets/Art/Fonts/NanumGothic-Regular.ttf";
        private const string KoreanFontAssetPath = "Assets/Art/Fonts/NanumGothic SDF.asset";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string SolidRectSpritePath = "Assets/Art/Sprites/Environment/dev_solid_rect.png";
        private const string CardsFolder = "Assets/ScriptableObjects/Cards";
        private const string CardViewPrefabPath = "Assets/Prefabs/UI/CardView.prefab";
        private const string RewardsFolder = "Assets/ScriptableObjects/Rewards";
        private const string RewardTableAssetPath = RewardsFolder + "/RewardTable_Normal.asset";
        // Resources 아래에 두어 런타임 폴백(RewardChest.CreateRuntimeFallback)도 같은 그림을 쓴다.
        private const string RewardChestSpritePath = "Assets/Resources/Sprites/reward_chest.png";

        // 방 배치: Room1 내부 x[-20,20] / 구분벽 x=21 / Room2 내부 x[22,62] / 구분벽 x=63
        //         / Room3 내부 x[64,104] / 구분벽 x=105 / Room4 내부 x[106,146]
        // 구분벽 문은 y±2.1 통로, 공통 y[-12,12]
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

            // 부채꼴 3발 — 영역형 일반 적용 (수치는 임시 확정)
            BulletPatternData fanPattern = LoadOrCreate<BulletPatternData>(FanPatternAssetPath, created =>
            {
                created.Id = "pattern-fan-shot";
                created.Shape = BulletPatternShape.Fan;
                created.BulletsPerShot = 3;
                created.SpreadAngleDegrees = 40f;
                created.ActionIntervalSeconds = 2.5f;
                created.IntraShotIntervalSeconds = 0.15f;
                created.ProjectileSpeed = 5.5f;
            });

            // 전방위 8발 — 보스용 (수치는 임시 확정)
            BulletPatternData ringPattern = LoadOrCreate<BulletPatternData>(RingPatternAssetPath, created =>
            {
                created.Id = "pattern-ring-shot";
                created.Shape = BulletPatternShape.Ring;
                created.BulletsPerShot = 8;
                created.ActionIntervalSeconds = 3f;
                created.IntraShotIntervalSeconds = 0.15f;
                created.ProjectileSpeed = 4.5f;
            });

            // 회전 십자 — 수호 석상·보스용. 월드 축 4개 팔이 발사마다 18도씩 돌아 틈으로 피한다.
            // 연발 5는 탄막 전용(오버라이드) — 카드 모드 타수는 행동 HitCount(2)로 낮게 유지한다.
            BulletPatternData crossPattern = LoadOrCreate<BulletPatternData>(CrossPatternAssetPath, created =>
            {
                created.Id = "pattern-cross-shot";
                created.Shape = BulletPatternShape.Cross;
                created.BulletsPerShot = 4;
                created.RotationDegreesPerShot = 18f;
                created.ShotsPerBurstOverride = 5;
                created.ActionIntervalSeconds = 2.6f;
                created.IntraShotIntervalSeconds = 0.25f;
                created.ProjectileSpeed = 5f;
            });

            // 나선 — 성화 혼불용. 조준 방향에서 시작한 2개 팔이 발사마다 24도씩 돌아 나선을 그린다.
            BulletPatternData spiralPattern = LoadOrCreate<BulletPatternData>(SpiralPatternAssetPath, created =>
            {
                created.Id = "pattern-spiral-shot";
                created.Shape = BulletPatternShape.Spiral;
                created.BulletsPerShot = 2;
                created.RotationDegreesPerShot = 24f;
                created.ShotsPerBurstOverride = 8;
                created.ActionIntervalSeconds = 3f;
                created.IntraShotIntervalSeconds = 0.12f;
                created.ProjectileSpeed = 4.2f;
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

            EnemyActionData fanAction = LoadOrCreate<EnemyActionData>(FanActionAssetPath, created =>
            {
                created.Id = "enemy-action-fan-shot";
                created.IntentType = IntentType.Attack;
                created.DamagePerHit = 3;
                created.HitCount = 1;
                created.BulletPattern = fanPattern;
                created.SelectionWeight = 1f;
            });

            EnemyActionData ringAction = LoadOrCreate<EnemyActionData>(RingActionAssetPath, created =>
            {
                created.Id = "enemy-action-ring-shot";
                created.IntentType = IntentType.Attack;
                created.DamagePerHit = 2;
                created.HitCount = 1;
                created.BulletPattern = ringPattern;
                created.SelectionWeight = 1f;
            });

            // 회전 십자 행동 — 카드 모드 의도는 3×2 (탄막 연발 수는 패턴 오버라이드가 담당)
            EnemyActionData crossAction = LoadOrCreate<EnemyActionData>(CrossActionAssetPath, created =>
            {
                created.Id = "enemy-action-cross-shot";
                created.IntentType = IntentType.Attack;
                created.DamagePerHit = 3;
                created.HitCount = 2;
                created.BulletPattern = crossPattern;
                created.SelectionWeight = 1f;
            });

            // 나선 행동 — 카드 모드 의도는 2×2
            EnemyActionData spiralAction = LoadOrCreate<EnemyActionData>(SpiralActionAssetPath, created =>
            {
                created.Id = "enemy-action-spiral-shot";
                created.IntentType = IntentType.Attack;
                created.DamagePerHit = 2;
                created.HitCount = 2;
                created.BulletPattern = spiralPattern;
                created.SelectionWeight = 1f;
            });

            // CONTENT_DATA 5.2: 일반 적1 — 체력 30, 고정 포탑형
            LoadOrCreate<EnemyData>(EnemyAssetPath, created =>
            {
                created.Id = "enemy-normal-1";
                created.DisplayName = "일반 적1";
                created.MaxHealth = 30;
                created.ActionList = new[] { action };
            });

            // 보스형 적 — 거리 유지 추적 + 전방위 탄막 (수치는 임시 확정)
            EnemyData chaser = LoadOrCreate<EnemyData>(ChaserEnemyAssetPath, created =>
            {
                created.Id = "enemy-chaser-1";
                created.DisplayName = "추적 적1";
                created.MaxHealth = 30;
                created.MoveSpeed = 3.5f;
            });

            // 기존 에셋도 최신 구성으로 갱신한다 (LoadOrCreate는 생성 시에만 초기화하므로)
            // 보스는 전방위 링과 회전 십자를 번갈아 쏜다 (다중 패턴 순환)
            chaser.MovePattern = MovePatternType.Chase;
            chaser.ActionList = new[] { ringAction, crossAction };
            EditorUtility.SetDirty(chaser);

            // 영역형 일반 적 — 스폰 반경 안에서만 활동, 부채꼴 사격 (수치는 임시 확정)
            EnemyData territory = LoadOrCreate<EnemyData>(TerritoryEnemyAssetPath, created =>
            {
                created.Id = "enemy-territory-1";
                created.DisplayName = "영역 적1";
                created.MaxHealth = 25;
                created.MoveSpeed = 2.5f;
            });

            territory.MovePattern = MovePatternType.Territory;
            territory.TerritoryRadius = 5f;
            territory.ActionList = new[] { fanAction };
            EditorUtility.SetDirty(territory);

            // 수호 석상 — 신전을 지키는 고정 석상. 회전 십자와 부채꼴을 번갈아 쏜다.
            EnemyData sentinel = LoadOrCreate<EnemyData>(SentinelEnemyAssetPath, created =>
            {
                created.Id = "enemy-sentinel-1";
                created.DisplayName = "수호 석상";
                created.MaxHealth = 40;
            });

            sentinel.MovePattern = MovePatternType.Stationary;
            sentinel.ActionList = new[] { crossAction, fanAction };
            EditorUtility.SetDirty(sentinel);

            // 성화 혼불 — 배회하며 따라붙는 신전 성화의 영혼. 나선과 조준 단발을 번갈아 쏜다.
            EnemyData wisp = LoadOrCreate<EnemyData>(WispEnemyAssetPath, created =>
            {
                created.Id = "enemy-wisp-1";
                created.DisplayName = "성화 혼불";
                created.MaxHealth = 20;
                created.MoveSpeed = 2.8f;
            });

            wisp.MovePattern = MovePatternType.WanderChase;
            wisp.ActionList = new[] { spiralAction, action };
            EditorUtility.SetDirty(wisp);

            // 이번 범위의 액션 무기는 권총 하나이며 ID를 카드 장착 권위와 통일한다.
            WeaponData pistol = LoadOrCreate<WeaponData>(WeaponAssetPath, created =>
            {
                created.Damage = 5;
                created.FireRate = 3f;
                created.ProjectileSpeed = 10f;
                created.Spread = 0f;
                created.MagazineCapacity = 12;
                created.MaxReserveAmmo = 999;
                created.ReloadTime = 1.2f;
            });
            pistol.Id = StandardWeaponIds.Pistol;
            pistol.DisplayName = "권총";
            pistol.Damage = 5;
            EditorUtility.SetDirty(pistol);

            CreateCardAssets();
            CreateRewardTableAsset();

            AssetDatabase.SaveAssets();
            Debug.Log("[DevActionEnemySceneSetup] 데이터 에셋 준비 완료 (총기·적·탄막·카드·보상 테이블)");
        }

        /// <summary>일반 전투 보상 테이블 (CONTENT_DATA 9.1: 후보 3, 카드 95%/총기 5%). 카드 풀·확률은 매번 최신 값으로 갱신한다.</summary>
        private static void CreateRewardTableAsset()
        {
            EnsureFolder(RewardsFolder);

            RewardTableData table = LoadOrCreate<RewardTableData>(RewardTableAssetPath, created =>
            {
                created.Id = "reward-normal";
                created.SlotCount = 3;
            });

            // 기존 에셋도 최신 확률로 갱신되도록 생성 초기화 밖에서 대입한다.
            table.CardProbability = 0.95f;
            table.CardPool = new[]
            {
                WeaponBasicAttackContentBuilder.LoadCard("card.basic_defense"),
                WeaponBasicAttackContentBuilder.LoadCard("card.extra_draw"),
                WeaponBasicAttackContentBuilder.LoadCard("card.slow")
            };
            EditorUtility.SetDirty(table);

            if (!table.TryValidate(out string error))
            {
                Debug.LogError($"[DevActionEnemySceneSetup] RewardTable_Normal 검증 실패: {error}", table);
            }
        }

        /// <summary>영구 덱 카드와 세션 전용 무기 기본 공격 Catalog를 생성한다.</summary>
        private static void CreateCardAssets()
        {
            WeaponBasicAttackContentBuilder.EnsureSharedPersistentCard(
                "card.basic_defense", "기본 방어", "방어도 5 획득",
                CardType.Defense, CardTargetType.Self,
                CardEffectType.GainBlock, CardTargetRule.Self, 5);
            WeaponBasicAttackContentBuilder.EnsureSharedPersistentCard(
                "card.extra_draw", "추가 드로우", "카드 2장 드로우",
                CardType.Utility, CardTargetType.Self,
                CardEffectType.Draw, CardTargetRule.Self, 2);
            WeaponBasicAttackContentBuilder.EnsureSharedPersistentCard(
                "card.slow", "둔화", "적에게 둔화를 2턴 적용합니다.",
                CardType.Debuff, CardTargetType.SingleEnemy,
                CardEffectType.ApplyStatus, CardTargetRule.SelectedTarget,
                0, StatusEffects.SlowId, 2f);
            WeaponBasicAttackContentBuilder.EnsureContent();
        }

        private static void CreateCard(
            string assetName, string displayName, string description,
            CardType cardType, CardTargetType targetType, CardEffectData effect)
        {
            CardData card = LoadOrCreate<CardData>($"{CardsFolder}/{assetName}.asset", created =>
            {
                created.Id = assetName.ToLowerInvariant().Replace('_', '-');
                created.DisplayName = displayName;
                created.Description = description;
                created.Cost = 1;   // CONTENT_DATA 3.2: MVP 카드 전부 비용 1
                created.CardType = cardType;
                created.TargetType = targetType;
                created.Effects = new[] { effect };
            });

            if (!card.TryValidate(out string error))
            {
                Debug.LogError($"[DevActionEnemySceneSetup] {assetName} 검증 실패: {error}", card);
            }
        }

        [MenuItem("Game/Setup/2. Create Dev_ActionEnemy Scene")]
        public static void CreateDevScene()
        {
            // 파일 존재만 미리 검사 (로드는 NewScene 이후에)
            if (AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<EnemyData>(ChaserEnemyAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<EnemyData>(TerritoryEnemyAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<EnemyData>(SentinelEnemyAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<EnemyData>(WispEnemyAssetPath) == null)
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
            var chaserData = AssetDatabase.LoadAssetAtPath<EnemyData>(ChaserEnemyAssetPath);
            var territoryData = AssetDatabase.LoadAssetAtPath<EnemyData>(TerritoryEnemyAssetPath);
            var sentinelData = AssetDatabase.LoadAssetAtPath<EnemyData>(SentinelEnemyAssetPath);
            var wispData = AssetDatabase.LoadAssetAtPath<EnemyData>(WispEnemyAssetPath);
            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            Projectile playerProjectilePrefab = EnsureProjectilePrefab(PlayerProjectilePrefabPath, new Color(1f, 0.9f, 0.3f));
            Projectile enemyProjectilePrefab = EnsureProjectilePrefab(EnemyProjectilePrefabPath, new Color(1f, 0.35f, 0.3f));

            if (weaponData == null || enemyData == null || chaserData == null || territoryData == null ||
                sentinelData == null || wispData == null ||
                inputAsset == null || playerProjectilePrefab == null || enemyProjectilePrefab == null)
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

            // 던전 지형: 방 4개 + 문 3개
            GameObject door = CreateDungeonGeometry(worldRoot, out GameObject room3Door, out GameObject room4Door);

            // 낙하 구멍 — 밟으면 체력 10 소모 후 가장자리 복귀, 대시(약 3유닛)로 건너뛸 수 있게 폭 2 유지.
            // 정수 좌표·짝수 크기로 배치해 타일 셀 경계와 맞춘다 (TempleTilemapSceneSetup.PaintPits).
            GameObject pitsRoot = CreateChild(worldRoot, "PitsRoot");
            CreatePit(pitsRoot, "Pit_Room2_A", new Vector2(40f, -6f), new Vector2(2f, 4f));
            CreatePit(pitsRoot, "Pit_Room2_B", new Vector2(52f, 4f), new Vector2(2f, 2f));
            CreatePit(pitsRoot, "Pit_Room3_A", new Vector2(78f, 2f), new Vector2(2f, 4f));
            CreatePit(pitsRoot, "Pit_Room3_B", new Vector2(90f, -4f), new Vector2(2f, 2f));
            CreatePit(pitsRoot, "Pit_Room4_A", new Vector2(116f, 5f), new Vector2(2f, 4f));
            CreatePit(pitsRoot, "Pit_Room4_B", new Vector2(136f, -6f), new Vector2(2f, 2f));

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

            // Room2(전투방) — 고정 포탑 2 + 영역형 1 (영역형은 스폰 반경 5 안에서만 활동)
            var turretColor = new Color(0.95f, 0.4f, 0.35f);
            var territoryColor = new Color(0.95f, 0.72f, 0.3f);
            var bossColor = new Color(0.72f, 0.4f, 0.95f);
            EnemyController enemyA = CreateEnemy(enemyRoot, "Enemy_Normal1_A", new Vector2(48f, 4f), enemyData, turretColor);
            EnemyController enemyB = CreateEnemy(enemyRoot, "Enemy_Normal1_B", new Vector2(48f, -4f), enemyData, turretColor);
            EnemyController enemyT = CreateEnemy(enemyRoot, "Enemy_Territory1_A", new Vector2(34f, 6f), territoryData, territoryColor);

            // Room2 컴포넌트: 입장 트리거(내부보다 작게 — 문을 완전히 지나야 발동) + 적·문 연결
            GameObject room2Go = CreateChild(worldRoot, "Room2");
            room2Go.transform.position = new Vector3(42f, 0f, 0f);
            var room2Trigger = room2Go.AddComponent<BoxCollider2D>();
            room2Trigger.isTrigger = true;
            room2Trigger.size = new Vector2(36f, 20f);
            var room2 = room2Go.AddComponent<Room>();
            // 입구·출구 문을 함께 닫아 전투 중 다음 방으로 빠져나가는 것을 막는다
            SetPrivateField(room2, "_doors", new[] { door, room3Door });

            // Room3(전투방2) — 수호 석상(회전 십자↔부채꼴) + 성화 혼불 2(나선↔조준탄)
            var sentinelColor = new Color(0.62f, 0.6f, 0.52f);
            var wispColor = new Color(0.35f, 0.85f, 0.75f);
            EnemyController enemyS = CreateEnemy(enemyRoot, "Enemy_Sentinel1_A", new Vector2(84f, 4f), sentinelData, sentinelColor);
            EnemyController enemyW1 = CreateEnemy(enemyRoot, "Enemy_Wisp1_A", new Vector2(76f, -3f), wispData, wispColor);
            EnemyController enemyW2 = CreateEnemy(enemyRoot, "Enemy_Wisp1_B", new Vector2(92f, -3f), wispData, wispColor);

            GameObject room3Go = CreateChild(worldRoot, "Room3");
            room3Go.transform.position = new Vector3(84f, 0f, 0f);
            var room3Trigger = room3Go.AddComponent<BoxCollider2D>();
            room3Trigger.isTrigger = true;
            room3Trigger.size = new Vector2(36f, 20f);
            var room3 = room3Go.AddComponent<Room>();
            SetPrivateField(room3, "_doors", new[] { room3Door, room4Door });

            // Room4(보스방) — 추적 보스(전방위 링↔회전 십자) + 수호 석상 호위
            EnemyController enemyC = CreateEnemy(enemyRoot, "Enemy_Chaser1_A", new Vector2(126f, 0f), chaserData, bossColor);
            EnemyController enemyS2 = CreateEnemy(enemyRoot, "Enemy_Sentinel1_B", new Vector2(134f, 5f), sentinelData, sentinelColor);

            GameObject room4Go = CreateChild(worldRoot, "Room4");
            room4Go.transform.position = new Vector3(126f, 0f, 0f);
            var room4Trigger = room4Go.AddComponent<BoxCollider2D>();
            room4Trigger.isTrigger = true;
            room4Trigger.size = new Vector2(36f, 20f);
            var room4 = room4Go.AddComponent<Room>();
            SetPrivateField(room4, "_doors", new[] { room4Door });

            // HUD + 모드 전환 UI (패널을 먼저 만들어 힌트 텍스트가 패널 위에 그려지게 한다)
            ActionHudPresenter hud = CreateHud(uiRoot);
            GameObject hudCanvas = hud.gameObject;
            GameObject cardModePanel = CreateCardModePanel(hudCanvas, out CardBattleHudPresenter cardHud);
            TMP_Text hintText = CreateHudText(hudCanvas, "ModeHintText", new Vector2(0.5f, 0f), new Vector2(0f, 60f), TextAlignmentOptions.Bottom, "");

            // 전투 조립자
            GameObject battleControllerGo = CreateChild(systemsRoot, "ActionBattleController");
            var battleController = battleControllerGo.AddComponent<ActionBattleController>();
            SetPrivateField(battleController, "_player", playerController);
            SetPrivateField(battleController, "_rooms", new[] { room2, room3, room4 });
            SetPrivateField(battleController, "_weaponData", weaponData);
            SetPrivateField(battleController, "_playerProjectilePool", playerPool);
            SetPrivateField(battleController, "_enemyProjectilePool", enemyPool);
            SetPrivateField(battleController, "_hud", hud);

            // 시간 배율 + 모드 전환
            GameObject timeScaleGo = CreateChild(systemsRoot, "TimeScaleController");
            var timeScale = timeScaleGo.AddComponent<TimeScaleController>();

            GameObject modeControllerGo = CreateChild(systemsRoot, "BattleModeController");
            var modeController = modeControllerGo.AddComponent<BattleModeController>();
            BasicAttackCardCatalog basicAttackCatalog =
                AssetDatabase.LoadAssetAtPath<BasicAttackCardCatalog>(
                    WeaponBasicAttackContentBuilder.CatalogPath);
            SetPrivateField(modeController, "_battle", battleController);
            SetPrivateField(modeController, "_player", playerController);
            SetPrivateField(modeController, "_cameraController", cameraController);
            SetPrivateField(modeController, "_inputActions", inputAsset);
            SetPrivateField(modeController, "_timeScale", timeScale);
            SetPrivateField(modeController, "_cardModePanel", cardModePanel);
            SetPrivateField(
                modeController,
                "_basicAttackCardCatalog",
                basicAttackCatalog);
            SetPrivateField(modeController, "_hintText", hintText);
            // 개발용 씬은 대기 5초 — 실제 규칙 20초는 통합 씬에서 사용 (COMBAT_RULES 16)
            SetPrivateField(modeController, "_actionSecondsBeforeCardMode", 5f);

            // 카드 대결 세션 (MODE-005 배선)
            CardData[] starterDeck = BuildDeckComposition();
            SetPrivateField(modeController, "_starterDeck", starterDeck);
            GameObject cardDuelGo = CreateChild(systemsRoot, "CardDuelRunner");
            var cardDuel = cardDuelGo.AddComponent<CardDuelRunner>();
            SetPrivateField(cardDuel, "_hud", cardHud);
            SetPrivateField(cardDuel, "_deckComposition", starterDeck);
            SetPrivateField(modeController, "_cardDuel", cardDuel);

            // 방 클리어 보상 흐름 (M7 배선)
            var rewardTable = AssetDatabase.LoadAssetAtPath<RewardTableData>(RewardTableAssetPath);
            if (rewardTable == null)
            {
                Debug.LogError("[DevActionEnemySceneSetup] 보상 테이블이 없습니다 — 메뉴 1을 먼저 실행하세요.");
                return;
            }

            RewardPanelPresenter rewardPanel = CreateRewardPanel(hudCanvas);
            RewardChest rewardChest = CreateRewardChest(worldRoot);
            GameObject rewardFlowGo = CreateChild(systemsRoot, "RewardFlowController");
            var rewardFlow = rewardFlowGo.AddComponent<RewardFlowController>();
            SetPrivateField(rewardFlow, "_battle", battleController);
            SetPrivateField(rewardFlow, "_cardDuel", cardDuel);
            SetPrivateField(rewardFlow, "_timeScale", timeScale);
            SetPrivateField(rewardFlow, "_inputActions", inputAsset);
            SetPrivateField(rewardFlow, "_rewardTable", rewardTable);
            SetPrivateField(rewardFlow, "_panel", rewardPanel);
            SetPrivateField(rewardFlow, "_chest", rewardChest);

            // 게임 오버 흐름: 사망 → 연출 대기 → 패널 → 다시하기(런 초기화·씬 재로드) / 메인 메뉴(미구현)
            GameOverPanelPresenter gameOverPanel = CreateGameOverPanel(hudCanvas);
            GameObject gameOverFlowGo = CreateChild(systemsRoot, "GameOverFlowController");
            var gameOverFlow = gameOverFlowGo.AddComponent<GameOverFlowController>();
            SetPrivateField(gameOverFlow, "_battle", battleController);
            SetPrivateField(gameOverFlow, "_timeScale", timeScale);
            SetPrivateField(gameOverFlow, "_panel", gameOverPanel);

            // 다음 층 포탈 — 보스 방(Room4) 클리어 시 개방 (GAME_STATE_FLOW 22: NextFloor)
            FloorPortal portal = CreateFloorPortal(worldRoot, new Vector2(142f, 0f), room4, cardDuel, battleController);

            // The base composition deliberately keeps simple collision renderers.
            // Reapply the environment/player decorators before saving so regeneration
            // cannot expose those placeholders or discard character visuals.
            DevelopmentSceneVisualSetup.ApplyToActiveScene();

            // 적 픽셀아트는 씬 인스턴스에 장착한다 — 대상 적이 없으면 데모 리그를
            // 만들어버리므로 반드시 스폰 지점 전환(아래) 전에 실행한다.
            GolemVisualSceneSetup.Attach();
            WatcherVisualSceneSetup.Attach();
            BossVisualSceneSetup.Attach();
            SentinelStatueVisualSceneSetup.Attach();
            FlameWispVisualSceneSetup.Attach();

            // 미리 배치 방식 제거: 장식이 끝난 적 인스턴스를 타입별 프리팹으로 저장하고
            // 같은 위치의 스폰 지점으로 대체한다 — 방의 모든 적은 Room.Activate 때 소환된다.
            var prefabCache = new Dictionary<EnemyData, EnemyController>();
            EnemySpawnPoint[] room2Spawns = ConvertEnemiesToSpawnPoints(
                room2Go, new[] { enemyA, enemyB, enemyT }, prefabCache);
            EnemySpawnPoint[] room3Spawns = ConvertEnemiesToSpawnPoints(
                room3Go, new[] { enemyS, enemyW1, enemyW2 }, prefabCache);
            EnemySpawnPoint[] room4Spawns = ConvertEnemiesToSpawnPoints(
                room4Go, new[] { enemyC, enemyS2 }, prefabCache);
            SetPrivateField(room2, "_spawnPoints", room2Spawns);
            SetPrivateField(room3, "_spawnPoints", room3Spawns);
            SetPrivateField(room4, "_spawnPoints", room4Spawns);

            EnsureFolder("Assets/Scenes/Development");
            EditorSceneManager.SaveScene(scene, ScenePath);

            bool wiringValid = VerifyWiring(playerController, room2, battleController, playerPool, enemyPool, cameraController)
                & CheckSpawnPoints(room2Spawns)
                & CheckSpawnPoints(room3Spawns)
                & CheckSpawnPoints(room4Spawns)
                & CheckField(room3, "_spawnPoints")
                & CheckField(room3, "_doors")
                & CheckField(room4, "_spawnPoints")
                & CheckField(room4, "_doors")
                & CheckField(modeController, "_battle")
                & CheckField(modeController, "_inputActions")
                & CheckField(modeController, "_timeScale")
                & CheckField(modeController, "_cardModePanel")
                & CheckField(modeController, "_hintText")
                & CheckField(modeController, "_cardDuel")
                & CheckField(modeController, "_basicAttackCardCatalog")
                & CheckField(modeController, "_starterDeck")
                & CheckField(cardDuel, "_hud")
                & CheckField(cardDuel, "_deckComposition")
                & CheckField(cardHud, "handPresenter")
                & CheckField(cardHud, "endTurnButton")
                & CheckField(rewardFlow, "_battle")
                & CheckField(rewardFlow, "_cardDuel")
                & CheckField(rewardFlow, "_timeScale")
                & CheckField(rewardFlow, "_inputActions")
                & CheckField(rewardFlow, "_rewardTable")
                & CheckField(rewardFlow, "_panel")
                & CheckField(rewardFlow, "_chest")
                & CheckField(rewardPanel, "_slots")
                & CheckField(rewardPanel, "_skipButton")
                & CheckField(gameOverFlow, "_battle")
                & CheckField(gameOverFlow, "_timeScale")
                & CheckField(gameOverFlow, "_panel")
                & CheckField(gameOverPanel, "_canvasGroup")
                & CheckField(gameOverPanel, "_restartButton")
                & CheckField(gameOverPanel, "_mainMenuButton")
                & CheckField(portal, "_bossRoom")
                & CheckField(portal, "_cardDuel")
                & CheckField(portal, "_battle");
            if (wiringValid)
            {
                Debug.Log($"[DevActionEnemySceneSetup] {ScenePath} 생성 완료 — Play로 검증하세요 (5초 후 TAB → 적 클릭 → 카드 전투 → 3턴 후 TAB 복귀)");
            }
            else
            {
                Debug.LogError("[DevActionEnemySceneSetup] 참조 연결 검증 실패 — 위 오류를 확인하세요.");
            }
        }

        /// <summary>
        /// 보상 상자: 방 클리어 시 방 중앙에 등장하는 트리거 (RewardChest가 스프라이트·콜라이더를
        /// 등장 전까지 꺼 둔다). 위치는 RewardFlowController가 클리어된 방 중앙으로 매번 옮긴다.
        /// </summary>
        internal static RewardChest CreateRewardChest(GameObject worldRoot)
        {
            GameObject chestGo = CreateChild(worldRoot, "RewardChest");
            chestGo.transform.position = Vector3.zero;   // 등장 시 방 중앙으로 이동

            var renderer = chestGo.AddComponent<SpriteRenderer>();
            var chestSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RewardChestSpritePath);
            if (chestSprite != null)
            {
                renderer.sprite = chestSprite;   // 32px @ PPU 20 = 월드 1.6유닛
            }
            else
            {
                // 픽셀아트 미생성 환경 대비 — Tools/PixelArt/make_reward_chest.py 실행을 권장
                Debug.LogWarning($"[DevActionEnemySceneSetup] {RewardChestSpritePath} 없음 — 임시 원형 스프라이트로 대체");
                renderer.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
                renderer.color = new Color(0.95f, 0.78f, 0.25f);   // 황금색 — 보상 상자
                chestGo.transform.localScale = new Vector3(3f, 3f, 1f);
            }

            renderer.sortingOrder = 1;

            var trigger = chestGo.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = chestSprite != null ? 1.1f : 0.37f;   // 월드 반경 ~1.1 — 근처만 가도 개봉

            return chestGo.AddComponent<RewardChest>();
        }

        /// <summary>
        /// 다음 층 포탈: 보스 방 클리어 시 열리는 트리거 (FloorPortal이 스프라이트·콜라이더를 개방 전까지 꺼 둔다).
        /// 스프라이트와 콜라이더는 FloorPortal의 RequireComponent 구조상 같은 오브젝트에 둔다.
        /// </summary>
        private static FloorPortal CreateFloorPortal(GameObject worldRoot, Vector2 position, Room bossRoom, CardDuelRunner cardDuel, ActionBattleController battleController)
        {
            GameObject portalGo = CreateChild(worldRoot, "FloorPortal");
            portalGo.transform.position = position;
            portalGo.transform.localScale = new Vector3(4f, 4f, 1f);

            var renderer = portalGo.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            renderer.color = new Color(0.35f, 0.9f, 1f);
            renderer.sortingOrder = 1;

            var trigger = portalGo.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 0.25f;   // 스케일 4 적용 시 월드 반경 ~1

            var portal = portalGo.AddComponent<FloorPortal>();
            SetPrivateField(portal, "_bossRoom", bossRoom);
            SetPrivateField(portal, "_cardDuel", cardDuel);
            SetPrivateField(portal, "_battle", battleController);
            return portal;
        }

        /// <summary>방 4개 + 구분벽 + 문 지형을 만들고 각 전투방의 문 오브젝트를 반환한다 (문은 열린 상태로 시작).</summary>
        private static GameObject CreateDungeonGeometry(GameObject worldRoot, out GameObject room3Door, out GameObject room4Door)
        {
            var floorColor = new Color(0.13f, 0.14f, 0.18f);
            var wallColor = new Color(0.35f, 0.37f, 0.45f);
            var doorColor = new Color(0.75f, 0.45f, 0.25f);
            float wallY = RoomHalfHeight + WallThickness / 2f;   // 12.5

            // 바닥
            CreateSpriteRect(worldRoot, "Floor_Room1", new Vector2(0f, 0f), new Vector2(42f, 25f), floorColor, sortingOrder: -10);
            CreateSpriteRect(worldRoot, "Floor_Room2", new Vector2(42f, 0f), new Vector2(41f, 25f), floorColor, sortingOrder: -10);
            CreateSpriteRect(worldRoot, "Floor_Room3", new Vector2(84f, 0f), new Vector2(41f, 25f), floorColor, sortingOrder: -10);
            CreateSpriteRect(worldRoot, "Floor_Room4", new Vector2(126f, 0f), new Vector2(41f, 25f), floorColor, sortingOrder: -10);

            // 외곽 벽 (x -21.5 ~ 147.5)
            GameObject wallsRoot = CreateChild(worldRoot, "WallsRoot");
            CreateWall(wallsRoot, "Wall_Top", new Vector2(63f, wallY), new Vector2(169f, WallThickness), wallColor);
            CreateWall(wallsRoot, "Wall_Bottom", new Vector2(63f, -wallY), new Vector2(169f, WallThickness), wallColor);
            CreateWall(wallsRoot, "Wall_Left", new Vector2(-20.5f, 0f), new Vector2(WallThickness, 26f), wallColor);
            CreateWall(wallsRoot, "Wall_Right", new Vector2(146.5f, 0f), new Vector2(WallThickness, 26f), wallColor);

            // 방 구분벽 1 (x=21, 중앙 y±2.1 통로)
            CreateWall(wallsRoot, "Divider_Upper", new Vector2(21f, 7.3f), new Vector2(WallThickness, 10.4f), wallColor);
            CreateWall(wallsRoot, "Divider_Lower", new Vector2(21f, -7.3f), new Vector2(WallThickness, 10.4f), wallColor);

            // 방 구분벽 2 (x=63, 중앙 y±2.1 통로)
            CreateWall(wallsRoot, "Divider2_Upper", new Vector2(63f, 7.3f), new Vector2(WallThickness, 10.4f), wallColor);
            CreateWall(wallsRoot, "Divider2_Lower", new Vector2(63f, -7.3f), new Vector2(WallThickness, 10.4f), wallColor);

            // 방 구분벽 3 (x=105, 중앙 y±2.1 통로)
            CreateWall(wallsRoot, "Divider3_Upper", new Vector2(105f, 7.3f), new Vector2(WallThickness, 10.4f), wallColor);
            CreateWall(wallsRoot, "Divider3_Lower", new Vector2(105f, -7.3f), new Vector2(WallThickness, 10.4f), wallColor);

            // 문 — 각 방이 잠길 때 활성화된다
            GameObject door = CreateWall(wallsRoot, "Door_Room2", new Vector2(21f, 0f), new Vector2(WallThickness, 4.2f), doorColor);
            door.SetActive(false);
            room3Door = CreateWall(wallsRoot, "Door_Room3", new Vector2(63f, 0f), new Vector2(WallThickness, 4.2f), doorColor);
            room3Door.SetActive(false);
            room4Door = CreateWall(wallsRoot, "Door_Room4", new Vector2(105f, 0f), new Vector2(WallThickness, 4.2f), doorColor);
            room4Door.SetActive(false);
            return door;
        }

        /// <summary>
        /// 낙하 구멍: 트리거 + HazardPit. 단색 자리표시 렌더러는 타일맵 셋업이
        /// 허공 타일로 교체하며 끈다. 크기는 대시로 건너뛸 수 있게 최소 축 2를 유지한다.
        /// </summary>
        private static void CreatePit(GameObject parent, string name, Vector2 center, Vector2 size)
        {
            var voidColor = new Color(0.04f, 0.04f, 0.06f);
            GameObject pit = CreateSpriteRect(parent, name, center, size, voidColor, sortingOrder: -9);
            var trigger = pit.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            // The transform scales the sprite to its requested world size, so the
            // collider must retain the sprite's local size to match that world size.
            trigger.size = pit.GetComponent<SpriteRenderer>().sprite.bounds.size;
            pit.AddComponent<HazardPit>();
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

        private static EnemyController CreateEnemy(GameObject parent, string name, Vector2 position, EnemyData data, Color color)
        {
            GameObject enemy = CreateChild(parent, name);
            enemy.transform.position = position;

            // 이동형 적만 물리 이동용 Rigidbody2D — 포탑형은 밀리지 않게 콜라이더만 둔다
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

        /// <summary>
        /// 장식이 끝난 적 인스턴스들을 타입별 프리팹으로 저장한 뒤 같은 위치의 스폰 지점으로
        /// 대체한다. 같은 EnemyData를 쓰는 인스턴스는 첫 번째 것 하나만 프리팹으로 저장해 공유한다.
        /// 프리팹은 재생성 때마다 덮어써 최신 비주얼을 반영한다.
        /// </summary>
        private static EnemySpawnPoint[] ConvertEnemiesToSpawnPoints(
            GameObject roomGo, EnemyController[] enemies, Dictionary<EnemyData, EnemyController> prefabCache)
        {
            var spawnPoints = new EnemySpawnPoint[enemies.Length];
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyController enemy = enemies[i];
                string sourceName = enemy.name;
                EnemyData data = enemy.Data;
                if (!prefabCache.TryGetValue(data, out EnemyController prefab))
                {
                    EnsureFolder("Assets/Prefabs/Enemies");
                    // 프리팹 이름은 인스턴스명("Enemy_Normal1_A")이 아니라 데이터 에셋명으로 맞춘다
                    enemy.gameObject.name = data.name;
                    GameObject prefabGo = PrefabUtility.SaveAsPrefabAsset(
                        enemy.gameObject, $"Assets/Prefabs/Enemies/{data.name}.prefab");
                    prefab = prefabGo.GetComponent<EnemyController>();
                    prefabCache.Add(data, prefab);
                }

                GameObject go = CreateChild(roomGo, $"Spawn_{sourceName}");
                go.transform.position = enemy.transform.position;
                var spawnPoint = go.AddComponent<EnemySpawnPoint>();
                SetPrivateField(spawnPoint, "_enemyPrefab", prefab);
                spawnPoints[i] = spawnPoint;
                Object.DestroyImmediate(enemy.gameObject);
            }

            return spawnPoints;
        }

        private static bool CheckSpawnPoints(EnemySpawnPoint[] spawnPoints)
        {
            bool valid = true;
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                valid &= CheckField(spawnPoints[i], "_enemyPrefab");
            }

            return valid;
        }

        private static bool VerifyWiring(
            PlayerActionController player, Room room, ActionBattleController battle,
            ProjectilePool playerPool, ProjectilePool enemyPool, ActionCameraController cameraController)
        {
            bool valid = true;
            valid &= CheckField(player, "_inputActions");
            valid &= CheckField(cameraController, "_player");
            valid &= CheckField(room, "_spawnPoints");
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
            collider.radius = 0.2f;
            collider.isTrigger = true;
            AddSprite(temp, color, 0.5f);
            temp.AddComponent<Projectile>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
            Object.DestroyImmediate(temp);
            return prefab.GetComponent<Projectile>();
        }

        internal static ProjectilePool CreatePool(GameObject parent, string name, Projectile prefab, int initialSize, int maxSize)
        {
            GameObject go = CreateChild(parent, name);
            var pool = go.AddComponent<ProjectilePool>();
            SetPrivateField(pool, "_prefab", prefab);
            SetPrivateField(pool, "_initialSize", initialSize);
            SetPrivateField(pool, "_maxSize", maxSize);
            return pool;
        }

        internal static ActionHudPresenter CreateHud(GameObject uiRoot)
        {
            // UI 클릭(카드·버튼)에 필수 — 없으면 모든 UI 입력이 무시된다
            GameObject eventSystemGo = CreateChild(uiRoot, "EventSystem");
            eventSystemGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystemGo.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

            GameObject canvasGo = CreateChild(uiRoot, "ActionHUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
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

        /// <summary>
        /// 카드 모드 UI: 어두운 배경 + 카드 전투 HUD (CardBattleHudPresenter, 이서영 님 CARD-008 구성 재사용).
        /// 카드 상태 텍스트는 CardBattleHudPresenter가 레거시 Text를 요구하므로 레거시 UI로 만든다.
        /// </summary>
        private static GameObject CreateCardModePanel(GameObject canvasGo, out CardBattleHudPresenter cardHud)
        {
            GameObject panel = CreateChild(canvasGo, "CardModePanel");
            var image = panel.AddComponent<Image>();
            image.color = new Color(0.05f, 0.05f, 0.12f, 0.92f);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TMP_Text title = CreateHudText(panel, "CardModeTitle", new Vector2(0.5f, 1f), new Vector2(0f, -24f), TextAlignmentOptions.Top,
                "카드 모드 — TAB: 액션 복귀 (3턴 완료 + 에너지 3)");
            title.rectTransform.sizeDelta = new Vector2(1000f, 40f);
            title.fontSize = 26f;

            // 카드 상태 텍스트 (좌상단 묶음)
            Text phaseText = CreateLegacyText(panel.transform, "PhaseText", new Vector2(-560f, 300f), new Vector2(460f, 30f), TextAnchor.MiddleLeft, "-");
            Text turnsText = CreateLegacyText(panel.transform, "TurnsText", new Vector2(-560f, 268f), new Vector2(460f, 30f), TextAnchor.MiddleLeft, "-");
            Text energyText = CreateLegacyText(panel.transform, "EnergyText", new Vector2(-560f, 236f), new Vector2(460f, 30f), TextAnchor.MiddleLeft, "-");
            Text pileText = CreateLegacyText(panel.transform, "PileText", new Vector2(-560f, 204f), new Vector2(460f, 30f), TextAnchor.MiddleLeft, "-");

            // 적 의도(상단 중앙)와 결과(그 아래)
            Text intentText = CreateLegacyText(panel.transform, "IntentText", new Vector2(0f, 270f), new Vector2(900f, 36f), TextAnchor.MiddleCenter, "-");
            intentText.fontSize = 24;
            Text resultText = CreateLegacyText(panel.transform, "ResultText", new Vector2(0f, 226f), new Vector2(1100f, 32f), TextAnchor.MiddleCenter, "");

            // 턴 버튼 (우측)
            Button endTurnButton = CreateLegacyButton(panel.transform, "턴 종료", new Vector2(540f, -40f));
            Button completeEnemyTurnButton = CreateLegacyButton(panel.transform, "적 행동 진행", new Vector2(540f, -104f));

            // 손패 (하단) — 저장소의 CardView 프리팹 재사용
            Text emptyHandText = CreateLegacyText(panel.transform, "EmptyHandText", new Vector2(0f, -230f), new Vector2(400f, 30f), TextAnchor.MiddleCenter, "손패 없음");
            CardHandPresenter handPresenter = CreateCardHand(panel.transform, emptyHandText, new Vector2(0f, -230f));

            // HUD 조율자
            GameObject hudGo = CreateChild(panel, "CardBattleHudPresenter");
            cardHud = hudGo.AddComponent<CardBattleHudPresenter>();
            SetPrivateField(cardHud, "handPresenter", handPresenter);
            SetPrivateField(cardHud, "energyText", energyText);
            SetPrivateField(cardHud, "pileText", pileText);
            SetPrivateField(cardHud, "phaseText", phaseText);
            SetPrivateField(cardHud, "completedTurnsText", turnsText);
            SetPrivateField(cardHud, "intentText", intentText);
            SetPrivateField(cardHud, "resultText", resultText);
            SetPrivateField(cardHud, "endTurnButton", endTurnButton);
            SetPrivateField(cardHud, "completeEnemyTurnButton", completeEnemyTurnButton);

            panel.SetActive(false);
            return panel;
        }

        /// <summary>
        /// 방 클리어 보상 선택 패널 (CONTENT_DATA 9.1): 후보 슬롯 3 + 건너뛰기 버튼.
        /// 슬롯 텍스트는 RewardSlotView가 CardView 관례를 따라 레거시 Text를 요구한다.
        /// </summary>
        internal static RewardPanelPresenter CreateRewardPanel(GameObject canvasGo)
        {
            GameObject panel = CreateChild(canvasGo, "RewardPanel");
            var image = panel.AddComponent<Image>();
            image.color = new Color(0.05f, 0.08f, 0.06f, 0.92f);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TMP_Text title = CreateHudText(panel, "RewardTitle", new Vector2(0.5f, 1f), new Vector2(0f, -24f), TextAlignmentOptions.Top,
                "방 클리어 보상 — 하나를 선택하거나 건너뛰세요 (카드 75% / 총 25%)");
            title.rectTransform.sizeDelta = new Vector2(1000f, 40f);
            title.fontSize = 26f;

            var slots = new RewardSlotView[3];
            slots[0] = CreateRewardSlot(panel.transform, "RewardSlot_0", new Vector2(-280f, 20f));
            slots[1] = CreateRewardSlot(panel.transform, "RewardSlot_1", new Vector2(0f, 20f));
            slots[2] = CreateRewardSlot(panel.transform, "RewardSlot_2", new Vector2(280f, 20f));

            Button skipButton = CreateLegacyButton(panel.transform, "건너뛰기", new Vector2(0f, -240f));

            var presenter = panel.AddComponent<RewardPanelPresenter>();
            SetPrivateField(presenter, "_slots", slots);
            SetPrivateField(presenter, "_skipButton", skipButton);

            panel.SetActive(false);
            return presenter;
        }

        /// <summary>게임 오버 패널: 어두운 전체 오버레이 + 타이틀 + 다시하기·메인 메뉴 버튼 (unscaled 페이드는 프레젠터 담당).</summary>
        internal static GameOverPanelPresenter CreateGameOverPanel(GameObject canvasGo)
        {
            GameObject panel = CreateChild(canvasGo, "GameOverPanel");
            var image = panel.AddComponent<Image>();
            image.color = new Color(0.06f, 0.02f, 0.03f, 0.95f);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var canvasGroup = panel.AddComponent<CanvasGroup>();

            TMP_Text title = CreateHudText(panel, "GameOverTitle", new Vector2(0.5f, 0.5f), new Vector2(0f, 130f), TextAlignmentOptions.Center, "게임 오버");
            title.rectTransform.sizeDelta = new Vector2(800f, 90f);
            title.fontSize = 64f;
            title.color = new Color(0.85f, 0.27f, 0.27f, 1f);

            TMP_Text subtitle = CreateHudText(panel, "GameOverSubtitle", new Vector2(0.5f, 0.5f), new Vector2(0f, 66f), TextAlignmentOptions.Center, "이번 런이 끝났습니다");
            subtitle.rectTransform.sizeDelta = new Vector2(800f, 40f);
            subtitle.fontSize = 24f;
            subtitle.color = new Color(0.75f, 0.72f, 0.70f, 1f);

            Button restartButton = CreateLegacyButton(panel.transform, "다시하기", new Vector2(0f, -30f));
            Button mainMenuButton = CreateLegacyButton(panel.transform, "메인 메뉴", new Vector2(0f, -100f));

            var presenter = panel.AddComponent<GameOverPanelPresenter>();
            SetPrivateField(presenter, "_canvasGroup", canvasGroup);
            SetPrivateField(presenter, "_restartButton", restartButton);
            SetPrivateField(presenter, "_mainMenuButton", mainMenuButton);

            panel.SetActive(false);
            return presenter;
        }

        /// <summary>보상 슬롯 1개: 선택 버튼(배경) + 아트워크 + 비용·이름·설명·타입 텍스트 (CardView 프리팹 레이아웃 준용).</summary>
        internal static RewardSlotView CreateRewardSlot(Transform parent, string name, Vector2 anchoredPosition)
        {
            var slotGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            slotGo.transform.SetParent(parent, false);
            var rect = slotGo.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(240f, 340f);

            var background = slotGo.GetComponent<Image>();
            background.color = new Color(0.13f, 0.17f, 0.24f, 1f);
            var button = slotGo.GetComponent<Button>();
            button.targetGraphic = background;

            var artworkGo = new GameObject("Artwork", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            artworkGo.transform.SetParent(slotGo.transform, false);
            var artworkRect = artworkGo.GetComponent<RectTransform>();
            artworkRect.anchoredPosition = new Vector2(0f, 80f);
            artworkRect.sizeDelta = new Vector2(200f, 130f);
            var artwork = artworkGo.GetComponent<Image>();
            artwork.raycastTarget = false;
            artwork.enabled = false;

            Text costText = CreateLegacyText(slotGo.transform, "CostText", new Vector2(-95f, 150f), new Vector2(50f, 30f), TextAnchor.MiddleLeft, "");
            Text nameText = CreateLegacyText(slotGo.transform, "NameText", new Vector2(0f, -10f), new Vector2(220f, 32f), TextAnchor.MiddleCenter, "");
            Text descriptionText = CreateLegacyText(slotGo.transform, "DescriptionText", new Vector2(0f, -70f), new Vector2(220f, 80f), TextAnchor.UpperCenter, "");
            Text typeText = CreateLegacyText(slotGo.transform, "TypeText", new Vector2(0f, -140f), new Vector2(220f, 28f), TextAnchor.MiddleCenter, "");
            costText.raycastTarget = false;
            nameText.raycastTarget = false;
            descriptionText.raycastTarget = false;
            typeText.raycastTarget = false;

            var view = slotGo.AddComponent<RewardSlotView>();
            SetPrivateField(view, "_selectButton", button);
            SetPrivateField(view, "_artworkImage", artwork);
            SetPrivateField(view, "_costText", costText);
            SetPrivateField(view, "_nameText", nameText);
            SetPrivateField(view, "_descriptionText", descriptionText);
            SetPrivateField(view, "_typeText", typeText);
            return view;
        }

        /// <summary>영구 덱 12장: 기본 공격 슬롯 4 · 방어 4 · 드로우 2 · 둔화 2.</summary>
        private static CardData[] BuildDeckComposition()
        {
            CardData slot = WeaponBasicAttackContentBuilder.LoadCard(
                BasicAttackCardCatalog.SlotCardId);
            CardData defense =
                WeaponBasicAttackContentBuilder.LoadCard("card.basic_defense");
            CardData draw =
                WeaponBasicAttackContentBuilder.LoadCard("card.extra_draw");
            CardData slow =
                WeaponBasicAttackContentBuilder.LoadCard("card.slow");

            if (slot == null || defense == null || draw == null || slow == null)
            {
                Debug.LogError("[DevActionEnemySceneSetup] 카드 에셋이 없습니다 — 메뉴 1을 먼저 실행하세요.");
                return new CardData[0];
            }

            return new[]
            {
                slot, slot, slot, slot,
                defense, defense, defense, defense,
                draw, draw,
                slow, slow
            };
        }

        private static CardHandPresenter CreateCardHand(Transform parent, Text emptyHandText, Vector2 anchoredPosition)
        {
            var cardViewPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CardViewPrefabPath);
            if (cardViewPrefab == null || cardViewPrefab.GetComponent<CardView>() == null)
            {
                Debug.LogError($"[DevActionEnemySceneSetup] {CardViewPrefabPath} 프리팹을 찾을 수 없습니다 (CARD-008 산출물 필요)");
            }

            var handGo = new GameObject("CardHand", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(CardHandPresenter));
            handGo.transform.SetParent(parent, false);
            var handRect = handGo.GetComponent<RectTransform>();
            handRect.anchoredPosition = anchoredPosition;
            handRect.sizeDelta = new Vector2(1280f, 225f);

            var background = handGo.GetComponent<Image>();
            background.color = new Color(0.11f, 0.13f, 0.20f, 0.98f);
            background.raycastTarget = false;

            var layout = handGo.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 14f;
            layout.padding = new RectOffset(24, 24, 8, 8);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var presenter = handGo.GetComponent<CardHandPresenter>();
            SetPrivateField(presenter, "cardContainer", handRect);
            SetPrivateField(presenter, "cardViewPrefab", cardViewPrefab);
            SetPrivateField(presenter, "emptyHandText", emptyHandText);
            return presenter;
        }

        private static Text CreateLegacyText(Transform parent, string name, Vector2 anchoredPosition, Vector2 size, TextAnchor alignment, string value)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 20;
            text.text = value;
            text.alignment = alignment;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static Button CreateLegacyButton(Transform parent, string caption, Vector2 anchoredPosition)
        {
            var go = new GameObject(caption.Replace(" ", string.Empty) + "Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(220f, 52f);

            var image = go.GetComponent<Image>();
            image.color = new Color(0.20f, 0.34f, 0.58f, 1f);
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;

            Text label = CreateLegacyText(go.transform, "Label", Vector2.zero, new Vector2(210f, 48f), TextAnchor.MiddleCenter, caption);
            label.raycastTarget = false;
            return button;
        }

        internal static TMP_Text CreateHudText(GameObject parent, string name, Vector2 anchor, Vector2 offset, TextAlignmentOptions alignment, string initialText)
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
