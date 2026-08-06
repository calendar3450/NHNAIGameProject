using System;
using System.IO;
using Game.GameFlow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    public static class ApplyMainMenuVisuals
    {
        private const string ScenePath = "Assets/Scenes/MainMenu.unity";
        private const string BackgroundPath =
            "Assets/Art/UI/MainMenu/Source/MainMenuBackground.png";
        private const string TitlePath =
            "Assets/Art/UI/MainMenu/Processed/ArcanaTriggerTitle.png";
        private const string StartButtonPath =
            "Assets/Art/UI/MainMenu/Processed/StartButton.png";
        private const string QuitButtonPath =
            "Assets/Art/UI/MainMenu/Processed/QuitButton.png";

        private static readonly string[] RequiredAssetPaths =
        {
            BackgroundPath,
            TitlePath,
            StartButtonPath,
            QuitButtonPath,
        };

        [MenuItem("Tools/Arcana Trigger/Apply Main Menu Visuals")]
        public static void Apply()
        {
            ValidateRequiredAssets();
            ConfigureImporters();

            Sprite backgroundSprite = LoadSprite(BackgroundPath);
            Sprite titleSprite = LoadSprite(TitlePath);
            Sprite startSprite = LoadSprite(StartButtonPath);
            Sprite quitSprite = LoadSprite(QuitButtonPath);
            if (startSprite.rect.size != quitSprite.rect.size)
            {
                throw new InvalidOperationException(
                    "StartButton and QuitButton processed sprites must have identical dimensions.");
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Transform canvas = FindRequiredSceneTransform(scene, "UI/MainMenuCanvas");
            Transform background = FindRequiredChild(canvas, "Background");
            Transform titleText = FindRequiredChild(canvas, "TitleText");
            Transform subtitleText = FindRequiredChild(canvas, "SubtitleText");
            Transform startButtonTransform = FindRequiredChild(canvas, "게임시작Button");
            Transform quitButtonTransform = FindRequiredChild(canvas, "종료Button");
            Transform startLabel = FindRequiredChild(startButtonTransform, "Label");
            Transform quitLabel = FindRequiredChild(quitButtonTransform, "Label");

            Button startButton = RequireComponent<Button>(startButtonTransform);
            Button quitButton = RequireComponent<Button>(quitButtonTransform);
            ValidateControllerReferences(scene, startButton, quitButton);

            ConfigureBackground(background, backgroundSprite);
            titleText.gameObject.SetActive(false);
            subtitleText.gameObject.SetActive(false);

            Transform titleLogo = GetOrCreateTitleLogo(canvas);
            ConfigureTitleLogo(titleLogo, titleSprite);
            ConfigureButton(startButtonTransform, startButton, startSprite, 0.39f);
            ConfigureButton(quitButtonTransform, quitButton, quitSprite, 0.22f);
            startLabel.gameObject.SetActive(false);
            quitLabel.gameObject.SetActive(false);

            background.SetSiblingIndex(0);
            titleText.SetSiblingIndex(1);
            subtitleText.SetSiblingIndex(2);
            titleLogo.SetSiblingIndex(3);
            startButtonTransform.SetSiblingIndex(4);
            quitButtonTransform.SetSiblingIndex(5);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException($"Failed to save {ScenePath}.");
            }

            AssetDatabase.SaveAssets();
            Debug.Log(
                "[ApplyMainMenuVisuals] MainMenu visuals applied without changing button references or game flow.");
        }

        private static void ValidateRequiredAssets()
        {
            if (!File.Exists(ScenePath))
            {
                throw new FileNotFoundException("MainMenu scene is missing.", ScenePath);
            }

            foreach (string path in RequiredAssetPaths)
            {
                if (!File.Exists(path))
                {
                    throw new FileNotFoundException(
                        "A required MainMenu visual asset is missing. No scene changes were made.",
                        path);
                }
            }
        }

        private static void ConfigureImporters()
        {
            ConfigureSpriteImporter(BackgroundPath, false);
            ConfigureSpriteImporter(TitlePath, true);
            ConfigureSpriteImporter(StartButtonPath, true);
            ConfigureSpriteImporter(QuitButtonPath, true);
        }

        private static void ConfigureSpriteImporter(string path, bool hasAlpha)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException($"TextureImporter not found for {path}.");
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.crunchedCompression = false;
            importer.alphaIsTransparency = hasAlpha;
            if (hasAlpha)
            {
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
            }

            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            textureSettings.spriteExtrude = 0;
            importer.SetTextureSettings(textureSettings);

            importer.SaveAndReimport();
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new InvalidOperationException($"Sprite import failed for {path}.");
            }

            return sprite;
        }

        private static void ConfigureBackground(Transform target, Sprite sprite)
        {
            Image image = RequireComponent<Image>(target);
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = false;

            RectTransform rect = RequireComponent<RectTransform>(target);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            AspectRatioFitter fitter = target.GetComponent<AspectRatioFitter>();
            if (fitter == null)
            {
                fitter = target.gameObject.AddComponent<AspectRatioFitter>();
            }

            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 1672f / 941f;
        }

        private static Transform GetOrCreateTitleLogo(Transform canvas)
        {
            Transform existing = canvas.Find("TitleLogo");
            if (existing != null)
            {
                RequireComponent<RectTransform>(existing);
                RequireComponent<CanvasRenderer>(existing);
                RequireComponent<Image>(existing);
                return existing;
            }

            var gameObject = new GameObject(
                "TitleLogo",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            gameObject.transform.SetParent(canvas, false);
            return gameObject.transform;
        }

        private static void ConfigureTitleLogo(Transform target, Sprite sprite)
        {
            Image image = RequireComponent<Image>(target);
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = false;

            const float width = 700f;
            RectTransform rect = RequireComponent<RectTransform>(target);
            rect.anchorMin = new Vector2(0.27f, 0.73f);
            rect.anchorMax = rect.anchorMin;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, HeightForWidth(sprite, width));
        }

        private static void ConfigureButton(
            Transform target,
            Button button,
            Sprite sprite,
            float anchorY)
        {
            Image image = RequireComponent<Image>(target);
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = true;

            const float width = 560f;
            RectTransform rect = RequireComponent<RectTransform>(target);
            rect.anchorMin = new Vector2(0.27f, anchorY);
            rect.anchorMax = rect.anchorMin;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, HeightForWidth(sprite, width));

            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.72f, 0.82f, 0.95f, 1f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.48f, 0.68f, 0.88f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.35f, 0.40f, 0.50f, 0.60f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.06f;
            button.colors = colors;
        }

        private static float HeightForWidth(Sprite sprite, float width)
        {
            return width * sprite.rect.height / sprite.rect.width;
        }

        private static void ValidateControllerReferences(
            Scene scene,
            Button startButton,
            Button quitButton)
        {
            MainMenuController controller = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                controller = root.GetComponentInChildren<MainMenuController>(true);
                if (controller != null)
                {
                    break;
                }
            }

            if (controller == null)
            {
                throw new InvalidOperationException("MainMenuController is missing.");
            }

            var serialized = new SerializedObject(controller);
            Button wiredStart = serialized.FindProperty("_startButton").objectReferenceValue as Button;
            Button wiredQuit = serialized.FindProperty("_quitButton").objectReferenceValue as Button;
            if (wiredStart != startButton || wiredQuit != quitButton)
            {
                throw new InvalidOperationException(
                    "MainMenuController button references do not match the existing scene buttons.");
            }
        }

        private static Transform FindRequiredSceneTransform(Scene scene, string path)
        {
            string[] segments = path.Split('/');
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != segments[0])
                {
                    continue;
                }

                Transform current = root.transform;
                for (int i = 1; i < segments.Length && current != null; i++)
                {
                    current = current.Find(segments[i]);
                }

                if (current != null)
                {
                    return current;
                }
            }

            throw new InvalidOperationException($"Required scene object not found: {path}");
        }

        private static Transform FindRequiredChild(Transform parent, string path)
        {
            Transform child = parent.Find(path);
            if (child == null)
            {
                throw new InvalidOperationException(
                    $"Required scene object not found: {parent.name}/{path}");
            }

            return child;
        }

        private static T RequireComponent<T>(Transform target) where T : Component
        {
            T component = target.GetComponent<T>();
            if (component == null)
            {
                throw new InvalidOperationException(
                    $"{target.name} is missing required component {typeof(T).Name}.");
            }

            return component;
        }
    }
}
