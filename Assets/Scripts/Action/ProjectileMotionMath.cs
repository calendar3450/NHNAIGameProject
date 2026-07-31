using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 탄환 이동 순수 수학 (가속·유도). Projectile이 FixedUpdate에서 호출하며,
    /// MonoBehaviour 없이 EditMode 테스트가 가능하도록 AimMath처럼 분리한다.
    /// </summary>
    public static class ProjectileMotionMath
    {
        /// <summary>
        /// 가속 램프 적용 후 현재 속도. 시작 속도(baseSpeed × startSpeedMultiplier)에서
        /// accelerationSecondsToFull 동안 선형으로 최고 속도(baseSpeed)까지 오르고 이후 유지된다.
        /// accelerationSecondsToFull이 0 이하면 가속 없이 항상 baseSpeed를 반환한다.
        /// </summary>
        public static float GetRampedSpeed(
            float baseSpeed,
            float startSpeedMultiplier,
            float accelerationSecondsToFull,
            float ageSeconds)
        {
            if (accelerationSecondsToFull <= 0f)
            {
                return baseSpeed;
            }

            float t = Mathf.Clamp01(ageSeconds / accelerationSecondsToFull);
            return Mathf.Lerp(baseSpeed * startSpeedMultiplier, baseSpeed, t);
        }

        /// <summary>
        /// 현재 방향을 목표 방향 쪽으로 최대 maxDegrees만큼만 회전시킨다.
        /// 각도 차가 maxDegrees 이내면 목표 방향을 그대로 반환한다. 결과는 정규화된 방향이다.
        /// </summary>
        public static Vector2 RotateTowardsDegrees(
            Vector2 currentDirection,
            Vector2 desiredDirection,
            float maxDegrees)
        {
            if (maxDegrees <= 0f
                || currentDirection.sqrMagnitude < 1e-6f
                || desiredDirection.sqrMagnitude < 1e-6f)
            {
                return currentDirection;
            }

            float signedAngle = Vector2.SignedAngle(currentDirection, desiredDirection);
            if (Mathf.Abs(signedAngle) <= maxDegrees)
            {
                return desiredDirection.normalized;
            }

            float stepRad = Mathf.Sign(signedAngle) * maxDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(stepRad);
            float sin = Mathf.Sin(stepRad);
            Vector2 rotated = new Vector2(
                currentDirection.x * cos - currentDirection.y * sin,
                currentDirection.x * sin + currentDirection.y * cos);
            return rotated.normalized;
        }
    }
}
