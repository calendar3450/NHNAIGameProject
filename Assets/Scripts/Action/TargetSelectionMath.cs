using System.Collections.Generic;
using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>카드 대상 선택의 거리 계산 (TECH 13.1). 순수 계산만 담당한다.</summary>
    public static class TargetSelectionMath
    {
        public static bool IsWithinRadius(Vector2 origin, Vector2 target, float radius)
        {
            return (target - origin).sqrMagnitude <= radius * radius;
        }

        /// <summary>주어진 위치들 중 기준점에서 가장 가까운 인덱스. maxDistance 밖이거나 비었으면 -1.</summary>
        public static int FindNearestIndex(Vector2 point, IReadOnlyList<Vector2> positions, float maxDistance)
        {
            int nearestIndex = -1;
            float nearestSqr = maxDistance * maxDistance;

            for (int i = 0; i < positions.Count; i++)
            {
                float sqr = (positions[i] - point).sqrMagnitude;
                if (sqr <= nearestSqr)
                {
                    nearestSqr = sqr;
                    nearestIndex = i;
                }
            }

            return nearestIndex;
        }
    }
}
