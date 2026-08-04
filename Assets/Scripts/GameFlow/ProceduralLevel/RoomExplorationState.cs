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

        public RoomExplorationState(DungeonFloorPlan plan)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            CurrentRoomId = plan.StartRoomId;
            _visited.Add(CurrentRoomId);
        }

        public string CurrentRoomId { get; private set; }
        public IReadOnlyCollection<string> VisitedRoomIds => _visited;
        public IReadOnlyCollection<string> ClearedRoomIds => _cleared;
        public IReadOnlyCollection<string> AdjacentPreviewRoomIds =>
            _plan.RoomById(CurrentRoomId).Exits.Values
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

            if (!_plan.RoomById(CurrentRoomId).Exits.Values.Contains(roomId))
            {
                return false;
            }

            CurrentRoomId = roomId;
            _visited.Add(roomId);
            return true;
        }

        public void MarkCleared(string roomId)
        {
            _plan.RoomById(roomId);
            _visited.Add(roomId);
            _cleared.Add(roomId);
        }
    }
}
