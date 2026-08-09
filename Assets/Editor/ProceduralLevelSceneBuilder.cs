using System;
using System.Linq;
using Game.ActionMode;
using Game.Battle;
using Game.Cards;
using Game.Enemies;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure;
using Game.Infrastructure.Pooling;
using Game.Rewards;
using Game.UI;
using Game.UI.Cards;
using Game.UI.Rewards;
using Game.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace Game.EditorTools
{
    public static class ProceduralLevelSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Development/Dev_ProceduralLevel.unity";
        public const string GameScenePath = "Assets/Scenes/Game.unity";
        public const string EncounterSettingsPath =
            "Assets/ScriptableObjects/Combat/NormalEnemyEncounterSettings.asset";
        public const string EncounterCatalogPath =
            "Assets/ScriptableObjects/Combat/NormalEnemyEncounterCatalog.asset";

        private const string InputPath = "Assets/Settings/Input/GameControls.inputactions";
        private const string WeaponPath = "Assets/ScriptableObjects/Weapons/Weapon_Sniper.asset";
        private const string RiflePath = "Assets/ScriptableObjects/Weapons/Weapon_Rifle.asset";
        private const string FlamethrowerPath = "Assets/ScriptableObjects/Weapons/Weapon_Flamethrower.asset";
        private const string ShotgunPath = "Assets/ScriptableObjects/Weapons/Weapon_Shotgun.asset";
        private const string GrenadeLauncherPath = "Assets/ScriptableObjects/Weapons/Weapon_GrenadeLauncher.asset";
        private const string HandgunPath = "Assets/ScriptableObjects/Weapons/Weapon_Pistol.asset";
        private const string PlayerProjectilePath = "Assets/Prefabs/Projectiles/PlayerProjectile.prefab";
        private const string EnemyProjectilePath = "Assets/Prefabs/Projectiles/EnemyProjectile.prefab";
        private const string RewardTablePath = "Assets/ScriptableObjects/Rewards/RewardTable_Normal.asset";
        private const string BossRewardTablePath = "Assets/ScriptableObjects/Rewards/RewardTable_Boss.asset";
        private const string DoorSpritePath = "Assets/Art/Sprites/Environment/temple_door.png";
        private const string PortalSpritePath = "UI/Skin/Knob.psd";
        private const string BossMarkerSpritePath =
            "Assets/Art/Sprites/Enemies/boss_warlord_idle_sheet.png";
        private const string BossMarkerSpriteName = "boss_warlord_idle_0";
        private const string SafeChestMarkerSpritePath = "Assets/Resources/Sprites/reward_chest.png";
        private const string PlayerMarkerSpritePath = "UI/Skin/Knob.psd";
        private const string TileFolder = "Assets/Art/Tiles/Temple";
        private static readonly int[] FloorTileWeights = { 35, 24, 18, 12, 8, 3 };

        [MenuItem("Tools/Procedural Level/Apply Minimap Navigation Visuals To Open Scene")]
        public static void ApplyMinimapNavigationVisualsToOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Minimap Scene authoring is unavailable in Play Mode.");
            }

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded
                || (scene.path != GameScenePath && scene.path != ScenePath))
            {
                throw new InvalidOperationException(
                    $"Open {GameScenePath} or {ScenePath} as the active Scene before authoring the minimap.");
            }

            ProceduralMinimapPresenter[] presenters = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<ProceduralMinimapPresenter>(true))
                .ToArray();
            if (presenters.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Expected exactly one ProceduralMinimapPresenter in {scene.path}, found {presenters.Length}.");
            }

            bool changed = ApplyMinimapNavigationVisuals(presenters[0]);
            if (changed)
            {
                EditorUtility.SetDirty(presenters[0]);
                EditorSceneManager.MarkSceneDirty(scene);
            }

            Selection.activeObject = presenters[0];
            Debug.Log(
                changed
                    ? $"[ProceduralLevelSceneBuilder] Applied minimap navigation visuals to {scene.path}."
                    : $"[ProceduralLevelSceneBuilder] Minimap navigation visuals already match {scene.path}.",
                presenters[0]);
        }

        internal static bool BuildForPromotion()
        {
            NormalEnemyEncounterCatalog encounterCatalog =
                PrepareEncounterCatalogForPromotion(out bool catalogRequiresCreation);

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                if (catalogRequiresCreation)
                {
                    UnityEngine.Object.DestroyImmediate(encounterCatalog);
                }
                return false;
            }

            NormalEnemyEncounterSettings encounterSettings = LoadOrCreateEncounterSettings();
            if (catalogRequiresCreation)
            {
                AssetDatabase.CreateAsset(encounterCatalog, EncounterCatalogPath);
                EditorUtility.SetDirty(encounterCatalog);
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Opening a new single scene can invalidate asset wrapper instances loaded during
            // preflight. Re-resolve the durable assets before assigning serialized references.
            encounterSettings = RequireAsset<NormalEnemyEncounterSettings>(EncounterSettingsPath);
            encounterCatalog = RequireAsset<NormalEnemyEncounterCatalog>(EncounterCatalogPath);
            InputActionAsset input = RequireAsset<InputActionAsset>(InputPath);
            WeaponData weapon = RequireAsset<WeaponData>(WeaponPath);
            WeaponData rifle = RequireAsset<WeaponData>(RiflePath);
            WeaponData flamethrower = RequireAsset<WeaponData>(FlamethrowerPath);
            WeaponData shotgun = RequireAsset<WeaponData>(ShotgunPath);
            WeaponData grenadeLauncher = RequireAsset<WeaponData>(GrenadeLauncherPath);
            WeaponData handgun = RequireAsset<WeaponData>(HandgunPath);
            Projectile playerProjectile = RequireAsset<GameObject>(PlayerProjectilePath).GetComponent<Projectile>();
            Projectile enemyProjectile = RequireAsset<GameObject>(EnemyProjectilePath).GetComponent<Projectile>();
            RewardTableData rewardTable = RequireAsset<RewardTableData>(RewardTablePath);
            RewardTableData bossRewardTable = RequireAsset<RewardTableData>(BossRewardTablePath);
            Sprite doorSprite = RequireAsset<Sprite>(DoorSpritePath);
            Sprite portalSprite = RequireBuiltinSprite(PortalSpritePath);
            TileBase[] floorTiles = LoadIndexedTiles("temple_floor_", FloorTileWeights.Length);
            if (floorTiles.Length != FloorTileWeights.Length)
            {
                throw new InvalidOperationException(
                    $"Expected {FloorTileWeights.Length} floor tiles but found {floorTiles.Length}.");
            }
            TileBase[] wallTiles = LoadTiles("temple_wall_");
            TileBase[] pitTiles = LoadTiles("temple_pit_");
            Camera camera = CreateCamera(out ActionCameraController cameraController);
            CreateGlobalLight();
            var systems = new GameObject("Systems");
            var battleRoot = new GameObject("BattleRoot");
            var uiRoot = new GameObject("UIRoot");
            var rewardRoot = new GameObject("RewardServiceRoot");
            var proceduralRoot = new GameObject("ProceduralLevelRoot");

            GameObject poolRoot = Child(battleRoot, "PoolRoot");
            ProjectilePool playerPool = DevActionEnemySceneSetup.CreatePool(
                poolRoot, "PlayerProjectilePool", playerProjectile, 50, 300);
            ProjectilePool enemyPool = DevActionEnemySceneSetup.CreatePool(
                poolRoot, "EnemyProjectilePool", enemyProjectile, 150, 300);
            PlayerActionController player = CreatePlayer(Child(battleRoot, "PlayerRoot"), input);
            SetObjectReference(cameraController, "_player", player);
            SoldierVisualSceneSetup.Attach();

            ActionHudPresenter hud = DevActionEnemySceneSetup.CreateHud(uiRoot);
            ActionHudSceneBuilder.BuildHud(hud);
            GameObject cardModePanel = CreateModernCardModePanel(hud.gameObject, out CardBattleHudPresenter cardHud);
            OffscreenEnemyIndicatorPresenter enemyIndicators =
                CreateOffscreenEnemyIndicators(hud.gameObject, cardModePanel, encounterSettings);
            TMP_Text hint = DevActionEnemySceneSetup.CreateHudText(
                hud.gameObject,
                "ModeHintText",
                new Vector2(0.5f, 0f),
                new Vector2(0f, 60f),
                TextAlignmentOptions.Bottom,
                string.Empty);

            var battle = Child(systems, "ActionBattleController").AddComponent<ActionBattleController>();
            SetObjectReference(battle, "_player", player);
            SetArray(battle, "_rooms", Array.Empty<UnityEngine.Object>());
            SetObjectReference(battle, "_weaponData", weapon);
            SetObjectArray(
                battle,
                "_weaponCatalog",
                new[] { weapon, rifle, flamethrower, shotgun, grenadeLauncher, handgun });
            SetObjectReference(battle, "_playerProjectilePool", playerPool);
            SetObjectReference(battle, "_enemyProjectilePool", enemyPool);
            SetObjectReference(battle, "_hud", hud);
            SetObjectReference(enemyIndicators, "_battle", battle);
            SetObjectReference(enemyIndicators, "_camera", camera);

            var timeScale = Child(systems, "TimeScaleController").AddComponent<TimeScaleController>();
            var cardDuel = Child(systems, "CardDuelRunner").AddComponent<CardDuelRunner>();
            CardData[] starterDeck = MvpCardValidationSceneBuilder.LoadStarterDeck();
            SetObjectReference(cardDuel, "_hud", cardHud);
            SetObjectArray(cardDuel, "_deckComposition", starterDeck);

            var mode = Child(systems, "BattleModeController").AddComponent<BattleModeController>();
            SetObjectReference(mode, "_battle", battle);
            SetObjectReference(mode, "_player", player);
            SetObjectReference(mode, "_cameraController", cameraController);
            SetObjectReference(mode, "_inputActions", input);
            SetObjectReference(mode, "_timeScale", timeScale);
            SetObjectReference(mode, "_cardModePanel", cardModePanel);
            SetObjectReference(mode, "_actionHud", hud);
            SetObjectReference(mode, "_cardBattleHud", cardHud);
            SetObjectReference(mode, "_hintText", hint);
            SetObjectReference(mode, "_cardDuel", cardDuel);
            SetObjectReference(
                mode,
                "_basicAttackCardCatalog",
                RequireAsset<BasicAttackCardCatalog>(WeaponBasicAttackContentBuilder.CatalogPath));
            SetObjectArray(mode, "_starterDeck", starterDeck);

            RewardPanelPresenter rewardPanel = CreateFiveSlotRewardPanel(hud.gameObject);
            RewardChest rewardChest = DevActionEnemySceneSetup.CreateRewardChest(rewardRoot);
            var rewardFlow = Child(systems, "RewardFlowController").AddComponent<RewardFlowController>();
            SetObjectReference(rewardFlow, "_battle", battle);
            SetObjectReference(rewardFlow, "_cardDuel", cardDuel);
            SetObjectReference(rewardFlow, "_timeScale", timeScale);
            SetObjectReference(rewardFlow, "_inputActions", input);
            SetObjectReference(rewardFlow, "_rewardTable", rewardTable);
            SetObjectReference(rewardFlow, "_bossRewardTable", bossRewardTable);
            SetObjectReference(rewardFlow, "_panel", rewardPanel);
            SetObjectReference(rewardFlow, "_chest", rewardChest);

            GameOverPanelPresenter gameOverPanel =
                DevActionEnemySceneSetup.CreateGameOverPanel(hud.gameObject);
            var gameOverFlow = Child(systems, "GameOverFlowController").AddComponent<GameOverFlowController>();
            SetObjectReference(gameOverFlow, "_battle", battle);
            SetObjectReference(gameOverFlow, "_timeScale", timeScale);
            SetObjectReference(gameOverFlow, "_panel", gameOverPanel);

            var materializer = proceduralRoot.AddComponent<ProceduralLevelMaterializer>();
            materializer.ConfigureTheme(
                floorTiles,
                FloorTileWeights,
                wallTiles,
                pitTiles,
                doorSprite,
                portalSprite);
            var minimap = proceduralRoot.AddComponent<ProceduralMinimapPresenter>();
            CreateMinimapUi(hud.gameObject, minimap);
            var fog = proceduralRoot.AddComponent<ProceduralFogPresenter>();
            var loading = proceduralRoot.AddComponent<ProceduralLevelLoadingPresenter>();
            var coordinator = proceduralRoot.AddComponent<ProceduralLevelCoordinator>();
            SetObjectReference(coordinator, "_battle", battle);
            SetObjectReference(coordinator, "_cardDuel", cardDuel);
            SetObjectReference(coordinator, "_rewardFlow", rewardFlow);
            SetObjectReference(coordinator, "_materializer", materializer);
            SetObjectReference(coordinator, "_minimapPresenter", minimap);
            SetObjectReference(coordinator, "_fogPresenter", fog);
            SetObjectReference(coordinator, "_loadingPresenter", loading);
            SetObjectReference(coordinator, "_normalEnemyEncounterSettings", encounterSettings);
            SetObjectReference(coordinator, "_normalEnemyEncounterCatalog", encounterCatalog);

            camera.transform.position = new Vector3(0.5f, 0.5f, -10f);
            ValidateRootManifest(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                if (catalogRequiresCreation
                    && AssetDatabase.LoadAssetAtPath<NormalEnemyEncounterCatalog>(EncounterCatalogPath)
                        == encounterCatalog)
                {
                    AssetDatabase.DeleteAsset(EncounterCatalogPath);
                }

                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                throw new InvalidOperationException($"Failed to save generated Dev scene at {ScenePath}.");
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[ProceduralLevelSceneBuilder] Created empty-based scene at {ScenePath}.", coordinator);
            return true;
        }

        internal static NormalEnemyEncounterCatalog PrepareEncounterCatalogForPromotion(
            out bool requiresCreation)
        {
            ValidateRequiredAssets();
            UnityEngine.Object existingAsset = AssetDatabase.LoadMainAssetAtPath(EncounterCatalogPath);
            if (existingAsset != null && !(existingAsset is NormalEnemyEncounterCatalog))
            {
                throw new InvalidOperationException(
                    $"Encounter catalog path is occupied by an unexpected asset: {EncounterCatalogPath}");
            }

            if (existingAsset is NormalEnemyEncounterCatalog existingCatalog)
            {
                requiresCreation = false;
                if (!TryValidateEncounterCatalog(existingCatalog, out string existingError))
                {
                    throw new InvalidOperationException(
                        $"Normal enemy encounter catalog preflight failed: {existingError}");
                }

                return existingCatalog;
            }

            EnemyController[] early = LoadEnemyPrefabs(
                "Enemy_Normal1", "Enemy_Territory1", "Enemy_Chaser1");
            EnemyController[] mid = LoadEnemyPrefabs(
                "Enemy_Sentinel1", "Enemy_Wisp1", "Enemy_BarrierMonk");
            EnemyController[] late = LoadEnemyPrefabs(
                "Enemy_BallistaStatue", "Enemy_ChillCenser", "Enemy_BronzeColossus", "Enemy_StoneTortoise");
            EnemyController boss = LoadEnemyPrefabs("BossWarlord").Single();
            return PrepareEncounterCatalog(early, mid, late, boss, out requiresCreation);
        }

        public static bool TryValidateEncounterCatalog(
            NormalEnemyEncounterCatalog catalog,
            out string error)
        {
            if (catalog == null)
            {
                error = "Normal enemy encounter catalog is not configured.";
                return false;
            }

            return catalog.TryBuildRuntimeData(out _, out _, out error);
        }

        public static NormalEnemyEncounterSettings LoadOrCreateEncounterSettings()
        {
            NormalEnemyEncounterSettings existing =
                AssetDatabase.LoadAssetAtPath<NormalEnemyEncounterSettings>(EncounterSettingsPath);
            if (existing != null)
            {
                return existing;
            }

            const string combatFolder = "Assets/ScriptableObjects/Combat";
            if (!AssetDatabase.IsValidFolder(combatFolder))
            {
                AssetDatabase.CreateFolder("Assets/ScriptableObjects", "Combat");
            }

            var settings = ScriptableObject.CreateInstance<NormalEnemyEncounterSettings>();
            AssetDatabase.CreateAsset(settings, EncounterSettingsPath);
            EditorUtility.SetDirty(settings);
            return settings;
        }

        private static NormalEnemyEncounterCatalog PrepareEncounterCatalog(
            EnemyController[] early,
            EnemyController[] mid,
            EnemyController[] late,
            EnemyController boss,
            out bool requiresCreation)
        {
            UnityEngine.Object existingAsset = AssetDatabase.LoadMainAssetAtPath(EncounterCatalogPath);
            if (existingAsset != null && !(existingAsset is NormalEnemyEncounterCatalog))
            {
                throw new InvalidOperationException(
                    $"Encounter catalog path is occupied by an unexpected asset: {EncounterCatalogPath}");
            }

            var catalog = existingAsset as NormalEnemyEncounterCatalog;
            requiresCreation = catalog == null;
            if (requiresCreation)
            {
                catalog = ScriptableObject.CreateInstance<NormalEnemyEncounterCatalog>();
                SetObjectArray(catalog, "_earlyEnemyPrefabs", early);
                SetObjectArray(catalog, "_midEnemyPrefabs", mid);
                SetObjectArray(catalog, "_lateEnemyPrefabs", late);
                SetObjectReference(catalog, "_bossEnemyPrefab", boss);
            }

            if (!TryValidateEncounterCatalog(catalog, out string error))
            {
                if (requiresCreation)
                {
                    UnityEngine.Object.DestroyImmediate(catalog);
                }

                throw new InvalidOperationException(
                    $"Normal enemy encounter catalog preflight failed: {error}");
            }

            return catalog;
        }

        private static Camera CreateCamera(out ActionCameraController controller)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 10f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.03f, 0.045f);
            controller = go.AddComponent<ActionCameraController>();
            return camera;
        }

        private static void CreateGlobalLight()
        {
            var go = new GameObject("Global Light 2D");
            var light = go.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
            light.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Global;
            light.intensity = 0.85f;
        }

        private static PlayerActionController CreatePlayer(GameObject parent, InputActionAsset input)
        {
            GameObject go = Child(parent, "Player");
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            go.AddComponent<CircleCollider2D>().radius = 0.3f;
            GameObject view = Child(go, "View");
            var renderer = view.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            renderer.color = Color.white;
            view.transform.localScale = Vector3.one * 1.8f;
            var player = go.AddComponent<PlayerActionController>();
            go.AddComponent<CombatantBinder>();
            SetObjectReference(player, "_inputActions", input);
            return player;
        }

        private static GameObject CreateModernCardModePanel(
            GameObject parent,
            out CardBattleHudPresenter cardHud)
        {
            var panel = new GameObject(
                "M3CardBattlePanel",
                typeof(RectTransform),
                typeof(CanvasRenderer));
            panel.transform.SetParent(parent.transform, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            cardHud = CardModeDemoSceneBuilder.BuildSharedDemoHierarchy(panel);
            panel.SetActive(false);
            return panel;
        }

        private static OffscreenEnemyIndicatorPresenter CreateOffscreenEnemyIndicators(
            GameObject hudRoot,
            GameObject cardModePanel,
            NormalEnemyEncounterSettings settings)
        {
            Transform existing = hudRoot.transform.Find("OffscreenEnemyIndicators");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            var rootObject = new GameObject("OffscreenEnemyIndicators", typeof(RectTransform));
            rootObject.transform.SetParent(hudRoot.transform, false);
            rootObject.transform.SetSiblingIndex(cardModePanel.transform.GetSiblingIndex());
            RectTransform root = rootObject.GetComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            var template = new GameObject("OffscreenEnemyIndicatorTemplate", typeof(RectTransform));
            template.transform.SetParent(root, false);
            RectTransform templateRect = template.GetComponent<RectTransform>();
            templateRect.anchorMin = new Vector2(0.5f, 0.5f);
            templateRect.anchorMax = new Vector2(0.5f, 0.5f);
            templateRect.sizeDelta = Vector2.zero;
            CreateIndicatorArm(template.transform, "OutlineUpper");
            CreateIndicatorArm(template.transform, "OutlineLower");
            CreateIndicatorArm(template.transform, "ArmUpper");
            CreateIndicatorArm(template.transform, "ArmLower");
            template.SetActive(false);

            var presenter = rootObject.AddComponent<OffscreenEnemyIndicatorPresenter>();
            SetObjectReference(presenter, "_root", root);
            SetObjectReference(presenter, "_template", template);
            SetObjectReference(presenter, "_settings", settings);
            return presenter;
        }

        private static void CreateIndicatorArm(Transform parent, string name)
        {
            var armObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            armObject.transform.SetParent(parent, false);
            Image image = armObject.GetComponent<Image>();
            image.raycastTarget = false;
        }

        private static TileBase[] LoadTiles(string prefix)
        {
            TileBase[] tiles = AssetDatabase.FindAssets("t:Tile", new[] { TileFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => System.IO.Path.GetFileNameWithoutExtension(path).StartsWith(prefix, StringComparison.Ordinal))
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<TileBase>)
                .ToArray();
            if (tiles.Length == 0 || tiles.Any(tile => tile == null))
            {
                throw new InvalidOperationException($"Missing required Temple tiles with prefix {prefix}.");
            }

            return tiles;
        }

        private static TileBase[] LoadIndexedTiles(string prefix, int count) =>
            Enumerable.Range(0, count)
                .Select(index => RequireAsset<TileBase>($"{TileFolder}/{prefix}{index}.asset"))
                .ToArray();

        private static EnemyController[] LoadEnemyPrefabs(params string[] names)
        {
            return names.Select(name =>
            {
                string path = $"Assets/Prefabs/Enemies/{name}.prefab";
                GameObject prefab = RequireAsset<GameObject>(path);
                return prefab.GetComponent<EnemyController>()
                    ?? throw new InvalidOperationException($"Enemy prefab lacks EnemyController: {path}");
            }).ToArray();
        }

        private static void ValidateRequiredAssets()
        {
            RequireAsset<InputActionAsset>(InputPath);
            RequireAsset<WeaponData>(WeaponPath);
            RequireAsset<WeaponData>(RiflePath);
            RequireAsset<WeaponData>(FlamethrowerPath);
            RequireAsset<WeaponData>(ShotgunPath);
            RequireAsset<WeaponData>(GrenadeLauncherPath);
            RequireAsset<WeaponData>(HandgunPath);
            GameObject playerProjectile = RequireAsset<GameObject>(PlayerProjectilePath);
            if (playerProjectile.GetComponent<Projectile>() == null)
            {
                throw new InvalidOperationException(
                    $"Player projectile prefab lacks {nameof(Projectile)}: {PlayerProjectilePath}");
            }

            GameObject enemyProjectile = RequireAsset<GameObject>(EnemyProjectilePath);
            if (enemyProjectile.GetComponent<Projectile>() == null)
            {
                throw new InvalidOperationException(
                    $"Enemy projectile prefab lacks {nameof(Projectile)}: {EnemyProjectilePath}");
            }

            RequireAsset<RewardTableData>(RewardTablePath);
            RequireAsset<RewardTableData>(BossRewardTablePath);
            RequireAsset<Sprite>(DoorSpritePath);
            RequireBuiltinSprite(PortalSpritePath);
            LoadIndexedTiles("temple_floor_", FloorTileWeights.Length);
            LoadTiles("temple_wall_");
            LoadTiles("temple_pit_");
            RequireAsset<BasicAttackCardCatalog>(WeaponBasicAttackContentBuilder.CatalogPath);
            MvpCardValidationSceneBuilder.LoadStarterDeck();
        }

        private static T RequireAsset<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new InvalidOperationException($"Missing required asset: {path}");
        }

        private static Sprite RequireBuiltinSprite(string path)
        {
            Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(path);
            if (sprite == null)
            {
                throw new InvalidOperationException($"Missing built-in sprite: {path}");
            }

            return sprite;
        }

        private static GameObject Child(GameObject parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        private static RewardPanelPresenter CreateFiveSlotRewardPanel(GameObject parent)
        {
            RewardPanelPresenter presenter = DevActionEnemySceneSetup.CreateRewardPanel(parent);
            var serialized = new SerializedObject(presenter);
            SerializedProperty existing = serialized.FindProperty("_slots")
                ?? throw new MissingFieldException(presenter.GetType().FullName, "_slots");
            var slots = new RewardSlotView[5];
            for (int index = 0; index < 3; index++)
            {
                slots[index] = existing.GetArrayElementAtIndex(index).objectReferenceValue as RewardSlotView;
            }

            slots[3] = DevActionEnemySceneSetup.CreateRewardSlot(
                presenter.transform, "RewardSlot_3", Vector2.zero);
            slots[4] = DevActionEnemySceneSetup.CreateRewardSlot(
                presenter.transform, "RewardSlot_4", Vector2.zero);
            float[] positions = { -480f, -240f, 0f, 240f, 480f };
            for (int index = 0; index < slots.Length; index++)
            {
                slots[index].GetComponent<RectTransform>().anchoredPosition = new Vector2(positions[index], 20f);
            }

            SetObjectArray(presenter, "_slots", slots);
            return presenter;
        }

        private static void CreateMinimapUi(
            GameObject hudRoot,
            ProceduralMinimapPresenter presenter)
        {
            var panelObject = new GameObject(
                "ProceduralMinimapPanel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(CanvasGroup));
            panelObject.transform.SetParent(hudRoot.transform, false);
            RectTransform panel = panelObject.GetComponent<RectTransform>();
            panel.anchorMin = Vector2.one;
            panel.anchorMax = Vector2.one;
            panel.pivot = Vector2.one;
            float minimapMargin = ProceduralMinimapPresenter.DefaultScreenMargin;
            panel.anchoredPosition = new Vector2(-minimapMargin, -minimapMargin);
            panel.sizeDelta = ProceduralMinimapPresenter.DefaultPanelSize;
            Image background = panelObject.GetComponent<Image>();
            background.color = new Color(0.025f, 0.04f, 0.065f, 0.9f);
            background.raycastTarget = false;
            CanvasGroup canvasGroup = panelObject.GetComponent<CanvasGroup>();

            Text title = CreateMinimapText(panel, "Title", "MINIMAP", 22, FontStyle.Bold);
            RectTransform titleRect = title.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = Vector2.one;
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = Vector2.zero;
            titleRect.sizeDelta = new Vector2(0f, 40f);

            var mapObject = new GameObject(
                "SilhouetteMap",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(RawImage));
            mapObject.transform.SetParent(panel, false);
            RectTransform content = mapObject.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0.5f, 0.5f);
            content.anchorMax = new Vector2(0.5f, 0.5f);
            content.pivot = new Vector2(0.5f, 0.5f);
            content.anchoredPosition = new Vector2(0f, -15f);
            content.sizeDelta = ProceduralMinimapPresenter.DefaultContentSize;
            RawImage mapImage = mapObject.GetComponent<RawImage>();
            mapImage.raycastTarget = false;

            var markerRootObject = new GameObject("Markers", typeof(RectTransform));
            markerRootObject.transform.SetParent(content, false);
            RectTransform markerRoot = markerRootObject.GetComponent<RectTransform>();
            markerRoot.anchorMin = Vector2.zero;
            markerRoot.anchorMax = Vector2.one;
            markerRoot.offsetMin = Vector2.zero;
            markerRoot.offsetMax = Vector2.zero;

            Text markerTemplate = CreateMinimapText(
                markerRoot, "UnknownRoomMarkerTemplate", "?", 20, FontStyle.Bold);
            markerTemplate.rectTransform.sizeDelta = new Vector2(28f, 28f);
            markerTemplate.gameObject.SetActive(false);
            Text playerMarker = CreateMinimapText(
                markerRoot, "PlayerMarker", string.Empty, 20, FontStyle.Bold);
            playerMarker.rectTransform.sizeDelta = new Vector2(28f, 28f);
            playerMarker.color = new Color(0.2f, 1f, 0.95f);
            ApplyMinimapNavigationVisuals(markerTemplate, playerMarker);

            presenter.ConfigureUi(
                canvasGroup,
                mapImage,
                content,
                markerRoot,
                markerTemplate,
                playerMarker);
        }

        private static bool ApplyMinimapNavigationVisuals(ProceduralMinimapPresenter presenter)
        {
            var serialized = new SerializedObject(presenter);
            Text markerTemplate = serialized.FindProperty("_markerTemplate")?.objectReferenceValue as Text;
            Text playerMarker = serialized.FindProperty("_playerMarker")?.objectReferenceValue as Text;
            if (markerTemplate == null || playerMarker == null)
            {
                throw new InvalidOperationException(
                    "ProceduralMinimapPresenter must retain its Text marker template and player marker references.");
            }

            return ApplyMinimapNavigationVisuals(markerTemplate, playerMarker);
        }

        private static bool ApplyMinimapNavigationVisuals(Text markerTemplate, Text playerMarker)
        {
            Sprite bossSprite = AssetDatabase.LoadAllAssetsAtPath(BossMarkerSpritePath)
                .OfType<Sprite>()
                .SingleOrDefault(sprite => sprite.name == BossMarkerSpriteName)
                ?? throw new InvalidOperationException(
                    $"Missing sprite {BossMarkerSpriteName} at {BossMarkerSpritePath}.");
            Sprite safeChestSprite = RequireAsset<Sprite>(SafeChestMarkerSpritePath);
            Sprite playerSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(PlayerMarkerSpritePath)
                ?? throw new InvalidOperationException($"Missing built-in sprite: {PlayerMarkerSpritePath}");

            bool changed = SetText(markerTemplate, "?");
            changed |= SetText(playerMarker, string.Empty);
            changed |= ConfigureMarkerImage(
                markerTemplate.transform,
                "BossRoomIcon",
                bossSprite,
                new Vector2(20f, 20f),
                Color.white,
                false);
            changed |= ConfigureMarkerImage(
                markerTemplate.transform,
                "SafeChestRoomIcon",
                safeChestSprite,
                new Vector2(20f, 20f),
                Color.white,
                false);
            changed |= ConfigureMarkerImage(
                playerMarker.transform,
                "PlayerDot",
                playerSprite,
                new Vector2(12f, 12f),
                new Color(0.2f, 1f, 0.95f),
                true);
            changed |= SetLocalRotation(playerMarker.rectTransform, Quaternion.identity);
            return changed;
        }

        private static bool ConfigureMarkerImage(
            Transform parent,
            string name,
            Sprite sprite,
            Vector2 size,
            Color color,
            bool active)
        {
            Transform[] matches = parent.Cast<Transform>()
                .Where(child => child.name == name)
                .ToArray();
            if (matches.Length > 1)
            {
                throw new InvalidOperationException($"Duplicate minimap marker child: {name}");
            }

            bool changed = false;
            GameObject markerObject;
            if (matches.Length == 0)
            {
                markerObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                markerObject.transform.SetParent(parent, false);
                changed = true;
            }
            else
            {
                markerObject = matches[0].gameObject;
            }

            RectTransform rect = markerObject.GetComponent<RectTransform>()
                ?? throw new InvalidOperationException($"Minimap marker child {name} must use RectTransform.");
            Image image = markerObject.GetComponent<Image>()
                ?? throw new InvalidOperationException($"Minimap marker child {name} must use Image.");
            Vector2 centered = new Vector2(0.5f, 0.5f);
            if (rect.anchorMin != centered)
            {
                rect.anchorMin = centered;
                changed = true;
            }

            if (rect.anchorMax != centered)
            {
                rect.anchorMax = centered;
                changed = true;
            }

            if (rect.pivot != centered)
            {
                rect.pivot = centered;
                changed = true;
            }

            if (rect.anchoredPosition != Vector2.zero)
            {
                rect.anchoredPosition = Vector2.zero;
                changed = true;
            }

            if (rect.sizeDelta != size)
            {
                rect.sizeDelta = size;
                changed = true;
            }

            if (rect.localScale != Vector3.one)
            {
                rect.localScale = Vector3.one;
                changed = true;
            }
            changed |= SetLocalRotation(rect, Quaternion.identity);
            if (image.sprite != sprite)
            {
                image.sprite = sprite;
                changed = true;
            }

            if (image.color != color)
            {
                image.color = color;
                changed = true;
            }

            if (!image.preserveAspect)
            {
                image.preserveAspect = true;
                changed = true;
            }

            if (image.raycastTarget)
            {
                image.raycastTarget = false;
                changed = true;
            }

            if (markerObject.activeSelf != active)
            {
                markerObject.SetActive(active);
                changed = true;
            }

            return changed;
        }

        private static bool SetText(Text text, string value)
        {
            if (text.text == value)
            {
                return false;
            }

            text.text = value;
            return true;
        }

        private static bool SetLocalRotation(Transform transform, Quaternion value)
        {
            if (transform.localRotation == value)
            {
                return false;
            }

            transform.localRotation = value;
            return true;
        }

        private static Text CreateMinimapText(
            Transform parent,
            string name,
            string value,
            int fontSize,
            FontStyle fontStyle)
        {
            var textObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Text));
            textObject.transform.SetParent(parent, false);
            Text text = textObject.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.fontSize = fontSize;
            text.fontStyle = fontStyle;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static void SetObjectReference(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName)
                ?? throw new MissingFieldException(target.GetType().FullName, propertyName);
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectArray<T>(UnityEngine.Object target, string propertyName, T[] values)
            where T : UnityEngine.Object
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName)
                ?? throw new MissingFieldException(target.GetType().FullName, propertyName);
            property.arraySize = values.Length;
            for (int index = 0; index < values.Length; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(UnityEngine.Object target, string propertyName, UnityEngine.Object[] values) =>
            SetObjectArray(target, propertyName, values);

        private static void ValidateRootManifest(Scene scene)
        {
            string[] expected =
            {
                "Main Camera", "Global Light 2D", "Systems", "BattleRoot",
                "UIRoot", "RewardServiceRoot", "ProceduralLevelRoot"
            };
            string[] actual = scene.GetRootGameObjects().Select(root => root.name).OrderBy(name => name).ToArray();
            if (!actual.SequenceEqual(expected.OrderBy(name => name)))
            {
                throw new InvalidOperationException("Procedural scene root manifest contains missing or legacy roots.");
            }
        }
    }
}
