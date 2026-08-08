using System;
using Game.GameFlow;
using TMPro;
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
        [SerializeField] private TMP_Text _summaryText;
        [SerializeField] private TMP_Text _scoreBreakdownText;
        [SerializeField] private TMP_Text _bestRecordText;
        [SerializeField] private TMP_Text _saveFailureText;
        [SerializeField] private TMP_Text _emptyFloorsText;
        [SerializeField] private Transform _floorListContent;
        [SerializeField] private RunResultFloorRowPresenter _floorRowTemplate;

        [Tooltip("오버레이 페이드 인 시간(초) — 월드 정지(timeScale 0) 중에도 흐르도록 unscaled 시간 사용")]
        [SerializeField] private float _fadeSeconds = 0.8f;

        private Action _onRestart;
        private Action _onMainMenu;
        private float _fadeElapsed;
        private bool _isFading;
        private bool _areListenersRegistered;
        private bool _hasInvokedAction;

        /// <summary>패널을 활성화하고 페이드 인을 시작한다. 참조 미설정이면 false.</summary>
        public bool Show(RunDefeatResult result, Action onRestart, Action onMainMenu)
        {
            if (result == null)
            {
                Debug.LogError("[GameOverPanelPresenter] Run result is required.", this);
                return false;
            }

            RenderResult(result);
            return Show(onRestart, onMainMenu);
        }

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
            _hasInvokedAction = false;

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
            InvokeActionOnce(_onRestart);
        }

        private void HandleMainMenuClicked()
        {
            InvokeActionOnce(_onMainMenu);
        }

        private void InvokeActionOnce(Action action)
        {
            if (_hasInvokedAction)
            {
                return;
            }

            _hasInvokedAction = true;
            _canvasGroup.interactable = false;
            UnregisterListeners();
            action?.Invoke();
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

        private void RenderResult(RunDefeatResult result)
        {
            RunResultSnapshot snapshot = result.Snapshot;
            RunKillStatistics kills = snapshot.KillStatistics;
            if (_summaryText != null)
            {
                _summaryText.text =
                    $"시간 {RunResultFloorRowPresenter.FormatTime(snapshot.TotalActiveSeconds)}   "
                    + $"도달 {snapshot.ReachedFloor}층   완료 {snapshot.CompletedFloorCount}층   "
                    + $"처치 {kills.TotalKills:N0}   점수 {snapshot.Score.FinalScore:N0}";
            }

            if (_scoreBreakdownText != null)
            {
                KillScoreBreakdown killScore = snapshot.Score.KillScore;
                _scoreBreakdownText.text =
                    $"층 {snapshot.Score.FloorPriorityScore:N0}  |  시간 {snapshot.Score.AccumulatedTimeScore:N0}  |  "
                    + $"처치 {killScore.TotalScore:N0} "
                    + $"(일반 {killScore.NormalScore:N0} / 정예 {killScore.EliteScore:N0} / 보스 {killScore.BossScore:N0})  |  "
                    + $"부가 {snapshot.Score.RawSubordinateScore:N0} -> {snapshot.Score.AppliedSubordinateScore:N0}  |  "
                    + $"최종 {snapshot.Score.FinalScore:N0}";
            }

            if (_bestRecordText != null)
            {
                string scoreMarker = result.RecordSaveSucceeded && result.RecordComparison.IsNewBestScore
                    ? "  NEW"
                    : string.Empty;
                string floorMarker = result.RecordSaveSucceeded && result.RecordComparison.IsNewHighestFloor
                    ? "  NEW"
                    : string.Empty;
                _bestRecordText.text =
                    $"로컬 최고 점수 {result.DisplayedBestRecord.BestScore:N0}{scoreMarker}   |   "
                    + $"최고 도달 {result.DisplayedBestRecord.HighestReachedFloor}층{floorMarker}";
            }

            if (_saveFailureText != null)
            {
                _saveFailureText.gameObject.SetActive(!result.RecordSaveSucceeded);
                _saveFailureText.text = result.RecordSaveSucceeded ? string.Empty : "최고 기록 저장 실패";
            }

            PopulateFloorRows(snapshot);
        }

        private void PopulateFloorRows(RunResultSnapshot snapshot)
        {
            if (_floorListContent == null || _floorRowTemplate == null)
            {
                return;
            }

            for (int index = _floorListContent.childCount - 1; index >= 0; index--)
            {
                Transform child = _floorListContent.GetChild(index);
                if (child != _floorRowTemplate.transform)
                {
                    Destroy(child.gameObject);
                }
            }

            bool hasCompletedFloors = snapshot.CompletedFloors.Count > 0;
            if (_emptyFloorsText != null)
            {
                _emptyFloorsText.gameObject.SetActive(!hasCompletedFloors);
            }

            _floorRowTemplate.gameObject.SetActive(false);
            for (int index = 0; index < snapshot.CompletedFloors.Count; index++)
            {
                RunResultFloorRowPresenter row = Instantiate(_floorRowTemplate, _floorListContent);
                row.name = $"FloorResult_{snapshot.CompletedFloors[index].Floor}";
                row.gameObject.SetActive(true);
                row.Bind(snapshot.CompletedFloors[index]);
            }
        }
    }
}
