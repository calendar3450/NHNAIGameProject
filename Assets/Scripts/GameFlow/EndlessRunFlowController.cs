using Game.Infrastructure;
using UnityEngine;

namespace Game.GameFlow
{
    [DefaultExecutionOrder(-1000)]
    public sealed class EndlessRunFlowController : MonoBehaviour
    {
        [SerializeField] private EndlessRunBalanceSettings _balanceSettings;
        [SerializeField] private TimeScaleController _timeScaleController;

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
            IsConfigured = true;
        }

        private void Update()
        {
            if (!IsConfigured)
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
