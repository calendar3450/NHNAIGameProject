using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.GameFlow.ProceduralLevel
{
    public static class DungeonLayoutValidator
    {
        private const int MaxWorldAxis = 256;
        private const float MinimumAspectRatio = 1f / 1.4f;
        private const float MaximumAspectRatio = 1.4f;
        private static readonly NormalEnemyEncounterTuning DefaultEncounterTuning =
            NormalEnemyEncounterTuning.CreateDefault();

        public static bool TryValidate(DungeonFloorPlan plan, out string error) =>
            TryValidate(plan, DefaultEncounterTuning, out error);

        public static bool TryValidate(
            DungeonFloorPlan plan,
            NormalEnemyEncounterTuning encounterTuning,
            out string error) =>
            TryValidate(plan, encounterTuning, null, out error);

        public static bool TryValidate(
            DungeonFloorPlan plan,
            NormalEnemyEncounterTuning encounterTuning,
            IReadOnlyList<EnemyCompositionProfile> enemyProfiles,
            out string error)
        {
            if (plan == null)
            {
                error = "Dungeon plan is null.";
                return false;
            }

            if (encounterTuning == null)
            {
                error = "Normal enemy encounter tuning is null.";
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

            if (!ValidateConnectionIdentity(plan, out error)
                || !ValidateRoomShapeContract(plan, out error)
                || !ValidateRoomBoundsAndAnchors(plan, out error)
                || !ValidateOwnedFloorContacts(plan, out error)
                || !ValidateCorridors(plan, out error)
                || !ValidateWallEnvelope(plan, out error)
                || !ValidateWalkableConnectivity(plan, out error)
                || !ValidateCornerRoles(plan, out error)
                || !ValidateInitialCombatEncounters(
                    plan,
                    encounterTuning,
                    enemyProfiles == null ? null : Array.AsReadOnly(enemyProfiles.ToArray()),
                    out error))
            {
                return false;
            }

            error = null;
            return true;
        }

        private static bool ValidateInitialCombatEncounters(
            DungeonFloorPlan plan,
            NormalEnemyEncounterTuning tuning,
            IReadOnlyList<EnemyCompositionProfile> enemyProfiles,
            out string error)
        {
            foreach (DungeonRoomPlan roomPlan in plan.Rooms
                         .Where(room => room.Kind == DungeonRoomKind.DirectCombat
                             || room.Kind == DungeonRoomKind.BranchCombat)
                         .OrderBy(room => room.Id, StringComparer.Ordinal))
            {
                DungeonRoomGeometryPlan room = plan.Geometry.RoomById(roomPlan.Id);
                RoomEncounterPlan encounter;
                try
                {
                    encounter = NormalEnemyEncounterPolicy.CreatePlan(
                        room.WalkableCells.Count,
                        roomPlan.EncounterBand,
                        tuning);
                }
                catch (Exception exception) when (
                    exception is ArgumentException || exception is InvalidOperationException)
                {
                    error = $"initial-placement-invalid: seed={plan.GenerationSeed}; room={roomPlan.Id}; "
                        + $"area={room.WalkableCells.Count}; band={roomPlan.EncounterBand}; "
                        + $"stage=encounter-plan; invariant={exception.Message}";
                    return false;
                }

                if (enemyProfiles != null)
                {
                    var waveSeeds = new ulong[encounter.WaveEnemyCounts.Count];
                    for (int waveIndex = 0; waveIndex < waveSeeds.Length; waveIndex++)
                    {
                        waveSeeds[waveIndex] = DeterministicSeedDeriver.DeriveCompositionSeed(
                            plan.GenerationSeed,
                            roomPlan.Id,
                            waveIndex);
                    }

                    try
                    {
                        EnemyWaveCompositionPolicy.ComposeEncounter(
                            enemyProfiles,
                            roomPlan.EncounterBand,
                            encounter.WaveEnemyCounts,
                            waveSeeds,
                            tuning);
                    }
                    catch (Exception exception) when (
                        exception is ArgumentException || exception is InvalidOperationException)
                    {
                        error = $"encounter-composition-invalid: seed={plan.GenerationSeed}; "
                            + $"room={roomPlan.Id}; area={room.WalkableCells.Count}; "
                            + $"band={roomPlan.EncounterBand}; stage=composition; "
                            + $"invariant={exception.Message}";
                        return false;
                    }
                }

                bool placed = EnemySpawnPlacementPolicy.TryPlaceWave(
                    new EnemySpawnPlacementRequest(
                        room.WalkableCells,
                        room.StaticWallAndPitCells,
                        room.DoorEntranceCells,
                        room.InteractionCells,
                        playerOccupiedCell: null,
                        occupiedEnemyCells: Array.Empty<DungeonCell>(),
                        waveSize: encounter.InitialEnemyCount,
                        dungeonSeed: plan.GenerationSeed,
                        stableRoomId: roomPlan.Id,
                        waveIndex: 0,
                        tuning),
                    out IReadOnlyList<DungeonCell> placements,
                    out EnemySpawnPlacementFailure failure);
                if (!placed)
                {
                    error = $"initial-placement-invalid: seed={plan.GenerationSeed}; room={roomPlan.Id}; "
                        + $"area={room.WalkableCells.Count}; size={encounter.RoomSize}; "
                        + $"band={roomPlan.EncounterBand}; required={encounter.InitialEnemyCount}; "
                        + $"available={failure.ValidCandidateCount}; compatible={failure.CompatiblePlacementCount}; "
                        + $"stage={failure.Stage}";
                    return false;
                }

                if (placements.Count != encounter.InitialEnemyCount)
                {
                    error = $"initial-placement-invalid: seed={plan.GenerationSeed}; room={roomPlan.Id}; "
                        + $"stage=atomic-result; required={encounter.InitialEnemyCount}; actual={placements.Count}";
                    return false;
                }
            }

            error = null;
            return true;
        }

        private static bool ValidateRoomShapeContract(DungeonFloorPlan plan, out string error)
        {
            DungeonRoomGeometryPlan[] combatRooms = plan.Geometry.Rooms
                .Where(room =>
                {
                    DungeonRoomKind kind = plan.RoomById(room.RoomId).Kind;
                    return kind == DungeonRoomKind.DirectCombat || kind == DungeonRoomKind.BranchCombat;
                })
                .ToArray();
            int compositeCount = combatRooms.Count(room => room.ShapeKind != DungeonRoomShapeKind.Rectangle);
            int requiredCompositeCount = (int)Math.Ceiling(combatRooms.Length * 0.8f);
            if (compositeCount < requiredCompositeCount)
            {
                error = $"Composite-room ratio is below 80%. actual={compositeCount}/{combatRooms.Length}";
                return false;
            }

            if (combatRooms.Count(room => room.ShapeKind == DungeonRoomShapeKind.AsymmetricFourRegion) > 3)
            {
                error = "E-shaped room count exceeds three.";
                return false;
            }

            foreach (DungeonRoomGeometryPlan room in plan.Geometry.Rooms)
            {
                DungeonRoomKind kind = plan.RoomById(room.RoomId).Kind;
                int walkableArea = room.WalkableCells.Count;
                int minimum;
                int maximum;
                if (kind == DungeonRoomKind.Start || kind == DungeonRoomKind.SafeChest)
                {
                    minimum = 450;
                    maximum = 600;
                }
                else if (kind == DungeonRoomKind.Boss)
                {
                    minimum = 900;
                    maximum = 1200;
                }
                else if (room.ShapeKind == DungeonRoomShapeKind.Rectangle)
                {
                    minimum = 550;
                    maximum = 750;
                }
                else
                {
                    minimum = 700;
                    maximum = 1000;
                }

                if (walkableArea < minimum || walkableArea > maximum)
                {
                    error = $"Room {room.RoomId} walkable-area is outside its role contract. area={walkableArea}";
                    return false;
                }

                if (!DungeonCellRect.Encapsulate(room.BaseFloorCells).Equals(room.Bounds))
                {
                    error = $"Room {room.RoomId} bounds do not encapsulate its footprint exactly.";
                    return false;
                }

                if ((kind == DungeonRoomKind.DirectCombat || kind == DungeonRoomKind.BranchCombat)
                    && room.BaseFloorCells.Count > 0)
                {
                    float blockedRatio = room.BlockedCells.Count / (float)room.BaseFloorCells.Count;
                    if (blockedRatio < 0.08f || blockedRatio > 0.18f)
                    {
                        error = $"Room {room.RoomId} obstacle ratio is outside 8-18%. ratio={blockedRatio:0.###}";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        private static bool ValidateConnectionIdentity(DungeonFloorPlan plan, out string error)
        {
            if (!plan.HasConsistentConnectionIdentity())
            {
                error = "Dungeon connection endpoint identity is inconsistent.";
                return false;
            }

            if (plan.Connections.Any(connection =>
                    string.Equals(connection.FirstRoomId, connection.SecondRoomId, StringComparison.Ordinal)))
            {
                error = "Dungeon connection cannot join a room to itself.";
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

                if (room.BossExitAnchor.HasValue)
                {
                    anchors = anchors.Concat(new[] { room.BossExitAnchor.Value });
                    if (room.InitialSpawnAnchors.Contains(room.BossExitAnchor.Value)
                        || room.ReinforcementSpawnAnchors.Contains(room.BossExitAnchor.Value)
                        || (room.ChestAnchor.HasValue
                            && room.ChestAnchor.Value.Equals(room.BossExitAnchor.Value)))
                    {
                        error = $"Room {room.RoomId} boss exit overlaps another reserved anchor.";
                        return false;
                    }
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
                if (room.Doors.Count > 6
                    || room.Doors.GroupBy(door => door.Direction).Any(group => group.Count() > 2))
                {
                    error = $"Room {room.RoomId} exceeds its door-count contract.";
                    return false;
                }

                foreach (IGrouping<CardinalDirection, DungeonDoorGeometryPlan> wall in room.Doors
                             .GroupBy(door => door.Direction))
                {
                    bool horizontalDoor = wall.Key == CardinalDirection.North
                        || wall.Key == CardinalDirection.South;
                    DungeonDoorGeometryPlan[] ordered = wall.OrderBy(door =>
                        horizontalDoor ? door.Socket.XMin : door.Socket.YMin).ToArray();
                    for (int doorIndex = 1; doorIndex < ordered.Length; doorIndex++)
                    {
                        int previousEnd = horizontalDoor
                            ? ordered[doorIndex - 1].Socket.XMax
                            : ordered[doorIndex - 1].Socket.YMax;
                        int currentStart = horizontalDoor
                            ? ordered[doorIndex].Socket.XMin
                            : ordered[doorIndex].Socket.YMin;
                        if (currentStart - previousEnd < 2)
                        {
                            error = $"Room {room.RoomId} doors on {wall.Key} lack two wall cells of separation.";
                            return false;
                        }
                    }
                }

                if (room.Doors.Count != roomPlan.Connections.Count)
                {
                    error = $"Room {room.RoomId} door sockets do not match graph exits.";
                    return false;
                }

                foreach (DungeonDoorGeometryPlan door in room.Doors)
                {
                    bool horizontalDoor = door.Direction == CardinalDirection.North
                        || door.Direction == CardinalDirection.South;
                    int leadingClearance = horizontalDoor
                        ? door.Socket.XMin - room.Bounds.XMin
                        : door.Socket.YMin - room.Bounds.YMin;
                    int trailingClearance = horizontalDoor
                        ? room.Bounds.XMax - door.Socket.XMax
                        : room.Bounds.YMax - door.Socket.YMax;
                    if (!roomPlan.Connections.Any(endpoint =>
                            string.Equals(endpoint.ConnectionId, door.ConnectionId, StringComparison.Ordinal)
                            && string.Equals(endpoint.DoorId, door.DoorId, StringComparison.Ordinal))
                        || leadingClearance < 3
                        || trailingClearance < 3
                        || !DoorSocketMatchesBoundary(room.Bounds, door)
                        || door.Socket.Cells.Any(cell => !room.Bounds.Contains(cell) || !plan.Geometry.IsWalkable(cell)))
                    {
                        error = $"Room {room.RoomId} has an invalid {door.Direction} door socket.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        private static bool ValidateOwnedFloorContacts(DungeonFloorPlan plan, out string error)
        {
            var roomFloorOwners = new Dictionary<DungeonCell, string>();
            foreach (DungeonRoomGeometryPlan room in plan.Geometry.Rooms
                         .OrderBy(value => value.RoomId, StringComparer.Ordinal))
            {
                foreach (DungeonCell cell in room.BaseFloorCells.OrderBy(value => value))
                {
                    roomFloorOwners[cell] = room.RoomId;
                }
            }

            foreach (KeyValuePair<DungeonCell, string> ownedCell in roomFloorOwners
                         .OrderBy(pair => pair.Key))
            {
                foreach (DungeonCell neighbour in CardinalNeighbours(ownedCell.Key))
                {
                    if (roomFloorOwners.TryGetValue(neighbour, out string otherRoomId)
                        && !string.Equals(ownedCell.Value, otherRoomId, StringComparison.Ordinal)
                        && !IsPairedDoorContact(
                            plan,
                            ownedCell.Value,
                            ownedCell.Key,
                            otherRoomId,
                            neighbour))
                    {
                        error = $"Rooms {ownedCell.Value} and {otherRoomId} have non-door contact at "
                            + $"{ownedCell.Key}/{neighbour}.";
                        return false;
                    }
                }
            }

            DungeonCorridorPlan[] corridors = plan.Geometry.Corridors
                .OrderBy(value => value.ConnectionId, StringComparer.Ordinal)
                .ToArray();
            var corridorFloorOwners = new Dictionary<DungeonCell, string>();
            foreach (DungeonCorridorPlan corridor in corridors)
            {
                foreach (DungeonCell cell in corridor.FloorCells.OrderBy(value => value))
                {
                    if (!corridorFloorOwners.ContainsKey(cell))
                    {
                        corridorFloorOwners.Add(cell, corridor.ConnectionId);
                    }
                }
            }

            foreach (DungeonCorridorPlan corridor in corridors)
            {
                foreach (DungeonCell cell in corridor.FloorCells.OrderBy(value => value))
                {
                    var invalidRoomOwners = new HashSet<string>(StringComparer.Ordinal);
                    var invalidCorridorOwners = new HashSet<string>(StringComparer.Ordinal);
                    CollectInvalidRoomContact(
                        plan,
                        corridor,
                        cell,
                        roomFloorOwners,
                        invalidRoomOwners,
                        false);
                    CollectOtherCorridorOwner(
                        corridor.ConnectionId,
                        cell,
                        corridorFloorOwners,
                        invalidCorridorOwners);
                    foreach (DungeonCell neighbour in CardinalNeighbours(cell))
                    {
                        CollectInvalidRoomContact(
                            plan,
                            corridor,
                            neighbour,
                            roomFloorOwners,
                            invalidRoomOwners,
                            true);
                        CollectOtherCorridorOwner(
                            corridor.ConnectionId,
                            neighbour,
                            corridorFloorOwners,
                            invalidCorridorOwners);
                    }

                    if (invalidRoomOwners.Count > 0 || invalidCorridorOwners.Count > 0)
                    {
                        string rooms = string.Join(",", invalidRoomOwners.OrderBy(value => value, StringComparer.Ordinal));
                        string otherCorridors = string.Join(",", invalidCorridorOwners
                            .OrderBy(value => value, StringComparer.Ordinal));
                        error = $"Corridor {corridor.ConnectionId} has invalid owned-floor contact at {cell}. "
                            + $"rooms={rooms}; corridors={otherCorridors}";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        private static void CollectInvalidRoomContact(
            DungeonFloorPlan plan,
            DungeonCorridorPlan corridor,
            DungeonCell roomCell,
            IReadOnlyDictionary<DungeonCell, string> roomFloorOwners,
            ISet<string> invalidRoomOwners,
            bool allowPairedDoorContact)
        {
            if (roomFloorOwners.TryGetValue(roomCell, out string roomId)
                && (!allowPairedDoorContact
                    || !IsPairedCorridorDoorContact(plan, corridor, roomId, roomCell)))
            {
                invalidRoomOwners.Add(roomId);
            }
        }

        private static void CollectOtherCorridorOwner(
            string connectionId,
            DungeonCell cell,
            IReadOnlyDictionary<DungeonCell, string> corridorFloorOwners,
            ISet<string> invalidCorridorOwners)
        {
            if (corridorFloorOwners.TryGetValue(cell, out string owner)
                && !string.Equals(connectionId, owner, StringComparison.Ordinal))
            {
                invalidCorridorOwners.Add(owner);
            }
        }

        private static bool IsPairedCorridorDoorContact(
            DungeonFloorPlan plan,
            DungeonCorridorPlan corridor,
            string roomId,
            DungeonCell roomCell)
        {
            string doorId;
            if (string.Equals(roomId, corridor.FirstRoomId, StringComparison.Ordinal))
            {
                doorId = corridor.FirstDoorId;
            }
            else if (string.Equals(roomId, corridor.SecondRoomId, StringComparison.Ordinal))
            {
                doorId = corridor.SecondDoorId;
            }
            else
            {
                return false;
            }

            return TryGetDoorSocket(plan, roomId, doorId, out DungeonCellRect socket)
                && socket.Contains(roomCell);
        }

        private static bool IsPairedDoorContact(
            DungeonFloorPlan plan,
            string firstRoomId,
            DungeonCell firstCell,
            string secondRoomId,
            DungeonCell secondCell)
        {
            DungeonConnectionPlan connection = plan.Connections.FirstOrDefault(candidate =>
                (string.Equals(candidate.FirstRoomId, firstRoomId, StringComparison.Ordinal)
                    && string.Equals(candidate.SecondRoomId, secondRoomId, StringComparison.Ordinal))
                || (string.Equals(candidate.FirstRoomId, secondRoomId, StringComparison.Ordinal)
                    && string.Equals(candidate.SecondRoomId, firstRoomId, StringComparison.Ordinal)));
            if (connection == null)
            {
                return false;
            }

            string firstDoorId = string.Equals(connection.FirstRoomId, firstRoomId, StringComparison.Ordinal)
                ? connection.FirstDoorId
                : connection.SecondDoorId;
            string secondDoorId = string.Equals(connection.FirstRoomId, secondRoomId, StringComparison.Ordinal)
                ? connection.FirstDoorId
                : connection.SecondDoorId;
            return TryGetDoorSocket(plan, firstRoomId, firstDoorId, out DungeonCellRect firstSocket)
                && TryGetDoorSocket(plan, secondRoomId, secondDoorId, out DungeonCellRect secondSocket)
                && firstSocket.Contains(firstCell)
                && secondSocket.Contains(secondCell);
        }

        private static IEnumerable<DungeonCell> CardinalNeighbours(DungeonCell cell)
        {
            yield return cell.Offset(1, 0);
            yield return cell.Offset(-1, 0);
            yield return cell.Offset(0, 1);
            yield return cell.Offset(0, -1);
        }

        private static bool ValidateCorridors(DungeonFloorPlan plan, out string error)
        {
            var graphEdges = new HashSet<string>(
                plan.Connections.Select(connection => connection.Id),
                StringComparer.Ordinal);

            var corridorEdges = new HashSet<string>(StringComparer.Ordinal);
            var corridorCellOwners = new Dictionary<DungeonCell, string>();
            foreach (DungeonCorridorPlan corridor in plan.Geometry.Corridors)
            {
                string edge = corridor.ConnectionId;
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

                int corridorWidth = corridor.Width;
                int corridorLength = corridor.Length;
                if (corridorWidth < 2 || corridorWidth > 4 || corridorLength < 2 || corridorLength > 20)
                {
                    error = $"Corridor {edge} violates width/length bounds. width={corridorWidth}; length={corridorLength}";
                    return false;
                }

                HashSet<DungeonCell> corridorCells = corridor.FloorCells.ToHashSet();
                DungeonConnectionPlan connection = plan.ConnectionById(corridor.ConnectionId);
                if (!string.Equals(connection.FirstRoomId, corridor.FirstRoomId, StringComparison.Ordinal)
                    || !string.Equals(connection.SecondRoomId, corridor.SecondRoomId, StringComparison.Ordinal)
                    || !string.Equals(connection.FirstDoorId, corridor.FirstDoorId, StringComparison.Ordinal)
                    || !string.Equals(connection.SecondDoorId, corridor.SecondDoorId, StringComparison.Ordinal)
                    || !TryGetDoor(plan, corridor.FirstRoomId, corridor.FirstDoorId, out DungeonDoorGeometryPlan firstDoor)
                    || !TryGetDoor(plan, corridor.SecondRoomId, corridor.SecondDoorId, out DungeonDoorGeometryPlan secondDoor)
                    || firstDoor.Direction != corridor.DirectionFromFirst
                    || secondDoor.Direction != DungeonDirection.Opposite(corridor.DirectionFromFirst)
                    || !DoorSocketMatchesBoundary(plan.Geometry.RoomById(corridor.FirstRoomId).Bounds, firstDoor)
                    || !DoorSocketMatchesBoundary(plan.Geometry.RoomById(corridor.SecondRoomId).Bounds, secondDoor)
                    || !SocketTouchesCorridor(firstDoor.Socket, corridorCells)
                    || !SocketTouchesCorridor(secondDoor.Socket, corridorCells))
                {
                    error = $"Corridor {edge} is not continuously connected to both door sockets.";
                    return false;
                }

                DungeonCellRect firstSocket = firstDoor.Socket;
                DungeonCellRect secondSocket = secondDoor.Socket;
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

            int longCorridorCount = plan.Geometry.Corridors.Count(corridor => corridor.Length >= 13);
            if (longCorridorCount > (int)Math.Floor(plan.Geometry.Corridors.Count * 0.2f))
            {
                error = $"Long-corridor ratio exceeds 20%. count={longCorridorCount}";
                return false;
            }

            error = null;
            return true;
        }

        private static bool ValidateWallEnvelope(DungeonFloorPlan plan, out string error)
        {
            foreach (DungeonCell floor in plan.Geometry.FloorCells)
            {
                if (IsOpenBoundaryCell(plan.Geometry, floor.Offset(1, 0), out DungeonCell open)
                    || IsOpenBoundaryCell(plan.Geometry, floor.Offset(-1, 0), out open)
                    || IsOpenBoundaryCell(plan.Geometry, floor.Offset(0, 1), out open)
                    || IsOpenBoundaryCell(plan.Geometry, floor.Offset(0, -1), out open))
                {
                    error = $"Walkable floor has an open wall-envelope gap at {open}.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        private static bool IsOpenBoundaryCell(
            DungeonFloorGeometryPlan geometry,
            DungeonCell cell,
            out DungeonCell open)
        {
            open = cell;
            return !geometry.IsFloorCell(cell)
                && !geometry.IsPitCell(cell)
                && !geometry.IsWallCell(cell);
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
                    .Concat(room.Doors.Select(door => door.Socket.Center))
                    .Concat(room.InitialSpawnAnchors)
                    .Concat(room.ReinforcementSpawnAnchors);
                if (room.ChestAnchor.HasValue)
                {
                    required = required.Concat(new[] { room.ChestAnchor.Value });
                }

                if (room.BossExitAnchor.HasValue)
                {
                    required = required.Concat(new[] { room.BossExitAnchor.Value });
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
            if (geometry.IsWalkable(cell) && visited.Add(cell))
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
            string doorId,
            out DungeonCellRect socket)
        {
            if (TryGetDoor(plan, roomId, doorId, out DungeonDoorGeometryPlan door))
            {
                socket = door.Socket;
                return true;
            }

            socket = default;
            return false;
        }

        private static bool TryGetDoor(
            DungeonFloorPlan plan,
            string roomId,
            string doorId,
            out DungeonDoorGeometryPlan door)
        {
            door = plan.Geometry.RoomById(roomId).Doors.FirstOrDefault(candidate =>
                string.Equals(candidate.DoorId, doorId, StringComparison.Ordinal));
            return door != null;
        }

        private static bool DoorSocketMatchesBoundary(
            DungeonCellRect roomBounds,
            DungeonDoorGeometryPlan door)
        {
            switch (door.Direction)
            {
                case CardinalDirection.North:
                    return door.Socket.Height == 1 && door.Socket.YMax == roomBounds.YMax;
                case CardinalDirection.East:
                    return door.Socket.Width == 1 && door.Socket.XMax == roomBounds.XMax;
                case CardinalDirection.South:
                    return door.Socket.Height == 1 && door.Socket.YMin == roomBounds.YMin;
                case CardinalDirection.West:
                    return door.Socket.Width == 1 && door.Socket.XMin == roomBounds.XMin;
                default:
                    return false;
            }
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

                EnqueueConnected(cell.Offset(1, 0), cells, visited, queue);
                EnqueueConnected(cell.Offset(-1, 0), cells, visited, queue);
                EnqueueConnected(cell.Offset(0, 1), cells, visited, queue);
                EnqueueConnected(cell.Offset(0, -1), cells, visited, queue);
            }

            return false;
        }

        private static void EnqueueConnected(
            DungeonCell candidate,
            ISet<DungeonCell> cells,
            ISet<DungeonCell> visited,
            Queue<DungeonCell> queue)
        {
            if (cells.Contains(candidate) && visited.Add(candidate))
            {
                queue.Enqueue(candidate);
            }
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
