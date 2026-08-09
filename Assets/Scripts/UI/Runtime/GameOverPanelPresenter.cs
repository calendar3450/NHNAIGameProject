using System;
using Game.GameFlow;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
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

        [Tooltip("게임 오버 패널 페이드 시간(초). timeScale 0에서도 진행되도록 unscaled 시간을 사용합니다.")]
        [SerializeField] private float _fadeSeconds = 0.8f;

        private Action _onRestart;
        private Action _onMainMenu;
        private float _fadeElapsed;
        private bool _isFading;
        private bool _areListenersRegistered;
        private bool _hasInvokedAction;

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
                Debug.LogError("[GameOverPanelPresenter] Restart and main-menu callbacks are required.", this);
                return false;
            }

            if (_canvasGroup == null || _restartButton == null || _mainMenuButton == null)
            {
                Debug.LogError("[GameOverPanelPresenter] Required panel references are missing.", this);
                return false;
            }

            _onRestart = onRestart;
            _onMainMenu = onMainMenu;
            _hasInvokedAction = false;

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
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
                _scoreBreakdownText.text =
                    $"완료 층 {snapshot.Score.CompletedFloorScore:N0}  |  "
                    + $"미완료 층 {snapshot.Score.IncompleteFloorScore:N0}  |  "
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
                    $"최고 점수 {result.DisplayedBestRecord.BestScore:N0}{scoreMarker}   |   "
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

            if (_emptyFloorsText != null)
            {
                _emptyFloorsText.gameObject.SetActive(snapshot.FloorResults.Count == 0);
            }

            _floorRowTemplate.gameObject.SetActive(false);
            for (int index = 0; index < snapshot.FloorResults.Count; index++)
            {
                FloorRunRecord record = snapshot.FloorResults[index];
                RunResultFloorRowPresenter row = Instantiate(_floorRowTemplate, _floorListContent);
                row.name = $"FloorResult_{record.Floor}";
                row.gameObject.SetActive(true);
                row.Bind(record);
            }
        }
    }
}
