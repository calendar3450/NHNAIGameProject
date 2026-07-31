using System;

namespace Game.Enemies
{
    /// <summary>
    /// 적 발사 타이밍 순수 로직 (ACT-007): 행동 간격마다 연발(burst)을 시작하고,
    /// 연발 내 발사는 짧은 간격으로 이어진다. EnemyController가 매 프레임 Tick 결과만큼 탄환을 스폰한다.
    /// 패턴이 2종 이상으로 늘어나는 M8에서 EnemyPatternController로 승격할 자리다.
    /// </summary>
    public sealed class BurstFireSchedule
    {
        // 여러 프레임에 걸친 dt 합산의 부동소수점 오차로 경계 발사가 한 프레임 밀리는 것을 방지한다.
        private const float TimingEpsilon = 1e-4f;

        private readonly float _actionIntervalSeconds;
        private readonly int _shotsPerBurst;
        private readonly float _intraShotIntervalSeconds;

        private float _timeUntilNextShot;
        private int _shotsLeftInBurst;

        /// <summary>다음 발사까지 남은 시간 초 — 레이저 조준선 같은 표현 레이어가 읽는다.</summary>
        public float TimeUntilNextShot => _timeUntilNextShot;

        /// <summary>연발 진행 중 여부 — 현재 연발에 남은 발사가 있으면 true.</summary>
        public bool IsMidBurst => _shotsLeftInBurst > 0;

        public BurstFireSchedule(float actionIntervalSeconds, int shotsPerBurst, float intraShotIntervalSeconds)
        {
            if (actionIntervalSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(actionIntervalSeconds), actionIntervalSeconds, "행동 간격은 0보다 커야 합니다.");
            }

            if (shotsPerBurst <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(shotsPerBurst), shotsPerBurst, "연발 수는 1 이상이어야 합니다.");
            }

            if (intraShotIntervalSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(intraShotIntervalSeconds), intraShotIntervalSeconds, "연발 내 간격은 음수일 수 없습니다.");
            }

            _actionIntervalSeconds = actionIntervalSeconds;
            _shotsPerBurst = shotsPerBurst;
            _intraShotIntervalSeconds = intraShotIntervalSeconds;
            Reset();
        }

        /// <summary>이번 프레임에 발사할 탄 수를 반환한다. 큰 deltaTime이면 누적 발사 수를 반환한다.</summary>
        public int Tick(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "deltaTime은 음수일 수 없습니다.");
            }

            int fired = 0;
            _timeUntilNextShot -= deltaTime;

            while (_timeUntilNextShot <= TimingEpsilon)
            {
                fired++;

                if (_shotsLeftInBurst == 0)
                {
                    _shotsLeftInBurst = _shotsPerBurst;
                }

                _shotsLeftInBurst--;
                _timeUntilNextShot += _shotsLeftInBurst > 0 ? _intraShotIntervalSeconds : _actionIntervalSeconds;
            }

            return fired;
        }

        /// <summary>타이머를 초기 상태(첫 행동 간격 대기)로 되돌린다.</summary>
        public void Reset()
        {
            _timeUntilNextShot = _actionIntervalSeconds;
            _shotsLeftInBurst = 0;
        }
    }
}
