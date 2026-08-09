using System.Collections.Generic;
using Game.Battle;
using Game.Infrastructure;
using Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.GameFlow
{
    /// <summary>
    /// 일시정지 흐름 조립자 — ESC 키 또는 창 포커스 손실 시 세계를
    /// 최우선 정지(TimeScaleController.BeginPause)하고 일시정지 패널을 연다.
    /// 마우스 화면 이탈 감지는 두지 않는다 — WebGL에서는 캔버스를 벗어나면 포인터
    /// 이벤트 자체가 끊겨 좌표 감지가 동작하지 않고, 클릭해서 벗어나는 경우는
    /// 포커스 손실이 잡아준다.
    /// 정지 중에는 게임플레이 입력맵을 통째로 꺼서(활성 목록 보존) 정지된 세계에
    /// 탄환이 생기는 사고를 막고, 해제 시 보존한 목록 그대로 복원한다 — 액션·카드
    /// 어느 모드에서 멈췄어도 그 모드로 그대로 돌아간다.
    /// '계속하기'(또는 ESC 재입력)는 정지만 해제하고, '메인 메뉴'는 런 상태를
    /// 초기화한 뒤 메인 메뉴 씬으로 이동한다. 사망(게임 오버) 이후에는 열리지 않는다.
    /// </summary>
    public sealed class PauseMenuController : MonoBehaviour
    {
        [Tooltip("메인 메뉴 버튼이 이동할 씬 이름 (씬 셋업 메뉴 15가 생성)")]
        [SerializeField] private string _mainMenuSceneName = "MainMenu";

        [Tooltip("빌드 설정에 없을 때 에디터에서 대체 로드할 씬 경로")]
        [SerializeField] private string _mainMenuScenePath = "Assets/Scenes/MainMenu.unity";

        [SerializeField] private TimeScaleController _timeScale;
        [SerializeField] private PauseMenuPanelPresenter _panel;

        [Tooltip("정지 중 꺼둘 게임플레이 입력맵 에셋 (BattleModeController와 같은 에셋)")]
        [SerializeField] private InputActionAsset _inputActions;

        [Tooltip("사망(게임 오버) 이후 일시정지를 막기 위한 참조 — 비우면 항상 허용")]
        [SerializeField] private ActionBattleController _battle;

        [Tooltip("대상 선택 중 ESC는 선택 취소로 소비 — 그 프레임엔 일시정지를 열지 않는다 (비우면 항상 허용)")]
        [SerializeField] private BattleModeController _battleMode;

        [Tooltip("창 포커스를 잃으면(다른 앱·페이지 클릭 등) 자동 일시정지")]
        [SerializeField] private bool _pauseOnFocusLoss = true;

        private readonly List<InputActionMap> _mapsToRestore =
            new List<InputActionMap>();
        private bool _isMenuOpen;
        private bool _isRunOver;

        public bool IsMenuOpen => _isMenuOpen;

        private void Start()
        {
            if (_timeScale == null || _panel == null || _inputActions == null)
            {
                Debug.LogError("[PauseMenuController] 필수 참조 미설정 — 씬 셋업 메뉴를 다시 실행하세요", this);
                enabled = false;
                return;
            }

            if (_battle != null)
            {
                _battle.OnDefeated += HandleDefeated;
            }
        }

        private void OnDestroy()
        {
            if (_battle != null)
            {
                _battle.OnDefeated -= HandleDefeated;
            }
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            bool escapePressed =
                keyboard != null && keyboard.escapeKey.wasPressedThisFrame;

            if (_isMenuOpen)
            {
                if (escapePressed)
                {
                    HandleResume();
                }

                return;
            }

            if (_isRunOver)
            {
                return;
            }

            if (escapePressed && !IsEscapeConsumedByTargetSelection())
            {
                Pause();
            }
        }

        /// <summary>
        /// 대상 선택 페이즈의 ESC는 '선택 취소' 입력이다 — 같은 프레임에 일시정지까지
        /// 열리면 안 된다. 두 컨트롤러의 Update 실행 순서와 무관하게 막기 위해
        /// 페이즈 상태와 소비 기록을 모두 본다.
        /// </summary>
        private bool IsEscapeConsumedByTargetSelection()
        {
            return _battleMode != null
                && (_battleMode.IsSelectingTarget
                    || _battleMode.ConsumedEscapeThisFrame);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus || !_pauseOnFocusLoss || !isActiveAndEnabled
                || _isMenuOpen || _isRunOver)
            {
                return;
            }

            Pause();
        }

        private void Pause()
        {
            if (_isMenuOpen || _isRunOver)
            {
                return;
            }

            if (!_panel.Show(HandleResume, HandleMainMenu))
            {
                Debug.LogError("[PauseMenuController] 일시정지 패널 표시 실패 — 정지하지 않습니다", this);
                return;
            }

            DisableGameplayInput();
            _timeScale.BeginPause();
            _isMenuOpen = true;
            Debug.Log("[PauseMenuController] 일시정지 — 세계 정지, 게임플레이 입력 차단");
        }

        private void HandleResume()
        {
            if (!_isMenuOpen)
            {
                return;
            }

            _panel.Hide();
            RestoreGameplayInput();
            _timeScale.EndPause();
            _isMenuOpen = false;
            Debug.Log("[PauseMenuController] 일시정지 해제 — 이전 모드로 복귀");
        }

        private void HandleMainMenu()
        {
            if (_isRunOver || (_battle != null && _battle.Context?.PlayerState.IsDead == true))
            {
                _isRunOver = true;
                return;
            }

            Debug.Log("[PauseMenuController] 메인 메뉴로 이동 — 런 종료");
            RunProgress.ResetRun();
            _timeScale.EndPause();
            _timeScale.RequestNormalTime();
            SceneReloader.LoadScene(_mainMenuSceneName, _mainMenuScenePath);
        }

        private void HandleDefeated()
        {
            // 게임 오버 연출·패널이 화면을 이어받는다 — 그 위로 일시정지를 열지 않는다.
            _isRunOver = true;
        }

        private void DisableGameplayInput()
        {
            _mapsToRestore.Clear();
            foreach (InputActionMap map in _inputActions.actionMaps)
            {
                if (map.enabled)
                {
                    _mapsToRestore.Add(map);
                    map.Disable();
                }
            }
        }

        private void RestoreGameplayInput()
        {
            for (int i = 0; i < _mapsToRestore.Count; i++)
            {
                _mapsToRestore[i].Enable();
            }

            _mapsToRestore.Clear();
        }
    }
}
