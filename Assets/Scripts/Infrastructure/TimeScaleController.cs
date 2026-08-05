using UnityEngine;

namespace Game.Infrastructure
{
    /// <summary>
    /// 시간 배율 중앙 관리 (TECH 21.2) — 다른 시스템이 Time.timeScale을 직접 수정하지 않는다.
    /// 어떤 경로로든(취소·전환·오브젝트 파괴) 원래 배율로 복구되어야 한다 (TECH 13.3 안전 규칙).
    /// 히트스톱(타격 순간 극단 슬로우)도 여기서만 처리한다 — 타이밍 로직은 HitStopTimer 참고.
    /// Pause·GameOver 우선순위 처리는 해당 기능(M7~) 구현 시 확장한다.
    /// </summary>
    public sealed class TimeScaleController : MonoBehaviour
    {
        [Tooltip("불릿 타임(대상 선택) 배율 — 임시 확정")]
        [Range(0.01f, 1f)]
        [SerializeField] private float _bulletTimeScale = 0.2f;

        [Tooltip("히트스톱 중 시간 배율 — 0이 아니어야 탄환·이펙트가 미세하게 흐르며 얼어붙은 느낌이 살아난다")]
        [Range(0.01f, 0.5f)]
        [SerializeField] private float _hitStopTimeScale = 0.05f;

        private readonly HitStopTimer _hitStop = new HitStopTimer();

        /// <summary>
        /// 씬의 활성 인스턴스 — 표현 레이어(피격 리액션)가 참조 배선 없이 히트스톱을 요청할 때 쓴다.
        /// 게임플레이 코드는 기존처럼 직렬화 참조를 유지한다.
        /// </summary>
        public static TimeScaleController ActiveInstance { get; private set; }

        /// <summary>
        /// 타격 순간 아주 짧게 시간을 얼린다 (게임필 연출). 정상 시간에서만 시작되고,
        /// 불릿 타임·카드 모드 정지 중에는 무시된다. 연타 시 남은 시간만 연장된다.
        /// </summary>
        public void RequestHitStop(float durationSeconds)
        {
            if (_hitStop.TryBegin(Time.timeScale, durationSeconds))
            {
                Time.timeScale = _hitStopTimeScale;
            }
        }

        /// <summary>대상 선택 불릿 타임: 시간이 느려지지만 흐른다.</summary>
        public void RequestBulletTime()
        {
            _hitStop.Cancel();   // 모드 전환이 히트스톱보다 우선한다
            Time.timeScale = _bulletTimeScale;
        }

        /// <summary>카드 모드: 월드 완전 정지 — 탄환·적 패턴이 보존된 채 멈춘다 (TECH 16.2). UI는 unscaled로 동작.</summary>
        public void RequestWorldFreeze()
        {
            _hitStop.Cancel();
            Time.timeScale = 0f;
        }

        public void RequestNormalTime()
        {
            _hitStop.Cancel();
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (_hitStop.Tick(Time.unscaledDeltaTime))
            {
                Time.timeScale = _hitStop.ResumeScale;
            }
        }

        private void OnEnable()
        {
            ActiveInstance = this;
        }

        private void OnDisable()
        {
            if (ActiveInstance == this)
            {
                ActiveInstance = null;
            }

            _hitStop.Cancel();
            Time.timeScale = 1f;   // 안전 복구
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }
    }
}
