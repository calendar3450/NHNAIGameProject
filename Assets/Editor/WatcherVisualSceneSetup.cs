using System.Linq;
using System.Reflection;
using Game.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// 열려 있는 씬의 이동형 일반 적(Territory·WanderChase) 전부에 부유 감시 코어 비주얼을 장착한다.
    /// 기존 Knob 자리표시자(View)는 끄고, 발사점(_firePoint)을 눈 높이에 연결한다.
    /// 보스형(Chase)은 별도 비주얼 예정이라 제외한다.
    /// 적이 없으면 원점에 독립 데모 리그를 만든다 (좌클릭으로 발사 연출 확인).
    /// 멱등 — 다시 실행하면 기존 WatcherVisual을 지우고 새로 구성한다.
    /// 주의: Dev_ActionEnemy 씬을 DevActionEnemySceneSetup으로 재생성하면 다시 실행해야 한다.
    /// </summary>
    public static class WatcherVisualSceneSetup
    {
        private const string EnemiesDir = "Assets/Art/Sprites/Enemies";
        private const string SoldierDir = "Assets/Art/Sprites/Soldier";
        private const string VisualRootName = "WatcherVisual";

        // 보스(추적 적1)는 WanderChase 패턴이라도 감시 코어 대상에서 제외한다 — 보스 비주얼 담당
        private const string BossEnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Chaser1.asset";

        // 성화 혼불은 같은 이동형이라도 전용 비주얼 담당 (FlameWispVisualSceneSetup)
        private const string WispEnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Wisp1.asset";

        // 셋업 스크립트들이 서로 만든 비주얼까지 지워 중복 장착을 막는다
        private static readonly string[] KnownVisualRootNames =
            { "GolemVisual", "WatcherVisual", "BossVisual", "SentinelVisual", "WispVisual" };

        // 몸통 피벗은 캔버스 발밑(BottomCenter). 구체 중심(캔버스 하단에서 9.5px)이
        // 적 중심 근처에 오도록 반 높이를 내린다. 하단 3px 공백이 부유 간격이 된다.
        private static readonly Vector3 BodyLocalPosition = new Vector3(0f, -0.5f, 0f);

        // 눈 슬릿 높이: 캔버스 하단 기준 9.5px(16px 중) = 0.475유닛 → 로컬 -0.025
        private static readonly Vector3 FirePointLocalPosition = new Vector3(0f, -0.025f, 0f);

        [MenuItem("Tools/Pixel Art/Attach Watcher Visual To Mobile Enemies")]
        public static void Attach()
        {
            Sprite[] idle = LoadFrames(EnemiesDir + "/watcher_core_idle_sheet.png");
            Sprite[] fire = LoadFrames(EnemiesDir + "/watcher_core_fire_sheet.png");
            if (idle == null || fire == null)
            {
                return;   // LoadFrames가 이미 오류 대화상자를 띄웠다
            }

            var bossData = AssetDatabase.LoadAssetAtPath<EnemyData>(BossEnemyAssetPath);
            var wispData = AssetDatabase.LoadAssetAtPath<EnemyData>(WispEnemyAssetPath);
            EnemyController[] mobiles = Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None)
                .Where(enemy => enemy.Data != null
                    && enemy.Data != bossData
                    && enemy.Data != wispData
                    && (enemy.Data.MovePattern == MovePatternType.Territory
                        || enemy.Data.MovePattern == MovePatternType.WanderChase))
                .ToArray();

            if (mobiles.Length == 0)
            {
                GameObject demo = BuildDemoRig(idle, fire);
                EditorSceneManager.MarkSceneDirty(demo.scene);
                EditorGUIUtility.PingObject(demo);
                Debug.Log("[WatcherVisualSceneSetup] 이동형 일반 적이 없어 데모 리그를 만들었습니다 — Play 후 좌클릭으로 발사 연출 확인", demo);
                return;
            }

            foreach (EnemyController mobile in mobiles)
            {
                AttachTo(mobile, idle, fire);
            }

            EditorSceneManager.MarkSceneDirty(mobiles[0].gameObject.scene);
            EditorGUIUtility.PingObject(mobiles[0]);
            Debug.Log($"[WatcherVisualSceneSetup] 감시 코어 비주얼 장착 완료 — 이동형 일반 적 {mobiles.Length}마리", mobiles[0]);
        }

        private static void AttachTo(EnemyController mobile, Sprite[] idle, Sprite[] fire)
        {
            // 기존 Knob 자리표시자는 렌더러만 끈다 (콜라이더·구조는 유지)
            Transform view = mobile.transform.Find("View");
            if (view != null && view.TryGetComponent(out SpriteRenderer viewRenderer))
            {
                viewRenderer.enabled = false;
            }

            foreach (string rootName in KnownVisualRootNames)
            {
                Transform existing = mobile.transform.Find(rootName);
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }
            }

            BuildVisual(mobile.transform, idle, fire, out Transform firePoint);

            // 탄환이 눈 높이에서 나가도록 발사점을 연결한다.
            SetPrivateField(mobile, "_firePoint", firePoint);
            EditorUtility.SetDirty(mobile);
        }

        /// <summary>비주얼 계층(Body + Shadow + FirePoint)을 만들고 WatcherCoreVisual을 배선한다.</summary>
        private static GameObject BuildVisual(Transform parent, Sprite[] idle, Sprite[] fire, out Transform firePoint)
        {
            var root = new GameObject(VisualRootName);
            root.transform.SetParent(parent, worldPositionStays: false);

            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, worldPositionStays: false);
            body.transform.localPosition = BodyLocalPosition;
            var bodyRenderer = body.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = idle[0];

            // 발밑 그림자 — 부유감을 위해 몸체보다 작게, 몸통(10)보다 한 단계 아래.
            var shadow = new GameObject("Shadow");
            shadow.transform.SetParent(root.transform, worldPositionStays: false);
            shadow.transform.localPosition = new Vector3(0f, -0.52f, 0f);
            shadow.transform.localScale = new Vector3(0.75f, 0.75f, 1f);
            var shadowRenderer = shadow.AddComponent<SpriteRenderer>();
            shadowRenderer.sprite = LoadSingleSprite(SoldierDir + "/shadow_blob.png");
            shadowRenderer.sortingOrder = 9;

            var firePointGo = new GameObject("FirePoint");
            firePointGo.transform.SetParent(root.transform, worldPositionStays: false);
            firePointGo.transform.localPosition = FirePointLocalPosition;
            firePoint = firePointGo.transform;

            var visual = root.AddComponent<WatcherCoreVisual>();
            SetPrivateField(visual, "_bodyRenderer", bodyRenderer);
            SetPrivateField(visual, "_idleFrames", idle);
            SetPrivateField(visual, "_fireFrames", fire);
            return root;
        }

        private static GameObject BuildDemoRig(Sprite[] idle, Sprite[] fire)
        {
            var demo = GameObject.Find("WatcherVisualDemo");
            if (demo != null)
            {
                Object.DestroyImmediate(demo);
            }

            demo = new GameObject("WatcherVisualDemo");
            EnsureCamera();
            BuildVisual(demo.transform, idle, fire, out _);
            return demo;
        }

        private static void EnsureCamera()
        {
            if (Camera.main != null)
            {
                return;
            }

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 2.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(26, 28, 44, 255);
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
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
                .OrderBy(s => s.name, System.StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (frames.Length == 0)
            {
                EditorUtility.DisplayDialog(
                    "Watcher Visual",
                    path + " 에서 슬라이스된 스프라이트를 찾지 못했습니다. 임포트 후 다시 실행해 주세요.",
                    "확인");
                return null;
            }

            return frames;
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
                    return;
                }
            }

            Debug.LogError($"[WatcherVisualSceneSetup] 필드를 찾지 못함: {fieldName}");
        }
    }
}
