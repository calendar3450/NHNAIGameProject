using System.Collections;
using Game.Battle;
using Game.Infrastructure;
using Game.UI;
using UnityEngine;

namespace Game.GameFlow
{
    /// <summary>
    /// 게임 오버 흐름 조립자 (로그라이크 런 종료 — Defeat).
    /// ActionBattleController.OnDefeated를 구독해 짧은 사망 연출 대기 후 월드를
    /// 보존 정지하고 게임 오버 패널을 연다.
    /// '다시하기'는 런 상태(RunProgress)를 초기화하고 현재 씬을 재로드해 1층부터
    /// 새 런을 시작한다. '메인 메뉴'는 런을 초기화하고 메인 메뉴 씬으로 이동한다.
    /// </summary>
    public sealed class GameOverFlowController : MonoBehaviour
    {
        [Tooltip("메인 메뉴 버튼이 이동할 씬 이름 (씬 셋업 메뉴 4가 생성)")]
        [SerializeField] private string _mainMenuSceneName = "MainMenu";

        [Tooltip("빌드 설정에 없을 때 에디터에서 대체 로드할 씬 경로")]
        [SerializeField] private string _mainMenuScenePath = "Assets/Scenes/MainMenu.unity";

        [SerializeField] private ActionBattleController _battle;
        [SerializeField] private TimeScaleController _timeScale;
        [SerializeField] private GameOverPanelPresenter _panel;

        [Tooltip("사망 후 패널이 뜨기까지의 연출 대기(초) — 종결 래치로 멈춘 화면을 잠시 보여준다")]
        [SerializeField] private float _panelDelaySeconds = 1.2f;

        private Coroutine _showRoutine;
        private IRunRecordStore _recordStore;
        private RunDefeatResult _defeatResult;
        private long _runGeneration;

        public RunDefeatResult DefeatResult => _defeatResult;

#if UNITY_INCLUDE_TESTS
        public void SetRecordStoreForTests(IRunRecordStore recordStore)
        {
            _recordStore = recordStore ?? throw new System.ArgumentNullException(nameof(recordStore));
        }
#endif

        private void Start()
        {
            if (_battle == null || _timeScale == null || _panel == null)
            {
                Debug.LogError("[GameOverFlowController] 필수 참조 미설정 — 씬 셋업 메뉴를 다시 실행하세요", this);
                enabled = false;
                return;
            }

            _recordStore = new PlayerPrefsRunRecordStore();
            _runGeneration = RunProgress.CurrentRunGeneration;
            _battle.OnDefeated += HandleDefeated;
        }

        private void OnDestroy()
        {
            if (_battle != null)
            {
                _battle.OnDefeated -= HandleDefeated;
            }
        }

        private void HandleDefeated()
        {
            if (_showRoutine != null)
            {
                return;
            }

            if (!RunProgress.TrySealDefeat(
                    _runGeneration,
                    out RunResultSnapshot snapshot))
            {
                return;
            }

            RunBestRecord previous = _recordStore.Read();
            RunRecordComparison comparison = RunRecordComparison.Create(
                previous,
                snapshot.Score.FinalScore,
                snapshot.ReachedFloor);
            bool saved = !comparison.HasNewRecord;
            RunBestRecord confirmed = previous;
            if (comparison.HasNewRecord)
            {
                saved = _recordStore.TryWrite(
                    comparison.MergedRecord,
                    out confirmed);
            }
            _defeatResult = new RunDefeatResult(
                snapshot,
                comparison,
                saved ? confirmed : previous,
                saved);

            _showRoutine = StartCoroutine(ShowPanelAfterDelay());
        }

        private IEnumerator ShowPanelAfterDelay()
        {
            // 사망 시점에 종결 래치(ActionBattleController)와 종결 정리(BattleModeController)가
            // 이미 적·탄환·입력을 세워 뒀다 — 그 멈춘 화면을 잠시 보여준 뒤 패널을 연다.
            // 카드 듀얼 중 사망하면 timeScale이 0일 수 있으므로 실시간으로 기다린다.
            yield return new WaitForSecondsRealtime(_panelDelaySeconds);

            // 카드 모드와 같은 보존 정지 (TECH 16.2) — 패널 페이드는 unscaled로 동작한다.
            _timeScale.RequestWorldFreeze();
            if (!_panel.Show(_defeatResult, HandleRestart, HandleMainMenu))
            {
                // 패널 없이 정지 상태로 남으면 복구 수단이 없다 — 즉시 재시작으로 대체
                Debug.LogError("[GameOverFlowController] 게임 오버 패널 표시 실패 — 즉시 재시작합니다", this);
                HandleRestart();
            }
        }

        private void HandleRestart()
        {
            Debug.Log("[GameOverFlowController] 다시하기 — 런 초기화 후 1층부터 재시작");
            RunProgress.ResetRun();

            // 입력맵은 건드리지 않는다 — 새 씬의 PlayerActionController.OnEnable이 다시 켠다.
            _timeScale.RequestNormalTime();
            SceneReloader.ReloadActiveScene();
        }

        private void HandleMainMenu()
        {
            Debug.Log("[GameOverFlowController] 메인 메뉴로 이동 — 런 종료");
            RunProgress.ResetRun();
            _timeScale.RequestNormalTime();
            SceneReloader.LoadScene(_mainMenuSceneName, _mainMenuScenePath);
        }
    }
}
