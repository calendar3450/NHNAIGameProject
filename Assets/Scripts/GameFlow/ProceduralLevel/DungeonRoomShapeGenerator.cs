using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.GameFlow.ProceduralLevel
{
    public enum DungeonRoomShapeKind
    {
        Rectangle = 0,
        Bent = 1,
        Stepped = 2,
        NarrowNeck = 3,
        CShaped = 4,
        AsymmetricFourRegion = 5
    }

    public static class DungeonRoomShapeGenerator
    {
        private const int MinimumDimension = 12;
        private const int MinimumNeckWidth = 2;

        public static IReadOnlyCollection<DungeonCell> Generate(
            DungeonRoomShapeKind kind,
            DungeonCellRect bounds)
        {
            if (bounds.Width < MinimumDimension || bounds.Height < MinimumDimension)
            {
                throw new ArgumentException(
                    $"Room shape bounds must be at least {MinimumDimension} cells on both axes.",
                    nameof(bounds));
            }

            var cells = new HashSet<DungeonCell>();
            switch (kind)
            {
                case DungeonRoomShapeKind.Rectangle:
                    Add(cells, bounds);
                    break;
                case DungeonRoomShapeKind.Bent:
                    AddBent(cells, bounds);
                    break;
                case DungeonRoomShapeKind.Stepped:
                    AddStepped(cells, bounds);
                    break;
                case DungeonRoomShapeKind.NarrowNeck:
                    AddNarrowNeck(cells, bounds);
                    break;
                case DungeonRoomShapeKind.CShaped:
                    AddCShaped(cells, bounds);
                    break;
                case DungeonRoomShapeKind.AsymmetricFourRegion:
                    AddAsymmetricFourRegion(cells, bounds);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }

            if (!IsConnected(cells))
            {
                throw new InvalidOperationException($"Generated {kind} room is disconnected.");
            }

            return cells.OrderBy(cell => cell).ToArray();
        }

        private static void AddBent(ISet<DungeonCell> cells, DungeonCellRect bounds)
        {
            int verticalWidth = Math.Max(MinimumNeckWidth, bounds.Width * 5 / 9);
            int horizontalHeight = Math.Max(MinimumNeckWidth, bounds.Height * 5 / 9);
            Add(cells, new DungeonCellRect(bounds.XMin, bounds.YMin, verticalWidth, bounds.Height));
            Add(cells, new DungeonCellRect(bounds.XMin, bounds.YMin, bounds.Width, horizontalHeight));
        }

        private static void AddStepped(ISet<DungeonCell> cells, DungeonCellRect bounds)
        {
            int tierHeight = bounds.Height / 3;
            Add(cells, new DungeonCellRect(bounds.XMin, bounds.YMin, bounds.Width, tierHeight));
            Add(cells, new DungeonCellRect(
                bounds.XMin,
                bounds.YMin + tierHeight,
                bounds.Width * 3 / 4,
                tierHeight));
            Add(cells, new DungeonCellRect(
                bounds.XMin,
                bounds.YMin + tierHeight * 2,
                bounds.Width / 2,
                bounds.Height - tierHeight * 2));
        }

        private static void AddNarrowNeck(ISet<DungeonCell> cells, DungeonCellRect bounds)
        {
            int lobeWidth = bounds.Width * 2 / 5;
            int neckHeight = Math.Max(MinimumNeckWidth, bounds.Height / 4);
            int neckY = bounds.Center.Y - neckHeight / 2;
            Add(cells, new DungeonCellRect(bounds.XMin, bounds.YMin, lobeWidth, bounds.Height));
            Add(cells, new DungeonCellRect(bounds.XMax - lobeWidth, bounds.YMin, lobeWidth, bounds.Height));
            Add(cells, new DungeonCellRect(
                bounds.XMin + lobeWidth,
                neckY,
                bounds.Width - lobeWidth * 2,
                neckHeight));
        }

        private static void AddCShaped(ISet<DungeonCell> cells, DungeonCellRect bounds)
        {
            int armThickness = Math.Max(MinimumNeckWidth, bounds.Height / 4);
            int spineWidth = Math.Max(MinimumNeckWidth, bounds.Width / 3);
            Add(cells, new DungeonCellRect(bounds.XMin, bounds.YMin, spineWidth, bounds.Height));
            Add(cells, new DungeonCellRect(bounds.XMin, bounds.YMin, bounds.Width, armThickness));
            Add(cells, new DungeonCellRect(
                bounds.XMin,
                bounds.YMax - armThickness,
                bounds.Width,
                armThickness));
        }

        private static void AddAsymmetricFourRegion(ISet<DungeonCell> cells, DungeonCellRect bounds)
        {
            int leftWidth = bounds.Width * 5 / 12;
            int rightWidth = bounds.Width * 5 / 12;
            int lowerHeight = bounds.Height * 5 / 12;
            int upperHeight = bounds.Height / 3;
            Add(cells, new DungeonCellRect(bounds.XMin, bounds.YMin, leftWidth, bounds.Height * 2 / 3));
            Add(cells, new DungeonCellRect(
                bounds.XMin + leftWidth - 1,
                bounds.YMin + lowerHeight / 2,
                bounds.Width - leftWidth - rightWidth + 2,
                lowerHeight));
            Add(cells, new DungeonCellRect(
                bounds.XMax - rightWidth,
                bounds.YMin + bounds.Height / 4,
                rightWidth,
                bounds.Height * 3 / 4));
            Add(cells, new DungeonCellRect(
                bounds.Center.X - bounds.Width / 6,
                bounds.YMax - upperHeight,
                bounds.Width / 3,
                upperHeight));
        }

        private static void Add(ISet<DungeonCell> cells, DungeonCellRect rect)
        {
            foreach (DungeonCell cell in rect.Cells)
            {
                cells.Add(cell);
            }
        }

        private static bool IsConnected(IReadOnlyCollection<DungeonCell> cells)
        {
            if (cells.Count == 0)
            {
                return false;
            }

            var available = new HashSet<DungeonCell>(cells);
            var visited = new HashSet<DungeonCell>();
            var queue = new Queue<DungeonCell>();
            DungeonCell start = available.First();
            visited.Add(start);
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                DungeonCell cell = queue.Dequeue();
                TryEnqueue(cell.Offset(1, 0), available, visited, queue);
                TryEnqueue(cell.Offset(-1, 0), available, visited, queue);
                TryEnqueue(cell.Offset(0, 1), available, visited, queue);
                TryEnqueue(cell.Offset(0, -1), available, visited, queue);
            }

            return visited.Count == available.Count;
        }

        private static void TryEnqueue(
            DungeonCell cell,
            ISet<DungeonCell> available,
            ISet<DungeonCell> visited,
            Queue<DungeonCell> queue)
        {
            if (available.Contains(cell) && visited.Add(cell))
            {
                queue.Enqueue(cell);
            }
        }
    }
}
