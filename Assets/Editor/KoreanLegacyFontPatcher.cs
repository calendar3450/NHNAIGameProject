using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// 기존 씬·프리팹의 legacy UI Text 중 한글 미지원 폰트(LegacyRuntime/Arial)를
    /// 나눔고딕 TTF로 일괄 교체한다. WebGL 빌드에서 한글이 사라지는 문제의 사후 수정용.
    /// 에디터 메뉴 또는 배치 모드(-executeMethod ...PatchAllBatch)로 실행한다. 멱등.
    /// </summary>
    public static class KoreanLegacyFontPatcher
    {
        private static readonly HashSet<string> BrokenFontNames = new HashSet<string>
        {
            "LegacyRuntime",
            "Liberation Sans",
            "Arial",
        };

        [MenuItem("Game/Setup/99. Fix Legacy Text Korean Font (WebGL)")]
        public static void PatchAll()
        {
            int total = PatchPrefabs() + PatchScenes();
            Debug.Log($"[KoreanLegacyFontPatcher] 총 {total}개 Text 폰트 교체 완료");
        }

        // 배치 모드 진입점: -executeMethod Game.EditorTools.KoreanLegacyFontPatcher.PatchAllBatch
        public static void PatchAllBatch()
        {
            PatchAll();
            EditorApplication.Exit(0);
        }

        private static int PatchPrefabs()
        {
            int patched = 0;
            Font koreanFont = KoreanFontUtility.LoadLegacyKoreanFont();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int changed = PatchTexts(root, koreanFont);
                    if (changed > 0)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        patched += changed;
                        Debug.Log($"[KoreanLegacyFontPatcher] 프리팹 {path}: {changed}개 교체");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            return patched;
        }

        private static int PatchScenes()
        {
            int patched = 0;
            Font koreanFont = KoreanFontUtility.LoadLegacyKoreanFont();
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int changed = 0;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    changed += PatchTexts(root, koreanFont);
                }

                if (changed > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    patched += changed;
                    Debug.Log($"[KoreanLegacyFontPatcher] 씬 {path}: {changed}개 교체");
                }
            }

            return patched;
        }

        private static int PatchTexts(GameObject root, Font koreanFont)
        {
            if (koreanFont == null)
            {
                return 0;
            }

            int changed = 0;
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                if (text.font == null || BrokenFontNames.Contains(text.font.name))
                {
                    text.font = koreanFont;
                    EditorUtility.SetDirty(text);
                    changed++;
                }
            }

            return changed;
        }
    }
}
