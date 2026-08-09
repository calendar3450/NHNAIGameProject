using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 일시정지 패널. 게임 로직 없는 순수 프레젠터 — 반투명 오버레이 뒤로 멈춘 화면을
    /// 보여주면서 계속하기·메인 메뉴 버튼만 표시하고, 요청은 콜백으로 전달만 한다.
    /// 월드 정지(timeScale 0) 중에 뜨므로 연출 없이 즉시 표시·즉시 닫는다.
    /// </summary>
    public sealed class PauseMenuPanelPresenter : MonoBehaviour
    {
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _mainMenuButton;

        /// <summary>
        /// 오버레이 최소 불투명도. 카드 모드처럼 밝고 복잡한 화면 위에서도 패널이
        /// 또렷이 읽히도록 씬에 저장된 옅은 값(구 0.72)을 런타임에 끌어올린다.
        /// PauseMenuSceneSetup의 오버레이 색과 함께 맞춘 값.
        /// </summary>
        private const float MinOverlayAlpha = 0.88f;

        private Action _onResume;
        private Action _onMainMenu;
        private bool _areListenersRegistered;

        public bool IsVisible => gameObject.activeSelf;

        /// <summary>패널을 즉시 표시한다. 참조 미설정이면 false.</summary>
        public bool Show(Action onResume, Action onMainMenu)
        {
            if (onResume == null || onMainMenu == null)
            {
                Debug.LogError("[PauseMenuPanelPresenter] 계속하기·메인 메뉴 콜백이 모두 필요합니다.", this);
                return false;
            }

            if (_resumeButton == null || _mainMenuButton == null)
            {
                Debug.LogError("[PauseMenuPanelPresenter] 버튼 미설정 — 씬 셋업 메뉴를 다시 실행하세요", this);
                return false;
            }

            _onResume = onResume;
            _onMainMenu = onMainMenu;

            Image overlay = GetComponent<Image>();
            if (overlay != null && overlay.color.a < MinOverlayAlpha)
            {
                Color color = overlay.color;
                color.a = MinOverlayAlpha;
                overlay.color = color;
            }

            UiButtonFeedback.Apply(_resumeButton);
            UiButtonFeedback.Apply(_mainMenuButton);

            gameObject.SetActive(true);
            transform.SetAsLastSibling();   // 카드·보상 패널이 열려 있어도 그 위에 그린다

            RegisterListeners();
            return true;
        }

        public void Hide()
        {
            UnregisterListeners();
            _onResume = null;
            _onMainMenu = null;
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            UnregisterListeners();
            _onResume = null;
            _onMainMenu = null;
        }

        private void HandleResumeClicked()
        {
            _onResume?.Invoke();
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

            _resumeButton.onClick.AddListener(HandleResumeClicked);
            _mainMenuButton.onClick.AddListener(HandleMainMenuClicked);
            _areListenersRegistered = true;
        }

        private void UnregisterListeners()
        {
            if (!_areListenersRegistered)
            {
                return;
            }

            _resumeButton?.onClick.RemoveListener(HandleResumeClicked);
            _mainMenuButton?.onClick.RemoveListener(HandleMainMenuClicked);
            _areListenersRegistered = false;
        }
    }
}
