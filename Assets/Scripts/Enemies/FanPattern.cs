using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 부채꼴 발사 (BulletPatternShape.Fan).
    /// 조준 방향을 중심으로 전체 확산각 안에 탄을 균등 배치한다:
    /// 1발이면 조준 방향 그대로, N발이면 -spread/2 ~ +spread/2 양 끝을 포함해 spread/(N-1) 간격.
    /// </summary>
    public sealed class FanPattern : IBulletPattern
    {
        private readonly int _bulletsPerShot;
        private readonly float _spreadAngleDegrees;

        public FanPattern(int bulletsPerShot, float spreadAngleDegrees)
        {
            if (bulletsPerShot < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(bulletsPerShot), bulletsPerShot, "탄 수는 1 이상이어야 합니다.");
            }

            if (spreadAngleDegrees < 0f || spreadAngleDegrees > 360f)
            {
                throw new ArgumentOutOfRangeException(nameof(spreadAngleDegrees), spreadAngleDegrees, "확산각은 0 이상 360 이하여야 합니다.");
            }

            _bulletsPerShot = bulletsPerShot;
            _spreadAngleDegrees = spreadAngleDegrees;
        }

        public void GetShotDirections(Vector2 toPlayer, List<Vector2> results)
        {
            if (_bulletsPerShot == 1)
            {
                results.Add(toPlayer);
                return;
            }

            // 양 끝 포함 균등 배치 — i=0이 -spread/2, i=N-1이 +spread/2
            float stepDegrees = _spreadAngleDegrees / (_bulletsPerShot - 1);
            float startDegrees = -_spreadAngleDegrees * 0.5f;

            for (int i = 0; i < _bulletsPerShot; i++)
            {
                float angleRad = (startDegrees + stepDegrees * i) * Mathf.Deg2Rad;
                results.Add(Rotate(toPlayer, angleRad).normalized);
            }
        }

        /// <summary>2D 회전 공식 (AimMath.ApplySpreadDegrees와 동일한 cos/sin 회전).</summary>
        private static Vector2 Rotate(Vector2 direction, float angleRad)
        {
            float cos = Mathf.Cos(angleRad);
            float sin = Mathf.Sin(angleRad);
            return new Vector2(
                direction.x * cos - direction.y * sin,
                direction.x * sin + direction.y * cos);
        }
    }
}
