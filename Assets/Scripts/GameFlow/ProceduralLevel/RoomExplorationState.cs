using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.GameFlow.ProceduralLevel
{
    public sealed class RoomExplorationState
    {
        private readonly DungeonFloorPlan _plan;
        private readonly HashSet<string> _visited = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _cleared = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<DungeonCell> _hardRevealed = new HashSet<DungeonCell>();
        private readonly HashSet<DungeonCell> _lastChanged = new HashSet<DungeonCell>();
        private readonly Dictionary<string, HashSet<DungeonCell>> _corridorCellsByRoom;

        public RoomExplorationState(DungeonFloorPlan plan)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _corridorCellsByRoom = BuildCorridorCellIndex(plan);
            CurrentRoomId = plan.StartRoomId;
            _visited.Add(CurrentRoomId);
            RevealRoom(CurrentRoomId);
        }

        public string CurrentRoomId { get; private set; }
        public IReadOnlyCollection<string> VisitedRoomIds => _visited;
        public IReadOnlyCollection<string> ClearedRoomIds => _cleared;
        public IReadOnlyCollection<DungeonCell> HardRevealedCells => _hardRevealed;
        public IReadOnlyCollection<DungeonCell> LastChangedCells => _lastChanged;
        public int Revision { get; private set; }
        public IReadOnlyCollection<string> AdjacentPreviewRoomIds =>
            _plan.NeighbourRoomIds(CurrentRoomId)
                .Where(roomId => !_visited.Contains(roomId))
                .ToArray();

        public bool TryEnter(string roomId)
        {
            if (string.IsNullOrEmpty(roomId))
            {
                return false;
            }

            if (string.Equals(CurrentRoomId, roomId, StringComparison.Ordinal))
            {
                return true;
            }

            if (!_plan.AreConnected(CurrentRoomId, roomId))
            {
                return false;
            }

            CurrentRoomId = roomId;
            _visited.Add(roomId);
            int revisionBeforeReveal = Revision;
            RevealRoom(roomId);
            if (Revision == revisionBeforeReveal)
            {
                TouchState();
            }
            return true;
        }

        public bool RevealCorridorSegment(DungeonCell from, DungeonCell to)
        {
            if (from.Equals(to))
            {
                return false;
            }

            HashSet<DungeonCell> traversableCorridorCells = _corridorCellsByRoom[CurrentRoomId];
            var changed = new HashSet<DungeonCell>();
            foreach (DungeonCell cell in RasterizeLine(from, to))
            {
                if (traversableCorridorCells.Contains(cell) && _hardRevealed.Add(cell))
                {
                    changed.Add(cell);
                }
            }

            return CommitReveal(changed);
        }

        public void MarkCleared(string roomId)
        {
            _plan.RoomById(roomId);
            bool changed = _visited.Add(roomId);
            changed |= _cleared.Add(roomId);
            if (changed)
            {
                TouchState();
            }
        }

        private void RevealRoom(string roomId)
        {
            DungeonRoomGeometryPlan room = _plan.Geometry.RoomById(roomId);
            var changed = new HashSet<DungeonCell>();
            AddNew(room.BaseFloorCells, changed);
            AddNew(room.BoundaryWallCells, changed);
            CommitReveal(changed);
        }

        private void AddNew(IEnumerable<DungeonCell> cells, ISet<DungeonCell> changed)
        {
            foreach (DungeonCell cell in cells)
            {
                if (_hardRevealed.Add(cell))
                {
                    changed.Add(cell);
                }
            }
        }

        private bool CommitReveal(IEnumerable<DungeonCell> changed)
        {
            _lastChanged.Clear();
            _lastChanged.UnionWith(changed);
            if (_lastChanged.Count == 0)
            {
                return false;
            }

            Revision++;
            return true;
        }

        private void TouchState()
        {
            _lastChanged.Clear();
            Revision++;
        }

        private static IEnumerable<DungeonCell> RasterizeLine(DungeonCell from, DungeonCell to)
        {
            int x = from.X;
            int y = from.Y;
            int dx = Math.Abs(to.X - from.X);
            int dy = Math.Abs(to.Y - from.Y);
            int stepX = from.X < to.X ? 1 : -1;
            int stepY = from.Y < to.Y ? 1 : -1;
            int error = dx - dy;
            while (true)
            {
                yield return new DungeonCell(x, y);
                if (x == to.X && y == to.Y)
                {
                    yield break;
                }

                int doubledError = error * 2;
                if (doubledError > -dy)
                {
                    error -= dy;
                    x += stepX;
                }

                if (doubledError < dx)
                {
                    error += dx;
                    y += stepY;
                }
            }
        }

        private static Dictionary<string, HashSet<DungeonCell>> BuildCorridorCellIndex(
            DungeonFloorPlan plan)
        {
            var result = plan.Rooms.ToDictionary(
                room => room.Id,
                _ => new HashSet<DungeonCell>(),
                StringComparer.Ordinal);
            foreach (DungeonCorridorPlan corridor in plan.Geometry.Corridors)
            {
                result[corridor.FirstRoomId].UnionWith(corridor.FloorCells);
                result[corridor.SecondRoomId].UnionWith(corridor.FloorCells);
            }

            return result;
        }
    }
}
