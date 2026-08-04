using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.GameFlow.ProceduralLevel
{
    public readonly struct DungeonWorldRect
    {
        public DungeonWorldRect(Vector2 center, Vector2 size)
        {
            Center = center;
            Size = size;
        }

        public Vector2 Center { get; }
        public Vector2 Size { get; }
    }

    public static class ProceduralGeometryProjection
    {
        public static Vector2 CellCenter(DungeonCell cell) => new Vector2(cell.X + 0.5f, cell.Y + 0.5f);

        public static Vector3Int TileCell(DungeonCell cell) => new Vector3Int(cell.X, cell.Y, 0);

        public static DungeonWorldRect ToWorldRect(DungeonCellRect rect) =>
            new DungeonWorldRect(
                new Vector2(rect.XMin + rect.Width * 0.5f, rect.YMin + rect.Height * 0.5f),
                new Vector2(rect.Width, rect.Height));

        public static IReadOnlyList<DungeonCellRect> MergeCellsToRectangles(IEnumerable<DungeonCell> cells)
        {
            if (cells == null)
            {
                throw new ArgumentNullException(nameof(cells));
            }

            var remaining = new HashSet<DungeonCell>(cells);
            var rectangles = new List<DungeonCellRect>();
            while (remaining.Count > 0)
            {
                DungeonCell origin = remaining.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).First();
                int width = 1;
                while (remaining.Contains(origin.Offset(width, 0)))
                {
                    width++;
                }

                int height = 1;
                while (RowExists(remaining, origin.X, origin.Y + height, width))
                {
                    height++;
                }

                var rect = new DungeonCellRect(origin.X, origin.Y, width, height);
                rectangles.Add(rect);
                foreach (DungeonCell cell in rect.Cells)
                {
                    remaining.Remove(cell);
                }
            }

            return rectangles;
        }

        private static bool RowExists(ISet<DungeonCell> cells, int x, int y, int width)
        {
            for (int offset = 0; offset < width; offset++)
            {
                if (!cells.Contains(new DungeonCell(x + offset, y)))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
