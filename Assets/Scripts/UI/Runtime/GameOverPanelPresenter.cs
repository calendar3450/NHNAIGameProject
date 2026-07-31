using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 게임 오버 패널 (로그라이크 런 종료). 게임 로직 없는 순수 프레젠터 —
    /// 어두운 오버레이가 unscaled 시간으로 서서히 짙어지고, 페이드가 끝난 뒤에야
    /// 버튼이 눌리게 해 사망 직후 오클릭을 막는다. 다시하기·메인 메뉴 요청은
    /// 콜백으로 전달만 한다.
    /// </summary>
    public sealed class GameOverPanelPresenter : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _mainMenuButton;

        [Tooltip("오버레이 페이드 인 시간(초) — 월드 정지(timeScale 0) 중에도 흐르도록 unscaled 시간 사용")]
        [SerializeField] private float _fadeSeconds = 0.8f;

        private Action _onRestart;
        private Action _onMainMenu;
        private float _fadeElapsed;
        private bool _isFading;
        private bool _areListenersRegistered;

        /// <summary>패널을 활성화하고 페이드 인을 시작한다. 참조 미설정이면 false.</summary>
        public bool Show(Action onRestart, Action onMainMenu)
        {
            if (onRestart == null || onMainMenu == null)
            {
                Debug.LogError("[GameOverPanelPresenter] 다시하기·메인 메뉴 콜백이 모두 필요합니다.", this);
                return false;
            }

            if (_canvasGroup == null || _restartButton == null || _mainMenuButton == null)
            {
                Debug.LogError("[GameOverPanelPresenter] 캔버스 그룹 또는 버튼 미설정 — 씬 셋업 메뉴를 다시 실행하세요", this);
                return false;
            }

            _onRestart = onRestart;
            _onMainMenu = onMainMenu;

            gameObject.SetActive(true);
            transform.SetAsLastSibling();   // 카드·보상 패널이 열려 있어도 그 위에 그린다

            // 페이드 중에는 아래 UI로의 클릭만 막고 버튼은 잠근다
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.interactable = false;
            _fadeElapsed = 0f;
            _isFading = true;

            RegisterListeners();
            return true;
        }

        public void Hide()
        {
            UnregisterListeners();
            _onRestart = null;
            _onMainMenu = null;
            _isFading = false;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_isFading)
            {
                return;
            }

            _fadeElapsed += Time.unscaledDeltaTime;
            float progress = _fadeSeconds > 0f
                ? Mathf.Clamp01(_fadeElapsed / _fadeSeconds)
                : 1f;
            _canvasGroup.alpha = progress;

            if (progress >= 1f)
            {
                _isFading = false;
                _canvasGroup.interactable = true;
            }
        }

        private void OnDestroy()
        {
            UnregisterListeners();
            _onRestart = null;
            _onMainMenu = null;
        }

        private void HandleRestartClicked()
        {
            _onRestart?.Invoke();
        }

        private void HandleMainMenuClicked()
        {
            _onMainMenu?.Invoke();
        }

        private void RegisterListeners()
        {
            if (_areListenersRegistered)
            {
                return;
            }

            _restartButton.onClick.AddListener(HandleRestartClicked);
            _mainMenuButton.onClick.AddListener(HandleMainMenuClicked);
            _areListenersRegistered = true;
        }

        private void UnregisterListeners()
        {
            if (!_areListenersRegistered)
            {
                return;
            }

            _restartButton?.onClick.RemoveListener(HandleRestartClicked);
            _mainMenuButton?.onClick.RemoveListener(HandleMainMenuClicked);
            _areListenersRegistered = false;
        }
    }
}
