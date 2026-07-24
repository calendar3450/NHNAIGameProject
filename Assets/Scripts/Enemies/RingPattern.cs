using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 전방위 발사 (BulletPatternShape.Ring).
    /// 조준 방향에서 시작해 360/N도 간격으로 N발을 원형 배치한다.
    /// </summary>
    public sealed class RingPattern : IBulletPattern
    {
        private readonly int _bulletsPerShot;

        public RingPattern(int bulletsPerShot)
        {
            if (bulletsPerShot < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(bulletsPerShot), bulletsPerShot, "탄 수는 1 이상이어야 합니다.");
            }

            _bulletsPerShot = bulletsPerShot;
        }

        public void GetShotDirections(Vector2 toPlayer, List<Vector2> results)
        {
            // 첫 발은 조준 방향 그대로, 이후 360/N도씩 회전
            float stepRad = Mathf.PI * 2f / _bulletsPerShot;

            for (int i = 0; i < _bulletsPerShot; i++)
            {
                float angleRad = stepRad * i;
                float cos = Mathf.Cos(angleRad);
                float sin = Mathf.Sin(angleRad);
                Vector2 rotated = new Vector2(
                    toPlayer.x * cos - toPlayer.y * sin,
                    toPlayer.x * sin + toPlayer.y * cos);
                results.Add(rotated.normalized);
            }
        }
    }
}
