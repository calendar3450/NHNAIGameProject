using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.GameFlow.ProceduralLevel
{
    public static class DungeonLayoutValidator
    {
        private const int MaxWorldAxis = 256;
        private const float MinimumAspectRatio = 0.8f;
        private const float MaximumAspectRatio = 1.25f;

        public static bool TryValidate(DungeonFloorPlan plan, out string error)
        {
            if (plan == null)
            {
                error = "Dungeon plan is null.";
                return false;
            }

            DungeonFloorGeometryPlan geometry = plan.Geometry;
            if (geometry.Rooms.Count != plan.Rooms.Count
                || geometry.Rooms.Select(room => room.RoomId).Distinct(StringComparer.Ordinal).Count()
                != plan.Rooms.Count)
            {
                error = "Geometry room identities do not match the dungeon plan.";
                return false;
            }

            if (geometry.WorldBounds.Width > MaxWorldAxis || geometry.WorldBounds.Height > MaxWorldAxis)
            {
                error = "Dungeon world bounds exceed the supported physics-safe size.";
                return false;
            }

            float aspectRatio = geometry.WorldBounds.Width / (float)geometry.WorldBounds.Height;
            if (aspectRatio < MinimumAspectRatio || aspectRatio > MaximumAspectRatio)
            {
                error = $"Dungeon world bounds are not balanced. ratio={aspectRatio:0.###}";
                return false;
            }

            if (!ValidateRoomBoundsAndAnchors(plan, out error)
                || !ValidateCorridors(plan, out error)
                || !ValidateWallEnvelope(plan, out error)
                || !ValidateWalkableConnectivity(plan, out error)
                || !ValidateCornerRoles(plan, out error))
            {
                return false;
            }

            error = null;
            return true;
        }

        private static bool ValidateRoomBoundsAndAnchors(DungeonFloorPlan plan, out string error)
        {
            IReadOnlyList<DungeonRoomGeometryPlan> rooms = plan.Geometry.Rooms;
            for (int index = 0; index < rooms.Count; index++)
            {
                DungeonRoomGeometryPlan room = rooms[index];
                if (!plan.Rooms.Any(value => string.Equals(value.Id, room.RoomId, StringComparison.Ordinal)))
                {
                    error = $"Geometry contains unknown room {room.RoomId}.";
                    return false;
                }

                for (int otherIndex = index + 1; otherIndex < rooms.Count; otherIndex++)
                {
                    if (room.Bounds.Overlaps(rooms[otherIndex].Bounds))
                    {
                        error = $"Room bounds overlap: {room.RoomId}, {rooms[otherIndex].RoomId}.";
                        return false;
                    }
                }

                IEnumerable<DungeonCell> anchors = new[] { room.CenterAnchor }
                    .Concat(room.InitialSpawnAnchors)
                    .Concat(room.ReinforcementSpawnAnchors);
                if (room.ChestAnchor.HasValue)
                {
                    anchors = anchors.Concat(new[] { room.ChestAnchor.Value });
                }

                foreach (DungeonCell anchor in anchors)
                {
                    if (!room.Bounds.Contains(anchor) || !plan.Geometry.IsWalkable(anchor))
                    {
                        error = $"Room {room.RoomId} has a blocked or out-of-bounds anchor at {anchor}.";
                        return false;
                    }
                }

                DungeonRoomPlan roomPlan = plan.RoomById(room.RoomId);
                if (room.DoorSockets.Count != roomPlan.Exits.Count)
                {
                    error = $"Room {room.RoomId} door sockets do not match graph exits.";
                    return false;
                }

                foreach (KeyValuePair<CardinalDirection, DungeonCellRect> door in room.DoorSockets)
                {
                    if (!roomPlan.Exits.ContainsKey(door.Key)
                        || door.Value.Cells.Any(cell => !room.Bounds.Contains(cell) || !plan.Geometry.IsWalkable(cell)))
                    {
                        error = $"Room {room.RoomId} has an invalid {door.Key} door socket.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        private static bool ValidateCorridors(DungeonFloorPlan plan, out string error)
        {
            var graphEdges = new HashSet<string>(StringComparer.Ordinal);
            foreach (DungeonRoomPlan room in plan.Rooms)
            {
                foreach (string neighbourId in room.Exits.Values)
                {
                    graphEdges.Add(EdgeKey(room.Id, neighbourId));
                }
            }

            var corridorEdges = new HashSet<string>(StringComparer.Ordinal);
            var corridorCellOwners = new Dictionary<DungeonCell, string>();
            foreach (DungeonCorridorPlan corridor in plan.Geometry.Corridors)
            {
                string edge = EdgeKey(corridor.FirstRoomId, corridor.SecondRoomId);
                if (!graphEdges.Contains(edge) || !corridorEdges.Add(edge))
                {
                    error = $"Corridor {edge} is missing from the graph or duplicated.";
                    return false;
                }

                if (corridor.FloorCells.Count == 0
                    || corridor.FloorCells.Any(cell => !plan.Geometry.IsWalkable(cell)))
                {
                    error = $"Corridor {edge} is empty or blocked.";
                    return false;
                }

                HashSet<DungeonCell> corridorCells = corridor.FloorCells.ToHashSet();
                if (!TryGetDoorSocket(plan, corridor.FirstRoomId, corridor.SecondRoomId, out DungeonCellRect firstSocket)
                    || !TryGetDoorSocket(plan, corridor.SecondRoomId, corridor.FirstRoomId, out DungeonCellRect secondSocket)
                    || !SocketTouchesCorridor(firstSocket, corridorCells)
                    || !SocketTouchesCorridor(secondSocket, corridorCells))
                {
                    error = $"Corridor {edge} is not continuously connected to both door sockets.";
                    return false;
                }

                var connectedCells = new HashSet<DungeonCell>(corridorCells);
                connectedCells.UnionWith(firstSocket.Cells);
                connectedCells.UnionWith(secondSocket.Cells);
                if (!IsConnectedWithin(connectedCells, firstSocket.Center, secondSocket.Center))
                {
                    error = $"Corridor {edge} has a disconnected path between door sockets.";
                    return false;
                }

                foreach (DungeonCell cell in corridorCells)
                {
                    if (corridorCellOwners.TryGetValue(cell, out string owner) && owner != edge)
                    {
                        error = $"Corridors {owner} and {edge} overlap or merge at {cell}.";
                        return false;
                    }

                    corridorCellOwners[cell] = edge;
                }

                foreach (DungeonRoomGeometryPlan room in plan.Geometry.Rooms)
                {
                    if (room.RoomId != corridor.FirstRoomId
                        && room.RoomId != corridor.SecondRoomId
                        && corridor.FloorCells.Any(room.Bounds.Contains))
                    {
                        error = $"Corridor {edge} crosses unrelated room {room.RoomId}.";
                        return false;
                    }
                }
            }

            if (!graphEdges.SetEquals(corridorEdges))
            {
                error = "Graph edges and geometry corridors are not one-to-one.";
                return false;
            }

            error = null;
            return true;
        }

        private static bool ValidateWallEnvelope(DungeonFloorPlan plan, out string error)
        {
            var floors = new HashSet<DungeonCell>(plan.Geometry.FloorCells);
            var pits = new HashSet<DungeonCell>(plan.Geometry.PitCells);
            var walls = new HashSet<DungeonCell>(plan.Geometry.WallCells);
            foreach (DungeonCell floor in floors)
            {
                DungeonCell[] neighbours =
                {
                    floor.Offset(1, 0), floor.Offset(-1, 0),
                    floor.Offset(0, 1), floor.Offset(0, -1)
                };
                foreach (DungeonCell neighbour in neighbours)
                {
                    if (!floors.Contains(neighbour) && !pits.Contains(neighbour) && !walls.Contains(neighbour))
                    {
                        error = $"Walkable floor has an open wall-envelope gap at {neighbour}.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        private static bool ValidateWalkableConnectivity(DungeonFloorPlan plan, out string error)
        {
            DungeonCell start = plan.Geometry.RoomById(plan.StartRoomId).CenterAnchor;
            if (!HasPlayerFootprintClearance(plan.Geometry, start))
            {
                error = "Start anchor lacks player-footprint clearance.";
                return false;
            }

            var visited = new HashSet<DungeonCell> { start };
            var queue = new Queue<DungeonCell>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                DungeonCell cell = queue.Dequeue();
                EnqueueWalkable(cell.Offset(1, 0), plan.Geometry, visited, queue);
                EnqueueWalkable(cell.Offset(-1, 0), plan.Geometry, visited, queue);
                EnqueueWalkable(cell.Offset(0, 1), plan.Geometry, visited, queue);
                EnqueueWalkable(cell.Offset(0, -1), plan.Geometry, visited, queue);
            }

            foreach (DungeonRoomGeometryPlan room in plan.Geometry.Rooms)
            {
                IEnumerable<DungeonCell> required = new[] { room.CenterAnchor }
                    .Concat(room.DoorSockets.Values.Select(rect => rect.Center))
                    .Concat(room.InitialSpawnAnchors)
                    .Concat(room.ReinforcementSpawnAnchors);
                if (room.ChestAnchor.HasValue)
                {
                    required = required.Concat(new[] { room.ChestAnchor.Value });
                }

                foreach (DungeonCell requiredCell in required)
                {
                    if (!visited.Contains(requiredCell))
                    {
                        error = $"Room {room.RoomId} has an unreachable required cell at {requiredCell}.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        private static bool ValidateCornerRoles(DungeonFloorPlan plan, out string error)
        {
            DungeonCellRect start = plan.Geometry.RoomById(plan.StartRoomId).Bounds;
            DungeonCellRect boss = plan.Geometry.RoomById(plan.BossRoomId).Bounds;
            if (start.XMin != plan.Geometry.Rooms.Min(room => room.Bounds.XMin)
                || start.YMin != plan.Geometry.Rooms.Min(room => room.Bounds.YMin)
                || boss.XMax != plan.Geometry.Rooms.Max(room => room.Bounds.XMax)
                || boss.YMax != plan.Geometry.Rooms.Max(room => room.Bounds.YMax))
            {
                error = "Start and boss rooms do not occupy the required opposite corners.";
                return false;
            }

            error = null;
            return true;
        }

        private static void EnqueueWalkable(
            DungeonCell cell,
            DungeonFloorGeometryPlan geometry,
            ISet<DungeonCell> visited,
            Queue<DungeonCell> queue)
        {
            if (HasPlayerFootprintClearance(geometry, cell) && visited.Add(cell))
            {
                queue.Enqueue(cell);
            }
        }

        private static bool HasPlayerFootprintClearance(
            DungeonFloorGeometryPlan geometry,
            DungeonCell cell) =>
            geometry.IsWalkable(cell)
            && geometry.IsWalkable(cell.Offset(1, 0))
            && geometry.IsWalkable(cell.Offset(-1, 0))
            && geometry.IsWalkable(cell.Offset(0, 1))
            && geometry.IsWalkable(cell.Offset(0, -1));

        private static bool TryGetDoorSocket(
            DungeonFloorPlan plan,
            string roomId,
            string neighbourId,
            out DungeonCellRect socket)
        {
            DungeonRoomPlan room = plan.RoomById(roomId);
            foreach (KeyValuePair<CardinalDirection, string> exit in room.Exits)
            {
                if (string.Equals(exit.Value, neighbourId, StringComparison.Ordinal))
                {
                    return plan.Geometry.RoomById(roomId).DoorSockets.TryGetValue(exit.Key, out socket);
                }
            }

            socket = default;
            return false;
        }

        private static bool IsConnectedWithin(
            ISet<DungeonCell> cells,
            DungeonCell start,
            DungeonCell destination)
        {
            var visited = new HashSet<DungeonCell> { start };
            var queue = new Queue<DungeonCell>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                DungeonCell cell = queue.Dequeue();
                if (cell.Equals(destination))
                {
                    return true;
                }

                DungeonCell[] neighbours =
                {
                    cell.Offset(1, 0), cell.Offset(-1, 0),
                    cell.Offset(0, 1), cell.Offset(0, -1)
                };
                foreach (DungeonCell neighbour in neighbours)
                {
                    if (cells.Contains(neighbour) && visited.Add(neighbour))
                    {
                        queue.Enqueue(neighbour);
                    }
                }
            }

            return false;
        }

        private static bool SocketTouchesCorridor(
            DungeonCellRect socket,
            ISet<DungeonCell> corridorCells)
        {
            foreach (DungeonCell cell in socket.Cells)
            {
                if (corridorCells.Contains(cell.Offset(1, 0))
                    || corridorCells.Contains(cell.Offset(-1, 0))
                    || corridorCells.Contains(cell.Offset(0, 1))
                    || corridorCells.Contains(cell.Offset(0, -1)))
                {
                    return true;
                }
            }

            return false;
        }

        private static string EdgeKey(string first, string second) =>
            string.CompareOrdinal(first, second) < 0 ? $"{first}|{second}" : $"{second}|{first}";
    }
}
