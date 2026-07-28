using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 회전 십자 발사 (BulletPatternShape.Cross).
    /// 조준 방향과 무관하게 월드 축(오른쪽 기준)에서 시작하는 N개 팔을 발사하고,
    /// 발사할 때마다 전체가 일정 각도씩 회전한다 — 팔 사이 틈으로 피하는 탄막.
    /// 상태(누적 회전각)를 가지므로 적마다 인스턴스를 따로 만든다 (Factory가 보장).
    /// </summary>
    public sealed class CrossPattern : IBulletPattern
    {
        private readonly int _arms;
        private readonly float _stepDegrees;

        private float _accumulatedDegrees;

        public CrossPattern(int arms, float stepDegrees)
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
            float armStepRad = Mathf.PI * 2f / _arms;
            float baseRad = _accumulatedDegrees * Mathf.Deg2Rad;

            for (int i = 0; i < _arms; i++)
            {
                float angleRad = baseRad + armStepRad * i;
                results.Add(new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad)));
            }

            _accumulatedDegrees += _stepDegrees;
        }
    }
}
