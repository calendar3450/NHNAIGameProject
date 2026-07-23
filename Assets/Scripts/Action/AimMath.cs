using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>조준 방향 계산 (ACT-002). 순수 계산만 담당하며 카메라·입력을 참조하지 않는다.</summary>
    public static class AimMath
    {
        /// <summary>원점에서 대상을 향하는 정규화 방향. 두 점이 사실상 같으면 오른쪽을 반환한다.</summary>
        public static Vector2 GetAimDirection(Vector2 origin, Vector2 targetWorld)
        {
            Vector2 delta = targetWorld - origin;
            return delta.sqrMagnitude < 1e-6f ? Vector2.right : delta.normalized;
        }

        /// <summary>
        /// 방향에 확산각을 적용한다. random01(0~1)이 0.5면 편차 없음,
        /// 0이면 -spread/2, 1이면 +spread/2 회전.
        /// </summary>
        public static Vector2 ApplySpreadDegrees(Vector2 direction, float spreadDegrees, float random01)
        {
            if (spreadDegrees == 0f)
            {
                return direction;
            }

            float angleRad = (random01 - 0.5f) * spreadDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angleRad);
            float sin = Mathf.Sin(angleRad);
            return new Vector2(
                direction.x * cos - direction.y * sin,
                direction.x * sin + direction.y * cos);
        }
    }
}
