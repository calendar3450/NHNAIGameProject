using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 나선 발사 (BulletPatternShape.Spiral).
    /// 첫 발사의 조준 방향을 기준으로 N개 팔(360/N도 간격)을 발사하고,
    /// 발사할 때마다 전체가 일정 각도씩 회전해 연발이 나선 궤적을 그린다.
    /// 상태(누적 회전각)를 가지므로 적마다 인스턴스를 따로 만든다 (Factory가 보장).
    /// </summary>
    public sealed class SpiralPattern : IBulletPattern
    {
        private readonly int _arms;
        private readonly float _stepDegrees;

        private float _accumulatedDegrees;
        private bool _anchored;
        private Vector2 _anchorDirection;

        public SpiralPattern(int arms, float stepDegrees)
        {
            if (arms < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(arms), arms, "팔 수는 1 이상이어야 합니다.");
            }

            _arms = arms;
            _stepDegrees = stepDegrees;
        }

        public void GetShotDirections(Vector2 toPlayer, List<Vector2> results)
        {
            // 첫 발사 순간의 조준 방향을 기준축으로 고정한다 — 이후에는 플레이어를 따라가지 않고
            // 매 발사 일정 각도씩만 회전해, 예측 가능한 나선 탄막이 된다.
            if (!_anchored)
            {
                _anchorDirection = toPlayer;
                _anchored = true;
            }

            float armStepRad = Mathf.PI * 2f / _arms;
            float baseRad = _accumulatedDegrees * Mathf.Deg2Rad;

            for (int i = 0; i < _arms; i++)
            {
                results.Add(Rotate(_anchorDirection, baseRad + armStepRad * i).normalized);
            }

            _accumulatedDegrees += _stepDegrees;
        }

        /// <summary>2D 회전 공식 (FanPattern.Rotate와 동일한 cos/sin 회전).</summary>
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
