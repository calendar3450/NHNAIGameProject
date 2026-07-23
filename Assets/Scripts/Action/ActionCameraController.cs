using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 액션 모드 카메라 (TECH 20.1): 플레이어를 따라가되 마우스 조준 방향으로 살짝 치우친다.
    /// SmoothDamp 감쇠로 급격한 화면 이동을 막는다. 카드 모드 카메라 전환은 M4에서 확장한다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ActionCameraController : MonoBehaviour
    {
        [SerializeField] private PlayerActionController _player;

        [Tooltip("조준점 방향으로 치우치는 비율 (0 = 플레이어 고정)")]
        [Range(0f, 1f)]
        [SerializeField] private float _aimWeight = 0.25f;

        [Tooltip("조준 치우침 최대 거리 (월드 유닛)")]
        [Min(0f)]
        [SerializeField] private float _maxAimOffset = 2.5f;

        [Tooltip("이동 감쇠 시간 — 클수록 천천히 따라간다")]
        [Min(0.01f)]
        [SerializeField] private float _smoothTime = 0.2f;

        private Vector2 _velocity;
        private Vector2? _focusOverride;

        /// <summary>카드 모드 등에서 특정 지점을 비추도록 고정한다 (BattleModeController가 사용).</summary>
        public void SetFocusOverride(Vector2 worldPoint)
        {
            _focusOverride = worldPoint;
        }

        public void ClearFocusOverride()
        {
            _focusOverride = null;
        }

        private void LateUpdate()
        {
            if (_player == null)
            {
                return;
            }

            Vector2 target = _focusOverride ?? CameraFollowMath.ComputeTargetPosition(
                _player.transform.position, _player.AimWorldPoint, _aimWeight, _maxAimOffset);

            // unscaled 시간 사용 — 불릿 타임·카드 모드(timeScale 0)에서도 카메라 연출은 진행된다 (TECH 21.1)
            Vector2 current = transform.position;
            Vector2 smoothed = Vector2.SmoothDamp(
                current, target, ref _velocity, _smoothTime, float.PositiveInfinity, Time.unscaledDeltaTime);
            transform.position = new Vector3(smoothed.x, smoothed.y, transform.position.z);
        }
    }
}
