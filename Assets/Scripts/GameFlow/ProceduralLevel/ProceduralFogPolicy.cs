using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.GameFlow.ProceduralLevel
{
    public static class ProceduralFogPolicy
    {
        public const int FadeRadius = 4;
        public const float HiddenAlpha = 0.94f;

        public static float AlphaForCell(
            DungeonCell cell,
            IReadOnlyCollection<DungeonCell> hardRevealedCells)
        {
            if (hardRevealedCells == null)
            {
                throw new ArgumentNullException(nameof(hardRevealedCells));
            }

            if (hardRevealedCells.Contains(cell))
            {
                return 0f;
            }

            for (int distance = 1; distance < FadeRadius; distance++)
            {
                for (int y = -distance; y <= distance; y++)
                {
                    for (int x = -distance; x <= distance; x++)
                    {
                        if (Math.Max(Math.Abs(x), Math.Abs(y)) == distance
                            && hardRevealedCells.Contains(cell.Offset(x, y)))
                        {
                            return HiddenAlpha * distance / FadeRadius;
                        }
                    }
                }
            }

            return HiddenAlpha;
        }

        public static IReadOnlyCollection<DungeonCell> AffectedCells(
            IEnumerable<DungeonCell> changedCells)
        {
            if (changedCells == null)
            {
                throw new ArgumentNullException(nameof(changedCells));
            }

            var affected = new HashSet<DungeonCell>();
            foreach (DungeonCell changed in changedCells)
            {
                for (int y = -FadeRadius; y <= FadeRadius; y++)
                {
                    for (int x = -FadeRadius; x <= FadeRadius; x++)
                    {
                        affected.Add(changed.Offset(x, y));
                    }
                }
            }

            return affected;
        }
    }
}
