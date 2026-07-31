using UnityEngine;
using UnityEngine.UI;

namespace Game.GameFlow
{
    /// <summary>
    /// 메인 메뉴(타이틀) 화면 조립자 — 게임 시작·종료 버튼을 배선한다.
    /// '게임 시작'은 런 상태(RunProgress)를 초기화하고 게임 씬을 로드해 1층부터
    /// 새 런을 시작한다. '종료'는 앱을 닫는다 (에디터에서는 플레이 모드 종료).
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _quitButton;

        [Tooltip("게임 시작 시 로드할 씬 이름 (빌드 설정 등록 씬)")]
        [SerializeField] private string _gameSceneName = "Dev_Integration";

        [Tooltip("빌드 설정에 없을 때 에디터에서 대체 로드할 씬 경로")]
        [SerializeField] private string _gameScenePath =
            "Assets/Scenes/Development/Dev_Integration.unity";

        private void Start()
        {
            if (_startButton == null || _quitButton == null
                || string.IsNullOrEmpty(_gameSceneName))
            {
                Debug.LogError("[MainMenuController] 필수 참조 미설정 — 씬 셋업 메뉴를 다시 실행하세요", this);
                enabled = false;
                return;
            }

            _startButton.onClick.AddListener(HandleStartClicked);
            _quitButton.onClick.AddListener(HandleQuitClicked);
        }

        private void OnDestroy()
        {
            if (_startButton != null)
            {
                _startButton.onClick.RemoveListener(HandleStartClicked);
            }

            if (_quitButton != null)
            {
                _quitButton.onClick.RemoveListener(HandleQuitClicked);
            }
        }

        private void HandleStartClicked()
        {
            Debug.Log($"[MainMenuController] 게임 시작 — 새 런 ({_gameSceneName})");
            RunProgress.ResetRun();
            SceneReloader.LoadScene(_gameSceneName, _gameScenePath);
        }

        private void HandleQuitClicked()
        {
            Debug.Log("[MainMenuController] 게임 종료");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
