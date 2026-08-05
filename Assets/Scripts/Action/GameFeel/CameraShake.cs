using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 카메라 흔들림 상태 보유 컴포넌트 (표현 전용). 오프셋만 계산하고 실제 적용은
    /// ActionCameraController가 팔로우 위치에 더한다 — 팔로우 SmoothDamp 상태가
    /// 흔들림에 오염되지 않게 하기 위해서다.
    /// unscaled 시간으로 진행하므로 히트스톱·불릿 타임 중에도 흔들림은 이어진다.
    /// 피격 리액션 같은 런타임 부착 표현 컴포넌트가 참조 배선 없이 쓸 수 있게
    /// 정적 진입점(AddTrauma/AddKick)을 둔다 (TimeScaleController.ActiveInstance 관례).
    /// </summary>
    public sealed class CameraShake : MonoBehaviour
    {
        [Tooltip("trauma 1일 때 최대 흔들림 거리 (월드 유닛)")]
        [Min(0f)]
        [SerializeField] private float _maxOffsetUnits = 0.35f;

        [Tooltip("초당 trauma 감쇠량 — 클수록 빨리 잦아든다")]
        [Min(0.01f)]
        [SerializeField] private float _traumaDecayPerSecond = 1.6f;

        [Tooltip("노이즈 주파수 (Hz) — 클수록 잘게 떨린다")]
        [Min(0.1f)]
        [SerializeField] private float _noiseFrequency = 16f;

        [Tooltip("방향성 킥(반동)의 절반 수명 초 — 작을수록 빨리 복귀한다")]
        [Min(0.005f)]
        [SerializeField] private float _kickHalfLifeSeconds = 0.045f;

        private static CameraShake _active;

        private float _trauma;
        private Vector2 _kick;

        /// <summary>이번 프레임에 카메라 위치에 더할 오프셋 (노이즈 + 킥).</summary>
        public Vector2 CurrentOffset { get; private set; }

        /// <summary>활성 카메라에 trauma를 쌓는다 (0~1 권장: 약한 피격 0.15, 사망 0.4).</summary>
        public static void AddTrauma(float amount)
        {
            if (_active != null)
            {
                _active._trauma = CameraShakeMath.AddTrauma(_active._trauma, amount);
            }
        }

        /// <summary>활성 카메라를 지정 방향으로 밀었다가 되돌린다 (발사 반동용).</summary>
        public static void AddKick(Vector2 worldOffset)
        {
            if (_active != null)
            {
                _active._kick += worldOffset;
            }
        }

        private void OnEnable()
        {
            _active = this;
        }

        private void OnDisable()
        {
            if (_active == this)
            {
                _active = null;
            }
        }

        private void Update()
        {
            float deltaSeconds = Time.unscaledDeltaTime;
            _trauma = CameraShakeMath.DecayTrauma(_trauma, deltaSeconds, _traumaDecayPerSecond);
            _kick = CameraShakeMath.DecayKick(_kick, deltaSeconds, _kickHalfLifeSeconds);

            Vector2 noise = CameraShakeMath.ComputeNoiseOffset(
                Time.unscaledTime,
                _noiseFrequency,
                CameraShakeMath.ComputeMagnitude(_trauma),
                _maxOffsetUnits);
            CurrentOffset = noise + _kick;
        }
    }
}
