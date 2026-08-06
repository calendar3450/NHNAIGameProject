using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Battle;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using Game.Rewards;
using Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    public static class ProceduralCombatPromotionSceneSetup
    {
        public const string ScenePath = "Assets/Scenes/Game.unity";
        public const string EncounterSettingsPath =
            "Assets/ScriptableObjects/Combat/NormalEnemyEncounterSettings.asset";
        public const string EncounterCatalogPath =
            "Assets/ScriptableObjects/Combat/NormalEnemyEncounterCatalog.asset";

        private const string IndicatorRootName = "OffscreenEnemyIndicators";
        private const string IndicatorTemplateName = "OffscreenEnemyIndicatorTemplate";
        private const string CardPanelName = "M3CardBattlePanel";

        private static readonly string[] IndicatorArmNames =
        {
            "OutlineUpper",
            "OutlineLower",
            "ArmUpper",
            "ArmLower",
        };

        [MenuItem("Game/Setup/Build Dev And Promote Procedural Combat")]
        public static void BuildDevAndPromote()
        {
            EnsureNoDirtyScenes();
            NormalEnemyEncounterSettings settings =
                RequireAsset<NormalEnemyEncounterSettings>(EncounterSettingsPath);
            NormalEnemyEncounterCatalog catalog =
                ProceduralLevelSceneBuilder.PrepareEncounterCatalogForPromotion(
                    out bool catalogRequiresCreation);
            try
            {
                Scene gameScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                CreatePatchPlanUsing(gameScene, settings, catalog);
            }
            finally
            {
                if (catalogRequiresCreation)
                {
                    UnityEngine.Object.DestroyImmediate(catalog);
                }
            }

            if (!ProceduralLevelSceneBuilder.BuildForPromotion())
            {
                return;
            }

            Apply();
        }

        [MenuItem("Game/Setup/Promote Procedural Combat To Game")]
        public static void Apply()
        {
            EnsureNoDirtyScenes();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (SceneManager.GetActiveScene() != scene)
            {
                throw new InvalidOperationException("Game scene must be the active scene before promotion.");
            }

            PatchPlan plan = CreatePatchPlan(scene);
            if (plan.IsNoOp)
            {
                Debug.Log($"[ProceduralCombatPromotionSceneSetup] {ScenePath} is already promoted.");
                return;
            }

            Apply(plan);

            PatchPlan verification = CreatePatchPlan(scene);
            if (!verification.IsNoOp)
            {
                throw new InvalidOperationException(
                    $"Game promotion did not converge. Remaining creates={verification.CreateCount}, " +
                    $"updates={verification.UpdateCount}.");
            }

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException($"Failed to save promoted Game scene at {ScenePath}.");
            }

            Debug.Log(
                $"[ProceduralCombatPromotionSceneSetup] Promoted {ScenePath}: " +
                $"creates={plan.CreateCount}, updates={plan.UpdateCount}.");
        }

        /// <summary>
        /// Builds and validates the complete Game-scene patch without mutating or saving it.
        /// Tests use this boundary to prove that an authored scene is a no-op on a second pass.
        /// </summary>
        public static PatchPlan CreatePatchPlan(Scene scene)
        {
            NormalEnemyEncounterSettings settings =
                RequireAsset<NormalEnemyEncounterSettings>(EncounterSettingsPath);
            NormalEnemyEncounterCatalog catalog =
                RequireAsset<NormalEnemyEncounterCatalog>(EncounterCatalogPath);
            return CreatePatchPlanUsing(scene, settings, catalog);
        }

        private static PatchPlan CreatePatchPlanUsing(
            Scene scene,
            NormalEnemyEncounterSettings settings,
            NormalEnemyEncounterCatalog catalog)
        {
            ValidateTargetScene(scene);
            ValidateNoMissingScripts(scene);

            if (settings == null)
            {
                throw new InvalidOperationException(
                    "Normal enemy encounter settings are not configured.");
            }

            if (!settings.TryToTuning(out _, out string settingsError))
            {
                throw new InvalidOperationException(
                    $"Normal enemy encounter settings preflight failed: {settingsError}");
            }

            if (catalog == null)
            {
                throw new InvalidOperationException("Normal enemy encounter catalog is not configured.");
            }

            if (!catalog.TryBuildRuntimeData(out _, out _, out string catalogError))
            {
                throw new InvalidOperationException(
                    $"Normal enemy encounter catalog preflight failed: {catalogError}");
            }

            Camera camera = RequireSingleComponent<Camera>(scene);
            if (camera.gameObject != RequireSingleNamedObject(scene, "Main Camera"))
            {
                throw new InvalidOperationException("The existing Camera must remain on Main Camera.");
            }

            AudioListener[] listeners = FindComponents<AudioListener>(scene);
            if (listeners.Length > 1)
            {
                throw new InvalidOperationException(
                    $"Expected at most one AudioListener in Game but found {listeners.Length}.");
            }

            AudioListener listener = listeners.SingleOrDefault();
            if (listener != null && listener.gameObject != camera.gameObject)
            {
                throw new InvalidOperationException("The existing AudioListener must belong to the existing Camera.");
            }

            RequireSingleComponent<EventSystem>(scene);
            ActionBattleController battle = RequireSingleComponent<ActionBattleController>(scene);
            RequireSingleComponent<BattleModeController>(scene);
            RequireSingleComponent<CardDuelRunner>(scene);
            RequireSingleComponent<RewardFlowController>(scene);
            ProceduralLevelCoordinator coordinator = RequireSingleComponent<ProceduralLevelCoordinator>(scene);
            ActionHudPresenter hud = RequireSingleComponent<ActionHudPresenter>(scene);

            GameObject proceduralRoot = RequireSingleNamedObject(scene, "ProceduralLevelRoot");
            if (coordinator.gameObject != proceduralRoot)
            {
                throw new InvalidOperationException(
                    "ProceduralLevelCoordinator must remain on the existing ProceduralLevelRoot.");
            }

            GameObject cardPanel = RequireSingleNamedObject(scene, CardPanelName);
            if (cardPanel.transform.parent != hud.transform)
            {
                throw new InvalidOperationException(
                    $"{CardPanelName} must be a direct child of the existing ActionHUD.");
            }

            GameObject indicatorRoot = OptionalSingleNamedObject(scene, IndicatorRootName);
            if (indicatorRoot != null && indicatorRoot.transform.parent != hud.transform)
            {
                throw new InvalidOperationException(
                    $"{IndicatorRootName} must be a direct child of the existing ActionHUD.");
            }

            OffscreenEnemyIndicatorPresenter[] presenters = FindComponents<OffscreenEnemyIndicatorPresenter>(scene);
            if (presenters.Length > 1)
            {
                throw new InvalidOperationException(
                    $"Expected at most one {nameof(OffscreenEnemyIndicatorPresenter)} but found {presenters.Length}.");
            }

            OffscreenEnemyIndicatorPresenter presenter = presenters.SingleOrDefault();
            ValidatePresenterFieldContract();
            if (presenter != null && (indicatorRoot == null || presenter.gameObject != indicatorRoot))
            {
                throw new InvalidOperationException(
                    $"The existing {nameof(OffscreenEnemyIndicatorPresenter)} must be on {IndicatorRootName}.");
            }

            GameObject template = OptionalSingleNamedObject(scene, IndicatorTemplateName);
            if (template != null && (indicatorRoot == null || template.transform.parent != indicatorRoot.transform))
            {
                throw new InvalidOperationException(
                    $"{IndicatorTemplateName} must be a direct child of {IndicatorRootName}.");
            }

            var arms = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            for (int index = 0; index < IndicatorArmNames.Length; index++)
            {
                string armName = IndicatorArmNames[index];
                GameObject arm = OptionalSingleDirectChild(template, armName);

                arms.Add(armName, arm);
            }

            ValidateRectTransform(indicatorRoot, IndicatorRootName);
            ValidateRectTransform(template, IndicatorTemplateName);
            foreach (KeyValuePair<string, GameObject> arm in arms)
            {
                ValidateRectTransform(arm.Value, arm.Key);
                if (arm.Value != null && arm.Value.GetComponents<Image>().Length > 1)
                {
                    throw new InvalidOperationException($"{arm.Key} contains duplicate Image components.");
                }
            }

            if (indicatorRoot != null)
            {
                foreach (Image image in indicatorRoot.GetComponentsInChildren<Image>(true))
                {
                    if (!arms.Values.Contains(image.gameObject))
                    {
                        throw new InvalidOperationException(
                            $"Unexpected indicator Image '{image.name}' is outside the four template arms.");
                    }
                }
            }

            int createCount = 0;
            int updateCount = 0;
            if (listener == null) createCount++;
            if (indicatorRoot == null) createCount++;
            else if (!IsRootRectConfigured(indicatorRoot.GetComponent<RectTransform>())) updateCount++;
            if (presenter == null) createCount++;
            if (template == null) createCount++;
            else
            {
                if (!IsTemplateRectConfigured(template.GetComponent<RectTransform>())) updateCount++;
                if (template.activeSelf) updateCount++;
            }

            foreach (KeyValuePair<string, GameObject> arm in arms)
            {
                if (arm.Value == null)
                {
                    createCount++;
                    continue;
                }

                if (arm.Value.GetComponent<Image>() == null) createCount++;
            }

            if (indicatorRoot != null)
            {
                updateCount += indicatorRoot.GetComponentsInChildren<Image>(true)
                    .Count(image => image.raycastTarget);
            }

            if (GetReference(coordinator, "_normalEnemyEncounterSettings") != settings)
                updateCount++;
            if (GetReference(coordinator, "_normalEnemyEncounterCatalog") != catalog)
                updateCount++;

            if (presenter != null)
            {
                if (!presenter.enabled) updateCount++;
                if (GetReference(presenter, "_battle") != battle) updateCount++;
                if (GetReference(presenter, "_camera") != camera) updateCount++;
                if (GetReference(presenter, "_root") != indicatorRoot.GetComponent<RectTransform>())
                    updateCount++;
                if (GetReference(presenter, "_template") != template) updateCount++;
                if (GetReference(presenter, "_settings") != settings) updateCount++;
            }

            if (indicatorRoot != null
                && indicatorRoot.transform.GetSiblingIndex() != cardPanel.transform.GetSiblingIndex() - 1)
            {
                updateCount++;
            }

            return new PatchPlan(
                scene,
                settings,
                catalog,
                camera,
                battle,
                coordinator,
                hud,
                cardPanel,
                indicatorRoot,
                presenter,
                template,
                arms,
                createCount,
                updateCount);
        }

        private static void Apply(PatchPlan plan)
        {
            if (plan.Camera.GetComponent<AudioListener>() == null)
            {
                plan.Camera.gameObject.AddComponent<AudioListener>();
            }

            GameObject rootObject = plan.IndicatorRoot;
            if (rootObject == null)
            {
                rootObject = new GameObject(IndicatorRootName, typeof(RectTransform));
                rootObject.transform.SetParent(plan.Hud.transform, false);
            }

            RectTransform root = rootObject.GetComponent<RectTransform>();
            ConfigureRootRect(root);

            GameObject template = plan.Template;
            if (template == null)
            {
                template = new GameObject(IndicatorTemplateName, typeof(RectTransform));
                template.transform.SetParent(root, false);
            }

            ConfigureTemplateRect(template.GetComponent<RectTransform>());

            for (int index = 0; index < IndicatorArmNames.Length; index++)
            {
                string armName = IndicatorArmNames[index];
                GameObject arm = plan.Arms[armName];
                if (arm == null)
                {
                    arm = new GameObject(armName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    arm.transform.SetParent(template.transform, false);
                }

                Image image = arm.GetComponent<Image>();
                if (image == null)
                {
                    image = arm.AddComponent<Image>();
                }
            }

            template.SetActive(false);

            Image[] indicatorImages = rootObject.GetComponentsInChildren<Image>(true);
            for (int index = 0; index < indicatorImages.Length; index++)
            {
                indicatorImages[index].raycastTarget = false;
                EditorUtility.SetDirty(indicatorImages[index]);
            }

            OffscreenEnemyIndicatorPresenter presenter = plan.Presenter;
            if (presenter == null)
            {
                presenter = rootObject.AddComponent<OffscreenEnemyIndicatorPresenter>();
            }
            presenter.enabled = true;

            SetReference(plan.Coordinator, "_normalEnemyEncounterSettings", plan.Settings);
            SetReference(plan.Coordinator, "_normalEnemyEncounterCatalog", plan.Catalog);
            SetReference(presenter, "_battle", plan.Battle);
            SetReference(presenter, "_camera", plan.Camera);
            SetReference(presenter, "_root", root);
            SetReference(presenter, "_template", template);
            SetReference(presenter, "_settings", plan.Settings);

            int cardIndex = plan.CardPanel.transform.GetSiblingIndex();
            int targetIndex = rootObject.transform.GetSiblingIndex() < cardIndex
                ? cardIndex - 1
                : cardIndex;
            rootObject.transform.SetSiblingIndex(targetIndex);

            EditorUtility.SetDirty(rootObject);
            EditorUtility.SetDirty(template);
            EditorUtility.SetDirty(presenter);
            EditorSceneManager.MarkSceneDirty(plan.Scene);
        }

        private static void EnsureNoDirtyScenes()
        {
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene openScene = SceneManager.GetSceneAt(index);
                if (openScene.isDirty)
                {
                    throw new InvalidOperationException(
                        $"Save or discard changes in '{openScene.path}' before promoting Game.");
                }
            }
        }

        private static void ValidateTargetScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != ScenePath)
            {
                throw new InvalidOperationException($"Patch target must be the loaded scene at {ScenePath}.");
            }

            if (SceneManager.sceneCount != 1 || SceneManager.GetActiveScene() != scene)
            {
                throw new InvalidOperationException("Game must be the only open and active scene.");
            }
        }

        private static void ValidateNoMissingScripts(Scene scene)
        {
            foreach (GameObject gameObject in EnumerateSceneObjects(scene))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(gameObject) != 0)
                {
                    throw new InvalidOperationException(
                        $"Game scene contains a missing script on '{gameObject.name}'.");
                }
            }
        }

        private static T RequireSingleComponent<T>(Scene scene) where T : Component
        {
            T[] components = FindComponents<T>(scene);
            if (components.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Expected exactly one {typeof(T).Name} in Game but found {components.Length}.");
            }

            T component = components[0];
            if (component.gameObject.scene != scene)
            {
                throw new InvalidOperationException($"{typeof(T).Name} is outside the target Game scene.");
            }

            return component;
        }

        private static T[] FindComponents<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true))
                .Where(component => component != null && component.gameObject.scene == scene)
                .ToArray();

        private static GameObject RequireSingleNamedObject(Scene scene, string name) =>
            OptionalSingleNamedObject(scene, name)
            ?? throw new InvalidOperationException($"Required Game object '{name}' was not found.");

        private static GameObject OptionalSingleNamedObject(Scene scene, string name)
        {
            GameObject[] matches = EnumerateSceneObjects(scene)
                .Where(gameObject => gameObject.name == name)
                .ToArray();
            if (matches.Length > 1)
            {
                throw new InvalidOperationException(
                    $"Expected at most one Game object named '{name}' but found {matches.Length}.");
            }

            return matches.SingleOrDefault();
        }

        private static GameObject OptionalSingleDirectChild(GameObject parent, string name)
        {
            if (parent == null)
            {
                return null;
            }

            GameObject[] matches = Enumerable.Range(0, parent.transform.childCount)
                .Select(index => parent.transform.GetChild(index).gameObject)
                .Where(gameObject => gameObject.name == name)
                .ToArray();
            if (matches.Length > 1)
            {
                throw new InvalidOperationException(
                    $"Expected at most one direct child named '{name}' under '{parent.name}' " +
                    $"but found {matches.Length}.");
            }

            return matches.SingleOrDefault();
        }

        private static IEnumerable<GameObject> EnumerateSceneObjects(Scene scene) =>
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Where(transform => transform != null && transform.gameObject.scene == scene)
                .Select(transform => transform.gameObject);

        private static void ValidateRectTransform(GameObject gameObject, string name)
        {
            if (gameObject != null && gameObject.GetComponent<RectTransform>() == null)
            {
                throw new InvalidOperationException($"Existing UI object '{name}' has no RectTransform.");
            }
        }

        private static UnityEngine.Object GetReference(UnityEngine.Object target, string propertyName)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName)
                ?? throw new MissingFieldException(target.GetType().FullName, propertyName);
            if (property.propertyType != SerializedPropertyType.ObjectReference)
            {
                throw new InvalidOperationException(
                    $"Serialized property {target.GetType().Name}.{propertyName} is not an object reference.");
            }

            return property.objectReferenceValue;
        }

        private static void ValidatePresenterFieldContract()
        {
            ValidateField("_battle", typeof(ActionBattleController));
            ValidateField("_camera", typeof(Camera));
            ValidateField("_root", typeof(RectTransform));
            ValidateField("_template", typeof(GameObject));
            ValidateField("_settings", typeof(NormalEnemyEncounterSettings));

            static void ValidateField(string name, Type expectedType)
            {
                FieldInfo field = typeof(OffscreenEnemyIndicatorPresenter).GetField(
                    name,
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (field == null || field.FieldType != expectedType)
                {
                    throw new MissingFieldException(
                        typeof(OffscreenEnemyIndicatorPresenter).FullName,
                        name);
                }
            }
        }

        private static void SetReference(
            UnityEngine.Object target,
            string propertyName,
            UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName)
                ?? throw new MissingFieldException(target.GetType().FullName, propertyName);
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static T RequireAsset<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null
                ? asset
                : throw new InvalidOperationException($"Missing required asset: {path}");
        }

        private static bool IsRootRectConfigured(RectTransform rect) =>
            rect.anchorMin == Vector2.zero
            && rect.anchorMax == Vector2.one
            && rect.offsetMin == Vector2.zero
            && rect.offsetMax == Vector2.zero;

        private static void ConfigureRootRect(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static bool IsTemplateRectConfigured(RectTransform rect) =>
            rect.anchorMin == new Vector2(0.5f, 0.5f)
            && rect.anchorMax == new Vector2(0.5f, 0.5f)
            && rect.sizeDelta == Vector2.zero;

        private static void ConfigureTemplateRect(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
        }

        public sealed class PatchPlan
        {
            internal PatchPlan(
                Scene scene,
                NormalEnemyEncounterSettings settings,
                NormalEnemyEncounterCatalog catalog,
                Camera camera,
                ActionBattleController battle,
                ProceduralLevelCoordinator coordinator,
                ActionHudPresenter hud,
                GameObject cardPanel,
                GameObject indicatorRoot,
                OffscreenEnemyIndicatorPresenter presenter,
                GameObject template,
                IReadOnlyDictionary<string, GameObject> arms,
                int createCount,
                int updateCount)
            {
                Scene = scene;
                Settings = settings;
                Catalog = catalog;
                Camera = camera;
                Battle = battle;
                Coordinator = coordinator;
                Hud = hud;
                CardPanel = cardPanel;
                IndicatorRoot = indicatorRoot;
                Presenter = presenter;
                Template = template;
                Arms = arms;
                CreateCount = createCount;
                UpdateCount = updateCount;
            }

            public int CreateCount { get; }
            public int UpdateCount { get; }
            public bool IsNoOp => CreateCount == 0 && UpdateCount == 0;

            internal Scene Scene { get; }
            internal NormalEnemyEncounterSettings Settings { get; }
            internal NormalEnemyEncounterCatalog Catalog { get; }
            internal Camera Camera { get; }
            internal ActionBattleController Battle { get; }
            internal ProceduralLevelCoordinator Coordinator { get; }
            internal ActionHudPresenter Hud { get; }
            internal GameObject CardPanel { get; }
            internal GameObject IndicatorRoot { get; }
            internal OffscreenEnemyIndicatorPresenter Presenter { get; }
            internal GameObject Template { get; }
            internal IReadOnlyDictionary<string, GameObject> Arms { get; }
        }
    }
}
