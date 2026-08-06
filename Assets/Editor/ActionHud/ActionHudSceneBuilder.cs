using System;
using System.Collections.Generic;
using Game.UI;
using Game.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// 개발 씬의 ActionHUD를 텍스트 최소판에서 픽셀 체력바 + 탄창 HUD로 교체한다.
    /// ActionHudPresenter 컴포넌트는 그대로 두고(컨트롤러 배선 유지) 자식 계층만 재구성한다.
    /// 씬 YAML은 Unity 직렬화로만 생성한다.
    /// </summary>
    public static class ActionHudSceneBuilder
    {
        private const string AssetRoot = "Assets/Art/UI/ActionHud";
        private const string FontPath = "Assets/Art/Fonts/NanumGothic SDF.asset";

        private static readonly string[] ScenePaths =
        {
            "Assets/Scenes/Development/Dev_ActionEnemy.unity",
            "Assets/Scenes/Development/Dev_Integration.unity",
        };

        private static readonly Color NormalText = new Color32(0xF5, 0xEF, 0xE0, 0xFF);
        private static readonly Color MutedText = new Color32(0x93, 0xA1, 0xB8, 0xFF);
        private static readonly Color GoldText = new Color32(0xE6, 0xB8, 0x4A, 0xFF);

        private const int MagazinePipCount = 12;

        [MenuItem("Game/Setup/7. Build Action HUD UI")]
        public static void Build()
        {
            ActionHudAssetBuilder.Build();

            foreach (string scenePath in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
                {
                    Debug.LogWarning($"[ActionHudSceneBuilder] {scenePath} 없음 — 건너뜁니다.");
                    continue;
                }

                Scene scene = SceneManager.GetActiveScene();
                if (scene.path != scenePath)
                {
                    scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                }

                ActionHudPresenter presenter = FindComponent<ActionHudPresenter>(scene);
                if (presenter == null)
                {
                    Debug.LogWarning(
                        $"[ActionHudSceneBuilder] {scenePath}에 ActionHudPresenter 없음 — 먼저 Setup 2/3을 실행하세요.");
                    continue;
                }

                BuildHud(presenter);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, scenePath);
                Debug.Log($"[ActionHudSceneBuilder] {scenePath} 액션 HUD 재구성 완료.");
            }

            AssetDatabase.SaveAssets();
        }

        internal static void BuildHud(ActionHudPresenter presenter)
        {
            GameObject canvasGo = presenter.gameObject;

            // 재실행 대비: 이전 세대(HealthText/AmmoText)와 이번 세대 산출물을 모두 제거한다.
            foreach (string legacyName in new[] { "HealthPanel", "AmmoPanel", "HealthText", "AmmoText" })
            {
                Transform previous = canvasGo.transform.Find(legacyName);
                if (previous != null)
                {
                    UnityEngine.Object.DestroyImmediate(previous.gameObject);
                }
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            Sprite panelSprite = LoadSprite("ui_actionhud_panel.png");
            Sprite barBgSprite = LoadSprite("ui_actionhud_bar_bg.png");
            Sprite healthFillSprite = LoadSprite("ui_actionhud_health_fill.png");
            Sprite ghostFillSprite = LoadSprite("ui_actionhud_ghost_fill.png");
            Sprite reloadFillSprite = LoadSprite("ui_actionhud_reload_fill.png");
            Sprite heartSprite = LoadSprite("icon_actionhud_heart.png");
            Sprite bulletFullSprite = LoadSprite("icon_actionhud_bullet_full.png");
            Sprite bulletEmptySprite = LoadSprite("icon_actionhud_bullet_empty.png");
            Sprite rifleFullSprite = LoadSprite("icon_actionhud_rifle_full.png");
            Sprite rifleEmptySprite = LoadSprite("icon_actionhud_rifle_empty.png");
            Sprite shellFullSprite = LoadSprite("icon_actionhud_shell_full.png");
            Sprite shellEmptySprite = LoadSprite("icon_actionhud_shell_empty.png");
            Sprite grenadeFullSprite = LoadSprite("icon_actionhud_grenade_full.png");
            Sprite grenadeEmptySprite = LoadSprite("icon_actionhud_grenade_empty.png");
            Sprite fuelFillSprite = LoadSprite("ui_actionhud_fuel_fill.png");
            Sprite flameIconSprite = LoadSprite("icon_actionhud_flame.png");

            // ---- 체력 패널 (좌상단) ----
            GameObject healthPanel = Ui("HealthPanel", canvasGo.transform);
            SetRect(healthPanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -24f), new Vector2(348f, 76f));

            GameObject healthBg = Ui("Bg", healthPanel.transform);
            Stretch(healthBg);
            AddImage(healthBg, panelSprite, Image.Type.Sliced, 0.5f);

            GameObject heart = Ui("HeartIcon", healthPanel.transform);
            SetRect(heart, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(16f, 0f), new Vector2(48f, 48f));
            AddImage(heart, heartSprite, Image.Type.Simple, 1f);

            GameObject barBg = Ui("BarBg", healthPanel.transform);
            SetRect(barBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(76f, 0f), new Vector2(248f, 36f));
            AddImage(barBg, barBgSprite, Image.Type.Sliced, 0.25f);

            GameObject ghostFill = Ui("GhostFill", barBg.transform);
            StretchInset(ghostFill, 8f);
            Image ghostImage = AddImage(ghostFill, ghostFillSprite, Image.Type.Filled, 1f);
            ghostImage.fillMethod = Image.FillMethod.Horizontal;
            ghostImage.fillOrigin = (int)Image.OriginHorizontal.Left;

            GameObject healthFill = Ui("HealthFill", barBg.transform);
            StretchInset(healthFill, 8f);
            Image healthFillImage = AddImage(healthFill, healthFillSprite, Image.Type.Filled, 1f);
            healthFillImage.fillMethod = Image.FillMethod.Horizontal;
            healthFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;

            TMP_Text healthText = Tmp(barBg.transform, "HealthText", "100/100", 20f, font,
                NormalText, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(healthText.gameObject);

            // ---- 탄약 패널 (우하단) ----
            GameObject ammoPanel = Ui("AmmoPanel", canvasGo.transform);
            SetRect(ammoPanel, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-24f, 24f), new Vector2(380f, 116f));

            GameObject ammoBg = Ui("Bg", ammoPanel.transform);
            Stretch(ammoBg);
            AddImage(ammoBg, panelSprite, Image.Type.Sliced, 0.5f);

            // 무기별 탄약 표시 그룹 5종 — ActionHudPresenter.SetAmmoProfile이 장착 무기로 전환한다
            Image[] bulletIcons = CreatePipGroup(
                ammoPanel.transform, "AmmoDisplay_Pistol", bulletFullSprite,
                count: 12, perRow: 12, pipSize: new Vector2(24f, 48f), spacing: new Vector2(28f, 0f),
                out GameObject bulletRow, out CanvasGroup bulletRowGroup);

            Image[] rifleIcons = CreatePipGroup(
                ammoPanel.transform, "AmmoDisplay_Rifle", rifleFullSprite,
                count: 30, perRow: 15, pipSize: new Vector2(12f, 24f), spacing: new Vector2(22f, 24f),
                out GameObject rifleRow, out CanvasGroup rifleRowGroup);
            rifleRow.SetActive(false);

            Image[] shellIcons = CreatePipGroup(
                ammoPanel.transform, "AmmoDisplay_Shotgun", shellFullSprite,
                count: 2, perRow: 2, pipSize: new Vector2(30f, 48f), spacing: new Vector2(40f, 0f),
                out GameObject shellRow, out CanvasGroup shellRowGroup);
            shellRow.SetActive(false);

            Image[] grenadeIcons = CreatePipGroup(
                ammoPanel.transform, "AmmoDisplay_GrenadeLauncher", grenadeFullSprite,
                count: 6, perRow: 6, pipSize: new Vector2(36f, 42f), spacing: new Vector2(44f, 0f),
                out GameObject grenadeRow, out CanvasGroup grenadeRowGroup);
            grenadeRow.SetActive(false);

            GameObject fuelGroupGo = Ui("AmmoDisplay_Fuel", ammoPanel.transform);
            SetRect(fuelGroupGo, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -14f), new Vector2(344f, 48f));
            var fuelGroup = fuelGroupGo.AddComponent<CanvasGroup>();
            fuelGroup.interactable = false;
            fuelGroup.blocksRaycasts = false;

            GameObject flameIcon = Ui("FlameIcon", fuelGroupGo.transform);
            SetRect(flameIcon, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -8f), new Vector2(32f, 32f));
            AddImage(flameIcon, flameIconSprite, Image.Type.Simple, 1f);

            GameObject fuelBg = Ui("FuelBg", fuelGroupGo.transform);
            SetRect(fuelBg, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(40f, -12f), new Vector2(304f, 24f));
            AddImage(fuelBg, barBgSprite, Image.Type.Sliced, 0.25f);

            GameObject fuelFill = Ui("FuelFill", fuelBg.transform);
            StretchInset(fuelFill, 6f);
            Image fuelFillImage = AddImage(fuelFill, fuelFillSprite, Image.Type.Filled, 1f);
            fuelFillImage.fillMethod = Image.FillMethod.Horizontal;
            fuelFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fuelFillImage.fillAmount = 1f;
            fuelGroupGo.SetActive(false);

            TMP_Text magazineText = Tmp(ammoPanel.transform, "MagazineText", "12", 36f, font,
                NormalText, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
            SetRect(magazineText.gameObject, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(20f, 8f), new Vector2(80f, 44f));

            TMP_Text ammoText = Tmp(ammoPanel.transform, "AmmoText", "/ 999", 22f, font,
                MutedText, TextAlignmentOptions.BottomLeft, FontStyles.Normal);
            SetRect(ammoText.gameObject, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(102f, 12f), new Vector2(160f, 32f));

            // ---- 재장전 게이지 (탄환 줄 위 오버레이, 평소 비활성) ----
            GameObject reloadGroup = Ui("ReloadGroup", ammoPanel.transform);
            SetRect(reloadGroup, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -14f), new Vector2(344f, 48f));

            TMP_Text reloadLabel = Tmp(reloadGroup.transform, "ReloadLabel", "재장전", 16f, font,
                GoldText, TextAlignmentOptions.Center, FontStyles.Bold);
            SetRect(reloadLabel.gameObject, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 22f));

            GameObject reloadBg = Ui("ReloadBg", reloadGroup.transform);
            SetRect(reloadBg, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 4f), new Vector2(0f, 18f));
            AddImage(reloadBg, barBgSprite, Image.Type.Sliced, 0.25f);

            GameObject reloadFill = Ui("ReloadFill", reloadBg.transform);
            StretchInset(reloadFill, 6f);
            Image reloadFillImage = AddImage(reloadFill, reloadFillSprite, Image.Type.Filled, 1f);
            reloadFillImage.fillMethod = Image.FillMethod.Horizontal;
            reloadFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            reloadFillImage.fillAmount = 0f;

            reloadGroup.SetActive(false);

            // 카드/보상 패널이 나중 형제로 남아 항상 HUD 위에 그려지도록 앞쪽에 배치한다.
            healthPanel.transform.SetSiblingIndex(0);
            ammoPanel.transform.SetSiblingIndex(1);

            WirePresenter(presenter, healthPanel, ammoPanel, healthFillImage, ghostImage, healthText,
                heart.GetComponent<RectTransform>(), bulletIcons, bulletFullSprite, bulletEmptySprite,
                magazineText, ammoText, bulletRowGroup, reloadGroup, reloadFillImage);

            WireAmmoProfiles(presenter, new[]
            {
                new AmmoProfileWiring(StandardWeaponIds.Sniper, bulletRow, bulletRowGroup,
                    bulletIcons, bulletFullSprite, bulletEmptySprite, gaugeFill: null),
                new AmmoProfileWiring(StandardWeaponIds.Rifle, rifleRow, rifleRowGroup,
                    rifleIcons, rifleFullSprite, rifleEmptySprite, gaugeFill: null),
                new AmmoProfileWiring(StandardWeaponIds.Shotgun, shellRow, shellRowGroup,
                    shellIcons, shellFullSprite, shellEmptySprite, gaugeFill: null),
                new AmmoProfileWiring(StandardWeaponIds.GrenadeLauncher, grenadeRow, grenadeRowGroup,
                    grenadeIcons, grenadeFullSprite, grenadeEmptySprite, gaugeFill: null),
                new AmmoProfileWiring(StandardWeaponIds.Flamethrower, fuelGroupGo, fuelGroup,
                    pips: null, pipFull: null, pipEmpty: null, gaugeFill: fuelFillImage),
            });
        }

        private readonly struct AmmoProfileWiring
        {
            public AmmoProfileWiring(
                string weaponId,
                GameObject root,
                CanvasGroup group,
                Image[] pips,
                Sprite pipFull,
                Sprite pipEmpty,
                Image gaugeFill)
            {
                WeaponId = weaponId;
                Root = root;
                Group = group;
                Pips = pips;
                PipFull = pipFull;
                PipEmpty = pipEmpty;
                GaugeFill = gaugeFill;
            }

            public string WeaponId { get; }
            public GameObject Root { get; }
            public CanvasGroup Group { get; }
            public Image[] Pips { get; }
            public Sprite PipFull { get; }
            public Sprite PipEmpty { get; }
            public Image GaugeFill { get; }
        }

        /// <summary>핍(탄환 아이콘) 그리드 그룹을 만든다. perRow 초과분은 다음 줄로 내려간다.</summary>
        private static Image[] CreatePipGroup(
            Transform parent,
            string name,
            Sprite pipSprite,
            int count,
            int perRow,
            Vector2 pipSize,
            Vector2 spacing,
            out GameObject root,
            out CanvasGroup group)
        {
            root = Ui(name, parent);
            SetRect(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -14f), new Vector2(344f, 48f));
            group = root.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var pips = new Image[count];
            for (int i = 0; i < count; i++)
            {
                int row = i / perRow;
                int column = i % perRow;
                GameObject pip = Ui($"Pip_{i}", root.transform);
                SetRect(pip, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(column * spacing.x, -row * spacing.y), pipSize);
                pips[i] = AddImage(pip, pipSprite, Image.Type.Simple, 1f);
            }

            return pips;
        }

        private static void WireAmmoProfiles(ActionHudPresenter presenter, AmmoProfileWiring[] entries)
        {
            var serialized = new SerializedObject(presenter);
            SerializedProperty profiles = serialized.FindProperty("_ammoProfiles");
            if (profiles == null)
            {
                throw new InvalidOperationException(
                    "[ActionHudSceneBuilder] ActionHudPresenter에 '_ammoProfiles' 필드가 없습니다.");
            }

            profiles.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; i++)
            {
                SerializedProperty element = profiles.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("WeaponId").stringValue = entries[i].WeaponId;
                element.FindPropertyRelative("Root").objectReferenceValue = entries[i].Root;
                element.FindPropertyRelative("Group").objectReferenceValue = entries[i].Group;
                element.FindPropertyRelative("PipFullSprite").objectReferenceValue = entries[i].PipFull;
                element.FindPropertyRelative("PipEmptySprite").objectReferenceValue = entries[i].PipEmpty;
                element.FindPropertyRelative("GaugeFill").objectReferenceValue = entries[i].GaugeFill;

                SerializedProperty pips = element.FindPropertyRelative("Pips");
                int pipCount = entries[i].Pips != null ? entries[i].Pips.Length : 0;
                pips.arraySize = pipCount;
                for (int p = 0; p < pipCount; p++)
                {
                    pips.GetArrayElementAtIndex(p).objectReferenceValue = entries[i].Pips[p];
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WirePresenter(
            ActionHudPresenter presenter,
            GameObject healthPanel,
            GameObject ammoPanel,
            Image healthFill,
            Image healthGhostFill,
            TMP_Text healthText,
            RectTransform heartIcon,
            Image[] bulletIcons,
            Sprite bulletFullSprite,
            Sprite bulletEmptySprite,
            TMP_Text magazineText,
            TMP_Text ammoText,
            CanvasGroup bulletRowGroup,
            GameObject reloadGroup,
            Image reloadFill)
        {
            var serialized = new SerializedObject(presenter);
            SetReference(serialized, "_healthPanel", healthPanel);
            SetReference(serialized, "_ammoPanel", ammoPanel);
            SetReference(serialized, "_healthFill", healthFill);
            SetReference(serialized, "_healthGhostFill", healthGhostFill);
            SetReference(serialized, "_healthText", healthText);
            SetReference(serialized, "_heartIcon", heartIcon);
            SetReference(serialized, "_bulletFullSprite", bulletFullSprite);
            SetReference(serialized, "_bulletEmptySprite", bulletEmptySprite);
            SetReference(serialized, "_magazineText", magazineText);
            SetReference(serialized, "_ammoText", ammoText);
            SetReference(serialized, "_bulletRowGroup", bulletRowGroup);
            SetReference(serialized, "_reloadGroup", reloadGroup);
            SetReference(serialized, "_reloadFill", reloadFill);

            SerializedProperty icons = serialized.FindProperty("_bulletIcons");
            icons.arraySize = bulletIcons.Length;
            for (int i = 0; i < bulletIcons.Length; i++)
            {
                icons.GetArrayElementAtIndex(i).objectReferenceValue = bulletIcons[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();

            // 배선 검증: 하나라도 비면 씬 저장 전에 바로 드러낸다.
            var missing = new List<string>();
            foreach (string field in new[]
            {
                "_healthPanel", "_ammoPanel", "_healthFill", "_healthGhostFill", "_healthText",
                "_heartIcon", "_bulletFullSprite", "_bulletEmptySprite", "_magazineText",
                "_ammoText", "_bulletRowGroup", "_reloadGroup", "_reloadFill",
            })
            {
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null || property.objectReferenceValue == null)
                {
                    missing.Add(field);
                }
            }

            if (missing.Count > 0)
            {
                throw new InvalidOperationException(
                    "[ActionHudSceneBuilder] 배선 누락: " + string.Join(", ", missing));
            }
        }

        private static void SetReference(SerializedObject serialized, string field, UnityEngine.Object value)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                throw new InvalidOperationException(
                    $"[ActionHudSceneBuilder] ActionHudPresenter에 '{field}' 필드가 없습니다.");
            }

            property.objectReferenceValue = value;
        }

        private static Sprite LoadSprite(string fileName)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(AssetRoot + "/" + fileName);
            if (sprite == null)
            {
                throw new InvalidOperationException(
                    $"[ActionHudSceneBuilder] {fileName} 없음 — 'Game/Setup/6. Build Action HUD Assets'를 먼저 실행하세요.");
            }

            return sprite;
        }

        private static T FindComponent<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(includeInactive: true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        private static GameObject Ui(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, worldPositionStays: false);
            go.layer = LayerMask.NameToLayer("UI");
            return go;
        }

        private static void SetRect(
            GameObject go,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
        }

        private static void Stretch(GameObject go)
        {
            StretchInset(go, 0f);
        }

        private static void StretchInset(GameObject go, float inset)
        {
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        private static Image AddImage(GameObject go, Sprite sprite, Image.Type type, float pixelsPerUnitMultiplier)
        {
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = type;
            image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Tmp(
            Transform parent,
            string name,
            string text,
            float fontSize,
            TMP_FontAsset font,
            Color color,
            TextAlignmentOptions alignment,
            FontStyles style)
        {
            GameObject go = Ui(name, parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
            }

            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.fontStyle = style;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
