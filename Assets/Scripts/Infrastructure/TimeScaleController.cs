using UnityEngine;

namespace Game.Infrastructure
{
    /// <summary>
    /// 시간 배율 중앙 관리 (TECH 21.2) — 다른 시스템이 Time.timeScale을 직접 수정하지 않는다.
    /// 어떤 경로로든(취소·전환·오브젝트 파괴) 원래 배율로 복구되어야 한다 (TECH 13.3 안전 규칙).
    /// Pause·GameOver 우선순위 처리는 해당 기능(M7~) 구현 시 확장한다.
    /// </summary>
    public sealed class TimeScaleController : MonoBehaviour
    {
        [Tooltip("불릿 타임(대상 선택) 배율 — 임시 확정")]
        [Range(0.01f, 1f)]
        [SerializeField] private float _bulletTimeScale = 0.2f;

        /// <summary>대상 선택 불릿 타임: 시간이 느려지지만 흐른다.</summary>
        public void RequestBulletTime()
        {
            Time.timeScale = _bulletTimeScale;
        }

        /// <summary>카드 모드: 월드 완전 정지 — 탄환·적 패턴이 보존된 채 멈춘다 (TECH 16.2). UI는 unscaled로 동작.</summary>
        public void RequestWorldFreeze()
        {
            Time.timeScale = 0f;
        }

        public void RequestNormalTime()
        {
            Time.timeScale = 1f;
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;   // 안전 복구
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }
    }
}
