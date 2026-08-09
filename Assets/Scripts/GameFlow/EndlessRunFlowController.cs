using Game.Infrastructure;
using UnityEngine;

namespace Game.GameFlow
{
    [DefaultExecutionOrder(-1000)]
    public sealed class EndlessRunFlowController : MonoBehaviour
    {
        [SerializeField] private EndlessRunBalanceSettings _balanceSettings;
        [SerializeField] private TimeScaleController _timeScaleController;
        [SerializeField] private bool _beginAtTutorialFloorOnAwake;
        [SerializeField] private bool _commitPlayableFloorOnAwake;
        [SerializeField] private bool _trackActiveTime = true;

        public bool IsConfigured { get; private set; }

        private void Awake()
        {
            if (_balanceSettings == null)
            {
                FailClosed("EndlessRunBalanceSettings reference is missing.");
                return;
            }

            if (_timeScaleController == null)
            {
                FailClosed("TimeScaleController reference is missing.");
                return;
            }

            if (!_balanceSettings.TryCreateBalance(out EndlessRunBalance balance, out string error))
            {
                FailClosed($"Endless run balance is invalid: {error}");
                return;
            }

            RunProgress.InstallEndlessBalance(balance);

            if (_beginAtTutorialFloorOnAwake
                && !RunProgress.TryBeginTutorialFloor(RunProgress.CurrentRunGeneration))
            {
                FailClosed("Tutorial floor 0 could not be started.");
                return;
            }

            IsConfigured = true;

            if (_commitPlayableFloorOnAwake
                && !RunProgress.TryCommitPlayableFloor(
                    RunProgress.CurrentRunGeneration,
                    RunProgress.CurrentFloor))
            {
                FailClosed($"Playable floor {RunProgress.CurrentFloor} could not be committed.");
            }
        }

        private void Update()
        {
            if (!IsConfigured || !_trackActiveTime)
            {
                return;
            }

            RunProgress.TickActiveRun(Time.unscaledDeltaTime, _timeScaleController.IsPaused);
        }

        private void FailClosed(string message)
        {
            IsConfigured = false;
            enabled = false;
            Debug.LogError($"[EndlessRunFlowController] {message}", this);
        }
    }
}
