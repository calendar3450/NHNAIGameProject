using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 보스 스윕 레이저(BossLaserBeam)의 순수 계산 모음 — 스윕 각도 진행과
    /// 선분-점 거리 기반 피격 판정. Unity 물리·시간에 의존하지 않아 EditMode 테스트가 가능하다.
    /// </summary>
    public static class BossLaserSweepMath
    {
        /// <summary>
        /// 시작각에서 목표각까지의 최단 회전 방향 부호를 구한다 (+1 반시계 / -1 시계).
        /// 각도 랩어라운드(±180 경계)를 고려하며, 두 각이 같으면 +1을 반환한다.
        /// </summary>
        public static float GetSweepDirectionSign(float startAngleDegrees, float targetAngleDegrees)
        {
            float delta = Mathf.DeltaAngle(startAngleDegrees, targetAngleDegrees);
            return delta < 0f ? -1f : 1f;
        }

        /// <summary>스윕 경과 시간에 따른 현재 빔 각도(도). 시작각에서 부호 방향으로 등속 회전한다.</summary>
        public static float GetSweepAngleDegrees(
            float startAngleDegrees,
            float directionSign,
            float degreesPerSecond,
            float elapsedSeconds)
        {
            return startAngleDegrees + directionSign * degreesPerSecond * elapsedSeconds;
        }

        /// <summary>각도(도)를 단위 방향 벡터로 변환한다 (0도 = +X, 반시계 양수).</summary>
        public static Vector2 GetDirectionFromAngleDegrees(float angleDegrees)
        {
            float radians = angleDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        /// <summary>방향 벡터의 각도(도)를 구한다 (0도 = +X, 반시계 양수).</summary>
        public static float GetAngleDegreesFromDirection(Vector2 direction)
        {
            return Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }

        /// <summary>점과 선분 사이의 최단 거리. 선분이 퇴화(길이 0)하면 점-점 거리를 반환한다.</summary>
        public static float DistancePointToSegment(Vector2 point, Vector2 segmentStart, Vector2 segmentEnd)
        {
            Vector2 segment = segmentEnd - segmentStart;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared < 1e-8f)
            {
                return Vector2.Distance(point, segmentStart);
            }

            float t = Mathf.Clamp01(Vector2.Dot(point - segmentStart, segment) / lengthSquared);
            return Vector2.Distance(point, segmentStart + segment * t);
        }

        /// <summary>
        /// 빔 선분이 반지름 hitRadius의 원(플레이어 몸통)을 스치는지 판정한다.
        /// 빔 반두께와 원 반지름의 합보다 선분-중심 거리가 작거나 같으면 피격이다.
        /// </summary>
        public static bool IsCircleHitByBeam(
            Vector2 circleCenter,
            float hitRadius,
            Vector2 beamStart,
            Vector2 beamEnd,
            float beamHalfWidth)
        {
            return DistancePointToSegment(circleCenter, beamStart, beamEnd)
                <= hitRadius + beamHalfWidth;
        }
    }
}
