using UnityEditor;
using UnityEditor.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// 에디터 Play 모드 시작 씬 토글 — 켜면 어떤 씬이 열려 있어도 Play 시
    /// MainMenu부터 시작해 실제 빌드와 같은 흐름(메뉴 → 게임 시작)을 재현한다.
    /// 끄면 기본 동작(현재 열린 씬 실행)으로 돌아간다. 설정은 에디터에 저장된다.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeStartSceneToggle
    {
        private const string MenuPath = "Game/Play Mode/메인 메뉴부터 시작";
        private const string PrefKey = "NHNAIGame.PlayModeStartFromMainMenu";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";

        static PlayModeStartSceneToggle()
        {
            // 에디터 부팅 직후에는 AssetDatabase가 준비 전일 수 있어 한 프레임 미룬다.
            EditorApplication.delayCall += Apply;
        }

        [MenuItem(MenuPath)]
        private static void Toggle()
        {
            EditorPrefs.SetBool(PrefKey, !EditorPrefs.GetBool(PrefKey, false));
            Apply();
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, EditorPrefs.GetBool(PrefKey, false));
            return true;
        }

        private static void Apply()
        {
            EditorSceneManager.playModeStartScene = EditorPrefs.GetBool(PrefKey, false)
                ? AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath)
                : null;
        }
    }
}
