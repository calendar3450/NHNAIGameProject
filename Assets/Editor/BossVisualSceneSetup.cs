using System.Linq;
using System.Reflection;
using Game.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// 열려 있는 씬의 보스형(Chase) 적 전부에 부유 신상 두상 비주얼을 장착한다.
    /// 기존 Knob 자리표시자(View)는 끄고, 발사점(_firePoint)을 눈 높이에 연결한다.
    /// 적이 없으면 원점에 독립 데모 리그를 만든다 (좌클릭으로 발사 연출 확인).
    /// 멱등 — 다시 실행하면 기존 BossVisual을 지우고 새로 구성한다.
    /// 주의: Dev_ActionEnemy 씬을 DevActionEnemySceneSetup으로 재생성하면 다시 실행해야 한다.
    /// </summary>
    public static class BossVisualSceneSetup
    {
        private const string EnemiesDir = "Assets/Art/Sprites/Enemies";
        private const string SoldierDir = "Assets/Art/Sprites/Soldier";
        private const string VisualRootName = "BossVisual";

        // 보스 식별은 데이터 에셋 기준 — MovePattern은 밸런싱 중 바뀔 수 있다
        // (실제로 wander-chase 작업에서 Chase → WanderChase로 바뀌어 패턴 필터가 어긋났다).
        private const string BossEnemyAssetPath = "Assets/ScriptableObjects/Enemies/Enemy_Chaser1.asset";

        // 셋업 스크립트들이 서로 만든 비주얼까지 지워 중복 장착을 막는다
        private static readonly string[] KnownVisualRootNames = { "GolemVisual", "WatcherVisual", "BossVisual" };

        // 몸통 피벗은 캔버스 발밑(BottomCenter). 두상 중심(캔버스 하단에서 19px)이
        // 적 중심 근처에 오도록 내린다. 하단 6px 공백이 부유 간격이 된다.
        private static readonly Vector3 BodyLocalPosition = new Vector3(0f, -0.95f, 0f);

        // 눈 높이: 캔버스 하단 기준 21.5px(32px 중) = 1.075유닛 → 로컬 0.125
        private static readonly Vector3 FirePointLocalPosition = new Vector3(0f, 0.125f, 0f);

        [MenuItem("Tools/Pixel Art/Attach Boss Visual To Chase Enemies")]
        public static void Attach()
        {
            Sprite[] idle = LoadFrames(EnemiesDir + "/boss_idol_idle_sheet.png");
            Sprite[] fire = LoadFrames(EnemiesDir + "/boss_idol_fire_sheet.png");
            if (idle == null || fire == null)
            {
                return;   // LoadFrames가 이미 오류 대화상자를 띄웠다
            }

            var bossData = AssetDatabase.LoadAssetAtPath<EnemyData>(BossEnemyAssetPath);
            EnemyController[] bosses = Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None)
                .Where(enemy => enemy.Data != null
                    && (enemy.Data == bossData || enemy.Data.MovePattern == MovePatternType.Chase))
                .ToArray();

            if (bosses.Length == 0)
            {
                GameObject demo = BuildDemoRig(idle, fire);
                EditorSceneManager.MarkSceneDirty(demo.scene);
                EditorGUIUtility.PingObject(demo);
                Debug.Log("[BossVisualSceneSetup] 보스형 적이 없어 데모 리그를 만들었습니다 — Play 후 좌클릭으로 발사 연출 확인", demo);
                return;
            }

            foreach (EnemyController boss in bosses)
            {
                AttachTo(boss, idle, fire);
            }

            EditorSceneManager.MarkSceneDirty(bosses[0].gameObject.scene);
            EditorGUIUtility.PingObject(bosses[0]);
            Debug.Log($"[BossVisualSceneSetup] 보스 비주얼 장착 완료 — 보스형 적 {bosses.Length}마리", bosses[0]);
        }

        private static void AttachTo(EnemyController boss, Sprite[] idle, Sprite[] fire)
        {
            // 기존 Knob 자리표시자는 렌더러만 끈다 (콜라이더·구조는 유지)
            Transform view = boss.transform.Find("View");
            if (view != null && view.TryGetComponent(out SpriteRenderer viewRenderer))
            {
                viewRenderer.enabled = false;
            }

            foreach (string rootName in KnownVisualRootNames)
            {
                Transform existing = boss.transform.Find(rootName);
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }
            }

            BuildVisual(boss.transform, idle, fire, out Transform firePoint);

            // 탄환이 눈 높이에서 나가도록 발사점을 연결한다.
            SetPrivateField(boss, "_firePoint", firePoint);
            EditorUtility.SetDirty(boss);
        }

        /// <summary>비주얼 계층(Body + Shadow + FirePoint)을 만들고 BossIdolVisual을 배선한다.</summary>
        private static GameObject BuildVisual(Transform parent, Sprite[] idle, Sprite[] fire, out Transform firePoint)
        {
            var root = new GameObject(VisualRootName);
            root.transform.SetParent(parent, worldPositionStays: false);

            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, worldPositionStays: false);
            body.transform.localPosition = BodyLocalPosition;
            var bodyRenderer = body.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = idle[0];

            // 발밑 그림자 — 보스 덩치에 맞게 크게, 몸통(10)보다 한 단계 아래.
            var shadow = new GameObject("Shadow");
            shadow.transform.SetParent(root.transform, worldPositionStays: false);
            shadow.transform.localPosition = new Vector3(0f, -0.9f, 0f);
            shadow.transform.localScale = new Vector3(1.5f, 1.2f, 1f);
            var shadowRenderer = shadow.AddComponent<SpriteRenderer>();
            shadowRenderer.sprite = LoadSingleSprite(SoldierDir + "/shadow_blob.png");
            shadowRenderer.sortingOrder = 9;

            var firePointGo = new GameObject("FirePoint");
            firePointGo.transform.SetParent(root.transform, worldPositionStays: false);
            firePointGo.transform.localPosition = FirePointLocalPosition;
            firePoint = firePointGo.transform;

            var visual = root.AddComponent<BossIdolVisual>();
            SetPrivateField(visual, "_bodyRenderer", bodyRenderer);
            SetPrivateField(visual, "_idleFrames", idle);
            SetPrivateField(visual, "_fireFrames", fire);
            return root;
        }

        private static GameObject BuildDemoRig(Sprite[] idle, Sprite[] fire)
        {
            var demo = GameObject.Find("BossVisualDemo");
            if (demo != null)
            {
                Object.DestroyImmediate(demo);
            }

            demo = new GameObject("BossVisualDemo");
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
                    "Boss Visual",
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

            Debug.LogError($"[BossVisualSceneSetup] 필드를 찾지 못함: {fieldName}");
        }
    }
}
