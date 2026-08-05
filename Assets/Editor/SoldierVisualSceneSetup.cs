using System.Linq;
using System.Reflection;
using Game.ActionMode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// 열려 있는 씬의 Player(PlayerActionController)에 군인 5방향 비주얼 + 회전 총 레이어를 장착한다.
    /// Player가 없으면 원점에 독립 데모 리그를 만든다 (SampleScene에서도 확인 가능).
    /// 멱등 — 다시 실행하면 기존 SoldierVisual을 지우고 새로 구성한다.
    /// 주의: Dev_ActionEnemy 씬을 DevActionEnemySceneSetup으로 재생성하면 다시 실행해야 한다.
    /// </summary>
    public static class SoldierVisualSceneSetup
    {
        private const string SoldierDir = "Assets/Art/Sprites/Soldier";
        private const string WeaponsDir = "Assets/Art/Sprites/Weapons";
        private const string VisualRootName = "SoldierVisual";

        // 몸통 피벗은 발밑(BottomCenter). 플레이어 중심에 몸 중앙이 오도록 반 유닛 내린다.
        private static readonly Vector3 BodyLocalPosition = new Vector3(0f, -0.5f, 0f);

        // 가슴 높이 총 소켓: 발밑 기준 0.45유닛 (20px 중 9px).
        private static readonly Vector3 GunPivotLocalPosition = new Vector3(0f, -0.05f, 0f);

        [MenuItem("Tools/Pixel Art/Attach Soldier Visual To Player")]
        public static void Attach()
        {
            Sprite[] front = LoadFrames(SoldierDir + "/soldier_idle_front_sheet.png");
            Sprite[] back = LoadFrames(SoldierDir + "/soldier_idle_back_sheet.png");
            Sprite[] side = LoadFrames(SoldierDir + "/soldier_idle_side_sheet.png");
            Sprite[] frontDiag = LoadFrames(SoldierDir + "/soldier_idle_front_diag_sheet.png");
            Sprite[] backDiag = LoadFrames(SoldierDir + "/soldier_idle_back_diag_sheet.png");
            Sprite[] dashFront = LoadFrames(SoldierDir + "/soldier_dash_front_sheet.png");
            Sprite[] dashBack = LoadFrames(SoldierDir + "/soldier_dash_back_sheet.png");
            Sprite[] dashSide = LoadFrames(SoldierDir + "/soldier_dash_side_sheet.png");
            Sprite[] dashFrontDiag = LoadFrames(SoldierDir + "/soldier_dash_front_diag_sheet.png");
            Sprite[] dashBackDiag = LoadFrames(SoldierDir + "/soldier_dash_back_diag_sheet.png");
            Sprite[] muzzleFlash = LoadFrames(WeaponsDir + "/muzzle_flash_sheet.png");
            if (front == null || back == null || side == null || frontDiag == null || backDiag == null
                || dashFront == null || dashBack == null || dashSide == null
                || dashFrontDiag == null || dashBackDiag == null
                || muzzleFlash == null)
            {
                return;   // LoadFrames가 이미 오류 대화상자를 띄웠다
            }

            // 인덱스는 SoldierAimVisual.TryApplyDebugWeapon의 무기 ID 매핑과 일치해야 한다
            // (0 기본총, 1 소총, 2 화염방사기, 3 샷건, 4 유탄발사기, 5 권총).
            // Weapon_Basic은 Id가 weapon.pistol이지만 실제 데이터는 저격총이라 sniper 아트를 쓴다.
            SoldierAimVisual.WeaponVisual[] weapons =
            {
                LoadWeapon("저격총", "sniper.png", new Vector2(0.15f, 0.025f), new Vector2(0.75f, 0.1f)),
                LoadWeapon("AK-47", "ak47.png", new Vector2(0.15f, 0.025f), new Vector2(0.75f, 0.15f)),
                LoadWeapon("화염방사기", "flamethrower.png", new Vector2(0.35f, 0.025f), new Vector2(0.75f, 0.1f)),
                LoadWeapon("샷건", "shotgun.png", new Vector2(0.2f, 0.025f), new Vector2(0.7f, 0.1f)),
                LoadWeapon("유탄발사기", "grenade_launcher.png", new Vector2(0.25f, 0.025f), new Vector2(0.675f, 0.1f)),
                // 권총 아트는 24px 캔버스의 왼쪽(x1~9)에만 그려져 있어 중앙 피벗 기준 전체가
                // 뒤쪽이다 — 그립(x≈3)이 손에 오도록 크게 앞으로 당긴다: (12-3)/20 = 0.45.
                LoadWeapon("권총", "pistol.png", new Vector2(0.45f, 0.025f), new Vector2(0.35f, 0.125f)),
            };

            Transform parent = ResolveParent(out PlayerActionController player);

            Transform existing = parent.Find(VisualRootName);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            var root = new GameObject(VisualRootName);
            root.transform.SetParent(parent, worldPositionStays: false);

            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, worldPositionStays: false);
            body.transform.localPosition = BodyLocalPosition;
            var bodyRenderer = body.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = front[0];

            // 발밑 그림자 — 접지감 + 바닥과의 분리. 몸통(10)보다 한 단계 아래에 그린다.
            var shadow = new GameObject("Shadow");
            shadow.transform.SetParent(root.transform, worldPositionStays: false);
            shadow.transform.localPosition = new Vector3(0f, -0.48f, 0f);
            var shadowRenderer = shadow.AddComponent<SpriteRenderer>();
            shadowRenderer.sprite = LoadSingleSprite(SoldierDir + "/shadow_blob.png");
            shadowRenderer.sortingOrder = 9;

            var gunPivot = new GameObject("GunPivot");
            gunPivot.transform.SetParent(root.transform, worldPositionStays: false);
            gunPivot.transform.localPosition = GunPivotLocalPosition;

            var gun = new GameObject("Gun");
            gun.transform.SetParent(gunPivot.transform, worldPositionStays: false);
            var gunRenderer = gun.AddComponent<SpriteRenderer>();
            gunRenderer.sprite = weapons[0].Sprite;
            gun.transform.localPosition = weapons[0].GripOffset;

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(gunPivot.transform, worldPositionStays: false);
            muzzle.transform.localPosition = weapons[0].MuzzleOffset;
            var muzzleFlashRenderer = muzzle.AddComponent<SpriteRenderer>();
            muzzleFlashRenderer.enabled = false;

            var visual = root.AddComponent<SoldierAimVisual>();
            SetPrivateField(visual, "_bodyRenderer", bodyRenderer);
            SetPrivateField(visual, "_gunPivot", gunPivot.transform);
            SetPrivateField(visual, "_gunRenderer", gunRenderer);
            SetPrivateField(visual, "_front", front);
            SetPrivateField(visual, "_back", back);
            SetPrivateField(visual, "_side", side);
            SetPrivateField(visual, "_frontDiag", frontDiag);
            SetPrivateField(visual, "_backDiag", backDiag);
            SetPrivateField(visual, "_dashFront", dashFront);
            SetPrivateField(visual, "_dashBack", dashBack);
            SetPrivateField(visual, "_dashSide", dashSide);
            SetPrivateField(visual, "_dashFrontDiag", dashFrontDiag);
            SetPrivateField(visual, "_dashBackDiag", dashBackDiag);
            SetPrivateField(visual, "_weapons", weapons);
            SetPrivateField(visual, "_muzzleFlashRenderer", muzzleFlashRenderer);
            SetPrivateField(visual, "_muzzleFlashFrames", muzzleFlash);

            // 발사점을 총구에 연결 — 탄환이 회전하는 총의 총구에서 나간다.
            if (player != null)
            {
                SetPrivateField(player, "_firePoint", muzzle.transform);
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorGUIUtility.PingObject(root);
            Debug.Log("[SoldierVisualSceneSetup] 군인 비주얼 장착 완료 — Play 후 마우스로 조준, 1/2/3으로 무기 교체", root);
        }

        /// <summary>Player가 있으면 그 아래(기존 View 렌더러는 끔), 없으면 독립 데모 리그를 만든다.</summary>
        private static Transform ResolveParent(out PlayerActionController player)
        {
            player = Object.FindFirstObjectByType<PlayerActionController>();
            if (player != null)
            {
                Transform view = player.transform.Find("View");
                if (view != null && view.TryGetComponent(out SpriteRenderer viewRenderer))
                {
                    viewRenderer.enabled = false;
                }

                return player.transform;
            }

            var demo = GameObject.Find("SoldierVisualDemo");
            if (demo == null)
            {
                demo = new GameObject("SoldierVisualDemo");
            }

            EnsureCamera();
            return demo.transform;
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
                    "Soldier Visual",
                    path + " 에서 슬라이스된 스프라이트를 찾지 못했습니다. 임포트 후 다시 실행해 주세요.",
                    "확인");
                return null;
            }

            return frames;
        }

        private static SoldierAimVisual.WeaponVisual LoadWeapon(
            string name, string fileName, Vector2 gripOffset, Vector2 muzzleOffset)
        {
            string path = WeaponsDir + "/" + fileName;
            AssetDatabase.ImportAsset(path);
            return new SoldierAimVisual.WeaponVisual
            {
                Name = name,
                Sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path),
                GripOffset = gripOffset,
                MuzzleOffset = muzzleOffset,
            };
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
            {
                Debug.LogError($"[SoldierVisualSceneSetup] 필드를 찾지 못함: {fieldName}");
                return;
            }

            field.SetValue(target, value);
        }
    }
}
