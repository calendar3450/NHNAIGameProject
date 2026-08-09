using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Audio
{
    /// <summary>
    /// 씬 → BGM 트랙 연결 (표현 전용, Audio 프리팹에 상주).
    /// 메인 메뉴 씬은 메뉴 트랙, 그 외(게임플레이·튜토리얼·개발 씬)는 게임플레이 트랙을
    /// 재생한다. 같은 트랙이 이어지는 씬 전환은 BgmPlayer.Play가 무시하므로 끊기지 않고,
    /// 트랙이 바뀔 때만 교차 페이드된다. GameplaySfxBinder와 같은 sceneLoaded 재배선 패턴.
    /// </summary>
    public sealed class BgmSceneBinder : MonoBehaviour
    {
        [Tooltip("메뉴 트랙을 재생할 씬 이름")]
        [SerializeField] private string _menuSceneName = "MainMenu";

        [SerializeField] private AudioClip _menuTrack;
        [SerializeField] private AudioClip _gameplayTrack;

        private void OnEnable()
        {
            // Audio 오브젝트는 DontDestroyOnLoad로 유지되므로 씬 전환마다 트랙을 다시 고른다
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void Start()
        {
            Apply(SceneManager.GetActiveScene());
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // 추가 로드(Additive)는 배경 씬이 유지되므로 트랙을 바꾸지 않는다
            if (mode == LoadSceneMode.Single)
            {
                Apply(scene);
            }
        }

        private void Apply(Scene scene)
        {
            bool isMenu = string.Equals(
                scene.name, _menuSceneName, System.StringComparison.Ordinal);
            BgmPlayer.Play(isMenu ? _menuTrack : _gameplayTrack);
        }
    }
}
