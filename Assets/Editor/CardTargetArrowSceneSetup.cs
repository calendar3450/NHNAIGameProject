using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Battle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// 카드 대상 선택 화살표(CardTargetArrowIndicator)를 Game·Tutorial 씬에 배선한다.
    /// 초록 픽셀 화살표 시트(card_target_arrow_sheet)를 월드 스프라이트 오브젝트로 만들고
    /// BattleModeController._targetArrow에 리플렉션으로 주입한다.
    /// 멱등 — 다시 실행하면 기존 인디케이터를 지우고 새로 구성한다.
    /// </summary>
    public static class CardTargetArrowSceneSetup
    {
        public const string MenuPath =
            "Game/Setup/22. Patch Card Target Arrow (Game + Tutorial)";

        private const string SheetPath =
            "Assets/Art/Effects/card_target_arrow_sheet.png";
        private const string IndicatorName = "CardTargetArrowIndicator";
        private const int ExpectedFrameCount = 4;

        // 적 몸통(10)·피격 연출(+1)·투사체보다 항상 위에 보이도록 여유를 둔다
        private const int SortingOrder = 30;

        private static readonly string[] ScenePaths =
        {
            "Assets/Scenes/Game.unity",
            "Assets/Scenes/Tutorial.unity",
        };

        [MenuItem(MenuPath, false, 1022)]
        public static void Patch()
        {
            EnsureNoDirtyLoadedScenes();
            Sprite[] frames = LoadFrames();
            foreach (string scenePath in ScenePaths)
            {
                PatchScene(scenePath, frames);
            }

            Debug.Log(
                "[CardTargetArrowSceneSetup] 카드 대상 선택 화살표 배선 완료 — "
                + string.Join(", ", ScenePaths));
        }

        /// <summary>-executeMethod 배치 진입점.</summary>
        public static void PatchBatch()
        {
            Patch();
        }

        private static void PatchScene(string scenePath, Sprite[] frames)
        {
            Scene scene = EditorSceneManager.OpenScene(
                scenePath, OpenSceneMode.Single);
            BattleModeController controller =
                FindSingle<BattleModeController>(scene);

            // 멱등: 기존 인디케이터는 지우고 새로 만든다
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == IndicatorName)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            var indicatorObject = new GameObject(IndicatorName);
            SceneManager.MoveGameObjectToScene(indicatorObject, scene);
            var renderer = indicatorObject.AddComponent<SpriteRenderer>();
            renderer.sprite = frames[0];
            renderer.sortingOrder = SortingOrder;
            var indicator =
                indicatorObject.AddComponent<CardTargetArrowIndicator>();
            SetPrivateField(indicator, "_renderer", renderer);
            SetPrivateField(indicator, "_frames", frames);
            // 대상 선택 페이즈에서 ShowOver가 켜기 전까지는 꺼져 있어야 한다
            indicatorObject.SetActive(false);
            SetPrivateField(controller, "_targetArrow", indicator);

            EditorUtility.SetDirty(indicator);
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, scenePath, false))
            {
                throw new InvalidOperationException(
                    "Could not save card target arrow wiring: " + scenePath);
            }
        }

        private static Sprite[] LoadFrames()
        {
            // 새로 복사된 PNG라면 임포터(PixelArtSpriteImporter) 슬라이스를 보장한다
            AssetDatabase.ImportAsset(
                SheetPath, ImportAssetOptions.ForceSynchronousImport);
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(SheetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (frames.Length != ExpectedFrameCount)
            {
                throw new InvalidOperationException(
                    $"Expected {ExpectedFrameCount} sliced frames in "
                    + $"{SheetPath}, found {frames.Length}. "
                    + "PixelArtSpriteImporter의 _sheet 자동 슬라이스를 확인하세요.");
            }

            return frames;
        }

        private static void EnsureNoDirtyLoadedScenes()
        {
            var dirtyScenes = new List<string>();
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene loadedScene = SceneManager.GetSceneAt(index);
                if (!loadedScene.IsValid()
                    || !loadedScene.isLoaded
                    || !loadedScene.isDirty)
                {
                    continue;
                }

                string identity = !string.IsNullOrEmpty(loadedScene.path)
                    ? loadedScene.path
                    : !string.IsNullOrEmpty(loadedScene.name)
                        ? loadedScene.name
                        : $"Untitled Scene [{index}]";
                dirtyScenes.Add(identity);
            }

            if (dirtyScenes.Count > 0)
            {
                throw new InvalidOperationException(
                    "Card target arrow patching was refused because loaded "
                    + "Scene changes must be saved or discarded first: "
                    + string.Join(", ", dirtyScenes));
            }
        }

        private static T FindSingle<T>(Scene scene) where T : Component
        {
            var matches = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                matches.AddRange(root.GetComponentsInChildren<T>(true));
            }

            if (matches.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Expected one {typeof(T).Name}, found {matches.Count} "
                    + $"in {scene.path}.");
            }

            return matches[0];
        }

        // SerializedObject 대신 리플렉션 주입 — 씬 전환 직후 에셋 참조가 null로
        // 저장되는 문제 회피 (DevActionEnemySceneSetup.SetPrivateField 주석 참고)
        private static void SetPrivateField(
            Component target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
            {
                throw new InvalidOperationException(
                    $"{target.GetType().Name} has no field '{fieldName}'.");
            }

            field.SetValue(target, value);
            EditorUtility.SetDirty(target);
        }
    }
}
