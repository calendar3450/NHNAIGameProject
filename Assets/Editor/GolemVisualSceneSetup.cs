using System.Linq;
using System.Reflection;
using Game.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// 열려 있는 씬의 고정 포탑형(Stationary) 적 전부에 녹슨 골렘 비주얼을 장착한다.
    /// 기존 Knob 자리표시자(View)는 끄고, 발사점(_firePoint)을 눈 높이에 연결한다.
    /// 적이 없으면 원점에 독립 데모 리그를 만든다 (좌클릭으로 발사 연출 확인).
    /// 멱등 — 다시 실행하면 기존 GolemVisual을 지우고 새로 구성한다.
    /// 주의: Dev_ActionEnemy 씬을 DevActionEnemySceneSetup으로 재생성하면 다시 실행해야 한다.
    /// </summary>
    public static class GolemVisualSceneSetup
    {
        private const string EnemiesDir = "Assets/Art/Sprites/Enemies";
        private const string SoldierDir = "Assets/Art/Sprites/Soldier";
        private const string VisualRootName = "GolemVisual";

        // 수호 석상은 같은 고정형이라도 전용 비주얼 담당 (SentinelStatueVisualSceneSetup)
        private const string SentinelEnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Sentinel1.asset";

        // 셋업 스크립트들이 서로 만든 비주얼까지 지워 중복 장착을 막는다
        private static readonly string[] KnownVisualRootNames =
            { "GolemVisual", "WatcherVisual", "BossVisual", "SentinelVisual", "WispVisual" };

        // 몸통 피벗은 발밑(BottomCenter). 적 중심에 몸 중앙이 오도록 반 높이(24px/20ppu/2) 내린다.
        private static readonly Vector3 BodyLocalPosition = new Vector3(0f, -0.6f, 0f);

        // 눈 슬릿 높이: 발밑 기준 18.5px(24px 중) = 0.925유닛 → 로컬 0.325
        private static readonly Vector3 FirePointLocalPosition = new Vector3(0f, 0.325f, 0f);

        [MenuItem("Tools/Pixel Art/Attach Golem Visual To Turret Enemies")]
        public static void Attach()
        {
            Sprite[] idle = LoadFrames(EnemiesDir + "/golem_turret_idle_sheet.png");
            Sprite[] fire = LoadFrames(EnemiesDir + "/golem_turret_fire_sheet.png");
            if (idle == null || fire == null)
            {
                return;   // LoadFrames가 이미 오류 대화상자를 띄웠다
            }

            var sentinelData = AssetDatabase.LoadAssetAtPath<EnemyData>(SentinelEnemyAssetPath);
            EnemyController[] turrets = Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None)
                .Where(enemy => enemy.Data != null
                    && enemy.Data != sentinelData
                    && enemy.Data.MovePattern == MovePatternType.Stationary)
                .ToArray();

            if (turrets.Length == 0)
            {
                GameObject demo = BuildDemoRig(idle, fire);
                EditorSceneManager.MarkSceneDirty(demo.scene);
                EditorGUIUtility.PingObject(demo);
                Debug.Log("[GolemVisualSceneSetup] 포탑형 적이 없어 데모 리그를 만들었습니다 — Play 후 좌클릭으로 발사 연출 확인", demo);
                return;
            }

            foreach (EnemyController turret in turrets)
            {
                AttachTo(turret, idle, fire);
            }

            EditorSceneManager.MarkSceneDirty(turrets[0].gameObject.scene);
            EditorGUIUtility.PingObject(turrets[0]);
            Debug.Log($"[GolemVisualSceneSetup] 골렘 비주얼 장착 완료 — 포탑형 적 {turrets.Length}마리", turrets[0]);
        }

        private static void AttachTo(EnemyController turret, Sprite[] idle, Sprite[] fire)
        {
            // 기존 Knob 자리표시자는 렌더러만 끈다 (콜라이더·구조는 유지)
            Transform view = turret.transform.Find("View");
            if (view != null && view.TryGetComponent(out SpriteRenderer viewRenderer))
            {
                viewRenderer.enabled = false;
            }

            foreach (string rootName in KnownVisualRootNames)
            {
                Transform existing = turret.transform.Find(rootName);
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }
            }

            BuildVisual(turret.transform, idle, fire, out Transform firePoint);

            // 탄환이 눈 높이에서 나가도록 발사점을 연결한다.
            SetPrivateField(turret, "_firePoint", firePoint);
            EditorUtility.SetDirty(turret);
        }

        /// <summary>비주얼 계층(Body + Shadow + FirePoint)을 만들고 GolemTurretVisual을 배선한다.</summary>
        private static GameObject BuildVisual(Transform parent, Sprite[] idle, Sprite[] fire, out Transform firePoint)
        {
            var root = new GameObject(VisualRootName);
            root.transform.SetParent(parent, worldPositionStays: false);

            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, worldPositionStays: false);
            body.transform.localPosition = BodyLocalPosition;
            var bodyRenderer = body.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = idle[0];

            // 발밑 그림자 — 접지감. 골렘 기단이 넓어 가로로 살짝 키운다. 몸통(10)보다 한 단계 아래.
            var shadow = new GameObject("Shadow");
            shadow.transform.SetParent(root.transform, worldPositionStays: false);
            shadow.transform.localPosition = new Vector3(0f, -0.58f, 0f);
            shadow.transform.localScale = new Vector3(1.25f, 1f, 1f);
            var shadowRenderer = shadow.AddComponent<SpriteRenderer>();
            shadowRenderer.sprite = LoadSingleSprite(SoldierDir + "/shadow_blob.png");
            shadowRenderer.sortingOrder = 9;

            var firePointGo = new GameObject("FirePoint");
            firePointGo.transform.SetParent(root.transform, worldPositionStays: false);
            firePointGo.transform.localPosition = FirePointLocalPosition;
            firePoint = firePointGo.transform;

            var visual = root.AddComponent<GolemTurretVisual>();
            SetPrivateField(visual, "_bodyRenderer", bodyRenderer);
            SetPrivateField(visual, "_idleFrames", idle);
            SetPrivateField(visual, "_fireFrames", fire);
            return root;
        }

        private static GameObject BuildDemoRig(Sprite[] idle, Sprite[] fire)
        {
            var demo = GameObject.Find("GolemVisualDemo");
            if (demo != null)
            {
                Object.DestroyImmediate(demo);
            }

            demo = new GameObject("GolemVisualDemo");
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
                    "Golem Visual",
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

            Debug.LogError($"[GolemVisualSceneSetup] 필드를 찾지 못함: {fieldName}");
        }
    }
}
