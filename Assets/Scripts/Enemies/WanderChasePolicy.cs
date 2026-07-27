using System;
using Game.ActionMode;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 일반 졸형 배회 추적 (MovePatternType.WanderChase).
    /// 플레이어를 직선으로 쫓지 않고 "플레이어 주변 랜덤 지점으로 이동 → 잠깐 정지 → 재선정"을
    /// 반복한다 — 지그재그로 어물어물 다가오는 리듬을 만든다.
    /// 목표 지점에서 플레이어가 멀어지면(stale) 즉시 재선정하고, 제한 시간 안에 도달하지 못하면
    /// 포기하고 정지 단계로 넘어가 벽 등에 영구히 끼는 것을 막는다.
    /// 순수 C# — 랜덤은 생성자로 주입해 테스트에서 결정적으로 재현한다.
    /// </summary>
    public sealed class WanderChasePolicy : IMovePolicy
    {
        private enum Phase
        {
            NeedTarget,
            Moving,
            Paused
        }

        private readonly System.Random _random;
        private readonly float _offsetRadius;
        private readonly float _arriveTolerance;
        private readonly float _pauseSecondsMin;
        private readonly float _pauseSecondsMax;
        private readonly float _maxTravelSeconds;
        private readonly float _targetStaleDistance;

        private Phase _phase = Phase.NeedTarget;
        private Vector2 _targetPoint;
        private float _pauseRemaining;
        private float _travelElapsed;

        /// <summary>기본값(반경 2.5·정지 0.25~0.7초 등)은 문서 미확정 임시값 — 생성자 주입으로 조정한다.</summary>
        public WanderChasePolicy(
            System.Random random = null,
            float offsetRadius = 2.5f,
            float arriveTolerance = 0.3f,
            float pauseSecondsMin = 0.25f,
            float pauseSecondsMax = 0.7f,
            float maxTravelSeconds = 3f,
            float targetStaleDistance = 5f)
        {
            if (offsetRadius <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(offsetRadius), offsetRadius, "목표점 반경은 0보다 커야 합니다.");
            }

            if (arriveTolerance <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(arriveTolerance), arriveTolerance, "도착 허용 거리는 0보다 커야 합니다.");
            }

            if (pauseSecondsMin < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(pauseSecondsMin), pauseSecondsMin, "정지 시간 최소값은 음수일 수 없습니다.");
            }

            if (pauseSecondsMax < pauseSecondsMin)
            {
                throw new ArgumentOutOfRangeException(nameof(pauseSecondsMax), pauseSecondsMax, "정지 시간 최대값은 최소값 이상이어야 합니다.");
            }

            if (maxTravelSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxTravelSeconds), maxTravelSeconds, "이동 제한 시간은 0보다 커야 합니다.");
            }

            if (targetStaleDistance <= offsetRadius)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(targetStaleDistance), targetStaleDistance,
                    "재선정 거리는 목표점 반경보다 커야 합니다 — 아니면 새 목표가 즉시 stale 판정됩니다.");
            }

            _random = random ?? new System.Random();
            _offsetRadius = offsetRadius;
            _arriveTolerance = arriveTolerance;
            _pauseSecondsMin = pauseSecondsMin;
            _pauseSecondsMax = pauseSecondsMax;
            _maxTravelSeconds = maxTravelSeconds;
            _targetStaleDistance = targetStaleDistance;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "deltaTime은 음수일 수 없습니다.");
            }

            switch (_phase)
            {
                case Phase.Moving:
                    _travelElapsed += deltaTime;
                    if (_travelElapsed >= _maxTravelSeconds)
                    {
                        EnterPause();   // 제한 시간 내 미도달 — 포기하고 쉰다
                    }

                    break;
                case Phase.Paused:
                    _pauseRemaining -= deltaTime;
                    if (_pauseRemaining <= 0f)
                    {
                        _phase = Phase.NeedTarget;
                    }

                    break;
            }
        }

        /// <summary>현재 위치에서 이동할 정규화 방향. 정지 단계에서는 Vector2.zero.</summary>
        public Vector2 GetMoveDirection(Vector2 selfPosition, Vector2 playerPosition)
        {
            if (_phase == Phase.Paused)
            {
                return Vector2.zero;
            }

            // 플레이어가 목표점에서 너무 멀어졌다 — 낡은 목표를 버리고 즉시 재선정
            if (_phase == Phase.Moving
                && Vector2.Distance(playerPosition, _targetPoint) > _targetStaleDistance)
            {
                _phase = Phase.NeedTarget;
            }

            if (_phase == Phase.NeedTarget)
            {
                PickTarget(playerPosition);
            }

            if (Vector2.Distance(selfPosition, _targetPoint) <= _arriveTolerance)
            {
                EnterPause();
                return Vector2.zero;
            }

            return AimMath.GetAimDirection(selfPosition, _targetPoint);
        }

        private void PickTarget(Vector2 playerPosition)
        {
            float angle = (float)(_random.NextDouble() * Math.PI * 2.0);
            // 반경의 50~100% — 플레이어 바로 위에 겹치는 목표점은 뽑지 않는다
            float distance = _offsetRadius * Mathf.Lerp(0.5f, 1f, (float)_random.NextDouble());
            _targetPoint = playerPosition
                + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            _travelElapsed = 0f;
            _phase = Phase.Moving;
        }

        private void EnterPause()
        {
            _phase = Phase.Paused;
            _pauseRemaining = Mathf.Lerp(_pauseSecondsMin, _pauseSecondsMax, (float)_random.NextDouble());
        }
    }
}
