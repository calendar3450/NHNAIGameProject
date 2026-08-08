using System.Reflection;
using Game.Battle;
using Game.GameFlow;
using Game.Rewards;
using Game.UI.Rewards;
using Game.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// 보스 총기 보상 콘텐츠(CONTENT_DATA 9.2)를 구성한다:
    /// 소총·화염방사기 WeaponData, 보스 보상 테이블(5칸, 총기 1 확정 + 4칸 75/25),
    /// 일반 테이블 총기 풀, 그리고 두 개발 씬의 보스 방 플래그·배선·보상 슬롯 5칸 확장.
    /// 멱등 — 재실행 시 값과 배선을 갱신한다.
    /// </summary>
    public static class BossRewardContentBuilder
    {
        private const string SniperAssetPath = "Assets/ScriptableObjects/Weapons/Weapon_Sniper.asset";
        private const string RifleAssetPath = "Assets/ScriptableObjects/Weapons/Weapon_Rifle.asset";
        private const string FlamethrowerAssetPath = "Assets/ScriptableObjects/Weapons/Weapon_Flamethrower.asset";
        private const string NormalTablePath = "Assets/ScriptableObjects/Rewards/RewardTable_Normal.asset";
        private const string BossTablePath = "Assets/ScriptableObjects/Rewards/RewardTable_Boss.asset";

        private static readonly string[] ScenePaths =
        {
            "Assets/Scenes/Development/Dev_ActionEnemy.unity",
            "Assets/Scenes/Development/Dev_Integration.unity",
        };

        private const int BossSlotCount = 5;

        [MenuItem("Game/Setup/8. Build Boss Weapon Reward Content")]
        public static void Build()
        {
            // Keep both reward tables on the same exact 12-card approved pool even
            // when this builder is run independently or repeatedly.
            MvpCardContentBuilder.EnsureContent();
            WeaponData sniper = AssetDatabase.LoadAssetAtPath<WeaponData>(SniperAssetPath);
            RewardTableData normalTable = AssetDatabase.LoadAssetAtPath<RewardTableData>(NormalTablePath);
            if (sniper == null || normalTable == null)
            {
                Debug.LogError(
                    "[BossRewardContentBuilder] 기본 데이터가 없습니다 — 'Game/Setup/1. Create M2 Data Assets'를 먼저 실행하세요.");
                return;
            }

            WeaponData rifle = CreateRifle();
            WeaponData flamethrower = CreateFlamethrower();
            var gunPool = new[] { rifle, flamethrower };

            // 일반 테이블: 25% 총기 슬롯이 실제 총기를 지급하도록 풀만 연결 (확정 0 유지 — 9.1)
            normalTable.GunPool = gunPool;
            normalTable.GuaranteedGunSlots = 0;
            EditorUtility.SetDirty(normalTable);
            ValidateTable(normalTable);

            RewardTableData bossTable = LoadOrCreate<RewardTableData>(BossTablePath, created =>
            {
                created.Id = "reward-boss";
            });
            bossTable.CardPool = (Game.Cards.CardData[])normalTable.CardPool.Clone();
            bossTable.CardProbability = 0.75f;
            bossTable.SlotCount = BossSlotCount;
            bossTable.GunPool = gunPool;
            bossTable.GuaranteedGunSlots = 1;
            EditorUtility.SetDirty(bossTable);
            ValidateTable(bossTable);

            AssetDatabase.SaveAssets();

            foreach (string scenePath in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
                {
                    Debug.LogWarning($"[BossRewardContentBuilder] {scenePath} 없음 — 건너뜁니다.");
                    continue;
                }

                Scene scene = SceneManager.GetActiveScene();
                if (scene.path != scenePath)
                {
                    scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                }

                if (!WireScene(scene, sniper, rifle, flamethrower, bossTable))
                {
                    continue;
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, scenePath);
                Debug.Log($"[BossRewardContentBuilder] {scenePath} 보스 보상 배선 완료.");
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[BossRewardContentBuilder] 보스 총기 보상 콘텐츠 준비 완료.");
        }

        private static WeaponData CreateRifle()
        {
            // 액션 확정 피해 8 (CONTENT_DATA 4.2) — 나머지는 임시 확정 수치
            WeaponData rifle = LoadOrCreate<WeaponData>(RifleAssetPath, created =>
            {
                created.FireRate = 6f;
                created.ProjectileSpeed = 21f;
                created.Spread = 3f;
                created.MagazineCapacity = 30;
                created.MaxReserveAmmo = 999;
                created.ReloadTime = 1.8f;
            });
            rifle.Id = StandardWeaponIds.Rifle;
            rifle.DisplayName = "소총";
            rifle.Damage = 8;
            EditorUtility.SetDirty(rifle);
            return rifle;
        }

        private static WeaponData CreateFlamethrower()
        {
            // 액션 확정 즉시 피해 3 (CONTENT_DATA 4.2) — 화상 부여는 후속, 나머지는 임시 확정
            WeaponData flamethrower = LoadOrCreate<WeaponData>(FlamethrowerAssetPath, created =>
            {
                created.FireRate = 10f;
                created.ProjectileSpeed = 9f;
                created.Spread = 8f;
                created.MagazineCapacity = 60;
                created.MaxReserveAmmo = 999;
                created.ReloadTime = 2f;
            });
            flamethrower.Id = StandardWeaponIds.Flamethrower;
            flamethrower.DisplayName = "화염방사기";
            flamethrower.Damage = 3;
            EditorUtility.SetDirty(flamethrower);
            return flamethrower;
        }

        private static bool WireScene(
            Scene scene,
            WeaponData sniper,
            WeaponData rifle,
            WeaponData flamethrower,
            RewardTableData bossTable)
        {
            ActionBattleController battle = FindComponent<ActionBattleController>(scene);
            RewardFlowController rewardFlow = FindComponent<RewardFlowController>(scene);
            RewardPanelPresenter rewardPanel = FindComponent<RewardPanelPresenter>(scene);
            FloorPortal portal = FindComponent<FloorPortal>(scene);
            if (battle == null || rewardFlow == null || rewardPanel == null)
            {
                Debug.LogWarning(
                    $"[BossRewardContentBuilder] {scene.path}에 전투/보상 구성 요소가 없습니다 — Setup 2/3을 먼저 실행하세요.");
                return false;
            }

            SetPrivateField(battle, "_weaponCatalog", new[] { sniper, rifle, flamethrower });
            SetPrivateField(rewardFlow, "_bossRewardTable", bossTable);

            // 층 이동 시 무기 인벤토리를 이월할 수 있게 포탈에 전투 조립자를 배선한다.
            if (portal != null)
            {
                SetPrivateField(portal, "_battle", battle);
            }

            // 보스 방 표시 — FloorPortal이 참조하는 방(관례상 마지막 방)이 보스 방이다.
            Room bossRoom = portal != null
                ? (Room)GetPrivateField(portal, "_bossRoom")
                : null;
            if (bossRoom != null)
            {
                SetPrivateField(bossRoom, "_isBossRoom", true);
            }
            else
            {
                Debug.LogWarning(
                    $"[BossRewardContentBuilder] {scene.path}에서 보스 방을 찾지 못했습니다 (FloorPortal._bossRoom 비어 있음).");
            }

            RebuildSlots(rewardPanel);
            return true;
        }

        /// <summary>보상 슬롯을 보스 후보 수(5)에 맞춰 재구성한다. 일반 보상(3)은 남는 슬롯이 자동 비활성화된다.</summary>
        private static void RebuildSlots(RewardPanelPresenter rewardPanel)
        {
            Transform panel = rewardPanel.transform;
            for (int i = panel.childCount - 1; i >= 0; i--)
            {
                Transform child = panel.GetChild(i);
                if (child.name.StartsWith("RewardSlot_"))
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            var slots = new RewardSlotView[BossSlotCount];
            float spacing = 260f;
            float startX = -spacing * (BossSlotCount - 1) / 2f;   // 5칸: -520 ~ 520
            for (int i = 0; i < BossSlotCount; i++)
            {
                slots[i] = CreateRewardSlot(
                    panel, $"RewardSlot_{i}", new Vector2(startX + spacing * i, 20f));
            }

            SetPrivateField(rewardPanel, "_slots", slots);
        }

        /// <summary>DevActionEnemySceneSetup.CreateRewardSlot과 같은 레이아웃 (CardView 프리팹 준용).</summary>
        private static RewardSlotView CreateRewardSlot(Transform parent, string name, Vector2 anchoredPosition)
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

        private static Text CreateLegacyText(Transform parent, string name, Vector2 anchoredPosition, Vector2 size, TextAnchor alignment, string value)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            var text = go.GetComponent<Text>();
            text.font = KoreanFontUtility.LoadLegacyKoreanFont();
            text.fontSize = 20;
            text.text = value;
            text.alignment = alignment;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static void ValidateTable(RewardTableData table)
        {
            if (!table.TryValidate(out string error))
            {
                Debug.LogError($"[BossRewardContentBuilder] {table.name} 검증 실패: {error}", table);
            }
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

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
            {
                Debug.LogError($"[BossRewardContentBuilder] '{target.GetType().Name}.{fieldName}' 필드가 없습니다.");
                return;
            }

            field.SetValue(target, value);
            if (target is Object unityObject)
            {
                EditorUtility.SetDirty(unityObject);
            }
        }

        private static object GetPrivateField(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            return field?.GetValue(target);
        }
    }
}
