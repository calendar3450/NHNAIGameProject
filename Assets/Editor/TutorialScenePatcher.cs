using System;
using System.Collections.Generic;
using Game.ActionMode;
using Game.Battle;
using Game.GameFlow;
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
    /// 1층 튜토리얼 배선 패처 — 배너·인터랙티브 프롬프트 UI·진행 컨트롤러를 추가하고,
    /// 시작 무기를 권총(Weapon_Pistol)으로 교체하며, 권총·샷건·유탄 탄약 HUD 프로필과
    /// 손 비주얼 권총 엔트리를 보강한다. CardModeUiScenePatcher와 같은 델타 전용
    /// 패처 — 액션 모드·보상 흐름 오브젝트는 재생성하지 않으며, 반복 실행해도 안전하다(멱등).
    /// 개발 원본(Dev_Integration)과 배포 씬(Tutorial) 모두 패치할 수 있고,
    /// Game 씬에는 권총 이월 복원에 필요한 최소 배선(카탈로그·HUD·비주얼)만 추가한다.
    /// </summary>
    public static class TutorialScenePatcher
    {
        public const string IntegrationScenePath =
            "Assets/Scenes/Development/Dev_Integration.unity";
        public const string DeployedTutorialScenePath = "Assets/Scenes/Tutorial.unity";
        public const string GameScenePath = "Assets/Scenes/Game.unity";

        private const string KoreanFontAssetPath = "Assets/Art/Fonts/NanumGothic SDF.asset";
        private const string PistolWeaponAssetPath =
            "Assets/ScriptableObjects/Weapons/Weapon_Pistol.asset";
        private const string PistolHandSpritePath = "Assets/Art/Sprites/Weapons/pistol.png";
        private const string ActionHudArtRoot = "Assets/Art/UI/ActionHud";
        private const string LegacyBannerObjectName = "TutorialBannerText";
        private const string BannerObjectName = "TutorialBanner";
        private const string FlowObjectName = "TutorialFlow";
        private const string PromptPanelName = "TutorialPromptPanel";
        private const string PromptTextName = "PromptText";
        private const string PauseMenuPanelName = "PauseMenuPanel";
        private const string RoundedSpritePath = "UI/Skin/UISprite.psd";

        // 전투 힌트 UI(TargetSelectPromptSceneSetup)와 같은 디자인 토큰
        private static readonly Color MessageColor =
            new Color(0.937f, 0.910f, 0.855f, 1f);          // #EFE8DA
        private static readonly Color SubduedColor =
            new Color(0.541f, 0.514f, 0.471f, 1f);          // #8A8378
        private static readonly Color OrnamentColor =
            new Color(0.353f, 0.329f, 0.294f, 1f);          // #5A544B
        private static readonly Color RibbonBorderColor =
            new Color(0.247f, 0.227f, 0.200f, 1f);          // #3F3A33
        private static readonly Color RibbonFillColor =
            new Color(0.028f, 0.025f, 0.020f, 0.88f);
        private static readonly Color KeycapBorderColor =
            new Color(0.420f, 0.396f, 0.361f, 1f);          // #6B655C
        private static readonly Color KeycapFillColor =
            new Color(0.078f, 0.071f, 0.059f, 1f);
        private static readonly Color KeycapTextColor =
            new Color(0.812f, 0.784f, 0.741f, 1f);          // #CFC8BD

        /// <summary>
        /// 튜토리얼 1회 완료(또는 T 스킵) 기록을 지운다 — 다음 플레이에서 배너가 다시 나온다.
        /// 에디터 PlayerPrefs는 플레이 모드와 같은 저장소를 쓰므로 바로 반영된다.
        /// </summary>
        [MenuItem("Game/Setup/17. Reset Tutorial Completion")]
        public static void ResetTutorialCompletion()
        {
            PlayerPrefs.DeleteKey(TutorialFlowController.CompletedPrefsKey);
            PlayerPrefs.Save();
            Debug.Log("[TutorialScenePatcher] 튜토리얼 완료 기록 초기화 — 다음 1층부터 배너가 다시 표시됩니다");
        }

        /// <summary>배치 실행용 진입점 (-executeMethod): 개발 원본·배포 튜토리얼·본 게임 씬을 한 번에 패치한다.</summary>
        public static void PatchAllScenesBatch()
        {
            PatchTutorialScene(IntegrationScenePath);
            PatchTutorialScene(DeployedTutorialScenePath);
            PatchGameSceneForHandgunCarryOver();
        }

        /// <summary>배치 실행용 진입점 (-executeMethod): 통합 씬만 패치한다 (기존 파이프라인 호환).</summary>
        public static void PatchIntegrationSceneBatch()
        {
            PatchTutorialScene(IntegrationScenePath);
        }

        [MenuItem("Game/Setup/16. Patch Tutorial into Integration Scene")]
        public static void PatchIntegrationScene()
        {
            PatchTutorialScene(IntegrationScenePath);
        }

        [MenuItem("Game/Setup/16b. Patch Deployed Tutorial + Game Scenes")]
        public static void PatchDeployedScenes()
        {
            PatchTutorialScene(DeployedTutorialScenePath);
            PatchGameSceneForHandgunCarryOver();
        }

        /// <summary>
        /// 튜토리얼 씬 하나를 패치한다: 배너·프롬프트 UI·플로 컨트롤러 배선,
        /// 시작 무기 권총 교체, 탄약 HUD 프로필·손 비주얼 보강.
        /// </summary>
        private static void PatchTutorialScene(string scenePath)
        {
            Scene scene = OpenScene(scenePath);

            ActionBattleController battle = FindSingle<ActionBattleController>(scene);
            BattleModeController modeController =
                FindSingle<BattleModeController>(scene);
            Room[] rooms = ReadBattleRooms(battle);
            ActionHudPresenter hud = FindSingle<ActionHudPresenter>(scene);
            TMP_FontAsset koreanFont = LoadKoreanFont();
            TutorialBannerView bannerView =
                EnsureBannerRibbon(hud.gameObject, koreanFont);
            EnsurePromptPanel(hud.gameObject, koreanFont,
                out GameObject promptRoot, out TMP_Text promptText);
            TutorialFlowController flow = EnsureFlowController(scene);

            var serialized = new SerializedObject(flow);
            serialized.FindProperty("_battle").objectReferenceValue = battle;
            // 카드 모드 기초 프롬프트용 세션 관찰 대상 — 미배선이면 카드 안내가 나오지 않는다.
            serialized.FindProperty("_modeController").objectReferenceValue =
                modeController;
            SerializedProperty roomsProperty = serialized.FindProperty("_rooms");
            roomsProperty.arraySize = rooms.Length;
            for (int i = 0; i < rooms.Length; i++)
            {
                roomsProperty.GetArrayElementAtIndex(i).objectReferenceValue = rooms[i];
            }

            // 리본 뷰가 배너를 담당한다 — 평문 텍스트 폴백은 비워 이중 표시를 막는다.
            serialized.FindProperty("_bannerText").objectReferenceValue = null;
            serialized.FindProperty("_bannerView").objectReferenceValue = bannerView;
            serialized.FindProperty("_promptRoot").objectReferenceValue = promptRoot;
            serialized.FindProperty("_promptText").objectReferenceValue = promptText;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            WeaponData pistol = LoadPistolWeapon();
            ApplyStartingWeapon(battle, pistol);
            EnsureWeaponInCatalog(battle, pistol);
            EnsureAmmoProfiles(hud);
            EnsureHandVisualEntry(scene);

            SaveScene(scene, scenePath);
            Debug.Log(
                $"[TutorialScenePatcher] {scenePath} 패치 완료 — 방 {rooms.Length}개, "
                + "시작 무기 권총, 프롬프트 UI·탄약 HUD·손 비주얼 배선 (1층에서만 동작)");
        }

        /// <summary>
        /// Game 씬에는 튜토리얼에서 권총을 든 채 2층으로 넘어와도 이월 복원이 되도록
        /// 카탈로그·탄약 HUD·손 비주얼만 보강한다. 시작 무기는 바꾸지 않는다.
        /// </summary>
        private static void PatchGameSceneForHandgunCarryOver()
        {
            Scene scene = OpenScene(GameScenePath);

            ActionBattleController battle = FindSingle<ActionBattleController>(scene);
            EnsureWeaponInCatalog(battle, LoadPistolWeapon());
            EnsureAmmoProfiles(FindSingle<ActionHudPresenter>(scene));
            EnsureHandVisualEntry(scene);

            SaveScene(scene, GameScenePath);
            Debug.Log("[TutorialScenePatcher] Game 씬 권총 이월 배선 완료 (카탈로그·HUD·비주얼)");
        }

        /// <summary>
        /// ActionBattleController._rooms를 그대로 읽어 전투 순서를 보존한다
        /// (전투1 → 전투2 → 보스). 마지막 방이 보스 방이 아니면 씬 구성이 기대와
        /// 다른 것이므로 아무것도 바꾸지 않고 중단한다.
        /// </summary>
        private static Room[] ReadBattleRooms(ActionBattleController battle)
        {
            var serialized = new SerializedObject(battle);
            SerializedProperty property = serialized.FindProperty("_rooms");
            if (property == null || !property.isArray || property.arraySize == 0)
            {
                throw new InvalidOperationException(
                    "ActionBattleController._rooms is empty; run scene setup menu 3 first.");
            }

            var rooms = new Room[property.arraySize];
            for (int i = 0; i < rooms.Length; i++)
            {
                rooms[i] = property.GetArrayElementAtIndex(i).objectReferenceValue as Room;
                if (rooms[i] == null)
                {
                    throw new InvalidOperationException(
                        $"ActionBattleController._rooms[{i}] is missing; no Scene changes were applied.");
                }
            }

            if (!rooms[rooms.Length - 1].IsBossRoom)
            {
                throw new InvalidOperationException(
                    "The last battle room is not a boss room; no Scene changes were applied.");
            }

            return rooms;
        }

        private static void ApplyStartingWeapon(ActionBattleController battle, WeaponData weapon)
        {
            var serialized = new SerializedObject(battle);
            SerializedProperty property = serialized.FindProperty("_weaponData");
            if (property == null)
            {
                throw new InvalidOperationException(
                    "ActionBattleController에 '_weaponData' 필드가 없습니다.");
            }

            property.objectReferenceValue = weapon;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureWeaponInCatalog(ActionBattleController battle, WeaponData weapon)
        {
            var serialized = new SerializedObject(battle);
            SerializedProperty catalog = serialized.FindProperty("_weaponCatalog");
            if (catalog == null || !catalog.isArray)
            {
                throw new InvalidOperationException(
                    "ActionBattleController에 '_weaponCatalog' 배열이 없습니다.");
            }

            for (int i = 0; i < catalog.arraySize; i++)
            {
                if (ReferenceEquals(
                        catalog.GetArrayElementAtIndex(i).objectReferenceValue, weapon))
                {
                    return;
                }
            }

            catalog.arraySize += 1;
            catalog.GetArrayElementAtIndex(catalog.arraySize - 1).objectReferenceValue = weapon;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// 누락된 탄약 HUD 프로필을 보강한다 — 권총(핍 12), 샷건(셸 2), 유탄(6).
        /// 그룹 규격은 ActionHudSceneBuilder의 5종 배선과 동일하게 맞춘다.
        /// </summary>
        private static void EnsureAmmoProfiles(ActionHudPresenter presenter)
        {
            var serialized = new SerializedObject(presenter);
            SerializedProperty profiles = serialized.FindProperty("_ammoProfiles");
            if (profiles == null || !profiles.isArray || profiles.arraySize == 0)
            {
                throw new InvalidOperationException(
                    "ActionHudPresenter._ammoProfiles가 비어 있습니다 — 먼저 'Game/Setup/7. Build Action HUD UI'를 실행하세요.");
            }

            var existingWeaponIds = new HashSet<string>(StringComparer.Ordinal);
            Transform ammoPanel = null;
            for (int i = 0; i < profiles.arraySize; i++)
            {
                SerializedProperty element = profiles.GetArrayElementAtIndex(i);
                existingWeaponIds.Add(element.FindPropertyRelative("WeaponId").stringValue);
                if (ammoPanel == null
                    && element.FindPropertyRelative("Root").objectReferenceValue
                        is GameObject root)
                {
                    ammoPanel = root.transform.parent;
                }
            }

            if (ammoPanel == null)
            {
                throw new InvalidOperationException(
                    "기존 탄약 프로필에서 AmmoPanel을 찾을 수 없습니다.");
            }

            TryAddPipProfile(profiles, ammoPanel, existingWeaponIds,
                StandardWeaponIds.Handgun, "AmmoDisplay_Handgun",
                "icon_actionhud_bullet_full.png", "icon_actionhud_bullet_empty.png",
                count: 12, perRow: 12, pipSize: new Vector2(24f, 48f),
                spacing: new Vector2(28f, 0f));
            TryAddPipProfile(profiles, ammoPanel, existingWeaponIds,
                StandardWeaponIds.Shotgun, "AmmoDisplay_Shotgun",
                "icon_actionhud_shell_full.png", "icon_actionhud_shell_empty.png",
                count: 2, perRow: 2, pipSize: new Vector2(30f, 48f),
                spacing: new Vector2(40f, 0f));
            TryAddPipProfile(profiles, ammoPanel, existingWeaponIds,
                StandardWeaponIds.GrenadeLauncher, "AmmoDisplay_GrenadeLauncher",
                "icon_actionhud_grenade_full.png", "icon_actionhud_grenade_empty.png",
                count: 6, perRow: 6, pipSize: new Vector2(36f, 42f),
                spacing: new Vector2(44f, 0f));

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void TryAddPipProfile(
            SerializedProperty profiles,
            Transform ammoPanel,
            HashSet<string> existingWeaponIds,
            string weaponId,
            string groupName,
            string fullSpriteFile,
            string emptySpriteFile,
            int count,
            int perRow,
            Vector2 pipSize,
            Vector2 spacing)
        {
            if (existingWeaponIds.Contains(weaponId))
            {
                return;
            }

            Sprite fullSprite = LoadHudSprite(fullSpriteFile);
            Sprite emptySprite = LoadHudSprite(emptySpriteFile);

            // 재실행 대비: 프로필 없이 그룹만 남아 있으면 지우고 다시 만든다.
            Transform stale = ammoPanel.Find(groupName);
            if (stale != null)
            {
                UnityEngine.Object.DestroyImmediate(stale.gameObject);
            }

            GameObject root = CreateUiObject(groupName, ammoPanel);
            SetRect(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -14f), new Vector2(344f, 48f));
            var group = root.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var pips = new Image[count];
            for (int i = 0; i < count; i++)
            {
                int row = i / perRow;
                int column = i % perRow;
                GameObject pip = CreateUiObject($"Pip_{i}", root.transform);
                SetRect(pip, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(column * spacing.x, -row * spacing.y), pipSize);
                var image = pip.AddComponent<Image>();
                image.sprite = fullSprite;
                image.raycastTarget = false;
                pips[i] = image;
            }

            root.SetActive(false);   // ActionHudPresenter.SetAmmoProfile이 장착 무기에 맞춰 켠다

            profiles.arraySize += 1;
            SerializedProperty element =
                profiles.GetArrayElementAtIndex(profiles.arraySize - 1);
            element.FindPropertyRelative("WeaponId").stringValue = weaponId;
            element.FindPropertyRelative("Root").objectReferenceValue = root;
            element.FindPropertyRelative("Group").objectReferenceValue = group;
            element.FindPropertyRelative("PipFullSprite").objectReferenceValue = fullSprite;
            element.FindPropertyRelative("PipEmptySprite").objectReferenceValue = emptySprite;
            element.FindPropertyRelative("GaugeFill").objectReferenceValue = null;

            SerializedProperty pipsProperty = element.FindPropertyRelative("Pips");
            pipsProperty.arraySize = pips.Length;
            for (int i = 0; i < pips.Length; i++)
            {
                pipsProperty.GetArrayElementAtIndex(i).objectReferenceValue = pips[i];
            }

            existingWeaponIds.Add(weaponId);
        }

        /// <summary>
        /// SoldierAimVisual._weapons에 권총(인덱스 5) 엔트리를 보강한다 —
        /// SoldierAimVisual.TryApplyDebugWeapon의 weapon.handgun 매핑과 짝.
        /// </summary>
        private static void EnsureHandVisualEntry(Scene scene)
        {
            SoldierAimVisual visual = FindSingle<SoldierAimVisual>(scene);
            var serialized = new SerializedObject(visual);
            SerializedProperty weapons = serialized.FindProperty("_weapons");
            if (weapons == null || !weapons.isArray || weapons.arraySize < 5)
            {
                throw new InvalidOperationException(
                    "SoldierAimVisual._weapons가 기존 5종보다 적습니다 — 먼저 군인 비주얼 셋업 메뉴를 실행하세요.");
            }

            Sprite pistolSprite = LoadFirstSprite(PistolHandSpritePath);
            if (weapons.arraySize < 6)
            {
                weapons.arraySize = 6;
            }

            SerializedProperty entry = weapons.GetArrayElementAtIndex(5);
            entry.FindPropertyRelative("Name").stringValue = "권총";
            entry.FindPropertyRelative("Sprite").objectReferenceValue = pistolSprite;
            // 권총 아트는 24px 캔버스의 왼쪽(x1~9)에만 그려져 있어 중앙 피벗 기준 전체가
            // 뒤쪽이다 — 그립이 손에 오도록 크게 앞으로 당긴다.
            // SoldierVisualSceneSetup의 권총 엔트리와 반드시 같은 값이어야 한다.
            entry.FindPropertyRelative("GripOffset").vector2Value = new Vector2(0.45f, 0.025f);
            entry.FindPropertyRelative("MuzzleOffset").vector2Value = new Vector2(0.35f, 0.125f);
            // 권총은 짧아서 위쪽 조준의 어깨 뒤 연출에 통째로 가려진다 — 항상 몸 앞에 그린다.
            entry.FindPropertyRelative("AlwaysInFront").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// 상단 배너 리본 — 전투 힌트 UI(TargetSelectPromptSceneSetup)와 같은
        /// 디자인 언어(둥근 테두리 + 어두운 채움 + 키캡)로, 목표 문구 행과
        /// T 스킵 키캡 행을 쌓는다. 폭은 문구 길이에 맞춰 늘어난다.
        /// 멱등 — 이전 평문 배너와 재실행 잔재를 지우고 새로 만든다.
        /// </summary>
        private static TutorialBannerView EnsureBannerRibbon(
            GameObject hudCanvas,
            TMP_FontAsset koreanFont)
        {
            DestroyStaleChild(hudCanvas, LegacyBannerObjectName);
            DestroyStaleChild(hudCanvas, BannerObjectName);

            Sprite rounded =
                AssetDatabase.GetBuiltinExtraResource<Sprite>(RoundedSpritePath);

            GameObject root = CreateUiObject(BannerObjectName, hudCanvas.transform);
            // 카드 모드 패널보다는 위, 일시정지 오버레이보다는 아래.
            root.transform.SetAsLastSibling();
            Transform pausePanel = hudCanvas.transform.Find(PauseMenuPanelName);
            if (pausePanel != null)
            {
                root.transform.SetSiblingIndex(pausePanel.GetSiblingIndex());
            }

            SetRect(root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(600f, 70f));

            var layout = root.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 8, 8);
            layout.spacing = 3f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var fitter = root.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject border = CreateUiObject("Border", root.transform);
            StretchRect(border, Vector2.zero, Vector2.zero);
            border.AddComponent<LayoutElement>().ignoreLayout = true;
            AddSlicedImage(border, rounded, RibbonBorderColor);

            GameObject fill = CreateUiObject("Fill", root.transform);
            StretchRect(fill, new Vector2(2f, 2f), new Vector2(-2f, -2f));
            fill.AddComponent<LayoutElement>().ignoreLayout = true;
            AddSlicedImage(fill, rounded, RibbonFillColor);

            // ── 1행: ◆ 목표 문구 ◆ ──
            GameObject messageRow = CreateUiObject("MessageRow", root.transform);
            var messageLayout = messageRow.AddComponent<HorizontalLayoutGroup>();
            messageLayout.spacing = 12f;
            messageLayout.childAlignment = TextAnchor.MiddleCenter;
            messageLayout.childControlWidth = true;
            messageLayout.childControlHeight = true;
            messageLayout.childForceExpandWidth = false;
            messageLayout.childForceExpandHeight = false;

            CreateBannerText(messageRow.transform, "LeftDiamond",
                koreanFont, 12f, "◆", OrnamentColor);
            TMP_Text message = CreateBannerText(messageRow.transform, "MessageText",
                koreanFont, 22f, string.Empty, MessageColor);
            CreateBannerText(messageRow.transform, "RightDiamond",
                koreanFont, 12f, "◆", OrnamentColor);

            // ── 2행: [T] 스킵 안내 ──
            GameObject skipRow = CreateUiObject("SkipRow", root.transform);
            var skipLayout = skipRow.AddComponent<HorizontalLayoutGroup>();
            skipLayout.spacing = 6f;
            skipLayout.childAlignment = TextAnchor.MiddleCenter;
            skipLayout.childControlWidth = true;
            skipLayout.childControlHeight = true;
            skipLayout.childForceExpandWidth = false;
            skipLayout.childForceExpandHeight = false;

            GameObject keycap = CreateUiObject("SkipKeycap", skipRow.transform);
            var keycapLayout = keycap.AddComponent<LayoutElement>();
            keycapLayout.preferredWidth = 24f;
            keycapLayout.preferredHeight = 20f;
            keycapLayout.minWidth = 24f;
            keycapLayout.minHeight = 20f;
            GameObject keycapBorder =
                CreateUiObject("KeycapBorder", keycap.transform);
            StretchRect(keycapBorder, Vector2.zero, Vector2.zero);
            AddSlicedImage(keycapBorder, rounded, KeycapBorderColor);
            GameObject keycapFill = CreateUiObject("KeycapFill", keycap.transform);
            StretchRect(keycapFill, new Vector2(1.5f, 1.5f), new Vector2(-1.5f, -1.5f));
            AddSlicedImage(keycapFill, rounded, KeycapFillColor);
            TMP_Text keycapText = CreateBannerText(keycap.transform, "KeycapText",
                koreanFont, 11f, "T", KeycapTextColor);
            var keycapTextRect = keycapText.rectTransform;
            keycapTextRect.anchorMin = Vector2.zero;
            keycapTextRect.anchorMax = Vector2.one;
            keycapTextRect.offsetMin = Vector2.zero;
            keycapTextRect.offsetMax = new Vector2(0f, 1f);

            CreateBannerText(skipRow.transform, "SkipText",
                koreanFont, 13f, "튜토리얼 안내 끄기 — 다시 표시되지 않음", SubduedColor);

            var view = root.AddComponent<TutorialBannerView>();
            var viewSerialized = new SerializedObject(view);
            viewSerialized.FindProperty("_message").objectReferenceValue = message;
            viewSerialized.ApplyModifiedPropertiesWithoutUndo();

            // TutorialFlowController의 첫 SetBanner가 켜기 전까지는 꺼져 있는다.
            root.SetActive(false);
            return view;
        }

        private static TMP_Text CreateBannerText(
            Transform parent,
            string name,
            TMP_FontAsset koreanFont,
            float fontSize,
            string value,
            Color color)
        {
            GameObject go = CreateUiObject(name, parent);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = koreanFont;
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private static void AddSlicedImage(GameObject go, Sprite rounded, Color color)
        {
            var image = go.AddComponent<Image>();
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
        }

        private static void StretchRect(
            GameObject go,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void DestroyStaleChild(GameObject parent, string childName)
        {
            Transform stale = parent.transform.Find(childName);
            if (stale != null)
            {
                UnityEngine.Object.DestroyImmediate(stale.gameObject);
            }
        }

        /// <summary>
        /// 화면 중앙 하단의 "이 키를 눌러보세요" 프롬프트 패널 — 어두운 배경판 + 문구.
        /// 평소 비활성이며 TutorialFlowController가 프롬프트 표시 중에만 켠다.
        /// </summary>
        private static void EnsurePromptPanel(
            GameObject hudCanvas,
            TMP_FontAsset koreanFont,
            out GameObject promptRoot,
            out TMP_Text promptText)
        {
            Transform stale = hudCanvas.transform.Find(PromptPanelName);
            if (stale != null)
            {
                UnityEngine.Object.DestroyImmediate(stale.gameObject);
            }

            promptRoot = CreateUiObject(PromptPanelName, hudCanvas.transform);
            promptRoot.transform.SetAsLastSibling();
            SetRect(promptRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(720f, 150f));

            var backdrop = promptRoot.AddComponent<Image>();
            backdrop.sprite = LoadHudSprite("ui_actionhud_panel.png");
            backdrop.type = Image.Type.Sliced;
            backdrop.pixelsPerUnitMultiplier = 0.5f;
            backdrop.color = new Color(0.07f, 0.06f, 0.1f, 0.88f);
            backdrop.raycastTarget = false;

            GameObject textGo = CreateUiObject(PromptTextName, promptRoot.transform);
            var rect = textGo.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(16f, 12f);
            rect.offsetMax = new Vector2(-16f, -12f);

            var text = textGo.AddComponent<TextMeshProUGUI>();
            text.font = koreanFont;
            text.fontSize = 30f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color32(0xF5, 0xEF, 0xE0, 0xFF);
            text.raycastTarget = false;
            text.text = string.Empty;
            promptText = text;

            promptRoot.SetActive(false);
        }

        private static TutorialFlowController EnsureFlowController(Scene scene)
        {
            List<TutorialFlowController> found =
                FindComponents<TutorialFlowController>(scene);
            if (found.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Expected at most one TutorialFlowController, found {found.Count}.");
            }

            if (found.Count == 1)
            {
                return found[0];
            }

            var flowGo = new GameObject(FlowObjectName);
            SceneManager.MoveGameObjectToScene(flowGo, scene);
            return flowGo.AddComponent<TutorialFlowController>();
        }

        private static Scene OpenScene(string scenePath)
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.path == scenePath)
            {
                return active;
            }

            return EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }

        private static void SaveScene(Scene scene, string scenePath)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, scenePath, false))
            {
                throw new InvalidOperationException(
                    $"Could not save the patched scene: {scenePath}");
            }
        }

        private static TMP_FontAsset LoadKoreanFont()
        {
            var koreanFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontAssetPath);
            if (koreanFont == null)
            {
                throw new InvalidOperationException(
                    "Missing Korean TMP font: " + KoreanFontAssetPath);
            }

            return koreanFont;
        }

        private static WeaponData LoadPistolWeapon()
        {
            var pistol = AssetDatabase.LoadAssetAtPath<WeaponData>(PistolWeaponAssetPath);
            if (pistol == null)
            {
                throw new InvalidOperationException(
                    "Missing pistol weapon asset: " + PistolWeaponAssetPath);
            }

            return pistol;
        }

        private static Sprite LoadHudSprite(string fileName)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                ActionHudArtRoot + "/" + fileName);
            if (sprite == null)
            {
                throw new InvalidOperationException(
                    $"{fileName} 없음 — 'Game/Setup/6. Build Action HUD Assets'를 먼저 실행하세요.");
            }

            return sprite;
        }

        private static Sprite LoadFirstSprite(string assetPath)
        {
            foreach (UnityEngine.Object asset in
                AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (asset is Sprite sprite)
                {
                    return sprite;
                }
            }

            throw new InvalidOperationException("Missing sprite asset: " + assetPath);
        }

        private static GameObject CreateUiObject(string name, Transform parent)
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

        private static List<T> FindComponents<T>(Scene scene) where T : Component
        {
            var result = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                result.AddRange(root.GetComponentsInChildren<T>(true));
            }

            return result;
        }

        private static T FindSingle<T>(Scene scene) where T : Component
        {
            List<T> matches = FindComponents<T>(scene);
            if (matches.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Expected one {typeof(T).Name}, found {matches.Count}.");
            }

            return matches[0];
        }
    }
}
