using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.GameFlow.ProceduralLevel
{
    public readonly struct DungeonMinimapEdge
    {
        public DungeonMinimapEdge(string connectionId, string firstRoomId, string secondRoomId)
        {
            ConnectionId = connectionId;
            FirstRoomId = firstRoomId;
            SecondRoomId = secondRoomId;
        }

        public string ConnectionId { get; }
        public string FirstRoomId { get; }
        public string SecondRoomId { get; }
    }

    public sealed class DungeonMinimapRoom
    {
        public DungeonMinimapRoom(
            string roomId,
            DungeonCell anchor,
            bool isUnknown,
            bool isCurrent,
            bool isCleared,
            bool isBoss,
            DungeonRoomKind kind,
            IReadOnlyCollection<DungeonCell> footprintCells)
        {
            RoomId = roomId;
            Anchor = anchor;
            IsUnknown = isUnknown;
            IsCurrent = isCurrent;
            IsCleared = isCleared;
            if (isBoss != (kind == DungeonRoomKind.Boss))
            {
                throw new ArgumentException("Boss marker state must match the room kind.", nameof(isBoss));
            }

            IsBoss = kind == DungeonRoomKind.Boss;
            Kind = kind;
            FootprintCells = footprintCells;
        }

        public string RoomId { get; }
        public DungeonCell Anchor { get; }
        public bool IsUnknown { get; }
        public bool IsCurrent { get; }
        public bool IsCleared { get; }
        public bool IsBoss { get; }
        public DungeonRoomKind Kind { get; }
        public IReadOnlyCollection<DungeonCell> FootprintCells { get; }
    }

    public sealed class DungeonMinimapCorridor
    {
        public DungeonMinimapCorridor(
            string connectionId,
            IReadOnlyCollection<DungeonCell> floorCells)
        {
            ConnectionId = connectionId;
            FloorCells = floorCells;
        }

        public string ConnectionId { get; }
        public IReadOnlyCollection<DungeonCell> FloorCells { get; }
    }

    public sealed class ProceduralMinimapSnapshot
    {
        public ProceduralMinimapSnapshot(
            IReadOnlyList<DungeonMinimapRoom> rooms,
            IReadOnlyList<DungeonMinimapCorridor> corridors)
        {
            Rooms = rooms;
            Corridors = corridors;
        }

        public IReadOnlyList<DungeonMinimapRoom> Rooms { get; }
        public IReadOnlyList<DungeonMinimapCorridor> Corridors { get; }
    }

    public static class ProceduralMinimapPolicy
    {
        public static HashSet<string> VisibleRoomIds(
            DungeonFloorPlan plan,
            RoomExplorationState state)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            var visible = new HashSet<string>(state.VisitedRoomIds, StringComparer.Ordinal);
            foreach (DungeonConnectionPlan connection in plan.Connections)
            {
                if (state.VisitedRoomIds.Contains(connection.FirstRoomId))
                {
                    visible.Add(connection.SecondRoomId);
                }

                if (state.VisitedRoomIds.Contains(connection.SecondRoomId))
                {
                    visible.Add(connection.FirstRoomId);
                }
            }

            return visible;
        }

        public static IReadOnlyList<DungeonMinimapEdge> VisibleEdges(
            DungeonFloorPlan plan,
            RoomExplorationState state)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            HashSet<string> visible = VisibleRoomIds(plan, state);
            return VisibleEdges(plan, state, visible);
        }

        private static IReadOnlyList<DungeonMinimapEdge> VisibleEdges(
            DungeonFloorPlan plan,
            RoomExplorationState state,
            ISet<string> visible)
        {
            var edges = new List<DungeonMinimapEdge>();
            foreach (DungeonConnectionPlan connection in plan.Connections)
            {
                if (visible.Contains(connection.FirstRoomId)
                    && visible.Contains(connection.SecondRoomId)
                    && (state.VisitedRoomIds.Contains(connection.FirstRoomId)
                        || state.VisitedRoomIds.Contains(connection.SecondRoomId)))
                {
                    edges.Add(new DungeonMinimapEdge(
                        connection.Id,
                        connection.FirstRoomId,
                        connection.SecondRoomId));
                }
            }

            return edges;
        }

        public static ProceduralMinimapSnapshot BuildSnapshot(
            DungeonFloorPlan plan,
            RoomExplorationState state)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            HashSet<string> visible = VisibleRoomIds(plan, state);
            var rooms = new List<DungeonMinimapRoom>();
            foreach (DungeonRoomPlan room in plan.Rooms.Where(room => visible.Contains(room.Id)))
            {
                bool unknown = !state.VisitedRoomIds.Contains(room.Id);
                DungeonRoomGeometryPlan geometry = plan.Geometry.RoomById(room.Id);
                rooms.Add(new DungeonMinimapRoom(
                    room.Id,
                    geometry.CenterAnchor,
                    unknown,
                    room.Id == state.CurrentRoomId,
                    state.ClearedRoomIds.Contains(room.Id),
                    room.Kind == DungeonRoomKind.Boss,
                    room.Kind,
                    unknown ? Array.Empty<DungeonCell>() : geometry.BaseFloorCells));
            }

            var corridors = new List<DungeonMinimapCorridor>();
            foreach (DungeonMinimapEdge edge in VisibleEdges(plan, state, visible))
            {
                DungeonCorridorPlan geometry = plan.Geometry.Corridors
                    .Single(corridor => corridor.ConnectionId == edge.ConnectionId);
                corridors.Add(new DungeonMinimapCorridor(edge.ConnectionId, geometry.FloorCells));
            }

            return new ProceduralMinimapSnapshot(rooms, corridors);
        }
    }
}
