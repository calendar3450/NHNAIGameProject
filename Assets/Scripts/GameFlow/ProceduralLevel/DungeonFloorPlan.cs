using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Infrastructure.Randomness;

namespace Game.GameFlow.ProceduralLevel
{
    public enum DungeonRoomKind
    {
        Start = 0,
        DirectCombat = 1,
        BranchCombat = 2,
        SafeChest = 3,
        Boss = 4
    }

    public enum CardinalDirection
    {
        North = 0,
        East = 1,
        South = 2,
        West = 3
    }

    public readonly struct DungeonGridPosition : IEquatable<DungeonGridPosition>
    {
        public DungeonGridPosition(int x, int y)
        {
            X = x;
            Y = y;
        }

        public int X { get; }
        public int Y { get; }

        public bool Equals(DungeonGridPosition other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is DungeonGridPosition other && Equals(other);
        public override int GetHashCode() => unchecked((X * 397) ^ Y);
        public override string ToString() => $"{X},{Y}";
    }

    public readonly struct DungeonRoomConnectionRef
    {
        public DungeonRoomConnectionRef(string connectionId, string doorId, string neighbourRoomId)
        {
            ConnectionId = connectionId ?? throw new ArgumentNullException(nameof(connectionId));
            DoorId = doorId ?? throw new ArgumentNullException(nameof(doorId));
            NeighbourRoomId = neighbourRoomId ?? throw new ArgumentNullException(nameof(neighbourRoomId));
        }

        public string ConnectionId { get; }
        public string DoorId { get; }
        public string NeighbourRoomId { get; }
    }

    public sealed class DungeonConnectionPlan
    {
        public DungeonConnectionPlan(
            string id,
            string firstRoomId,
            string firstDoorId,
            string secondRoomId,
            string secondDoorId)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            FirstRoomId = firstRoomId ?? throw new ArgumentNullException(nameof(firstRoomId));
            FirstDoorId = firstDoorId ?? throw new ArgumentNullException(nameof(firstDoorId));
            SecondRoomId = secondRoomId ?? throw new ArgumentNullException(nameof(secondRoomId));
            SecondDoorId = secondDoorId ?? throw new ArgumentNullException(nameof(secondDoorId));
        }

        public string Id { get; }
        public string FirstRoomId { get; }
        public string FirstDoorId { get; }
        public string SecondRoomId { get; }
        public string SecondDoorId { get; }

        public string OtherRoomId(string roomId)
        {
            if (string.Equals(roomId, FirstRoomId, StringComparison.Ordinal))
            {
                return SecondRoomId;
            }

            if (string.Equals(roomId, SecondRoomId, StringComparison.Ordinal))
            {
                return FirstRoomId;
            }

            throw new ArgumentException("The room is not an endpoint of this connection.", nameof(roomId));
        }
    }

    public sealed class DungeonRoomPlan
    {
        private readonly Dictionary<CardinalDirection, string> _exits =
            new Dictionary<CardinalDirection, string>();
        private readonly List<DungeonRoomConnectionRef> _connections =
            new List<DungeonRoomConnectionRef>();

        internal DungeonRoomPlan(
            string id,
            DungeonRoomKind kind,
            DungeonGridPosition position,
            string templateId)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Kind = kind;
            Position = position;
            TemplateId = templateId ?? throw new ArgumentNullException(nameof(templateId));
        }

        public string Id { get; }
        public DungeonRoomKind Kind { get; }
        public DungeonGridPosition Position { get; }
        public string TemplateId { get; }
        public IReadOnlyDictionary<CardinalDirection, string> Exits => _exits;
        public IReadOnlyList<DungeonRoomConnectionRef> Connections => _connections;

        internal void Connect(CardinalDirection direction, string roomId)
        {
            if (_exits.ContainsKey(direction))
            {
                throw new InvalidOperationException($"Room {Id} already has a {direction} exit.");
            }

            _exits.Add(direction, roomId);
        }

        internal void AttachConnection(DungeonRoomConnectionRef connection)
        {
            if (_connections.Any(existing =>
                    string.Equals(existing.ConnectionId, connection.ConnectionId, StringComparison.Ordinal)))
            {
                throw new InvalidOperationException(
                    $"Room {Id} already references connection {connection.ConnectionId}.");
            }

            _connections.Add(connection);
        }
    }

    public sealed class DungeonFloorPlan
    {
        private readonly Dictionary<string, DungeonRoomPlan> _roomsById;
        private readonly List<DungeonRoomPlan> _rooms;
        private readonly List<DungeonConnectionPlan> _connections;
        private readonly Dictionary<string, DungeonConnectionPlan> _connectionsById;

        internal DungeonFloorPlan(
            IEnumerable<DungeonRoomPlan> rooms,
            string startRoomId,
            string bossRoomId,
            DungeonFloorGeometryPlan geometry)
            : this(
                rooms,
                InferConnections(rooms),
                startRoomId,
                bossRoomId,
                geometry)
        {
        }

        internal DungeonFloorPlan(
            IEnumerable<DungeonRoomPlan> rooms,
            IEnumerable<DungeonConnectionPlan> connections,
            string startRoomId,
            string bossRoomId,
            DungeonFloorGeometryPlan geometry)
        {
            _rooms = rooms?.ToList() ?? throw new ArgumentNullException(nameof(rooms));
            _roomsById = _rooms.ToDictionary(room => room.Id, StringComparer.Ordinal);
            _connections = connections?.ToList() ?? throw new ArgumentNullException(nameof(connections));
            _connectionsById = _connections
                .GroupBy(connection => connection.Id, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            StartRoomId = startRoomId ?? throw new ArgumentNullException(nameof(startRoomId));
            BossRoomId = bossRoomId ?? throw new ArgumentNullException(nameof(bossRoomId));
            Geometry = geometry ?? throw new ArgumentNullException(nameof(geometry));
        }

        public IReadOnlyList<DungeonRoomPlan> Rooms => _rooms;
        public IReadOnlyList<DungeonConnectionPlan> Connections => _connections;
        public string StartRoomId { get; }
        public string BossRoomId { get; }
        public DungeonFloorGeometryPlan Geometry { get; }

        public DungeonRoomPlan RoomById(string roomId)
        {
            if (string.IsNullOrEmpty(roomId) || !_roomsById.TryGetValue(roomId, out DungeonRoomPlan room))
            {
                throw new ArgumentException("The requested room does not belong to this dungeon plan.", nameof(roomId));
            }

            return room;
        }

        public DungeonConnectionPlan ConnectionById(string connectionId)
        {
            if (string.IsNullOrEmpty(connectionId)
                || !_connectionsById.TryGetValue(connectionId, out DungeonConnectionPlan connection))
            {
                throw new ArgumentException(
                    "The requested connection does not belong to this dungeon plan.",
                    nameof(connectionId));
            }

            return connection;
        }

        public IReadOnlyList<DungeonConnectionPlan> ConnectionsForRoom(string roomId)
        {
            RoomById(roomId);
            return _connections.Where(connection =>
                    string.Equals(connection.FirstRoomId, roomId, StringComparison.Ordinal)
                    || string.Equals(connection.SecondRoomId, roomId, StringComparison.Ordinal))
                .ToArray();
        }

        public IEnumerable<string> NeighbourRoomIds(string roomId) =>
            ConnectionsForRoom(roomId).Select(connection => connection.OtherRoomId(roomId));

        public bool AreConnected(string firstRoomId, string secondRoomId) =>
            ConnectionsForRoom(firstRoomId).Any(connection =>
                string.Equals(connection.OtherRoomId(firstRoomId), secondRoomId, StringComparison.Ordinal));

        public int GetShortestGraphDistance(string fromRoomId, string toRoomId)
        {
            if (!_roomsById.ContainsKey(fromRoomId) || !_roomsById.ContainsKey(toRoomId))
            {
                throw new ArgumentException("Both rooms must belong to this dungeon plan.");
            }

            var visited = new HashSet<string> { fromRoomId };
            var queue = new Queue<Tuple<string, int>>();
            queue.Enqueue(Tuple.Create(fromRoomId, 0));
            while (queue.Count > 0)
            {
                Tuple<string, int> entry = queue.Dequeue();
                if (entry.Item1 == toRoomId)
                {
                    return entry.Item2;
                }

                foreach (string neighbourId in NeighbourRoomIds(entry.Item1))
                {
                    if (visited.Add(neighbourId))
                    {
                        queue.Enqueue(Tuple.Create(neighbourId, entry.Item2 + 1));
                    }
                }
            }

            return -1;
        }

        public bool IsFullyReachableFromStart() =>
            _rooms.All(room => GetShortestGraphDistance(StartRoomId, room.Id) >= 0);

        public bool HasOnlySymmetricCardinalExits()
        {
            foreach (DungeonRoomPlan room in _rooms)
            {
                foreach (KeyValuePair<CardinalDirection, string> exit in room.Exits)
                {
                    if (!_roomsById.TryGetValue(exit.Value, out DungeonRoomPlan neighbour)
                        || !neighbour.Exits.TryGetValue(DungeonDirection.Opposite(exit.Key), out string returnId)
                        || !string.Equals(returnId, room.Id, StringComparison.Ordinal)
                        || !DungeonDirection.Offset(room.Position, exit.Key).Equals(neighbour.Position))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public bool HasConsistentConnectionIdentity()
        {
            if (_connections.Select(connection => connection.Id).Distinct(StringComparer.Ordinal).Count()
                != _connections.Count)
            {
                return false;
            }

            string[] doorIds = _connections.SelectMany(connection =>
                new[] { connection.FirstDoorId, connection.SecondDoorId }).ToArray();
            if (doorIds.Distinct(StringComparer.Ordinal).Count() != doorIds.Length)
            {
                return false;
            }

            foreach (DungeonConnectionPlan connection in _connections)
            {
                if (!_roomsById.TryGetValue(connection.FirstRoomId, out DungeonRoomPlan first)
                    || !_roomsById.TryGetValue(connection.SecondRoomId, out DungeonRoomPlan second)
                    || !HasEndpoint(first, connection.Id, connection.FirstDoorId, connection.SecondRoomId)
                    || !HasEndpoint(second, connection.Id, connection.SecondDoorId, connection.FirstRoomId))
                {
                    return false;
                }
            }

            return _rooms.SelectMany(room => room.Connections).Count() == _connections.Count * 2;
        }

        public string ToSnapshot()
        {
            var builder = new StringBuilder();
            foreach (DungeonRoomPlan room in _rooms.OrderBy(room => room.Id, StringComparer.Ordinal))
            {
                builder.Append(room.Id).Append('|').Append((int)room.Kind).Append('|')
                    .Append(room.Position).Append('|').Append(room.TemplateId);
                foreach (KeyValuePair<CardinalDirection, string> exit in room.Exits.OrderBy(exit => exit.Key))
                {
                    builder.Append('|').Append((int)exit.Key).Append(':').Append(exit.Value);
                }

                DungeonRoomGeometryPlan geometry = Geometry.RoomById(room.Id);
                builder.Append("|B:").Append(geometry.Bounds)
                    .Append("|C:").Append(geometry.CenterAnchor);
                foreach (DungeonDoorGeometryPlan door in geometry.Doors.OrderBy(value => value.DoorId, StringComparer.Ordinal))
                {
                    builder.Append("|D:").Append(door.DoorId).Append(':')
                        .Append(door.ConnectionId).Append(':')
                        .Append((int)door.Direction).Append(':').Append(door.Socket);
                }

                foreach (DungeonCellRect wall in geometry.InteriorWalls.OrderBy(rect => rect.XMin).ThenBy(rect => rect.YMin))
                {
                    builder.Append("|W:").Append(wall);
                }

                foreach (DungeonCellRect pit in geometry.Pits.OrderBy(rect => rect.XMin).ThenBy(rect => rect.YMin))
                {
                    builder.Append("|P:").Append(pit);
                }

                builder.AppendLine();
            }

            foreach (DungeonConnectionPlan connection in _connections.OrderBy(value => value.Id, StringComparer.Ordinal))
            {
                builder.Append("CONNECTION|").Append(connection.Id).Append('|')
                    .Append(connection.FirstRoomId).Append('|').Append(connection.FirstDoorId).Append('|')
                    .Append(connection.SecondRoomId).Append('|').Append(connection.SecondDoorId).AppendLine();
            }

            foreach (DungeonCorridorPlan corridor in Geometry.Corridors
                         .OrderBy(value => value.FirstRoomId, StringComparer.Ordinal)
                         .ThenBy(value => value.SecondRoomId, StringComparer.Ordinal))
            {
                builder.Append("EDGE|").Append(corridor.ConnectionId).Append('|')
                    .Append(corridor.FirstDoorId).Append('|').Append(corridor.SecondDoorId).Append('|')
                    .Append(corridor.FirstRoomId).Append('|')
                    .Append(corridor.SecondRoomId).Append('|')
                    .Append((int)corridor.DirectionFromFirst).Append('|')
                    .AppendJoin(';', corridor.FloorCells).AppendLine();
            }

            return builder.ToString();
        }

        private static bool HasEndpoint(
            DungeonRoomPlan room,
            string connectionId,
            string doorId,
            string neighbourRoomId) =>
            room.Connections.Any(endpoint =>
                string.Equals(endpoint.ConnectionId, connectionId, StringComparison.Ordinal)
                && string.Equals(endpoint.DoorId, doorId, StringComparison.Ordinal)
                && string.Equals(endpoint.NeighbourRoomId, neighbourRoomId, StringComparison.Ordinal));

        private static IEnumerable<DungeonConnectionPlan> InferConnections(IEnumerable<DungeonRoomPlan> rooms)
        {
            if (rooms == null)
            {
                throw new ArgumentNullException(nameof(rooms));
            }

            var endpoints = new Dictionary<string, List<Tuple<string, DungeonRoomConnectionRef>>>(StringComparer.Ordinal);
            foreach (DungeonRoomPlan room in rooms)
            {
                foreach (DungeonRoomConnectionRef endpoint in room.Connections)
                {
                    if (!endpoints.TryGetValue(
                            endpoint.ConnectionId,
                            out List<Tuple<string, DungeonRoomConnectionRef>> group))
                    {
                        group = new List<Tuple<string, DungeonRoomConnectionRef>>();
                        endpoints.Add(endpoint.ConnectionId, group);
                    }

                    group.Add(Tuple.Create(room.Id, endpoint));
                }
            }

            foreach (KeyValuePair<string, List<Tuple<string, DungeonRoomConnectionRef>>> group in endpoints)
            {
                if (group.Value.Count != 2)
                {
                    continue;
                }

                Tuple<string, DungeonRoomConnectionRef> first = group.Value[0];
                Tuple<string, DungeonRoomConnectionRef> second = group.Value[1];
                yield return new DungeonConnectionPlan(
                    group.Key,
                    first.Item1,
                    first.Item2.DoorId,
                    second.Item1,
                    second.Item2.DoorId);
            }
        }
    }

    public static class DungeonPlanValidator
    {
        public static bool TryValidate(DungeonFloorPlan plan, out string error)
        {
            if (plan == null)
            {
                error = "Dungeon plan is null.";
                return false;
            }

            int branchCombatCount = plan.Rooms.Count - 9;
            if (plan.Rooms.Count < 15
                || plan.Rooms.Count > 20
                || plan.Rooms.Count(room => room.Kind == DungeonRoomKind.Start) != 1
                || plan.Rooms.Count(room => room.Kind == DungeonRoomKind.DirectCombat) != 6
                || plan.Rooms.Count(room => room.Kind == DungeonRoomKind.BranchCombat) != branchCombatCount
                || plan.Rooms.Count(room => room.Kind == DungeonRoomKind.SafeChest) != 1
                || plan.Rooms.Count(room => room.Kind == DungeonRoomKind.Boss) != 1)
            {
                error = "Dungeon room-role counts do not match the floor contract.";
                return false;
            }

            if (!plan.IsFullyReachableFromStart()
                || !plan.HasOnlySymmetricCardinalExits()
                || !plan.HasConsistentConnectionIdentity())
            {
                error = "Dungeon graph is not fully reachable with consistent connection identity.";
                return false;
            }

            if (plan.GetShortestGraphDistance(plan.StartRoomId, plan.BossRoomId) != 7)
            {
                error = "Boss route must contain exactly six combat rooms.";
                return false;
            }

            return DungeonLayoutValidator.TryValidate(plan, out error);
        }
    }

    public sealed class DungeonPlanGenerator
    {
        public const int MaxCandidateAttempts = 32;
        private const int GridWidth = 5;
        private const int GridHeight = 4;
        private const int HorizontalStep = 22;
        private const int VerticalStep = 26;
        private const int DoorWidth = 4;

        private readonly IRandomProvider _random;
        private readonly int _seed;

        public DungeonPlanGenerator(IRandomProvider random)
            : this(random, 0)
        {
        }

        public DungeonPlanGenerator(IRandomProvider random, int seed)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _seed = seed;
        }

        public DungeonFloorPlan Generate()
        {
            string lastError = null;
            for (int candidateIndex = 0; candidateIndex < MaxCandidateAttempts; candidateIndex++)
            {
                try
                {
                    DungeonFloorPlan plan = GenerateCandidate();
                    if (DungeonPlanValidator.TryValidate(plan, out string error))
                    {
                        return plan;
                    }

                    lastError = error;
                }
                catch (InvalidOperationException exception)
                {
                    lastError = exception.Message;
                }
            }

            throw new InvalidOperationException(
                $"Dungeon generation exhausted {MaxCandidateAttempts} candidates. "
                + $"seed={_seed}; stage=layout; invariant={lastError ?? "unknown"}");
        }

        private DungeonFloorPlan GenerateCandidate()
        {
            List<CardinalDirection> directMoves = CreateShuffledDirectMoves();
            int targetRoomCount = _random.Range(15, 21);
            var rooms = new List<DungeonRoomPlan>(targetRoomCount);
            var connections = new List<DungeonConnectionPlan>(targetRoomCount - 1);
            var occupied = new Dictionary<DungeonGridPosition, DungeonRoomPlan>();

            DungeonGridPosition current = new DungeonGridPosition(0, 0);
            DungeonRoomPlan start = CreateRoom("Start", DungeonRoomKind.Start, current);
            rooms.Add(start);
            occupied.Add(current, start);
            DungeonRoomPlan previous = start;
            for (int i = 0; i < directMoves.Count; i++)
            {
                current = DungeonDirection.Offset(current, directMoves[i]);
                bool boss = i == directMoves.Count - 1;
                DungeonRoomPlan room = CreateRoom(
                    boss ? "Boss" : $"C{i + 1}",
                    boss ? DungeonRoomKind.Boss : DungeonRoomKind.DirectCombat,
                    current);
                rooms.Add(room);
                occupied.Add(current, room);
                Connect(previous, room, connections);
                previous = room;
            }

            int optionalRoomCount = targetRoomCount - 8;
            int chestIndex = _random.Range(0, optionalRoomCount);
            int branchNumber = 1;
            for (int i = 0; i < optionalRoomCount; i++)
            {
                List<Tuple<DungeonGridPosition, DungeonRoomPlan>> candidates = CollectOptionalCandidates(occupied);
                if (candidates.Count == 0)
                {
                    throw new InvalidOperationException("no-optional-placement");
                }

                Tuple<DungeonGridPosition, DungeonRoomPlan> selected = candidates[_random.Range(0, candidates.Count)];
                bool chest = i == chestIndex;
                DungeonRoomPlan room = CreateRoom(
                    chest ? "Chest" : $"Branch{branchNumber++}",
                    chest ? DungeonRoomKind.SafeChest : DungeonRoomKind.BranchCombat,
                    selected.Item1);
                rooms.Add(room);
                occupied.Add(selected.Item1, room);
                Connect(selected.Item2, room, connections);
            }

            DungeonFloorGeometryPlan geometry = CreateGeometry(rooms, connections);
            return new DungeonFloorPlan(rooms, connections, "Start", "Boss", geometry);
        }

        private List<CardinalDirection> CreateShuffledDirectMoves()
        {
            var moves = new List<CardinalDirection>
            {
                CardinalDirection.East, CardinalDirection.East,
                CardinalDirection.East, CardinalDirection.East,
                CardinalDirection.North, CardinalDirection.North, CardinalDirection.North
            };
            for (int i = moves.Count - 1; i > 0; i--)
            {
                int swapIndex = _random.Range(0, i + 1);
                CardinalDirection value = moves[i];
                moves[i] = moves[swapIndex];
                moves[swapIndex] = value;
            }

            return moves;
        }

        private static List<Tuple<DungeonGridPosition, DungeonRoomPlan>> CollectOptionalCandidates(
            IReadOnlyDictionary<DungeonGridPosition, DungeonRoomPlan> occupied)
        {
            var candidates = new List<Tuple<DungeonGridPosition, DungeonRoomPlan>>();
            var seen = new HashSet<DungeonGridPosition>();
            foreach (DungeonRoomPlan parent in occupied.Values.OrderBy(room => room.Id, StringComparer.Ordinal))
            {
                if (parent.Kind == DungeonRoomKind.Boss)
                {
                    continue;
                }

                foreach (CardinalDirection direction in Enum.GetValues(typeof(CardinalDirection)))
                {
                    DungeonGridPosition position = DungeonDirection.Offset(parent.Position, direction);
                    if (position.X < 0 || position.X >= GridWidth || position.Y < 0 || position.Y >= GridHeight
                        || occupied.ContainsKey(position) || !seen.Add(position))
                    {
                        continue;
                    }

                    candidates.Add(Tuple.Create(position, parent));
                }
            }

            return candidates;
        }

        private DungeonFloorGeometryPlan CreateGeometry(
            IReadOnlyList<DungeonRoomPlan> rooms,
            IReadOnlyList<DungeonConnectionPlan> connections)
        {
            var boundsByRoom = new Dictionary<string, DungeonCellRect>(StringComparer.Ordinal);
            foreach (DungeonRoomPlan room in rooms)
            {
                bool cornerAnchor = room.Kind == DungeonRoomKind.Start || room.Kind == DungeonRoomKind.Boss;
                int width = cornerAnchor ? 18 : 14 + _random.Range(0, 3) * 2;
                int height = cornerAnchor ? 16 : 12 + _random.Range(0, 3) * 2;
                int centerX = room.Position.X * HorizontalStep;
                int centerY = room.Position.Y * VerticalStep;
                boundsByRoom.Add(room.Id, new DungeonCellRect(centerX - width / 2, centerY - height / 2, width, height));
            }

            var corridorPlans = new List<DungeonCorridorPlan>();
            foreach (DungeonConnectionPlan connection in connections.OrderBy(value => value.Id, StringComparer.Ordinal))
            {
                DungeonRoomPlan firstRoom = rooms.First(room => room.Id == connection.FirstRoomId);
                DungeonRoomPlan secondRoom = rooms.First(room => room.Id == connection.SecondRoomId);
                CardinalDirection direction = GetDirection(firstRoom.Position, secondRoom.Position);
                DungeonCellRect first = boundsByRoom[firstRoom.Id];
                DungeonCellRect second = boundsByRoom[secondRoom.Id];
                corridorPlans.Add(new DungeonCorridorPlan(
                    connection.Id,
                    connection.FirstRoomId,
                    connection.FirstDoorId,
                    connection.SecondRoomId,
                    connection.SecondDoorId,
                    direction,
                    CreateCorridorCells(first, second, direction)));
            }

            var geometryRooms = new List<DungeonRoomGeometryPlan>(rooms.Count);
            foreach (DungeonRoomPlan room in rooms)
            {
                DungeonCellRect bounds = boundsByRoom[room.Id];
                var doorPlans = room.Connections.Select(endpoint =>
                {
                    DungeonRoomPlan neighbour = rooms.First(candidate => candidate.Id == endpoint.NeighbourRoomId);
                    CardinalDirection direction = GetDirection(room.Position, neighbour.Position);
                    return new DungeonDoorGeometryPlan(
                        endpoint.DoorId,
                        endpoint.ConnectionId,
                        direction,
                        CreateDoorSocket(bounds, direction));
                }).ToArray();
                Dictionary<CardinalDirection, DungeonCellRect> doors = doorPlans.ToDictionary(
                    door => door.Direction,
                    door => door.Socket);
                DungeonCell center = bounds.Center;
                var initialAnchors = new List<DungeonCell>
                {
                    center.Offset(-3, 2), center.Offset(3, 2),
                    center.Offset(-3, -2), center.Offset(3, -2)
                };
                var reinforcementAnchors = new List<DungeonCell>
                {
                    center.Offset(-4, 0), center.Offset(4, 0), center.Offset(0, 3)
                };
                var reserved = BuildReservedCells(bounds, doors.Values, center, initialAnchors, reinforcementAnchors);
                CreateObstacles(room.Kind, bounds, reserved, out List<DungeonCellRect> walls, out List<DungeonCellRect> pits);
                geometryRooms.Add(new DungeonRoomGeometryPlan(
                    room.Id,
                    bounds,
                    doorPlans,
                    walls,
                    pits,
                    center,
                    initialAnchors,
                    reinforcementAnchors,
                    room.Kind == DungeonRoomKind.SafeChest ? center : (DungeonCell?)null));
            }

            return new DungeonFloorGeometryPlan(geometryRooms, corridorPlans);
        }

        private void CreateObstacles(
            DungeonRoomKind kind,
            DungeonCellRect bounds,
            HashSet<DungeonCell> reserved,
            out List<DungeonCellRect> walls,
            out List<DungeonCellRect> pits)
        {
            walls = new List<DungeonCellRect>();
            pits = new List<DungeonCellRect>();
            if (kind == DungeonRoomKind.Start || kind == DungeonRoomKind.SafeChest || kind == DungeonRoomKind.Boss)
            {
                return;
            }

            int obstacleCount = 1 + _random.Range(0, 2);
            var occupied = new HashSet<DungeonCell>(reserved);
            for (int obstacle = 0; obstacle < obstacleCount; obstacle++)
            {
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    int width = _random.Range(0, 2) == 0 ? 2 : 3;
                    int height = 2;
                    int x = _random.Range(bounds.XMin + 2, bounds.XMax - width - 1);
                    int y = _random.Range(bounds.YMin + 2, bounds.YMax - height - 1);
                    var rect = new DungeonCellRect(x, y, width, height);
                    if (rect.Cells.Any(occupied.Contains))
                    {
                        continue;
                    }

                    bool pit = _random.Range(0, 2) == 0;
                    (pit ? pits : walls).Add(rect);
                    foreach (DungeonCell cell in rect.Cells)
                    {
                        occupied.Add(cell);
                    }
                    break;
                }
            }
        }

        private static HashSet<DungeonCell> BuildReservedCells(
            DungeonCellRect bounds,
            IEnumerable<DungeonCellRect> doors,
            DungeonCell center,
            IEnumerable<DungeonCell> initialAnchors,
            IEnumerable<DungeonCell> reinforcementAnchors)
        {
            var reserved = new HashSet<DungeonCell> { center };
            foreach (DungeonCell anchor in initialAnchors.Concat(reinforcementAnchors))
            {
                ReserveFootprint(reserved, anchor);
            }

            foreach (DungeonCellRect door in doors)
            {
                DungeonCell cursor = door.Center;
                while (!cursor.Equals(center))
                {
                    ReserveFootprint(reserved, cursor);
                    if (cursor.X != center.X)
                    {
                        cursor = cursor.Offset(Math.Sign(center.X - cursor.X), 0);
                    }
                    else if (cursor.Y != center.Y)
                    {
                        cursor = cursor.Offset(0, Math.Sign(center.Y - cursor.Y));
                    }

                    if (!bounds.Contains(cursor))
                    {
                        break;
                    }
                }
            }

            return reserved;
        }

        private static void ReserveFootprint(ISet<DungeonCell> reserved, DungeonCell cell)
        {
            reserved.Add(cell);
            reserved.Add(cell.Offset(1, 0));
            reserved.Add(cell.Offset(-1, 0));
            reserved.Add(cell.Offset(0, 1));
            reserved.Add(cell.Offset(0, -1));
        }

        private DungeonRoomPlan CreateRoom(string id, DungeonRoomKind kind, DungeonGridPosition position)
        {
            return new DungeonRoomPlan(id, kind, position, $"shell-{_random.Range(0, 3)}");
        }

        private static void Connect(
            DungeonRoomPlan first,
            DungeonRoomPlan second,
            ICollection<DungeonConnectionPlan> connections)
        {
            CardinalDirection direction = GetDirection(first.Position, second.Position);
            first.Connect(direction, second.Id);
            second.Connect(DungeonDirection.Opposite(direction), first.Id);
            string connectionId = $"connection-{connections.Count:D2}";
            string firstDoorId = $"{connectionId}:first";
            string secondDoorId = $"{connectionId}:second";
            connections.Add(new DungeonConnectionPlan(
                connectionId,
                first.Id,
                firstDoorId,
                second.Id,
                secondDoorId));
            first.AttachConnection(new DungeonRoomConnectionRef(connectionId, firstDoorId, second.Id));
            second.AttachConnection(new DungeonRoomConnectionRef(connectionId, secondDoorId, first.Id));
        }

        private static CardinalDirection GetDirection(DungeonGridPosition from, DungeonGridPosition to)
        {
            foreach (CardinalDirection direction in Enum.GetValues(typeof(CardinalDirection)))
            {
                if (DungeonDirection.Offset(from, direction).Equals(to))
                {
                    return direction;
                }
            }

            throw new ArgumentException("Dungeon rooms must be cardinal neighbours.");
        }

        private static DungeonCellRect CreateDoorSocket(DungeonCellRect bounds, CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.North:
                    return new DungeonCellRect(bounds.Center.X - DoorWidth / 2, bounds.YMax - 1, DoorWidth, 1);
                case CardinalDirection.East:
                    return new DungeonCellRect(bounds.XMax - 1, bounds.Center.Y - DoorWidth / 2, 1, DoorWidth);
                case CardinalDirection.South:
                    return new DungeonCellRect(bounds.Center.X - DoorWidth / 2, bounds.YMin, DoorWidth, 1);
                case CardinalDirection.West:
                    return new DungeonCellRect(bounds.XMin, bounds.Center.Y - DoorWidth / 2, 1, DoorWidth);
                default:
                    throw new ArgumentOutOfRangeException(nameof(direction));
            }
        }

        private static IEnumerable<DungeonCell> CreateCorridorCells(
            DungeonCellRect first,
            DungeonCellRect second,
            CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.East:
                    return new DungeonCellRect(
                        first.XMax,
                        first.Center.Y - DoorWidth / 2,
                        second.XMin - first.XMax,
                        DoorWidth).Cells;
                case CardinalDirection.West:
                    return new DungeonCellRect(
                        second.XMax,
                        first.Center.Y - DoorWidth / 2,
                        first.XMin - second.XMax,
                        DoorWidth).Cells;
                case CardinalDirection.North:
                    return new DungeonCellRect(
                        first.Center.X - DoorWidth / 2,
                        first.YMax,
                        DoorWidth,
                        second.YMin - first.YMax).Cells;
                case CardinalDirection.South:
                    return new DungeonCellRect(
                        first.Center.X - DoorWidth / 2,
                        second.YMax,
                        DoorWidth,
                        first.YMin - second.YMax).Cells;
                default:
                    throw new ArgumentOutOfRangeException(nameof(direction));
            }
        }
    }

    public static class ProceduralFloorPacing
    {
        public static int CardCountAfterSelections(int startingCards, int cardSelections)
        {
            if (startingCards < 0 || cardSelections < 0)
            {
                throw new ArgumentOutOfRangeException();
            }

            return startingCards + cardSelections;
        }

        public static int CardCountAfterRewards(
            int startingCards,
            int cardSelections,
            int gunSelections,
            int skippedRewards)
        {
            if (gunSelections < 0 || skippedRewards < 0)
            {
                throw new ArgumentOutOfRangeException();
            }

            return CardCountAfterSelections(startingCards, cardSelections);
        }

        public static int RequiredOptionalCardSelections(
            int startingCards,
            int targetCards,
            int directCardSelections)
        {
            if (targetCards < startingCards || directCardSelections < 0)
            {
                throw new ArgumentOutOfRangeException();
            }

            return Math.Max(0, targetCards - CardCountAfterSelections(startingCards, directCardSelections));
        }
    }
}
