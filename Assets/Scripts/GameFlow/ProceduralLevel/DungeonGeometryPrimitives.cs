using System;
using System.Collections.Generic;

namespace Game.GameFlow.ProceduralLevel
{
    public readonly struct DungeonCell : IEquatable<DungeonCell>, IComparable<DungeonCell>
    {
        public DungeonCell(int x, int y)
        {
            X = x;
            Y = y;
        }

        public int X { get; }
        public int Y { get; }

        public DungeonCell Offset(int x, int y) => new DungeonCell(X + x, Y + y);

        public int CompareTo(DungeonCell other)
        {
            int x = X.CompareTo(other.X);
            return x != 0 ? x : Y.CompareTo(other.Y);
        }

        public bool Equals(DungeonCell other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is DungeonCell other && Equals(other);
        public override int GetHashCode() => unchecked((X * 397) ^ Y);
        public override string ToString() => $"{X},{Y}";
    }

    public readonly struct DungeonCellRect : IEquatable<DungeonCellRect>
    {
        public DungeonCellRect(int xMin, int yMin, int width, int height)
        {
            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width));
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height));
            }

            XMin = xMin;
            YMin = yMin;
            Width = width;
            Height = height;
        }

        public int XMin { get; }
        public int YMin { get; }
        public int Width { get; }
        public int Height { get; }
        public int XMax => XMin + Width;
        public int YMax => YMin + Height;
        public DungeonCell Center => new DungeonCell(XMin + Width / 2, YMin + Height / 2);

        public IEnumerable<DungeonCell> Cells
        {
            get
            {
                for (int y = YMin; y < YMax; y++)
                {
                    for (int x = XMin; x < XMax; x++)
                    {
                        yield return new DungeonCell(x, y);
                    }
                }
            }
        }

        public bool Contains(DungeonCell cell) =>
            cell.X >= XMin && cell.X < XMax && cell.Y >= YMin && cell.Y < YMax;

        public bool Overlaps(DungeonCellRect other) =>
            XMin < other.XMax && XMax > other.XMin && YMin < other.YMax && YMax > other.YMin;

        public bool Equals(DungeonCellRect other) =>
            XMin == other.XMin && YMin == other.YMin && Width == other.Width && Height == other.Height;

        public override bool Equals(object obj) => obj is DungeonCellRect other && Equals(other);
        public override int GetHashCode() => unchecked((((XMin * 397) ^ YMin) * 397 ^ Width) * 397 ^ Height);
        public override string ToString() => $"{XMin},{YMin},{Width},{Height}";

        public static DungeonCellRect Encapsulate(IEnumerable<DungeonCell> cells)
        {
            if (cells == null)
            {
                throw new ArgumentNullException(nameof(cells));
            }

            bool any = false;
            int minX = int.MaxValue;
            int minY = int.MaxValue;
            int maxX = int.MinValue;
            int maxY = int.MinValue;
            foreach (DungeonCell cell in cells)
            {
                any = true;
                minX = Math.Min(minX, cell.X);
                minY = Math.Min(minY, cell.Y);
                maxX = Math.Max(maxX, cell.X);
                maxY = Math.Max(maxY, cell.Y);
            }

            if (!any)
            {
                throw new ArgumentException("At least one cell is required.", nameof(cells));
            }

            return new DungeonCellRect(minX, minY, maxX - minX + 1, maxY - minY + 1);
        }
    }

    internal static class DungeonDirection
    {
        public static CardinalDirection Opposite(CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.North: return CardinalDirection.South;
                case CardinalDirection.East: return CardinalDirection.West;
                case CardinalDirection.South: return CardinalDirection.North;
                case CardinalDirection.West: return CardinalDirection.East;
                default: throw new ArgumentOutOfRangeException(nameof(direction));
            }
        }

        public static DungeonGridPosition Offset(DungeonGridPosition position, CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.North: return new DungeonGridPosition(position.X, position.Y + 1);
                case CardinalDirection.East: return new DungeonGridPosition(position.X + 1, position.Y);
                case CardinalDirection.South: return new DungeonGridPosition(position.X, position.Y - 1);
                case CardinalDirection.West: return new DungeonGridPosition(position.X - 1, position.Y);
                default: throw new ArgumentOutOfRangeException(nameof(direction));
            }
        }
    }
}
