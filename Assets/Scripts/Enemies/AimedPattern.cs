using System.Collections.Generic;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>조준 단발 (BulletPatternShape.Aimed) — 기존 M2 동작과 동일하다.</summary>
    public sealed class AimedPattern : IBulletPattern
    {
        public void GetShotDirections(Vector2 toPlayer, List<Vector2> results)
        {
            results.Add(toPlayer);
        }
    }
}
