using System.Collections;
using Game.Core.Runtime;
using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// Owns the scaled-time pit-fall presentation and restores player physics and
    /// input even when floor regeneration cancels an active fall.
    /// </summary>
    public sealed class PitFallSequence : MonoBehaviour
    {
        private const float FallDurationSeconds = 1.2f;
        private const float EndScale = 0.05f;
        private const float SpinDegrees = 720f;

        private IHazardPitTimeSource _timeSource = UnityScaledHazardPitTimeSource.Instance;
        private Rigidbody2D _activeBody;
        private PlayerActionController _activeController;
        private Vector3 _restoreScale;
        private Quaternion _restoreRotation;
        private bool _bodyWasSimulated;
        private bool _controllerWasEnabled;

        public bool IsFalling { get; private set; }

        public void ConfigureTimeSource(IHazardPitTimeSource timeSource)
        {
            _timeSource = timeSource ?? UnityScaledHazardPitTimeSource.Instance;
        }

        public void Play(Vector2 pitCenter, Vector2 safePosition, int fallDamage, CombatantState state)
        {
            if (!IsFalling)
            {
                StartCoroutine(FallRoutine(pitCenter, safePosition, fallDamage, state));
            }
        }

        public void CancelAndRestore()
        {
            if (!IsFalling)
            {
                return;
            }

            StopAllCoroutines();
            RestoreControlledComponents();
            IsFalling = false;
            ClearActiveReferences();
        }

        private IEnumerator FallRoutine(
            Vector2 pitCenter,
            Vector2 safePosition,
            int fallDamage,
            CombatantState state)
        {
            IsFalling = true;
            TryGetComponent(out _activeBody);
            TryGetComponent(out _activeController);
            _restoreScale = transform.localScale;
            _restoreRotation = transform.rotation;
            _bodyWasSimulated = _activeBody == null || _activeBody.simulated;
            _controllerWasEnabled = _activeController == null || _activeController.enabled;
            Vector3 startPosition = transform.position;

            if (_activeController != null)
            {
                _activeController.enabled = false;
            }

            if (_activeBody != null)
            {
                _activeBody.linearVelocity = Vector2.zero;
                _activeBody.simulated = false;
            }

            float elapsed = 0f;
            while (elapsed < FallDurationSeconds)
            {
                elapsed += Mathf.Max(0f, _timeSource.DeltaTime);
                float progress = Mathf.Clamp01(elapsed / FallDurationSeconds);
                float eased = progress * progress;
                transform.position = Vector3.Lerp(startPosition, pitCenter, eased);
                transform.localScale = _restoreScale * Mathf.Lerp(1f, EndScale, eased);
                transform.rotation = _restoreRotation * Quaternion.Euler(0f, 0f, SpinDegrees * eased);
                yield return null;
            }

            transform.position = safePosition;
            if (_activeBody != null)
            {
                _activeBody.position = safePosition;
            }

            RestoreControlledComponents();
            (int blocked, int healthDamage) = state != null ? state.ApplyDamage(fallDamage) : (0, 0);
            Debug.Log(
                $"[PitFallSequence] Fall completed: damage={healthDamage}, blocked={blocked}.",
                this);
            IsFalling = false;
            ClearActiveReferences();
        }

        private void RestoreControlledComponents()
        {
            transform.localScale = _restoreScale;
            transform.rotation = _restoreRotation;
            if (_activeBody != null)
            {
                _activeBody.simulated = _bodyWasSimulated;
            }

            if (_activeController != null)
            {
                _activeController.enabled = _controllerWasEnabled;
            }
        }

        private void ClearActiveReferences()
        {
            _activeBody = null;
            _activeController = null;
        }

        private void OnDisable()
        {
            CancelAndRestore();
        }
    }
}
