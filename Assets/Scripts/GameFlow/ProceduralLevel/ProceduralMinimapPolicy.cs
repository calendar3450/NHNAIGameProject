using System;
using System.Collections.Generic;

namespace Game.GameFlow.ProceduralLevel
{
    public readonly struct DungeonMinimapEdge
    {
        public DungeonMinimapEdge(string firstRoomId, string secondRoomId)
        {
            FirstRoomId = firstRoomId;
            SecondRoomId = secondRoomId;
        }

        public string FirstRoomId { get; }
        public string SecondRoomId { get; }
    }

    public static class ProceduralMinimapPolicy
    {
        public static HashSet<string> VisibleRoomIds(RoomExplorationState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            var visible = new HashSet<string>(state.VisitedRoomIds, StringComparer.Ordinal)
            {
                state.CurrentRoomId
            };
            visible.UnionWith(state.AdjacentPreviewRoomIds);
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

            HashSet<string> visible = VisibleRoomIds(state);
            return VisibleEdges(plan, visible);
        }

        public static IReadOnlyList<DungeonMinimapEdge> VisibleEdges(
            DungeonFloorPlan plan,
            ISet<string> visible)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            if (visible == null)
            {
                throw new ArgumentNullException(nameof(visible));
            }

            var edges = new List<DungeonMinimapEdge>();
            foreach (DungeonRoomPlan room in plan.Rooms)
            {
                if (!visible.Contains(room.Id))
                {
                    continue;
                }

                foreach (string neighbour in room.Exits.Values)
                {
                    if (visible.Contains(neighbour) && string.CompareOrdinal(room.Id, neighbour) < 0)
                    {
                        edges.Add(new DungeonMinimapEdge(room.Id, neighbour));
                    }
                }
            }

            return edges;
        }
    }
}
