using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.GameFlow
{
    /// <summary>
    /// 씬 전환 공용 헬퍼 — 층 이동(FloorPortal), 게임 오버 재시작·메인 메뉴 이동
    /// (GameOverFlowController), 메인 메뉴의 게임 시작(MainMenuController)이 같은 경로를 사용한다.
    /// </summary>
    public static class SceneReloader
    {
        public static void ReloadActiveScene()
        {
            Scene active = SceneManager.GetActiveScene();
            LoadScene(active.name, active.path);
        }

        /// <summary>
        /// 이름으로 씬을 로드한다. 빌드 설정에 없는 개발 씬은 에디터 전용 경로로 대체 로드한다.
        /// </summary>
        public static void LoadScene(string sceneName, string scenePath)
        {
            if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                SceneManager.LoadScene(sceneName);
                return;
            }

#if UNITY_EDITOR
            // 개발 씬은 빌드 설정에 없어도 플레이 중 로드할 수 있게 한다 (에디터 전용 경로)
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                scenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Debug.LogError($"[SceneReloader] '{sceneName}' 씬이 빌드 설정에 없어 로드할 수 없습니다");
#endif
        }
    }
}
