using System.Linq;
using System.Reflection;
using Game.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// 열려 있는 씬의 수호 석상(Enemy_Sentinel1) 적 전부에 석상 비주얼을 장착한다.
    /// 기존 Knob 자리표시자(View)는 끄고, 발사점(_firePoint)을 문양 눈 높이에 연결한다.
    /// 같은 고정형이라도 골렘 포탑(GolemVisualSceneSetup)과는 데이터 에셋으로 구분한다.
    /// 적이 없으면 원점에 독립 데모 리그를 만든다 (좌클릭으로 발사 연출 확인).
    /// 멱등 — 다시 실행하면 기존 SentinelVisual을 지우고 새로 구성한다.
    /// 주의: Dev_ActionEnemy 씬을 DevActionEnemySceneSetup으로 재생성하면 다시 실행해야 한다.
    /// </summary>
    public static class SentinelStatueVisualSceneSetup
    {
        private const string EnemiesDir = "Assets/Art/Sprites/Enemies";
        private const string SoldierDir = "Assets/Art/Sprites/Soldier";
        private const string VisualRootName = "SentinelVisual";
        private const string SentinelEnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Sentinel1.asset";

        // 셋업 스크립트들이 서로 만든 비주얼까지 지워 중복 장착을 막는다
        private static readonly string[] KnownVisualRootNames =
            { "GolemVisual", "WatcherVisual", "BossVisual", "SentinelVisual", "WispVisual" };

        // 몸통 피벗은 캔버스 발밑(BottomCenter). 16px 몸의 중앙이 적 중심에 오도록 반 높이를 내린다.
        private static readonly Vector3 BodyLocalPosition = new Vector3(0f, -0.4f, 0f);

        // 문양 눈 높이: 발밑 기준 10.5px(16px 중) = 0.525유닛 → 로컬 0.125
        private static readonly Vector3 FirePointLocalPosition = new Vector3(0f, 0.125f, 0f);

        [MenuItem("Tools/Pixel Art/Attach Sentinel Statue Visual To Sentinel Enemies")]
        public static void Attach()
        {
            Sprite[] idle = LoadFrames(EnemiesDir + "/sentinel_statue_idle_sheet.png");
            Sprite[] fire = LoadFrames(EnemiesDir + "/sentinel_statue_fire_sheet.png");
            if (idle == null || fire == null)
            {
                return;   // LoadFrames가 이미 오류 대화상자를 띄웠다
            }

            var sentinelData = AssetDatabase.LoadAssetAtPath<EnemyData>(SentinelEnemyAssetPath);
            EnemyController[] sentinels = Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None)
                .Where(enemy => enemy.Data != null && enemy.Data == sentinelData)
                .ToArray();

            if (sentinels.Length == 0)
            {
                GameObject demo = BuildDemoRig(idle, fire);
                EditorSceneManager.MarkSceneDirty(demo.scene);
                EditorGUIUtility.PingObject(demo);
                Debug.Log("[SentinelStatueVisualSceneSetup] 수호 석상 적이 없어 데모 리그를 만들었습니다 — Play 후 좌클릭으로 발사 연출 확인", demo);
                return;
            }

            foreach (EnemyController sentinel in sentinels)
            {
                AttachTo(sentinel, idle, fire);
            }

            EditorSceneManager.MarkSceneDirty(sentinels[0].gameObject.scene);
            EditorGUIUtility.PingObject(sentinels[0]);
            Debug.Log($"[SentinelStatueVisualSceneSetup] 수호 석상 비주얼 장착 완료 — {sentinels.Length}마리", sentinels[0]);
        }

        private static void AttachTo(EnemyController sentinel, Sprite[] idle, Sprite[] fire)
        {
            // 기존 Knob 자리표시자는 렌더러만 끈다 (콜라이더·구조는 유지)
            Transform view = sentinel.transform.Find("View");
            if (view != null && view.TryGetComponent(out SpriteRenderer viewRenderer))
            {
                viewRenderer.enabled = false;
            }

            foreach (string rootName in KnownVisualRootNames)
            {
                Transform existing = sentinel.transform.Find(rootName);
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }
            }

            BuildVisual(sentinel.transform, idle, fire, out Transform firePoint);

            // 탄환이 문양 눈 높이에서 나가도록 발사점을 연결한다.
            SetPrivateField(sentinel, "_firePoint", firePoint);
            EditorUtility.SetDirty(sentinel);
        }

        /// <summary>비주얼 계층(Body + Shadow + FirePoint)을 만들고 SentinelStatueVisual을 배선한다.</summary>
        private static GameObject BuildVisual(Transform parent, Sprite[] idle, Sprite[] fire, out Transform firePoint)
        {
            var root = new GameObject(VisualRootName);
            root.transform.SetParent(parent, worldPositionStays: false);

            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, worldPositionStays: false);
            body.transform.localPosition = BodyLocalPosition;
            var bodyRenderer = body.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = idle[0];

            // 발밑 그림자 — 접지감. 기단이 넓어 가로로 살짝 키운다. 몸통(10)보다 한 단계 아래.
            var shadow = new GameObject("Shadow");
            shadow.transform.SetParent(root.transform, worldPositionStays: false);
            shadow.transform.localPosition = new Vector3(0f, -0.38f, 0f);
            shadow.transform.localScale = new Vector3(1.1f, 0.9f, 1f);
            var shadowRenderer = shadow.AddComponent<SpriteRenderer>();
            shadowRenderer.sprite = LoadSingleSprite(SoldierDir + "/shadow_blob.png");
            shadowRenderer.sortingOrder = 9;

            var firePointGo = new GameObject("FirePoint");
            firePointGo.transform.SetParent(root.transform, worldPositionStays: false);
            firePointGo.transform.localPosition = FirePointLocalPosition;
            firePoint = firePointGo.transform;

            var visual = root.AddComponent<SentinelStatueVisual>();
            SetPrivateField(visual, "_bodyRenderer", bodyRenderer);
            SetPrivateField(visual, "_idleFrames", idle);
            SetPrivateField(visual, "_fireFrames", fire);
            return root;
        }

        private static GameObject BuildDemoRig(Sprite[] idle, Sprite[] fire)
        {
            var demo = GameObject.Find("SentinelVisualDemo");
            if (demo != null)
            {
                Object.DestroyImmediate(demo);
            }

            demo = new GameObject("SentinelVisualDemo");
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
                    "Sentinel Statue Visual",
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

            Debug.LogError($"[SentinelStatueVisualSceneSetup] 필드를 찾지 못함: {fieldName}");
        }
    }
}
