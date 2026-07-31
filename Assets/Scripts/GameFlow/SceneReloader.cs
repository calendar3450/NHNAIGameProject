using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.GameFlow
{
    /// <summary>
    /// 현재 활성 씬 재로드 공용 헬퍼 — 층 이동(FloorPortal)과 게임 오버 재시작
    /// (GameOverFlowController)이 같은 경로를 사용한다.
    /// </summary>
    public static class SceneReloader
    {
        public static void ReloadActiveScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (Application.CanStreamedLevelBeLoaded(active.name))
            {
                SceneManager.LoadScene(active.name);
                return;
            }

#if UNITY_EDITOR
            // 개발 씬은 빌드 설정에 없어도 플레이 중 재로드할 수 있게 한다 (에디터 전용 경로)
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                active.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Debug.LogError($"[SceneReloader] '{active.name}' 씬이 빌드 설정에 없어 재로드할 수 없습니다");
#endif
        }
    }
}
