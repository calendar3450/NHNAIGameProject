using System;
using Game.Enemies;
using Game.UI.Cards.Demo;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Authors only the Warlord's card-mode pattern and presentation mappings.
    /// It deliberately does not invoke or modify action-mode boss content.
    /// </summary>
    public static class BossWarlordCardModeContentBuilder
    {
        public const string PatternPath =
            "Assets/ScriptableObjects/EnemyCardPatterns/EnemyCardPattern_BossWarlord.asset";
        public const string EnemyPath =
            "Assets/ScriptableObjects/Enemies/Enemy_BossWarlord.asset";
        public const string EnemyViewCatalogPath =
            "Assets/ScriptableObjects/UI/CardMode/EnemyCardViewCatalog.asset";
        public const string IntentCatalogPath =
            "Assets/ScriptableObjects/UI/CardMode/IntentPresentationCatalog.asset";
        public const string BossIdleSheetPath =
            "Assets/Art/Sprites/Enemies/boss_warlord_idle_sheet.png";
        public const string ModeSealIconPath =
            "Assets/Art/UI/CardMode/Icons/icon_intent_harmful.png";
        public const string CardDemoFontPath =
            "Assets/Art/Fonts/NanumGothic CardDemo SDF.asset";
        public const string GameScenePath = "Assets/Scenes/Game.unity";

        [MenuItem("Game/Setup/15. Build Boss Warlord Card Mode Content", false, 1015)]
        public static void BuildContent()
        {
            EnemyCardPatternData pattern =
                AssetDatabase.LoadAssetAtPath<EnemyCardPatternData>(PatternPath);
            if (pattern == null)
            {
                pattern = ScriptableObject.CreateInstance<EnemyCardPatternData>();
                AssetDatabase.CreateAsset(pattern, PatternPath);
            }

            pattern.Id = "card-pattern.boss-warlord";
            pattern.ResetCursorOnSuccessfulManualExit = true;
            pattern.Steps = new[]
            {
                Attack("boss.warlord.machine-gun", "기관총 연사", 1, 9),
                Attack("boss.warlord.homing-volley", "유도탄 집중사격", 5, 2),
                Attack("boss.warlord.precision-strike", "유도탄 정밀 타격", 14, 1),
                new EnemyCardPatternStepData
                {
                    Id = "boss.warlord.mode-seal",
                    DisplayName = "모드 전환 봉인",
                    ActionType = EnemyCardActionType.ModeSeal,
                    ModeSealCardTurns = 2
                },
                Attack("boss.warlord.strong-barrage", "강한 탄막", 4, 5)
            };
            EditorUtility.SetDirty(pattern);

            EnemyData boss = RequireAsset<EnemyData>(EnemyPath);
            boss.CardPattern = pattern;
            EditorUtility.SetDirty(boss);

            EnemyCardViewCatalog enemyViews =
                RequireAsset<EnemyCardViewCatalog>(EnemyViewCatalogPath);
            enemyViews.Upsert(
                "boss.warlord",
                RequireSpriteFrame(BossIdleSheetPath, "boss_warlord_idle_0"));
            EditorUtility.SetDirty(enemyViews);

            IntentPresentationCatalog intents =
                RequireAsset<IntentPresentationCatalog>(IntentCatalogPath);
            intents.Upsert(
                IntentPresentationKey.ModeSeal,
                IntentPresentationCategory.ModeSeal,
                RequireAsset<Sprite>(ModeSealIconPath));
            EditorUtility.SetDirty(intents);

            AssetDatabase.SaveAssets();
            Debug.Log(
                "[BossWarlordCardModeContentBuilder] Built the five-step card pattern "
                + "and exact boss portrait/ModeSeal mappings without touching action content.");
        }

        [MenuItem("Game/Setup/15a. Patch Game Boss Intent Name", false, 1016)]
        public static void PatchGameIntentName()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()
                || !string.Equals(scene.path, GameScenePath, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Open '{GameScenePath}' as the active scene before patching the boss intent HUD.");
            }
            if (scene.isDirty)
            {
                throw new InvalidOperationException(
                    "The Game scene must be clean before the bounded HUD patch runs.");
            }

            EnemyIntentHudPresenter presenter = FindSceneIntentPresenter(scene);
            var serialized = new SerializedObject(presenter);
            SerializedProperty nameProperty =
                serialized.FindProperty("displayNameText");
            SerializedProperty valueProperty = serialized.FindProperty("valueText");
            TMP_Text value = valueProperty.objectReferenceValue as TMP_Text;
            if (nameProperty == null || value == null)
            {
                throw new InvalidOperationException(
                    "The Game enemy intent presenter is missing its value binding.");
            }

            TMP_Text displayName = nameProperty.objectReferenceValue as TMP_Text;
            if (displayName == null)
            {
                Transform existing = presenter.transform.Find("ActionName");
                GameObject nameObject = existing != null
                    ? existing.gameObject
                    : new GameObject(
                        "ActionName",
                        typeof(RectTransform),
                        typeof(TextMeshProUGUI));
                if (existing == null)
                {
                    Undo.RegisterCreatedObjectUndo(
                        nameObject,
                        "Add boss card intent name");
                    nameObject.transform.SetParent(presenter.transform, false);
                }
                displayName = nameObject.GetComponent<TMP_Text>();
            }

            CopyTextStyle(value, displayName);
            ConfigureTextRect(
                displayName.rectTransform,
                new Vector2(20f, 17f),
                new Vector2(150f, 28f));
            displayName.fontSize = 20f;
            displayName.enableAutoSizing = true;
            displayName.fontSizeMin = 13f;
            displayName.fontSizeMax = 20f;
            displayName.textWrappingMode = TextWrappingModes.NoWrap;
            displayName.overflowMode = TextOverflowModes.Truncate;
            displayName.text = string.Empty;
            nameProperty.objectReferenceValue = displayName;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            ConfigureTextRect(
                value.rectTransform,
                new Vector2(-28f, -18f),
                new Vector2(76f, 28f));
            EditorUtility.SetDirty(presenter);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException("Failed to save the bounded Game HUD patch.");
            }

            ClearCardDemoDynamicFontCache();
            AssetDatabase.SaveAssets();

            Debug.Log(
                "[BossWarlordCardModeContentBuilder] Patched Game enemy intent with a dedicated one-line action name.");
        }

        private static EnemyCardPatternStepData Attack(
            string id,
            string displayName,
            int damagePerHit,
            int hitCount)
        {
            return new EnemyCardPatternStepData
            {
                Id = id,
                DisplayName = displayName,
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = damagePerHit,
                HitCount = hitCount
            };
        }

        private static T RequireAsset<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null
                ? asset
                : throw new InvalidOperationException($"Required asset is missing: {path}");
        }

        private static Sprite RequireSpriteFrame(string path, string frameName)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int index = 0; index < assets.Length; index++)
            {
                if (assets[index] is Sprite sprite
                    && string.Equals(sprite.name, frameName, StringComparison.Ordinal))
                {
                    return sprite;
                }
            }

            throw new InvalidOperationException(
                $"Required sprite frame '{frameName}' is missing from '{path}'.");
        }

        private static EnemyIntentHudPresenter FindSceneIntentPresenter(Scene scene)
        {
            EnemyIntentHudPresenter[] presenters =
                Resources.FindObjectsOfTypeAll<EnemyIntentHudPresenter>();
            EnemyIntentHudPresenter match = null;
            for (int index = 0; index < presenters.Length; index++)
            {
                EnemyIntentHudPresenter candidate = presenters[index];
                if (candidate.gameObject.scene != scene)
                {
                    continue;
                }
                if (match != null)
                {
                    throw new InvalidOperationException(
                        "Game must contain exactly one enemy intent presenter.");
                }
                match = candidate;
            }

            return match != null
                ? match
                : throw new InvalidOperationException(
                    "Game does not contain an enemy intent presenter.");
        }

        private static void CopyTextStyle(TMP_Text source, TMP_Text target)
        {
            target.font = source.font;
            target.fontSharedMaterial = source.fontSharedMaterial;
            target.color = source.color;
            target.alignment = TextAlignmentOptions.Center;
            target.raycastTarget = false;
        }

        private static void ConfigureTextRect(
            RectTransform rect,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        internal static void ClearCardDemoDynamicFontCache()
        {
            TMP_FontAsset font = RequireAsset<TMP_FontAsset>(CardDemoFontPath);
            font.ClearFontAssetData(setAtlasSizeToZero: true);
            EditorUtility.SetDirty(font);
        }
    }
}
