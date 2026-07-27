using System;
using Game.ActionMode;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 영역형 적 이동 (MovePatternType.Territory).
    /// 플레이어가 홈 기준 영역 반경 안에 있으면 내부 추적 정책(기본 ChaseMovePolicy)에 위임하되,
    /// 자신이 경계 위·밖에서 바깥 방향으로 나가려 하면 홈 방향으로 보정해 영역 이탈을 막는다.
    /// 플레이어가 영역 밖이면 홈으로 복귀하고, 홈 근처(arriveTolerance 이내)에서는 정지한다(떨림 방지 데드존).
    /// </summary>
    public sealed class TerritoryMovePolicy : IMovePolicy
    {
        private readonly Vector2 _homePosition;
        private readonly float _territoryRadius;
        private readonly float _arriveTolerance;
        private readonly IMovePolicy _chase;

        /// <summary>chase가 null이면 기본 ChaseMovePolicy를 내부에서 생성한다(합성).</summary>
        public TerritoryMovePolicy(
            Vector2 homePosition,
            float territoryRadius,
            float arriveTolerance = 0.5f,
            IMovePolicy chase = null)
        {
            if (territoryRadius <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(territoryRadius), territoryRadius, "영역 반경은 0보다 커야 합니다.");
            }

            if (arriveTolerance < 0f || arriveTolerance >= territoryRadius)
            {
                throw new ArgumentOutOfRangeException(nameof(arriveTolerance), arriveTolerance, "도착 허용 거리는 0 이상, 영역 반경 미만이어야 합니다.");
            }

            _homePosition = homePosition;
            _territoryRadius = territoryRadius;
            _arriveTolerance = arriveTolerance;
            _chase = chase ?? new ChaseMovePolicy();
        }

        public void Tick(float deltaTime)
        {
            _chase.Tick(deltaTime);
        }

        public Vector2 GetMoveDirection(Vector2 selfPosition, Vector2 playerPosition)
        {
            bool playerInTerritory = Vector2.Distance(playerPosition, _homePosition) <= _territoryRadius;

            if (playerInTerritory)
            {
                Vector2 chaseDirection = _chase.GetMoveDirection(selfPosition, playerPosition);

                // 자신이 경계 위·밖인데 바깥쪽으로 향하면 홈 방향으로 보정 — 영역 이탈 방지
                bool selfAtOrBeyondBoundary = Vector2.Distance(selfPosition, _homePosition) >= _territoryRadius;
                bool headingOutward = Vector2.Dot(chaseDirection, selfPosition - _homePosition) > 0f;
                if (selfAtOrBeyondBoundary && headingOutward)
                {
                    return AimMath.GetAimDirection(selfPosition, _homePosition);
                }

                return chaseDirection;
            }

            // 플레이어가 영역 밖 → 홈 복귀. 홈 근처면 정지(데드존)로 왕복 떨림을 막는다.
            if (Vector2.Distance(selfPosition, _homePosition) > _arriveTolerance)
            {
                return AimMath.GetAimDirection(selfPosition, _homePosition);
            }

            return Vector2.zero;
        }
    }
}
