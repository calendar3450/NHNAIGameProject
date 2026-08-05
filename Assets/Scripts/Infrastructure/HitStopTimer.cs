namespace Game.Infrastructure
{
    /// <summary>
    /// 히트스톱(타격 순간 극단 슬로우) 타이밍 순수 로직.
    /// MonoBehaviour(TimeScaleController)와 분리해 EditMode 테스트로 검증한다.
    /// 불릿 타임·카드 모드 정지(배율이 이미 낮은 상태) 위에는 히트스톱을 얹지 않는다 —
    /// 복구 배율이 꼬여 세계가 영영 느려지는 사고를 막기 위한 안전 규칙 (TECH 13.3 정신).
    /// </summary>
    public sealed class HitStopTimer
    {
        /// <summary>이 값 미만의 현재 배율에서는 히트스톱을 시작하지 않는다 (정상 시간에서만 허용).</summary>
        public const float MinimumBaseScale = 0.99f;

        private float _remainingSeconds;

        public bool IsActive { get; private set; }

        /// <summary>히트스톱이 끝났을 때 되돌릴 시간 배율.</summary>
        public float ResumeScale { get; private set; } = 1f;

        /// <summary>
        /// 히트스톱을 시작하거나(정상 시간에서만) 이미 진행 중이면 남은 시간을 연장한다.
        /// 시작·연장했으면 true — 호출자가 실제 Time.timeScale을 낮춘다.
        /// </summary>
        public bool TryBegin(float currentScale, float durationSeconds)
        {
            if (durationSeconds <= 0f)
            {
                return false;
            }

            if (IsActive)
            {
                // 연타 시 남은 시간을 더 긴 쪽으로만 갱신한다 — 짧은 히트가 긴 정지를 깎지 않는다
                _remainingSeconds =
                    _remainingSeconds > durationSeconds ? _remainingSeconds : durationSeconds;
                return true;
            }

            if (currentScale < MinimumBaseScale)
            {
                return false;
            }

            IsActive = true;
            ResumeScale = currentScale;
            _remainingSeconds = durationSeconds;
            return true;
        }

        /// <summary>
        /// unscaled 경과 시간으로 진행한다. 이번 호출로 히트스톱이 끝났으면 true —
        /// 호출자가 ResumeScale로 복구한다.
        /// </summary>
        public bool Tick(float unscaledDeltaSeconds)
        {
            if (!IsActive)
            {
                return false;
            }

            _remainingSeconds -= unscaledDeltaSeconds;
            if (_remainingSeconds > 0f)
            {
                return false;
            }

            IsActive = false;
            return true;
        }

        /// <summary>모드 전환(불릿 타임·정지·복귀)이 히트스톱보다 우선한다 — 진행 중이던 정지를 폐기.</summary>
        public void Cancel()
        {
            IsActive = false;
            _remainingSeconds = 0f;
        }
    }
}
