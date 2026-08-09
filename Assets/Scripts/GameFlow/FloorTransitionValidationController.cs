#if UNITY_EDITOR
using System.Collections;
using Game.ActionMode;
using Game.Core.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Game.GameFlow
{
    [DefaultExecutionOrder(-500)]
    public sealed class FloorTransitionValidationController : MonoBehaviour
    {
        [SerializeField] private EndlessRunBalanceSettings _balanceSettings;
        [SerializeField] private FloorPortal _portal;
        [SerializeField] private CombatantBinder _playerBinder;
        [SerializeField] private Rigidbody2D _playerBody;
        [SerializeField] private SpriteRenderer _playerRenderer;
        [SerializeField] private Sprite[] _walkFrames;
        [SerializeField] private TMP_Text _scoreSummary;
        [SerializeField, Min(0.1f)] private float _moveSpeed = 5f;
        [SerializeField, Min(0.01f)] private float _walkFramesPerSecond = 6f;

        private static bool _sessionInitialized;
        private PlayerState _playerState;
        private Vector2 _moveInput;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => _sessionInitialized = false;

        private void Awake()
        {
            string error = _balanceSettings == null ? "Balance settings reference is missing." : string.Empty;
            EndlessRunBalance balance = null;
            if (_balanceSettings == null || !_balanceSettings.TryCreateBalance(out balance, out error))
            {
                enabled = false;
                Debug.LogError($"[FloorTransitionValidation] Invalid balance settings: {error}", this);
                return;
            }

            if (!_sessionInitialized)
            {
                RunProgress.ResetRun();
                RunProgress.InstallEndlessBalance(balance);
                _sessionInitialized = true;
            }

            _playerState = new PlayerState(100);
            _playerBinder.Bind("validation-player", _playerState, ProjectileTeam.Player);
            _portal.ConfigureForEditorValidation();
        }

        private IEnumerator Start()
        {
            yield return null;
            if (!RunProgress.TryCommitPlayableFloor(RunProgress.CurrentRunGeneration, RunProgress.CurrentFloor))
            {
                Debug.LogError("[FloorTransitionValidation] Playable floor commit failed.", this);
                yield break;
            }

            FloorTimeThresholds thresholds = RunProgress.EndlessBalance.GetFloorTimeThresholds(RunProgress.CurrentFloor);
            double simulatedBGradeSeconds = (thresholds.ASeconds + thresholds.BSeconds) * 0.5d;
            RunProgress.TickActiveRun(simulatedBGradeSeconds, isPaused: false);
            _portal.OpenForEditorValidation();
            RefreshScoreSummary();
            FloorTransitionPresenter.Instance?.NotifyFloorReady(RunProgress.CurrentFloor);
        }

        private void Update()
        {
            if (_playerBody == null || FloorTransitionPresenter.Instance?.IsTravelVisible == true)
            {
                _moveInput = Vector2.zero;
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                _moveInput = Vector2.zero;
                return;
            }

            _moveInput = new Vector2(
                ReadAxis(keyboard.aKey, keyboard.dKey),
                ReadAxis(keyboard.sKey, keyboard.wKey)).normalized;
            UpdatePlayerVisual();
        }

        private void FixedUpdate()
        {
            if (_playerBody != null)
            {
                _playerBody.linearVelocity = _moveInput * _moveSpeed;
            }
        }

        private void UpdatePlayerVisual()
        {
            if (_playerRenderer == null || _walkFrames == null || _walkFrames.Length == 0)
            {
                return;
            }

            int frame = _moveInput.sqrMagnitude > 0f
                ? Mathf.FloorToInt(Time.unscaledTime * _walkFramesPerSecond) % _walkFrames.Length
                : 0;
            _playerRenderer.sprite = _walkFrames[frame];
            if (Mathf.Abs(_moveInput.x) > 0.01f)
            {
                _playerRenderer.flipX = _moveInput.x < 0f;
            }
        }

        private void RefreshScoreSummary()
        {
            long accumulatedTimeScore = 0L;
            foreach (FloorRunRecord record in RunProgress.CompletedFloorRecords)
            {
                accumulatedTimeScore += record.TotalTimeScore;
            }

            var calculator = new RunScoreCalculator(RunProgress.EndlessBalance);
            KillScoreBreakdown kills = calculator.CalculateKillScore(RunProgress.KillStatistics);
            RunScoreBreakdown score = calculator.CalculateRunScore(
                RunProgress.CompletedFloorRecords.Count,
                accumulatedTimeScore,
                kills);
            _scoreSummary.text =
                $"현재 {RunProgress.CurrentFloor}층\n"
                + $"완료 {RunProgress.CompletedFloorRecords.Count}층 × 1,000 = {score.FloorPriorityScore:N0}\n"
                + $"시간 {score.AccumulatedTimeScore:N0} / 처치 {score.KillScore.TotalScore:N0}\n"
                + $"현재 계산 점수 {score.FinalScore:N0}";
        }

        private static float ReadAxis(KeyControl negative, KeyControl positive)
        {
            return (positive.isPressed ? 1f : 0f) - (negative.isPressed ? 1f : 0f);
        }
    }
}
#endif
