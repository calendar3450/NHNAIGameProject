using System;
using Game.ActionMode;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 보스형 거리 유지 추적 (MovePatternType.Chase).
    /// 플레이어와의 거리를 선호 거리로 유지한다: 대역보다 멀면 접근, 가까우면 후퇴,
    /// 선호 대역 안이면 플레이어 기준 접선 방향으로 배회(strafe)하며 일정 주기로 방향을 뒤집는다.
    /// TerritoryMovePolicy가 영역 내 추적에 이 클래스를 합성해 재사용한다.
    /// </summary>
    public sealed class ChaseMovePolicy : IMovePolicy
    {
        private readonly float _preferredDistance;
        private readonly float _distanceTolerance;
        private readonly float _strafeSwitchIntervalSeconds;

        private float _strafeTimeRemaining;
        private float _strafeSign = 1f;

        /// <summary>선호 거리 6·허용 오차 1.5·배회 전환 2초는 문서 미확정 임시값 — 생성자 주입으로 조정한다.</summary>
        public ChaseMovePolicy(
            float preferredDistance = 6f,
            float distanceTolerance = 1.5f,
            float strafeSwitchIntervalSeconds = 2f)
        {
            if (preferredDistance <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(preferredDistance), preferredDistance, "선호 거리는 0보다 커야 합니다.");
            }

            if (distanceTolerance < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(distanceTolerance), distanceTolerance, "허용 오차는 음수일 수 없습니다.");
            }

            if (strafeSwitchIntervalSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(strafeSwitchIntervalSeconds), strafeSwitchIntervalSeconds, "배회 전환 주기는 0보다 커야 합니다.");
            }

            _preferredDistance = preferredDistance;
            _distanceTolerance = distanceTolerance;
            _strafeSwitchIntervalSeconds = strafeSwitchIntervalSeconds;
            _strafeTimeRemaining = strafeSwitchIntervalSeconds;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "deltaTime은 음수일 수 없습니다.");
            }

            _strafeTimeRemaining -= deltaTime;
            while (_strafeTimeRemaining <= 0f)
            {
                _strafeTimeRemaining += _strafeSwitchIntervalSeconds;
                _strafeSign = -_strafeSign;
            }
        }

        /// <summary>현재 위치에서 이동할 정규화 방향. 두 위치가 사실상 같으면 후퇴 방향(왼쪽)을 반환한다.</summary>
        public Vector2 GetMoveDirection(Vector2 selfPosition, Vector2 playerPosition)
        {
            Vector2 toPlayer = AimMath.GetAimDirection(selfPosition, playerPosition);
            float distance = Vector2.Distance(selfPosition, playerPosition);

            if (distance > _preferredDistance + _distanceTolerance)
            {
                return toPlayer;
            }

            if (distance < _preferredDistance - _distanceTolerance)
            {
                return -toPlayer;
            }

            return new Vector2(-toPlayer.y, toPlayer.x) * _strafeSign;
        }
    }
}
