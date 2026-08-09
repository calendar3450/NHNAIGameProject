using System;
using System.Collections.Generic;
using System.Diagnostics;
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

    public enum DungeonGenerationSource
    {
        Primary = 0,
        SafeFallback = 1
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
        public NormalEnemyEncounterBand EncounterBand { get; private set; }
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

        internal void AssignEncounterBand(NormalEnemyEncounterBand band)
        {
            if (Kind != DungeonRoomKind.DirectCombat && Kind != DungeonRoomKind.BranchCombat)
            {
                throw new InvalidOperationException($"Room {Id} is not a normal combat room.");
            }

            if (EncounterBand != NormalEnemyEncounterBand.None)
            {
                throw new InvalidOperationException($"Room {Id} already has an encounter band.");
            }

            EncounterBand = band;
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
            : this(rooms, connections, startRoomId, bossRoomId, geometry, 0)
        {
        }

        internal DungeonFloorPlan(
            IEnumerable<DungeonRoomPlan> rooms,
            IEnumerable<DungeonConnectionPlan> connections,
            string startRoomId,
            string bossRoomId,
            DungeonFloorGeometryPlan geometry,
            int generationSeed)
            : this(
                rooms,
                connections,
                startRoomId,
                bossRoomId,
                geometry,
                generationSeed,
                generationSeed)
        {
        }

        internal DungeonFloorPlan(
            IEnumerable<DungeonRoomPlan> rooms,
            IEnumerable<DungeonConnectionPlan> connections,
            string startRoomId,
            string bossRoomId,
            DungeonFloorGeometryPlan geometry,
            int generationSeed,
            int structuralVariantSeed)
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
            GenerationSeed = generationSeed;
            StructuralVariantSeed = structuralVariantSeed;
        }

        public IReadOnlyList<DungeonRoomPlan> Rooms => _rooms;
        public IReadOnlyList<DungeonConnectionPlan> Connections => _connections;
        public string StartRoomId { get; }
        public string BossRoomId { get; }
        public DungeonFloorGeometryPlan Geometry { get; }
        public int GenerationSeed { get; }
        public int StructuralVariantSeed { get; }
        public DungeonGenerationSource GenerationSource { get; private set; }

        internal void MarkAsSafeFallback()
        {
            GenerationSource = DungeonGenerationSource.SafeFallback;
        }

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
            builder.Append("SOURCE|").Append((int)GenerationSource).AppendLine();
            builder.Append("SEED|").Append(GenerationSeed).AppendLine();
            builder.Append("STRUCTURE|").Append(StructuralVariantSeed).AppendLine();
            foreach (DungeonRoomPlan room in _rooms.OrderBy(room => room.Id, StringComparer.Ordinal))
            {
                builder.Append(room.Id).Append('|').Append((int)room.Kind).Append('|')
                    .Append(room.Position).Append('|').Append(room.TemplateId)
                    .Append("|T:").Append((int)room.EncounterBand);
                foreach (KeyValuePair<CardinalDirection, string> exit in room.Exits.OrderBy(exit => exit.Key))
                {
                    builder.Append('|').Append((int)exit.Key).Append(':').Append(exit.Value);
                }

                DungeonRoomGeometryPlan geometry = Geometry.RoomById(room.Id);
                builder.Append("|B:").Append(geometry.Bounds)
                    .Append("|S:").Append((int)geometry.ShapeKind)
                    .Append("|C:").Append(geometry.CenterAnchor)
                    .Append("|F:").AppendJoin(';', geometry.BaseFloorCells.OrderBy(cell => cell));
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
        public static bool TryValidate(DungeonFloorPlan plan, out string error) =>
            TryValidate(plan, NormalEnemyEncounterTuning.CreateDefault(), null, out error);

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

            DungeonRoomPlan[] combatRooms = plan.Rooms.Where(room =>
                room.Kind == DungeonRoomKind.DirectCombat
                || room.Kind == DungeonRoomKind.BranchCombat).ToArray();
            try
            {
                DungeonDistanceBandResult expected = DungeonDistanceBandPolicy.Assign(combatRooms.Select(room =>
                    new DungeonDistanceRoom(
                        room.Id,
                        plan.GetShortestGraphDistance(plan.StartRoomId, room.Id))));
                if (combatRooms.Any(room => room.EncounterBand != expected.BandByRoomId[room.Id])
                    || plan.Rooms.Except(combatRooms).Any(room =>
                        room.EncounterBand != NormalEnemyEncounterBand.None))
                {
                    error = "Dungeon encounter bands do not match graph-distance quantiles.";
                    return false;
                }
            }
            catch (InvalidOperationException exception)
            {
                error = exception.Message;
                return false;
            }

            return DungeonLayoutValidator.TryValidate(
                plan,
                encounterTuning,
                enemyProfiles,
                out error);
        }
    }

    public sealed class DungeonPlanGenerator
    {
        public const int MaxCandidateAttempts = 16;
        private const int CorridorRouteAttemptBudget = 256;
        private const int GridWidth = 5;
        private const int GridHeight = 4;
        private const int HorizontalStep = 42;
        private const int VerticalStep = 39;

        private readonly IRandomProvider _random;
        private readonly int _seed;
        private readonly int _encounterSeed;
        private readonly DungeonGenerationSettings _settings;
        private readonly DungeonSafeLayoutProvider _safeLayoutProvider;
        private readonly NormalEnemyEncounterTuning _encounterTuning;
        private readonly IReadOnlyList<EnemyCompositionProfile> _enemyProfiles;

        public DungeonPlanGenerator(IRandomProvider random)
            : this(random, 0, new DungeonGenerationSettings(), new DungeonSafeLayoutProvider())
        {
        }

        public DungeonPlanGenerator(IRandomProvider random, int seed)
            : this(random, seed, new DungeonGenerationSettings(), new DungeonSafeLayoutProvider())
        {
        }

        public DungeonPlanGenerator(
            IRandomProvider random,
            int seed,
            DungeonGenerationSettings settings,
            DungeonSafeLayoutProvider safeLayoutProvider)
            : this(
                random,
                seed,
                settings,
                safeLayoutProvider,
                NormalEnemyEncounterTuning.CreateDefault(),
                null,
                seed)
        {
        }

        public DungeonPlanGenerator(
            IRandomProvider random,
            int seed,
            DungeonGenerationSettings settings,
            DungeonSafeLayoutProvider safeLayoutProvider,
            NormalEnemyEncounterTuning encounterTuning,
            IReadOnlyList<EnemyCompositionProfile> enemyProfiles)
            : this(random, seed, settings, safeLayoutProvider, encounterTuning, enemyProfiles, seed)
        {
        }

        public DungeonPlanGenerator(
            IRandomProvider random,
            int structuralSeed,
            DungeonGenerationSettings settings,
            DungeonSafeLayoutProvider safeLayoutProvider,
            NormalEnemyEncounterTuning encounterTuning,
            IReadOnlyList<EnemyCompositionProfile> enemyProfiles,
            int encounterSeed)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _seed = structuralSeed;
            _encounterSeed = encounterSeed;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _safeLayoutProvider = safeLayoutProvider;
            _encounterTuning = encounterTuning ?? throw new ArgumentNullException(nameof(encounterTuning));
            _enemyProfiles = enemyProfiles == null
                ? null
                : Array.AsReadOnly(enemyProfiles.ToArray());
        }

        public int LastAttemptCount { get; private set; }
        public bool UsedFallback { get; private set; }
        public string LastFailure { get; private set; }
        public double LastElapsedMilliseconds { get; private set; }

        public DungeonFloorPlan Generate()
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                string lastError = null;
                LastAttemptCount = 0;
                UsedFallback = false;
                LastFailure = null;
                for (int candidateIndex = 0; candidateIndex < _settings.PrimaryAttemptBudget; candidateIndex++)
                {
                    LastAttemptCount++;
                    try
                    {
                        DungeonFloorPlan plan = GenerateCandidate();
                        if (DungeonPlanValidator.TryValidate(
                                plan,
                                _encounterTuning,
                                _enemyProfiles,
                                out string error))
                        {
                            return plan;
                        }

                        lastError = $"stage=validation; attempt={candidateIndex + 1}; invariant={error}";
                    }
                    catch (InvalidOperationException exception)
                    {
                        lastError = $"stage=candidate; attempt={candidateIndex + 1}; invariant={exception.Message}";
                    }
                }

                LastFailure = lastError;
                if (_safeLayoutProvider != null)
                {
                    UsedFallback = true;
                    return _safeLayoutProvider.Create(
                        _encounterSeed,
                        _encounterTuning,
                        _enemyProfiles);
                }

                throw new InvalidOperationException(
                    $"Dungeon generation exhausted {_settings.PrimaryAttemptBudget} candidates. "
                    + $"seed={_seed}; stage=layout; invariant={lastError ?? "unknown"}");
            }
            finally
            {
                stopwatch.Stop();
                LastElapsedMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
            }
        }

        internal DungeonFloorPlan GenerateValidatedSingleCandidate()
        {
            DungeonFloorPlan plan = GenerateCandidate();
            if (!DungeonPlanValidator.TryValidate(
                    plan,
                    _encounterTuning,
                    _enemyProfiles,
                    out string error))
            {
                throw new InvalidOperationException(error);
            }

            return plan;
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

            TryAddSameWallConnection(rooms, occupied, connections);

            DungeonFloorGeometryPlan geometry = CreateGeometry(rooms, connections);
            var plan = new DungeonFloorPlan(
                rooms,
                connections,
                "Start",
                "Boss",
                geometry,
                _encounterSeed,
                _seed);
            AssignEncounterBands(plan);
            return plan;
        }

        private static void AssignEncounterBands(DungeonFloorPlan plan)
        {
            DungeonRoomPlan[] combatRooms = plan.Rooms.Where(room =>
                room.Kind == DungeonRoomKind.DirectCombat
                || room.Kind == DungeonRoomKind.BranchCombat).ToArray();
            DungeonDistanceBandResult result = DungeonDistanceBandPolicy.Assign(combatRooms.Select(room =>
                new DungeonDistanceRoom(
                    room.Id,
                    plan.GetShortestGraphDistance(plan.StartRoomId, room.Id))));
            foreach (DungeonRoomPlan room in combatRooms)
            {
                room.AssignEncounterBand(result.BandByRoomId[room.Id]);
            }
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
            var shapeByRoom = new Dictionary<string, DungeonRoomShapeKind>(StringComparer.Ordinal);
            var floorByRoom = new Dictionary<string, HashSet<DungeonCell>>(StringComparer.Ordinal);
            int combatIndex = 0;
            foreach (DungeonRoomPlan room in rooms)
            {
                bool combat = room.Kind == DungeonRoomKind.DirectCombat
                    || room.Kind == DungeonRoomKind.BranchCombat;
                DungeonRoomShapeKind shapeKind = combat
                    ? (DungeonRoomShapeKind)(1 + combatIndex++ % 5)
                    : DungeonRoomShapeKind.Rectangle;
                int width;
                int height;
                if (combat)
                {
                    ChooseCompositeSize(shapeKind, out width, out height);
                }
                else
                {
                    width = room.Kind == DungeonRoomKind.Boss ? 40 : 24;
                    height = room.Kind == DungeonRoomKind.Boss ? 30 : 22;
                }
                int xMin = room.Position.X * HorizontalStep;
                int yMin = room.Position.Y * VerticalStep
                    + (room.Kind == DungeonRoomKind.Boss ? 4 : 0);
                var bounds = new DungeonCellRect(xMin, yMin, width, height);
                boundsByRoom.Add(room.Id, bounds);
                shapeByRoom.Add(room.Id, shapeKind);
                floorByRoom.Add(
                    room.Id,
                    new HashSet<DungeonCell>(DungeonRoomShapeGenerator.Generate(shapeKind, bounds)));
            }

            var corridorPlans = new List<DungeonCorridorPlan>();
            var acceptedCorridorCells = new HashSet<DungeonCell>();
            var roomFloorOwners = new Dictionary<DungeonCell, string>();
            foreach (KeyValuePair<string, HashSet<DungeonCell>> roomFloor in floorByRoom
                         .OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                AddRoomFloorOwners(roomFloorOwners, roomFloor.Key, roomFloor.Value);
            }

            var doorsByRoom = rooms.ToDictionary(
                room => room.Id,
                _ => new List<DungeonDoorGeometryPlan>(),
                StringComparer.Ordinal);
            int connectionIndex = 0;
            foreach (DungeonConnectionPlan connection in connections.OrderBy(value => value.Id, StringComparer.Ordinal))
            {
                DungeonRoomPlan firstRoom = rooms.First(room => room.Id == connection.FirstRoomId);
                DungeonRoomPlan secondRoom = rooms.First(room => room.Id == connection.SecondRoomId);
                CardinalDirection direction = GetSpatialDirection(firstRoom.Position, secondRoom.Position);
                DungeonCellRect first = boundsByRoom[firstRoom.Id];
                DungeonCellRect second = boundsByRoom[secondRoom.Id];
                int doorWidth = connectionIndex % 7 == 6 ? 4 : connectionIndex % 5 == 4 ? 2 : 3;
                int preferredOffset = connectionIndex % 3 - 1;
                FindValidCorridorRoute(
                    connection.Id,
                    firstRoom.Id,
                    floorByRoom[firstRoom.Id],
                    first,
                    doorsByRoom[firstRoom.Id],
                    secondRoom.Id,
                    floorByRoom[secondRoom.Id],
                    second,
                    doorsByRoom[secondRoom.Id],
                    roomFloorOwners,
                    acceptedCorridorCells,
                    direction,
                    doorWidth,
                    preferredOffset,
                    out DungeonCellRect firstSocket,
                    out DungeonCellRect secondSocket,
                    out HashSet<DungeonCell> corridorCells,
                    out int corridorLength);
                doorsByRoom[firstRoom.Id].Add(new DungeonDoorGeometryPlan(
                    connection.FirstDoorId,
                    connection.Id,
                    direction,
                    firstSocket));
                doorsByRoom[secondRoom.Id].Add(new DungeonDoorGeometryPlan(
                    connection.SecondDoorId,
                    connection.Id,
                    DungeonDirection.Opposite(direction),
                    secondSocket));
                corridorPlans.Add(new DungeonCorridorPlan(
                    connection.Id,
                    connection.FirstRoomId,
                    connection.FirstDoorId,
                    connection.SecondRoomId,
                    connection.SecondDoorId,
                    direction,
                    corridorCells,
                    doorWidth,
                    corridorLength));
                acceptedCorridorCells.UnionWith(corridorCells);
                connectionIndex++;
            }

            var geometryRooms = new List<DungeonRoomGeometryPlan>(rooms.Count);
            foreach (DungeonRoomPlan room in rooms)
            {
                DungeonCellRect bounds = boundsByRoom[room.Id];
                IReadOnlyCollection<DungeonCell> baseFloor = floorByRoom[room.Id];
                List<DungeonCell> anchors = SelectAnchors(
                    baseFloor,
                    bounds.Center,
                    8);
                DungeonCell center = anchors[0];
                List<DungeonCell> initialAnchors = anchors.Skip(1).Take(4).ToList();
                List<DungeonCell> reinforcementAnchors = anchors.Skip(5).Take(3).ToList();
                DungeonCell? bossExitAnchor = room.Kind == DungeonRoomKind.Boss
                    ? SelectBossExitAnchor(baseFloor, bounds.Center, anchors)
                    : (DungeonCell?)null;
                var reserved = BuildReservedCells(
                    baseFloor,
                    doorsByRoom[room.Id].Select(door => door.Socket),
                    center,
                    initialAnchors,
                    reinforcementAnchors);
                if (bossExitAnchor.HasValue)
                {
                    ReserveFootprint(reserved, bossExitAnchor.Value);
                }
                CreateObstacles(
                    room.Kind,
                    baseFloor,
                    bounds,
                    reserved,
                    out List<DungeonCellRect> walls,
                    out List<DungeonCellRect> pits);
                geometryRooms.Add(new DungeonRoomGeometryPlan(
                    room.Id,
                    bounds,
                    shapeByRoom[room.Id],
                    baseFloor,
                    doorsByRoom[room.Id],
                    walls,
                    pits,
                    center,
                    initialAnchors,
                    reinforcementAnchors,
                    room.Kind == DungeonRoomKind.SafeChest ? center : (DungeonCell?)null,
                    bossExitAnchor,
                    reserved));
            }

            return new DungeonFloorGeometryPlan(geometryRooms, corridorPlans);
        }

        private void ChooseCompositeSize(
            DungeonRoomShapeKind shapeKind,
            out int width,
            out int height)
        {
            switch (shapeKind)
            {
                case DungeonRoomShapeKind.Bent:
                    width = 34 + _random.Range(0, 3) * 2;
                    height = 30 + _random.Range(0, 3) * 2;
                    return;
                case DungeonRoomShapeKind.Stepped:
                    width = 36 + _random.Range(0, 2) * 2;
                    height = 32 + _random.Range(0, 2) * 2;
                    return;
                case DungeonRoomShapeKind.NarrowNeck:
                    width = 34 + _random.Range(0, 3) * 2;
                    height = 30 + _random.Range(0, 2) * 2;
                    return;
                case DungeonRoomShapeKind.CShaped:
                    width = 36 + _random.Range(0, 3) * 2;
                    height = 34;
                    return;
                case DungeonRoomShapeKind.AsymmetricFourRegion:
                    width = 38 + _random.Range(0, 2) * 2;
                    height = 34;
                    return;
                default:
                    throw new ArgumentOutOfRangeException(nameof(shapeKind));
            }
        }

        private static void FindValidCorridorRoute(
            string connectionId,
            string firstRoomId,
            ISet<DungeonCell> firstFloor,
            DungeonCellRect firstBounds,
            IReadOnlyCollection<DungeonDoorGeometryPlan> firstExistingDoors,
            string secondRoomId,
            ISet<DungeonCell> secondFloor,
            DungeonCellRect secondBounds,
            IReadOnlyCollection<DungeonDoorGeometryPlan> secondExistingDoors,
            Dictionary<DungeonCell, string> roomFloorOwners,
            ISet<DungeonCell> acceptedCorridorCells,
            CardinalDirection direction,
            int width,
            int preferredOffset,
            out DungeonCellRect firstSocket,
            out DungeonCellRect secondSocket,
            out HashSet<DungeonCell> corridorCells,
            out int corridorLength)
        {
            bool horizontal = direction == CardinalDirection.East || direction == CardinalDirection.West;
            int preferred = horizontal
                ? (firstBounds.Center.Y + secondBounds.Center.Y) / 2 - width / 2 + preferredOffset
                : (firstBounds.Center.X + secondBounds.Center.X) / 2 - width / 2 + preferredOffset;
            List<DungeonCellRect> firstCandidates = FindSocketCandidates(
                firstFloor,
                firstBounds,
                direction,
                width,
                firstExistingDoors);
            List<DungeonCellRect> secondCandidates = FindSocketCandidates(
                secondFloor,
                secondBounds,
                DungeonDirection.Opposite(direction),
                width,
                secondExistingDoors);
            var pairs = firstCandidates
                .SelectMany(first => secondCandidates.Select(second => new { First = first, Second = second }))
                .OrderBy(value => horizontal
                    ? Math.Abs(value.First.Center.Y - value.Second.Center.Y)
                    : Math.Abs(value.First.Center.X - value.Second.Center.X))
                .ThenBy(value => horizontal
                    ? Math.Abs(value.First.YMin - preferred) + Math.Abs(value.Second.YMin - preferred)
                    : Math.Abs(value.First.XMin - preferred) + Math.Abs(value.Second.XMin - preferred))
                .ThenBy(value => value.First.XMin)
                .ThenBy(value => value.First.YMin)
                .ThenBy(value => value.Second.XMin)
                .ThenBy(value => value.Second.YMin);
            int routeAttempts = 0;
            foreach (var pair in pairs)
            {
                if (routeAttempts >= CorridorRouteAttemptBudget)
                {
                    break;
                }

                int candidateLength = CalculateCorridorLength(pair.First, pair.Second, direction);
                foreach (HashSet<DungeonCell> candidateCells in CreateCorridorRouteCandidates(
                             pair.First,
                             pair.Second,
                             direction))
                {
                    if (routeAttempts >= CorridorRouteAttemptBudget)
                    {
                        break;
                    }

                    routeAttempts++;
                    if (!IsValidCorridorRoute(
                            firstRoomId,
                            pair.First,
                            secondRoomId,
                            pair.Second,
                            candidateCells,
                            width,
                            candidateLength,
                            roomFloorOwners,
                            acceptedCorridorCells))
                    {
                        continue;
                    }

                    firstSocket = pair.First;
                    secondSocket = pair.Second;
                    corridorCells = candidateCells;
                    corridorLength = candidateLength;
                    return;
                }
            }

            if (firstCandidates.Count == 0 || secondCandidates.Count == 0)
            {
                firstSocket = CreateFallbackSocket(firstBounds, direction, width, preferred, firstExistingDoors);
                secondSocket = CreateFallbackSocket(
                    secondBounds,
                    DungeonDirection.Opposite(direction),
                    width,
                    preferred,
                    secondExistingDoors);
                CarveSocketApproach(firstFloor, firstBounds, firstSocket, direction);
                CarveSocketApproach(
                    secondFloor,
                    secondBounds,
                    secondSocket,
                    DungeonDirection.Opposite(direction));
                AddRoomFloorOwners(roomFloorOwners, firstRoomId, firstFloor);
                AddRoomFloorOwners(roomFloorOwners, secondRoomId, secondFloor);
                corridorLength = CalculateCorridorLength(firstSocket, secondSocket, direction);
                routeAttempts = 0;
                foreach (HashSet<DungeonCell> candidateCells in CreateCorridorRouteCandidates(
                             firstSocket,
                             secondSocket,
                             direction))
                {
                    if (routeAttempts >= CorridorRouteAttemptBudget)
                    {
                        break;
                    }

                    routeAttempts++;
                    if (!IsValidCorridorRoute(
                            firstRoomId,
                            firstSocket,
                            secondRoomId,
                            secondSocket,
                            candidateCells,
                            width,
                            corridorLength,
                            roomFloorOwners,
                            acceptedCorridorCells))
                    {
                        continue;
                    }

                    corridorCells = candidateCells;
                    return;
                }

                corridorCells = null;
                throw new InvalidOperationException(
                    $"no-valid-corridor-route:{connectionId}:fallback-attempts={routeAttempts}");
            }

            throw new InvalidOperationException(
                $"no-valid-corridor-route:{connectionId}:attempts={routeAttempts}");
        }

        private static void AddRoomFloorOwners(
            IDictionary<DungeonCell, string> roomFloorOwners,
            string roomId,
            IEnumerable<DungeonCell> roomFloor)
        {
            foreach (DungeonCell cell in roomFloor)
            {
                roomFloorOwners[cell] = roomId;
            }
        }

        private static bool IsValidCorridorRoute(
            string firstRoomId,
            DungeonCellRect firstSocket,
            string secondRoomId,
            DungeonCellRect secondSocket,
            IReadOnlyCollection<DungeonCell> corridorCells,
            int width,
            int length,
            IReadOnlyDictionary<DungeonCell, string> roomFloorOwners,
            ISet<DungeonCell> acceptedCorridorCells)
        {
            if (width < 2 || width > 4 || length < 2 || length > 20)
            {
                return false;
            }

            foreach (DungeonCell cell in corridorCells)
            {
                if (roomFloorOwners.ContainsKey(cell)
                    || acceptedCorridorCells.Contains(cell)
                    || TouchesAcceptedCorridor(cell, acceptedCorridorCells))
                {
                    return false;
                }

                if (!HasOnlyPairedSocketRoomContacts(
                        cell,
                        firstRoomId,
                        firstSocket,
                        secondRoomId,
                        secondSocket,
                        roomFloorOwners))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool HasOnlyPairedSocketRoomContacts(
            DungeonCell corridorCell,
            string firstRoomId,
            DungeonCellRect firstSocket,
            string secondRoomId,
            DungeonCellRect secondSocket,
            IReadOnlyDictionary<DungeonCell, string> roomFloorOwners)
        {
            foreach (DungeonCell neighbour in CardinalNeighbours(corridorCell))
            {
                if (!roomFloorOwners.TryGetValue(neighbour, out string roomId))
                {
                    continue;
                }

                if ((string.Equals(roomId, firstRoomId, StringComparison.Ordinal)
                        && firstSocket.Contains(neighbour))
                    || (string.Equals(roomId, secondRoomId, StringComparison.Ordinal)
                        && secondSocket.Contains(neighbour)))
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        private static bool TouchesAcceptedCorridor(
            DungeonCell cell,
            ISet<DungeonCell> acceptedCorridorCells)
        {
            return acceptedCorridorCells.Contains(cell.Offset(1, 0))
                || acceptedCorridorCells.Contains(cell.Offset(-1, 0))
                || acceptedCorridorCells.Contains(cell.Offset(0, 1))
                || acceptedCorridorCells.Contains(cell.Offset(0, -1));
        }

        private static IEnumerable<DungeonCell> CardinalNeighbours(DungeonCell cell)
        {
            yield return cell.Offset(1, 0);
            yield return cell.Offset(-1, 0);
            yield return cell.Offset(0, 1);
            yield return cell.Offset(0, -1);
        }

        private static List<DungeonCellRect> FindSocketCandidates(
            ISet<DungeonCell> floor,
            DungeonCellRect bounds,
            CardinalDirection direction,
            int width,
            IReadOnlyCollection<DungeonDoorGeometryPlan> existingDoors)
        {
            bool horizontalDoor = direction == CardinalDirection.North || direction == CardinalDirection.South;
            int minimum = (horizontalDoor ? bounds.XMin : bounds.YMin) + 3;
            int maximumExclusive = (horizontalDoor ? bounds.XMax : bounds.YMax) - 3 - width + 1;
            if (maximumExclusive <= minimum)
            {
                return new List<DungeonCellRect>();
            }

            return Enumerable.Range(minimum, maximumExclusive - minimum)
                .Select(coordinate => CreateSocketAt(bounds, direction, coordinate, width))
                .Where(socket => socket.Cells.All(floor.Contains)
                    && HasDoorSpacing(socket, direction, existingDoors))
                .ToList();
        }

        private static DungeonCellRect CreateFallbackSocket(
            DungeonCellRect bounds,
            CardinalDirection direction,
            int width,
            int preferred,
            IReadOnlyCollection<DungeonDoorGeometryPlan> existingDoors)
        {
            bool horizontalDoor = direction == CardinalDirection.North || direction == CardinalDirection.South;
            int minimum = (horizontalDoor ? bounds.XMin : bounds.YMin) + 3;
            int maximumExclusive = (horizontalDoor ? bounds.XMax : bounds.YMax) - 3 - width + 1;
            foreach (int coordinate in Enumerable.Range(minimum, Math.Max(0, maximumExclusive - minimum))
                         .OrderBy(value => Math.Abs(value - preferred)))
            {
                DungeonCellRect socket = CreateSocketAt(bounds, direction, coordinate, width);
                if (HasDoorSpacing(socket, direction, existingDoors))
                {
                    return socket;
                }
            }

            throw new InvalidOperationException($"no-door-spacing:{direction}:{width}");
        }

        private static bool HasDoorSpacing(
            DungeonCellRect candidate,
            CardinalDirection direction,
            IEnumerable<DungeonDoorGeometryPlan> existingDoors)
        {
            bool horizontalDoor = direction == CardinalDirection.North || direction == CardinalDirection.South;
            int candidateMin = horizontalDoor ? candidate.XMin : candidate.YMin;
            int candidateMax = horizontalDoor ? candidate.XMax : candidate.YMax;
            foreach (DungeonDoorGeometryPlan existing in existingDoors.Where(door => door.Direction == direction))
            {
                int existingMin = horizontalDoor ? existing.Socket.XMin : existing.Socket.YMin;
                int existingMax = horizontalDoor ? existing.Socket.XMax : existing.Socket.YMax;
                if (candidateMin < existingMax + 2 && candidateMax + 2 > existingMin)
                {
                    return false;
                }
            }

            return true;
        }

        private static void CarveSocketApproach(
            ISet<DungeonCell> floor,
            DungeonCellRect bounds,
            DungeonCellRect socket,
            CardinalDirection direction)
        {
            var originalFloor = new HashSet<DungeonCell>(floor);
            foreach (DungeonCell socketCell in socket.Cells)
            {
                floor.Add(socketCell);
            }

            DungeonCell cursor = socket.Center;
            int xStep = direction == CardinalDirection.East ? -1 : direction == CardinalDirection.West ? 1 : 0;
            int yStep = direction == CardinalDirection.North ? -1 : direction == CardinalDirection.South ? 1 : 0;
            int maximumDepth = Math.Max(bounds.Width, bounds.Height);
            int thickness = Math.Max(socket.Width, socket.Height);
            int firstOffset = -(thickness / 2);
            for (int depth = 0; depth < maximumDepth && bounds.Contains(cursor); depth++)
            {
                for (int offset = firstOffset; offset < firstOffset + thickness; offset++)
                {
                    DungeonCell cell = direction == CardinalDirection.East || direction == CardinalDirection.West
                        ? cursor.Offset(0, offset)
                        : cursor.Offset(offset, 0);
                    if (bounds.Contains(cell))
                    {
                        floor.Add(cell);
                    }
                }

                if (originalFloor.Contains(cursor))
                {
                    return;
                }

                cursor = cursor.Offset(xStep, yStep);
            }

            throw new InvalidOperationException($"door-approach:{direction}");
        }

        private static DungeonCellRect CreateSocketAt(
            DungeonCellRect bounds,
            CardinalDirection direction,
            int coordinate,
            int width)
        {
            switch (direction)
            {
                case CardinalDirection.North:
                    return new DungeonCellRect(coordinate, bounds.YMax - 1, width, 1);
                case CardinalDirection.East:
                    return new DungeonCellRect(bounds.XMax - 1, coordinate, 1, width);
                case CardinalDirection.South:
                    return new DungeonCellRect(coordinate, bounds.YMin, width, 1);
                case CardinalDirection.West:
                    return new DungeonCellRect(bounds.XMin, coordinate, 1, width);
                default:
                    throw new ArgumentOutOfRangeException(nameof(direction));
            }
        }

        private static List<DungeonCell> SelectAnchors(
            IReadOnlyCollection<DungeonCell> floor,
            DungeonCell preferredCenter,
            int count)
        {
            var floorSet = new HashSet<DungeonCell>(floor);
            List<DungeonCell> candidates = floorSet
                .Where(cell => HasCrossClearance(floorSet, cell))
                .OrderBy(cell => Math.Abs(cell.X - preferredCenter.X) + Math.Abs(cell.Y - preferredCenter.Y))
                .ThenBy(cell => cell)
                .ToList();
            if (candidates.Count < count)
            {
                throw new InvalidOperationException("room-anchor-capacity");
            }

            DungeonCell center = candidates[0];
            var selected = new List<DungeonCell> { center };
            foreach (DungeonCell candidate in candidates
                         .Skip(1)
                         .OrderByDescending(cell => Math.Abs(cell.X - center.X) + Math.Abs(cell.Y - center.Y))
                         .ThenBy(cell => cell))
            {
                if (selected.All(existing =>
                        Math.Abs(existing.X - candidate.X) + Math.Abs(existing.Y - candidate.Y) >= 4))
                {
                    selected.Add(candidate);
                    if (selected.Count == count)
                    {
                        return selected;
                    }
                }
            }

            throw new InvalidOperationException("room-anchor-spacing");
        }

        private static DungeonCell SelectBossExitAnchor(
            IReadOnlyCollection<DungeonCell> floor,
            DungeonCell preferredCenter,
            IReadOnlyCollection<DungeonCell> occupiedAnchors)
        {
            var floorSet = new HashSet<DungeonCell>(floor);
            List<DungeonCell> candidates = floorSet
                .Where(cell => HasCrossClearance(floorSet, cell))
                .Where(cell => occupiedAnchors.All(anchor =>
                    Math.Abs(anchor.X - cell.X) + Math.Abs(anchor.Y - cell.Y) >= 4))
                .OrderByDescending(cell => cell.X)
                .ThenBy(cell => Math.Abs(cell.Y - preferredCenter.Y))
                .ThenBy(cell => cell)
                .ToList();
            if (candidates.Count == 0)
            {
                throw new InvalidOperationException("boss-exit-anchor-capacity");
            }

            return candidates[0];
        }

        private static bool HasCrossClearance(ISet<DungeonCell> floor, DungeonCell cell) =>
            floor.Contains(cell)
            && floor.Contains(cell.Offset(1, 0))
            && floor.Contains(cell.Offset(-1, 0))
            && floor.Contains(cell.Offset(0, 1))
            && floor.Contains(cell.Offset(0, -1));

        private void CreateObstacles(
            DungeonRoomKind kind,
            IReadOnlyCollection<DungeonCell> floor,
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

            int targetBlockedCells = (int)Math.Ceiling(floor.Count * 0.08f);
            int blockedCells = 0;
            var occupied = new HashSet<DungeonCell>(reserved);
            var floorSet = new HashSet<DungeonCell>(floor);
            for (int attempt = 0; attempt < 240 && blockedCells < targetBlockedCells; attempt++)
            {
                int width = _random.Range(0, 2) == 0 ? 2 : 3;
                int height = 2 + _random.Range(0, 2);
                int x = _random.Range(bounds.XMin + 2, bounds.XMax - width - 1);
                int y = _random.Range(bounds.YMin + 2, bounds.YMax - height - 1);
                var rect = new DungeonCellRect(x, y, width, height);
                DungeonCell[] cells = rect.Cells.ToArray();
                if (cells.Any(cell => occupied.Contains(cell) || !floorSet.Contains(cell)))
                {
                    continue;
                }

                bool pit = _random.Range(0, 2) == 0;
                (pit ? pits : walls).Add(rect);
                foreach (DungeonCell cell in cells)
                {
                    occupied.Add(cell);
                }

                blockedCells += cells.Length;
            }

            if (blockedCells < targetBlockedCells)
            {
                throw new InvalidOperationException("obstacle-coverage");
            }
        }

        private static HashSet<DungeonCell> BuildReservedCells(
            IReadOnlyCollection<DungeonCell> floor,
            IEnumerable<DungeonCellRect> doors,
            DungeonCell center,
            IEnumerable<DungeonCell> initialAnchors,
            IEnumerable<DungeonCell> reinforcementAnchors)
        {
            var floorSet = new HashSet<DungeonCell>(floor);
            var reserved = new HashSet<DungeonCell> { center };
            foreach (DungeonCell anchor in initialAnchors.Concat(reinforcementAnchors))
            {
                ReserveFootprint(reserved, anchor);
            }

            foreach (DungeonCellRect door in doors)
            {
                foreach (DungeonCell cell in door.Cells)
                {
                    ReserveFootprint(reserved, cell);
                }

                foreach (DungeonCell cell in FindPath(floorSet, door.Center, center))
                {
                    ReserveFootprint(reserved, cell);
                }
            }

            return reserved;
        }

        private static IReadOnlyList<DungeonCell> FindPath(
            ISet<DungeonCell> floor,
            DungeonCell start,
            DungeonCell destination)
        {
            var previous = new Dictionary<DungeonCell, DungeonCell>();
            var visited = new HashSet<DungeonCell> { start };
            var queue = new Queue<DungeonCell>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                DungeonCell current = queue.Dequeue();
                if (current.Equals(destination))
                {
                    var path = new List<DungeonCell> { destination };
                    while (previous.TryGetValue(path[path.Count - 1], out DungeonCell parent))
                    {
                        path.Add(parent);
                    }

                    return path;
                }

                EnqueuePathCell(current.Offset(1, 0), current, floor, visited, previous, queue);
                EnqueuePathCell(current.Offset(-1, 0), current, floor, visited, previous, queue);
                EnqueuePathCell(current.Offset(0, 1), current, floor, visited, previous, queue);
                EnqueuePathCell(current.Offset(0, -1), current, floor, visited, previous, queue);
            }

            throw new InvalidOperationException("door-anchor-path");
        }

        private static void EnqueuePathCell(
            DungeonCell candidate,
            DungeonCell parent,
            ISet<DungeonCell> floor,
            ISet<DungeonCell> visited,
            IDictionary<DungeonCell, DungeonCell> previous,
            Queue<DungeonCell> queue)
        {
            if (!floor.Contains(candidate) || !visited.Add(candidate))
            {
                return;
            }

            previous.Add(candidate, parent);
            queue.Enqueue(candidate);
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
            AttachConnection(first, second, connections);
        }

        private static void TryAddSameWallConnection(
            IReadOnlyList<DungeonRoomPlan> rooms,
            IReadOnlyDictionary<DungeonGridPosition, DungeonRoomPlan> occupied,
            ICollection<DungeonConnectionPlan> connections)
        {
            foreach (DungeonRoomPlan hub in rooms
                         .Where(room => room.Kind == DungeonRoomKind.DirectCombat
                             || room.Kind == DungeonRoomKind.BranchCombat)
                         .OrderBy(room => room.Id, StringComparer.Ordinal))
            {
                if (!occupied.TryGetValue(
                        new DungeonGridPosition(hub.Position.X + 1, hub.Position.Y),
                        out DungeonRoomPlan east)
                    || (east.Kind != DungeonRoomKind.DirectCombat
                        && east.Kind != DungeonRoomKind.BranchCombat))
                {
                    continue;
                }

                DungeonRoomPlan diagonal = null;
                if (!occupied.TryGetValue(
                        new DungeonGridPosition(hub.Position.X + 1, hub.Position.Y + 1),
                        out diagonal))
                {
                    occupied.TryGetValue(
                        new DungeonGridPosition(hub.Position.X + 1, hub.Position.Y - 1),
                        out diagonal);
                }

                if (diagonal == null
                    || (diagonal.Kind != DungeonRoomKind.DirectCombat
                        && diagonal.Kind != DungeonRoomKind.BranchCombat)
                    || hub.Connections.Count >= 6
                    || diagonal.Connections.Count >= 6
                    || hub.Connections.Any(endpoint => endpoint.NeighbourRoomId == diagonal.Id)
                    || !PreservesBossDistance(rooms, connections, hub.Id, diagonal.Id))
                {
                    continue;
                }

                AttachConnection(hub, diagonal, connections);
                return;
            }
        }

        private static bool PreservesBossDistance(
            IReadOnlyList<DungeonRoomPlan> rooms,
            IEnumerable<DungeonConnectionPlan> connections,
            string extraFirstRoomId,
            string extraSecondRoomId)
        {
            var adjacency = rooms.ToDictionary(
                room => room.Id,
                _ => new List<string>(),
                StringComparer.Ordinal);
            foreach (DungeonConnectionPlan connection in connections)
            {
                adjacency[connection.FirstRoomId].Add(connection.SecondRoomId);
                adjacency[connection.SecondRoomId].Add(connection.FirstRoomId);
            }

            adjacency[extraFirstRoomId].Add(extraSecondRoomId);
            adjacency[extraSecondRoomId].Add(extraFirstRoomId);
            var visited = new HashSet<string>(StringComparer.Ordinal) { "Start" };
            var queue = new Queue<Tuple<string, int>>();
            queue.Enqueue(Tuple.Create("Start", 0));
            while (queue.Count > 0)
            {
                Tuple<string, int> current = queue.Dequeue();
                if (current.Item1 == "Boss")
                {
                    return current.Item2 == 7;
                }

                foreach (string neighbour in adjacency[current.Item1])
                {
                    if (visited.Add(neighbour))
                    {
                        queue.Enqueue(Tuple.Create(neighbour, current.Item2 + 1));
                    }
                }
            }

            return false;
        }

        private static void AttachConnection(
            DungeonRoomPlan first,
            DungeonRoomPlan second,
            ICollection<DungeonConnectionPlan> connections)
        {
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

        private static CardinalDirection GetSpatialDirection(DungeonGridPosition from, DungeonGridPosition to)
        {
            int x = to.X - from.X;
            int y = to.Y - from.Y;
            if (x == 0 && y == 0)
            {
                throw new ArgumentException("Dungeon connection endpoints must be distinct.");
            }

            if (Math.Abs(x) >= Math.Abs(y))
            {
                return x > 0 ? CardinalDirection.East : CardinalDirection.West;
            }

            return y > 0 ? CardinalDirection.North : CardinalDirection.South;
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

        private static IEnumerable<HashSet<DungeonCell>> CreateCorridorRouteCandidates(
            DungeonCellRect firstSocket,
            DungeonCellRect secondSocket,
            CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.East:
                case CardinalDirection.West:
                {
                    DungeonCellRect west = direction == CardinalDirection.East ? firstSocket : secondSocket;
                    DungeonCellRect east = direction == CardinalDirection.East ? secondSocket : firstSocket;
                    int gapWidth = east.XMin - west.XMax;
                    if (west.Center.Y == east.Center.Y)
                    {
                        yield return CreateStraightHorizontalCorridor(west, gapWidth);
                        yield break;
                    }

                    int corridorWidth = Math.Max(west.Height, east.Height);
                    int firstBendX = east.XMin - corridorWidth;
                    for (int bendX = firstBendX; bendX >= west.XMax; bendX--)
                    {
                        yield return CreateHorizontalDoglegCorridor(west, east, bendX, corridorWidth);
                    }

                    yield break;
                }
                case CardinalDirection.North:
                case CardinalDirection.South:
                {
                    DungeonCellRect south = direction == CardinalDirection.North ? firstSocket : secondSocket;
                    DungeonCellRect north = direction == CardinalDirection.North ? secondSocket : firstSocket;
                    int gapHeight = north.YMin - south.YMax;
                    if (south.Center.X == north.Center.X)
                    {
                        yield return CreateStraightVerticalCorridor(south, gapHeight);
                        yield break;
                    }

                    int corridorWidth = Math.Max(south.Width, north.Width);
                    int firstBendY = north.YMin - corridorWidth;
                    for (int bendY = firstBendY; bendY >= south.YMax; bendY--)
                    {
                        yield return CreateVerticalDoglegCorridor(south, north, bendY, corridorWidth);
                    }

                    yield break;
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(direction));
            }
        }

        private static HashSet<DungeonCell> CreateStraightHorizontalCorridor(
            DungeonCellRect west,
            int gapWidth)
        {
            var cells = new HashSet<DungeonCell>();
            AddCorridorRect(cells, new DungeonCellRect(
                west.XMax,
                west.YMin,
                gapWidth,
                west.Height));
            return cells;
        }

        private static HashSet<DungeonCell> CreateHorizontalDoglegCorridor(
            DungeonCellRect west,
            DungeonCellRect east,
            int bendX,
            int width)
        {
            var cells = new HashSet<DungeonCell>();
            AddCorridorRect(cells, new DungeonCellRect(
                west.XMax,
                west.YMin,
                bendX + width - west.XMax,
                width));
            AddCorridorRect(cells, new DungeonCellRect(
                bendX,
                Math.Min(west.YMin, east.YMin),
                width,
                Math.Abs(east.YMin - west.YMin) + width));
            AddCorridorRect(cells, new DungeonCellRect(
                bendX,
                east.YMin,
                east.XMin - bendX,
                width));
            return cells;
        }

        private static HashSet<DungeonCell> CreateStraightVerticalCorridor(
            DungeonCellRect south,
            int gapHeight)
        {
            var cells = new HashSet<DungeonCell>();
            AddCorridorRect(cells, new DungeonCellRect(
                south.XMin,
                south.YMax,
                south.Width,
                gapHeight));
            return cells;
        }

        private static HashSet<DungeonCell> CreateVerticalDoglegCorridor(
            DungeonCellRect south,
            DungeonCellRect north,
            int bendY,
            int width)
        {
            var cells = new HashSet<DungeonCell>();
            AddCorridorRect(cells, new DungeonCellRect(
                south.XMin,
                south.YMax,
                width,
                bendY + width - south.YMax));
            AddCorridorRect(cells, new DungeonCellRect(
                Math.Min(south.XMin, north.XMin),
                bendY,
                Math.Abs(north.XMin - south.XMin) + width,
                width));
            AddCorridorRect(cells, new DungeonCellRect(
                north.XMin,
                bendY,
                width,
                north.YMin - bendY));
            return cells;
        }

        private static void AddCorridorRect(ISet<DungeonCell> cells, DungeonCellRect rect)
        {
            cells.UnionWith(rect.Cells);
        }

        private static int CalculateCorridorLength(
            DungeonCellRect firstSocket,
            DungeonCellRect secondSocket,
            CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.East:
                    return secondSocket.XMin - firstSocket.XMax
                        + Math.Abs(secondSocket.Center.Y - firstSocket.Center.Y);
                case CardinalDirection.West:
                    return firstSocket.XMin - secondSocket.XMax
                        + Math.Abs(secondSocket.Center.Y - firstSocket.Center.Y);
                case CardinalDirection.North:
                    return secondSocket.YMin - firstSocket.YMax
                        + Math.Abs(secondSocket.Center.X - firstSocket.Center.X);
                case CardinalDirection.South:
                    return firstSocket.YMin - secondSocket.YMax
                        + Math.Abs(secondSocket.Center.X - firstSocket.Center.X);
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
