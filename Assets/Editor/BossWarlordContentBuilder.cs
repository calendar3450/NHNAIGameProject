using System.Linq;
using System.Reflection;
using Game.ActionMode;
using Game.Enemies;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// 2층 보스 '기관 군신상'(boss.warlord) 콘텐츠를 구성한다:
    /// 탄막 패턴 3종(기관총 연사·유도 10발·봉인 탄막), 행동 3종, EnemyData, 그리고
    /// 스프라이트·레이저·봉인기가 배선된 보스 프리팹.
    /// 행동 매핑 — [0] 기관총(기본), [1] 유도탄, [2] 봉인 탄막(BossModeSealCaster가 봉인 중 강제).
    /// 봉인 탄막의 카드 모드 의도는 3뎀 × 17타 = 51뎀으로 '봉인 중 50뎀 이상' 조건을 만족한다.
    /// 멱등 — 재실행 시 값과 프리팹 배선을 갱신한다 (프리팹 GUID 유지).
    /// </summary>
    public static class BossWarlordContentBuilder
    {
        private const string PatternDir = "Assets/ScriptableObjects/BulletPatterns";
        private const string ActionDir = "Assets/ScriptableObjects/EnemyActions";
        private const string EnemyDir = "Assets/ScriptableObjects/Enemies";
        private const string PrefabDir = "Assets/Prefabs/Enemies";
        private const string PrefabPath = PrefabDir + "/BossWarlord.prefab";
        private const string IdleSheetPath = "Assets/Art/Sprites/Enemies/boss_warlord_idle_sheet.png";
        private const string FireSheetPath = "Assets/Art/Sprites/Enemies/boss_warlord_fire_sheet.png";
        private const string ShadowSpritePath = "Assets/Art/Sprites/Soldier/shadow_blob.png";

        /// <summary>봉인 중 강제되는 ActionList 인덱스 — BossModeSealCaster 기본값과 일치해야 한다.</summary>
        private const int SealedActionIndex = 2;

        // 32x32 시트 기준 배치 — BossVisualSceneSetup(boss_idol)과 같은 규약
        private static readonly Vector3 BodyLocalPosition = new Vector3(0f, -0.95f, 0f);
        private static readonly Vector3 FirePointLocalPosition = new Vector3(0f, 0.125f, 0f);

        [MenuItem("Game/Setup/14. Build Boss Warlord Content", false, 1014)]
        public static void Build()
        {
            BulletPatternData machineGunPattern = BuildMachineGunPattern();
            BulletPatternData homingPattern = BuildHomingVolleyPattern();
            BulletPatternData barragePattern = BuildSealBarragePattern();

            EnemyActionData machineGunAction = BuildAction(
                ActionDir + "/EnemyAction_WarlordMachineGun.asset",
                "enemy.warlord.machine_gun",
                damagePerHit: 2,
                hitCount: 6,
                machineGunPattern);
            EnemyActionData homingAction = BuildAction(
                ActionDir + "/EnemyAction_WarlordHomingVolley.asset",
                "enemy.warlord.homing_volley",
                damagePerHit: 4,
                hitCount: 3,
                homingPattern);
            // 카드 모드 의도 총 피해 = DamagePerHit × HitCount = 3 × 17 = 51 ≥ 50 (봉인 스펙)
            EnemyActionData barrageAction = BuildAction(
                ActionDir + "/EnemyAction_WarlordSealBarrage.asset",
                "enemy.warlord.seal_barrage",
                damagePerHit: 3,
                hitCount: 17,
                barragePattern);

            EnemyData bossData = LoadOrCreate<EnemyData>(EnemyDir + "/Enemy_BossWarlord.asset");
            bossData.Id = "boss.warlord";
            bossData.DisplayName = "기관 군신상";
            bossData.MaxHealth = 300;
            bossData.MoveSpeed = 1.2f;
            bossData.MovePattern = MovePatternType.Chase;
            // 순서 고정: [2]가 봉인 탄막이어야 BossModeSealCaster의 봉인 액션 인덱스와 맞는다
            bossData.ActionList = new[] { machineGunAction, homingAction, barrageAction };
            EditorUtility.SetDirty(bossData);

            AssetDatabase.SaveAssets();

            if (!BuildPrefab(bossData))
            {
                return;
            }

            AssetDatabase.SaveAssets();
            Debug.Log(
                "[BossWarlordContentBuilder] 기관 군신상 콘텐츠 준비 완료 — "
                + $"패턴 3종, 행동 3종(봉인 탄막 3×17=51뎀, 인덱스 {SealedActionIndex}), "
                + $"Enemy_BossWarlord(HP 300, Chase), {PrefabPath}");
        }

        /// <summary>기본 공격: 기관총식 조준 연사 (12연발, 발사 간격 0.08초).</summary>
        private static BulletPatternData BuildMachineGunPattern()
        {
            BulletPatternData pattern = LoadOrCreate<BulletPatternData>(
                PatternDir + "/Pattern_WarlordMachineGun.asset");
            pattern.Id = "pattern.warlord.machine_gun";
            pattern.Shape = BulletPatternShape.Aimed;
            pattern.BulletsPerShot = 1;
            pattern.ShotsPerBurstOverride = 12;
            pattern.ActionIntervalSeconds = 3.5f;
            pattern.IntraShotIntervalSeconds = 0.08f;
            pattern.ProjectileSpeed = 9f;
            pattern.StartSpeedMultiplier = 1f;
            pattern.AccelerationSecondsToFull = 0f;
            pattern.HomingTurnRateDegreesPerSecond = 0f;
            pattern.HomingDurationSeconds = 0f;
            pattern.ProjectileLifetimeSecondsOverride = 0f;
            EditorUtility.SetDirty(pattern);
            return pattern;
        }

        /// <summary>유도탄: 순차 10발, 2.5초간 유도 후 직선, 수명 4초 뒤 삭제.</summary>
        private static BulletPatternData BuildHomingVolleyPattern()
        {
            BulletPatternData pattern = LoadOrCreate<BulletPatternData>(
                PatternDir + "/Pattern_WarlordHomingVolley.asset");
            pattern.Id = "pattern.warlord.homing_volley";
            pattern.Shape = BulletPatternShape.Fan;   // 1발 Fan = 조준 단발 — 순차 10연발이 유도와 잘 읽힌다
            pattern.BulletsPerShot = 1;
            pattern.SpreadAngleDegrees = 0f;
            pattern.ShotsPerBurstOverride = 10;
            pattern.ActionIntervalSeconds = 8f;
            pattern.IntraShotIntervalSeconds = 0.12f;
            pattern.ProjectileSpeed = 5f;
            pattern.StartSpeedMultiplier = 1f;
            pattern.AccelerationSecondsToFull = 0f;
            pattern.HomingTurnRateDegreesPerSecond = 140f;
            pattern.HomingDurationSeconds = 2.5f;
            pattern.ProjectileLifetimeSecondsOverride = 4f;
            EditorUtility.SetDirty(pattern);
            return pattern;
        }

        /// <summary>봉인 중 고밀도 탄막: 18방향 링 × 3연발.</summary>
        private static BulletPatternData BuildSealBarragePattern()
        {
            BulletPatternData pattern = LoadOrCreate<BulletPatternData>(
                PatternDir + "/Pattern_WarlordSealBarrage.asset");
            pattern.Id = "pattern.warlord.seal_barrage";
            pattern.Shape = BulletPatternShape.Ring;
            pattern.BulletsPerShot = 18;
            pattern.ShotsPerBurstOverride = 3;
            pattern.ActionIntervalSeconds = 3f;
            pattern.IntraShotIntervalSeconds = 0.5f;
            pattern.ProjectileSpeed = 6.5f;
            pattern.StartSpeedMultiplier = 1f;
            pattern.AccelerationSecondsToFull = 0f;
            pattern.HomingTurnRateDegreesPerSecond = 0f;
            pattern.HomingDurationSeconds = 0f;
            pattern.ProjectileLifetimeSecondsOverride = 0f;
            EditorUtility.SetDirty(pattern);
            return pattern;
        }

        private static EnemyActionData BuildAction(
            string path,
            string id,
            int damagePerHit,
            int hitCount,
            BulletPatternData pattern)
        {
            EnemyActionData action = LoadOrCreate<EnemyActionData>(path);
            action.Id = id;
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = damagePerHit;
            action.HitCount = hitCount;
            action.BlockAmount = 0;
            action.SlowTurnsOnHit = 0;
            action.BulletPattern = pattern;
            action.SelectionWeight = 1f;
            EditorUtility.SetDirty(action);
            return action;
        }

        /// <summary>
        /// 보스 프리팹을 (재)생성한다: EnemyController + CombatantBinder + Rigidbody2D +
        /// CircleCollider2D + BossLaserBeam + BossModeSealCaster + BossWarlordVisual 자식 리그.
        /// 기존 프리팹이 있으면 같은 경로에 덮어써 GUID·씬 참조를 유지한다.
        /// </summary>
        private static bool BuildPrefab(EnemyData bossData)
        {
            Sprite[] idle = LoadFrames(IdleSheetPath);
            Sprite[] fire = LoadFrames(FireSheetPath);
            if (idle == null || fire == null)
            {
                return false;   // LoadFrames가 이미 오류를 보고했다
            }

            EnsureFolder(PrefabDir);

            var temp = new GameObject("BossWarlord");
            try
            {
                var body = temp.AddComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                body.freezeRotation = true;

                var collider = temp.AddComponent<CircleCollider2D>();
                collider.radius = 0.5f;

                var controller = temp.AddComponent<EnemyController>();
                temp.AddComponent<CombatantBinder>();
                temp.AddComponent<BossLaserBeam>();
                temp.AddComponent<BossModeSealCaster>();
                SetPrivateField(controller, "_data", bossData);

                Transform firePoint = BuildVisual(temp.transform, idle, fire);
                SetPrivateField(controller, "_firePoint", firePoint);

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath);
                if (prefab == null)
                {
                    Debug.LogError($"[BossWarlordContentBuilder] 프리팹 저장 실패: {PrefabPath}");
                    return false;
                }
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }

            return true;
        }

        /// <summary>비주얼 계층(Body + Shadow + FirePoint + BossWarlordVisual)을 만들고 발사점을 반환한다.</summary>
        private static Transform BuildVisual(Transform parent, Sprite[] idle, Sprite[] fire)
        {
            var root = new GameObject("BossWarlordVisual");
            root.transform.SetParent(parent, worldPositionStays: false);

            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(root.transform, worldPositionStays: false);
            bodyGo.transform.localPosition = BodyLocalPosition;
            var bodyRenderer = bodyGo.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = idle[0];

            // 발밑 그림자 — 보스 덩치에 맞게 크게, 몸통(10)보다 한 단계 아래
            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(root.transform, worldPositionStays: false);
            shadowGo.transform.localPosition = new Vector3(0f, -0.9f, 0f);
            shadowGo.transform.localScale = new Vector3(1.6f, 1.25f, 1f);
            var shadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
            shadowRenderer.sprite = LoadSingleSprite(ShadowSpritePath);
            shadowRenderer.sortingOrder = 9;

            var firePointGo = new GameObject("FirePoint");
            firePointGo.transform.SetParent(root.transform, worldPositionStays: false);
            firePointGo.transform.localPosition = FirePointLocalPosition;

            var visual = root.AddComponent<BossWarlordVisual>();
            SetPrivateField(visual, "_bodyRenderer", bodyRenderer);
            SetPrivateField(visual, "_idleFrames", idle);
            SetPrivateField(visual, "_fireFrames", fire);
            return firePointGo.transform;
        }

        private static Sprite LoadSingleSprite(string path)
        {
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] LoadFrames(string path)
        {
            AssetDatabase.ImportAsset(path);   // 슬라이스 보장 (PixelArtSpriteImporter)
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(sprite => sprite.name, System.StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (frames.Length == 0)
            {
                Debug.LogError(
                    $"[BossWarlordContentBuilder] {path} 에서 슬라이스된 스프라이트를 찾지 못했습니다 — "
                    + "Tools/PixelArt 시트 생성·임포트 후 다시 실행하세요.");
                return null;
            }

            return frames;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
            {
                return existing;
            }

            EnsureFolder(path.Substring(0, path.LastIndexOf('/')));
            var created = ScriptableObject.CreateInstance<T>();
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

        /// <summary>베이스 클래스(EnemySpriteVisual 등)에 선언된 private 필드까지 거슬러 올라가며 찾는다.</summary>
        private static void SetPrivateField(object target, string fieldName, object value)
        {
            for (System.Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                if (field != null)
                {
                    field.SetValue(target, value);
                    if (target is Object unityObject)
                    {
                        EditorUtility.SetDirty(unityObject);
                    }

                    return;
                }
            }

            Debug.LogError($"[BossWarlordContentBuilder] 필드를 찾지 못함: {fieldName}");
        }
    }
}
