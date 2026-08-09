using Game.GameFlow;
using Game.Infrastructure;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    public static class EndlessRunSceneSetup
    {
        private const string GameScenePath = "Assets/Scenes/Game.unity";
        private const string BalanceAssetPath =
            "Assets/ScriptableObjects/GameFlow/EndlessRunBalanceSettings.asset";

        [MenuItem("Tools/NHNAI/Apply Endless Run Integration")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != GameScenePath)
            {
                scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            }

            if (scene.isDirty)
            {
                throw new System.InvalidOperationException(
                    "Game.unity has unsaved changes. Save or discard them before applying Endless Run integration.");
            }

            EndlessRunBalanceSettings settings = GetOrCreateBalanceSettings();
            ConfigureBalanceSettings(settings);
            Transform systems = GameObject.Find("Systems")?.transform;
            TimeScaleController timeScale = Object.FindFirstObjectByType<TimeScaleController>();
            GameOverPanelPresenter panel = Object.FindFirstObjectByType<GameOverPanelPresenter>(
                FindObjectsInactive.Include);
            if (systems == null || timeScale == null || panel == null)
            {
                throw new System.InvalidOperationException(
                    "Game.unity is missing Systems, TimeScaleController, or GameOverPanelPresenter.");
            }

            ConfigureFlowController(systems, timeScale, settings);
            ConfigureResultPanel(panel);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[EndlessRunSceneSetup] Endless run settings and Game.unity wiring applied.");
        }

        private static EndlessRunBalanceSettings GetOrCreateBalanceSettings()
        {
            EnsureFolder("Assets/ScriptableObjects");
            EnsureFolder("Assets/ScriptableObjects/GameFlow");
            EndlessRunBalanceSettings settings =
                AssetDatabase.LoadAssetAtPath<EndlessRunBalanceSettings>(BalanceAssetPath);
            if (settings != null)
            {
                return settings;
            }

            settings = ScriptableObject.CreateInstance<EndlessRunBalanceSettings>();
            AssetDatabase.CreateAsset(settings, BalanceAssetPath);
            return settings;
        }

        private static void ConfigureBalanceSettings(EndlessRunBalanceSettings settings)
        {
            EndlessRunBalance defaults = EndlessRunBalance.CreateDefault();
            var serialized = new SerializedObject(settings);
            SetThresholds(serialized.FindProperty("_floorOne"), defaults.GetFloorTimeThresholds(1));
            SetThresholds(serialized.FindProperty("_floorTwo"), defaults.GetFloorTimeThresholds(2));
            SetThresholds(serialized.FindProperty("_floorThree"), defaults.GetFloorTimeThresholds(3));
            serialized.FindProperty("_floorTimeExtensionMultiplier").doubleValue =
                defaults.FloorTimeExtensionMultiplier;
            serialized.FindProperty("_difficultyGrowthMultiplier").doubleValue =
                defaults.DifficultyGrowthMultiplier;
            serialized.FindProperty("_clearScore").longValue = defaults.ClearScore;
            serialized.FindProperty("_sTimeScore").longValue = defaults.STimeScore;
            serialized.FindProperty("_aTimeScore").longValue = defaults.ATimeScore;
            serialized.FindProperty("_bTimeScore").longValue = defaults.BTimeScore;
            serialized.FindProperty("_cTimeScore").longValue = defaults.CTimeScore;
            serialized.FindProperty("_overLimitTimeScore").longValue = defaults.OverLimitTimeScore;
            serialized.FindProperty("_normalKillScore").longValue = defaults.NormalKillScore;
            serialized.FindProperty("_eliteKillScore").longValue = defaults.EliteKillScore;
            serialized.FindProperty("_bossKillScore").longValue = defaults.BossKillScore;
            serialized.FindProperty("_floorScoreMultiplierStepPercent").longValue =
                defaults.FloorScoreMultiplierStepPercent;
            if (serialized.ApplyModifiedPropertiesWithoutUndo())
            {
                EditorUtility.SetDirty(settings);
            }
        }

        private static void SetThresholds(
            SerializedProperty property,
            FloorTimeThresholds thresholds)
        {
            property.FindPropertyRelative("_sSeconds").doubleValue = thresholds.SSeconds;
            property.FindPropertyRelative("_aSeconds").doubleValue = thresholds.ASeconds;
            property.FindPropertyRelative("_bSeconds").doubleValue = thresholds.BSeconds;
            property.FindPropertyRelative("_cSeconds").doubleValue = thresholds.CSeconds;
        }

        private static void ConfigureFlowController(
            Transform systems,
            TimeScaleController timeScale,
            EndlessRunBalanceSettings settings)
        {
            EndlessRunFlowController flow =
                Object.FindFirstObjectByType<EndlessRunFlowController>(FindObjectsInactive.Include);
            if (flow == null)
            {
                var flowObject = new GameObject("EndlessRunFlowController");
                flowObject.transform.SetParent(systems, false);
                flow = flowObject.AddComponent<EndlessRunFlowController>();
            }

            var serialized = new SerializedObject(flow);
            serialized.FindProperty("_balanceSettings").objectReferenceValue = settings;
            serialized.FindProperty("_timeScaleController").objectReferenceValue = timeScale;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureResultPanel(GameOverPanelPresenter panel)
        {
            Transform root = panel.transform;
            TMP_Text title = root.Find("GameOverTitle")?.GetComponent<TMP_Text>();
            TMP_Text summary = root.Find("GameOverSubtitle")?.GetComponent<TMP_Text>();
            var serialized = new SerializedObject(panel);
            Button restart = serialized.FindProperty("_restartButton").objectReferenceValue as Button;
            Button mainMenu = serialized.FindProperty("_mainMenuButton").objectReferenceValue as Button;
            if (title == null || summary == null || restart == null || mainMenu == null)
            {
                throw new System.InvalidOperationException("The existing GameOverPanel structure is incomplete.");
            }

            Transform previous = root.Find("EndlessRunResults");
            if (previous != null)
            {
                Object.DestroyImmediate(previous.gameObject);
            }

            SetRect(title.rectTransform, new Vector2(0f, 430f), new Vector2(900f, 80f));
            title.text = "게임 오버";
            title.fontSize = 56f;
            SetRect(summary.rectTransform, new Vector2(0f, 340f), new Vector2(1500f, 52f));
            summary.fontSize = 25f;

            GameObject results = CreateRect(root, "EndlessRunResults", Vector2.zero, new Vector2(1500f, 620f));
            TMP_Text breakdown = CreateText(results.transform, "ScoreBreakdown", title, new Vector2(0f, 235f), new Vector2(1400f, 46f), 22f);
            CreateFloorScroll(results.transform, title, out Transform content, out RunResultFloorRowPresenter template, out TMP_Text empty);
            TMP_Text best = CreateText(results.transform, "BestRecord", title, new Vector2(0f, -225f), new Vector2(1400f, 46f), 24f);
            best.color = new Color(1f, 0.82f, 0.3f, 1f);
            TMP_Text failure = CreateText(results.transform, "SaveFailure", title, new Vector2(0f, -270f), new Vector2(1400f, 36f), 20f);
            failure.color = new Color(1f, 0.35f, 0.35f, 1f);
            failure.gameObject.SetActive(false);

            SetRect(restart.GetComponent<RectTransform>(), new Vector2(-170f, -430f), new Vector2(280f, 58f));
            SetRect(mainMenu.GetComponent<RectTransform>(), new Vector2(170f, -430f), new Vector2(280f, 58f));

            serialized.Update();
            serialized.FindProperty("_summaryText").objectReferenceValue = summary;
            serialized.FindProperty("_scoreBreakdownText").objectReferenceValue = breakdown;
            serialized.FindProperty("_bestRecordText").objectReferenceValue = best;
            serialized.FindProperty("_saveFailureText").objectReferenceValue = failure;
            serialized.FindProperty("_emptyFloorsText").objectReferenceValue = empty;
            serialized.FindProperty("_floorListContent").objectReferenceValue = content;
            serialized.FindProperty("_floorRowTemplate").objectReferenceValue = template;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateFloorScroll(
            Transform parent,
            TMP_Text style,
            out Transform content,
            out RunResultFloorRowPresenter template,
            out TMP_Text empty)
        {
            GameObject scrollObject = CreateRect(parent, "CompletedFloorScroll", new Vector2(0f, 10f), new Vector2(1400f, 360f));
            Image background = scrollObject.AddComponent<Image>();
            background.color = new Color(0.03f, 0.03f, 0.05f, 0.8f);
            ScrollRect scroll = scrollObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            GameObject viewportObject = CreateStretch(scrollObject.transform, "Viewport");
            Image viewportImage = viewportObject.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.01f);
            viewportObject.AddComponent<Mask>().showMaskGraphic = false;

            GameObject contentObject = CreateRect(viewportObject.transform, "Content", Vector2.zero, new Vector2(1360f, 0f));
            RectTransform contentRect = contentObject.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0.5f, 1f);
            contentRect.anchorMax = new Vector2(0.5f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            var layout = contentObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(10, 10, 10, 10);
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            contentObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            content = contentObject.transform;

            empty = CreateText(viewportObject.transform, "EmptyFloors", style, Vector2.zero, new Vector2(900f, 60f), 24f);
            empty.text = "완료한 층이 없습니다";

            GameObject rowObject = CreateRect(content, "FloorRowTemplate", Vector2.zero, new Vector2(1340f, 54f));
            rowObject.AddComponent<LayoutElement>().preferredHeight = 54f;
            Image rowBackground = rowObject.AddComponent<Image>();
            rowBackground.color = new Color(0.12f, 0.13f, 0.18f, 0.95f);
            TMP_Text floor = CreateColumn(rowObject.transform, "Floor", style, 0f, 0.10f, 20f);
            TMP_Text time = CreateColumn(rowObject.transform, "Time", style, 0.10f, 0.23f, 20f);
            TMP_Text grade = CreateColumn(rowObject.transform, "Grade", style, 0.23f, 0.36f, 20f);
            TMP_Text score = CreateColumn(rowObject.transform, "Score", style, 0.36f, 1f, 18f);
            template = rowObject.AddComponent<RunResultFloorRowPresenter>();
            var templateSerialized = new SerializedObject(template);
            templateSerialized.FindProperty("_floorText").objectReferenceValue = floor;
            templateSerialized.FindProperty("_timeText").objectReferenceValue = time;
            templateSerialized.FindProperty("_gradeText").objectReferenceValue = grade;
            templateSerialized.FindProperty("_scoreText").objectReferenceValue = score;
            templateSerialized.ApplyModifiedPropertiesWithoutUndo();
            rowObject.SetActive(false);

            scroll.viewport = viewportObject.GetComponent<RectTransform>();
            scroll.content = contentRect;
        }

        private static TMP_Text CreateColumn(
            Transform parent,
            string name,
            TMP_Text style,
            float minX,
            float maxX,
            float fontSize)
        {
            TMP_Text text = CreateText(parent, name, style, Vector2.zero, Vector2.zero, fontSize);
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(minX, 0f);
            rect.anchorMax = new Vector2(maxX, 1f);
            rect.offsetMin = new Vector2(8f, 0f);
            rect.offsetMax = new Vector2(-8f, 0f);
            return text;
        }

        private static TMP_Text CreateText(
            Transform parent,
            string name,
            TMP_Text style,
            Vector2 position,
            Vector2 size,
            float fontSize)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            TMP_Text text = textObject.GetComponent<TMP_Text>();
            text.font = style.font;
            text.fontSharedMaterial = style.fontSharedMaterial;
            text.color = style.color;
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = fontSize;
            text.raycastTarget = false;
            SetRect(text.rectTransform, position, size);
            return text;
        }

        private static GameObject CreateRect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            SetRect(gameObject.GetComponent<RectTransform>(), position, size);
            return gameObject;
        }

        private static GameObject CreateStretch(Transform parent, string name)
        {
            GameObject gameObject = CreateRect(parent, name, Vector2.zero, Vector2.zero);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(8f, 8f);
            rect.offsetMax = new Vector2(-8f, -8f);
            return gameObject;
        }

        private static void SetRect(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int separator = path.LastIndexOf('/');
            string parent = path.Substring(0, separator);
            string name = path.Substring(separator + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
