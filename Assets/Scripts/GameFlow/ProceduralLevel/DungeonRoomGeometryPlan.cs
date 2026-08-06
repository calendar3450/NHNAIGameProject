using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.GameFlow.ProceduralLevel
{
    public sealed class DungeonDoorGeometryPlan
    {
        public DungeonDoorGeometryPlan(
            string doorId,
            string connectionId,
            CardinalDirection direction,
            DungeonCellRect socket)
        {
            DoorId = doorId ?? throw new ArgumentNullException(nameof(doorId));
            ConnectionId = connectionId ?? throw new ArgumentNullException(nameof(connectionId));
            Direction = direction;
            Socket = socket;
        }

        public string DoorId { get; }
        public string ConnectionId { get; }
        public CardinalDirection Direction { get; }
        public DungeonCellRect Socket { get; }
    }

    public sealed class DungeonRoomGeometryPlan
    {
        private readonly Dictionary<CardinalDirection, DungeonCellRect> _doorSockets;
        private readonly List<DungeonDoorGeometryPlan> _doors;
        private readonly List<DungeonCellRect> _interiorWalls;
        private readonly List<DungeonCellRect> _pits;
        private readonly HashSet<DungeonCell> _baseFloorCells;
        private readonly HashSet<DungeonCell> _blockedCells;
        private readonly HashSet<DungeonCell> _walkableCells;
        private readonly HashSet<DungeonCell> _boundaryWallCells;
        private readonly HashSet<DungeonCell> _staticWallAndPitCells;
        private readonly HashSet<DungeonCell> _doorEntranceCells;
        private readonly HashSet<DungeonCell> _interactionCells;
        private readonly HashSet<DungeonCell> _reservedApproachCells;
        private readonly List<DungeonCell> _initialSpawnAnchors;
        private readonly List<DungeonCell> _reinforcementSpawnAnchors;

        public DungeonRoomGeometryPlan(
            string roomId,
            DungeonCellRect bounds,
            IReadOnlyDictionary<CardinalDirection, DungeonCellRect> doorSockets,
            IEnumerable<DungeonCellRect> interiorWalls,
            IEnumerable<DungeonCellRect> pits,
            DungeonCell centerAnchor,
            IEnumerable<DungeonCell> initialSpawnAnchors,
            IEnumerable<DungeonCell> reinforcementSpawnAnchors,
            DungeonCell? chestAnchor)
            : this(
                roomId,
                bounds,
                DungeonRoomShapeKind.Rectangle,
                bounds.Cells,
                doorSockets?.Select(pair => new DungeonDoorGeometryPlan(
                    $"legacy:{roomId}:{pair.Key}",
                    $"legacy:{roomId}:{pair.Key}",
                    pair.Key,
                    pair.Value)),
                interiorWalls,
                pits,
                centerAnchor,
                initialSpawnAnchors,
                reinforcementSpawnAnchors,
                chestAnchor,
                null,
                Array.Empty<DungeonCell>())
        {
        }

        public DungeonRoomGeometryPlan(
            string roomId,
            DungeonCellRect bounds,
            DungeonRoomShapeKind shapeKind,
            IEnumerable<DungeonCell> baseFloorCells,
            IEnumerable<DungeonDoorGeometryPlan> doors,
            IEnumerable<DungeonCellRect> interiorWalls,
            IEnumerable<DungeonCellRect> pits,
            DungeonCell centerAnchor,
            IEnumerable<DungeonCell> initialSpawnAnchors,
            IEnumerable<DungeonCell> reinforcementSpawnAnchors,
            DungeonCell? chestAnchor,
            DungeonCell? bossExitAnchor,
            IEnumerable<DungeonCell> reservedApproachCells)
        {
            RoomId = roomId ?? throw new ArgumentNullException(nameof(roomId));
            Bounds = bounds;
            ShapeKind = shapeKind;
            _baseFloorCells = new HashSet<DungeonCell>(
                baseFloorCells ?? throw new ArgumentNullException(nameof(baseFloorCells)));
            _doors = doors?.ToList() ?? throw new ArgumentNullException(nameof(doors));
            _doorSockets = _doors
                .GroupBy(door => door.Direction)
                .ToDictionary(group => group.Key, group => group.First().Socket);
            _interiorWalls = interiorWalls?.ToList() ?? throw new ArgumentNullException(nameof(interiorWalls));
            _pits = pits?.ToList() ?? throw new ArgumentNullException(nameof(pits));
            _blockedCells = new HashSet<DungeonCell>(
                _interiorWalls.Concat(_pits).SelectMany(rect => rect.Cells));
            _walkableCells = new HashSet<DungeonCell>(_baseFloorCells);
            _walkableCells.ExceptWith(_blockedCells);
            _boundaryWallCells = BuildBoundaryWallCells(_baseFloorCells);
            _staticWallAndPitCells = new HashSet<DungeonCell>(_boundaryWallCells);
            _staticWallAndPitCells.UnionWith(_blockedCells);
            _doorEntranceCells = new HashSet<DungeonCell>(
                _doors.SelectMany(door => door.Socket.Cells));
            _reservedApproachCells = new HashSet<DungeonCell>(
                reservedApproachCells ?? throw new ArgumentNullException(nameof(reservedApproachCells)));
            CenterAnchor = centerAnchor;
            _initialSpawnAnchors = initialSpawnAnchors?.ToList()
                ?? throw new ArgumentNullException(nameof(initialSpawnAnchors));
            _reinforcementSpawnAnchors = reinforcementSpawnAnchors?.ToList()
                ?? throw new ArgumentNullException(nameof(reinforcementSpawnAnchors));
            ChestAnchor = chestAnchor;
            BossExitAnchor = bossExitAnchor;
            _interactionCells = new HashSet<DungeonCell>();
            if (chestAnchor.HasValue) _interactionCells.Add(chestAnchor.Value);
            if (bossExitAnchor.HasValue) _interactionCells.Add(bossExitAnchor.Value);
        }

        public string RoomId { get; }
        public DungeonCellRect Bounds { get; }
        public DungeonRoomShapeKind ShapeKind { get; }
        public IReadOnlyCollection<DungeonCell> BaseFloorCells => _baseFloorCells;
        public IReadOnlyCollection<DungeonCell> BlockedCells => _blockedCells;
        public IReadOnlyCollection<DungeonCell> WalkableCells => _walkableCells;
        public IReadOnlyCollection<DungeonCell> BoundaryWallCells => _boundaryWallCells;
        public IReadOnlyCollection<DungeonCell> StaticWallAndPitCells => _staticWallAndPitCells;
        public IReadOnlyCollection<DungeonCell> DoorEntranceCells => _doorEntranceCells;
        public IReadOnlyCollection<DungeonCell> InteractionCells => _interactionCells;
        public IReadOnlyCollection<DungeonCell> ReservedApproachCells => _reservedApproachCells;
        public IReadOnlyList<DungeonDoorGeometryPlan> Doors => _doors;
        public IReadOnlyDictionary<CardinalDirection, DungeonCellRect> DoorSockets => _doorSockets;
        public IReadOnlyList<DungeonCellRect> InteriorWalls => _interiorWalls;
        public IReadOnlyList<DungeonCellRect> Pits => _pits;
        public DungeonCell CenterAnchor { get; }
        public IReadOnlyList<DungeonCell> InitialSpawnAnchors => _initialSpawnAnchors;
        public IReadOnlyList<DungeonCell> ReinforcementSpawnAnchors => _reinforcementSpawnAnchors;
        public DungeonCell? ChestAnchor { get; }
        public DungeonCell? BossExitAnchor { get; }

        private static HashSet<DungeonCell> BuildBoundaryWallCells(ISet<DungeonCell> floorCells)
        {
            var boundary = new HashSet<DungeonCell>();
            foreach (DungeonCell floor in floorCells)
            {
                AddBoundary(floor.Offset(1, 0), floorCells, boundary);
                AddBoundary(floor.Offset(-1, 0), floorCells, boundary);
                AddBoundary(floor.Offset(0, 1), floorCells, boundary);
                AddBoundary(floor.Offset(0, -1), floorCells, boundary);
            }

            return boundary;
        }

        private static void AddBoundary(
            DungeonCell candidate,
            ISet<DungeonCell> floorCells,
            ISet<DungeonCell> boundary)
        {
            if (!floorCells.Contains(candidate))
            {
                boundary.Add(candidate);
            }
        }
    }

    public sealed class DungeonCorridorPlan
    {
        private readonly List<DungeonCell> _floorCells;

        public DungeonCorridorPlan(
            string firstRoomId,
            string secondRoomId,
            CardinalDirection directionFromFirst,
            IEnumerable<DungeonCell> floorCells)
            : this(
                $"legacy:{firstRoomId}:{secondRoomId}",
                firstRoomId,
                $"legacy:{firstRoomId}:{directionFromFirst}",
                secondRoomId,
                $"legacy:{secondRoomId}:{DungeonDirection.Opposite(directionFromFirst)}",
                directionFromFirst,
                floorCells)
        {
        }

        public DungeonCorridorPlan(
            string connectionId,
            string firstRoomId,
            string firstDoorId,
            string secondRoomId,
            string secondDoorId,
            CardinalDirection directionFromFirst,
            IEnumerable<DungeonCell> floorCells,
            int width = 0,
            int length = 0)
        {
            ConnectionId = connectionId ?? throw new ArgumentNullException(nameof(connectionId));
            FirstRoomId = firstRoomId ?? throw new ArgumentNullException(nameof(firstRoomId));
            FirstDoorId = firstDoorId ?? throw new ArgumentNullException(nameof(firstDoorId));
            SecondRoomId = secondRoomId ?? throw new ArgumentNullException(nameof(secondRoomId));
            SecondDoorId = secondDoorId ?? throw new ArgumentNullException(nameof(secondDoorId));
            DirectionFromFirst = directionFromFirst;
            _floorCells = floorCells?.Distinct().OrderBy(cell => cell).ToList()
                ?? throw new ArgumentNullException(nameof(floorCells));
            Width = width > 0 ? width : InferWidth(_floorCells, directionFromFirst);
            Length = length > 0 ? length : InferLength(_floorCells, directionFromFirst);
        }

        public string ConnectionId { get; }
        public string FirstRoomId { get; }
        public string FirstDoorId { get; }
        public string SecondRoomId { get; }
        public string SecondDoorId { get; }
        public CardinalDirection DirectionFromFirst { get; }
        public int Width { get; }
        public int Length { get; }
        public IReadOnlyList<DungeonCell> FloorCells => _floorCells;

        private static int InferWidth(
            IEnumerable<DungeonCell> cells,
            CardinalDirection direction) =>
            direction == CardinalDirection.East || direction == CardinalDirection.West
                ? cells.Select(cell => cell.Y).Distinct().Count()
                : cells.Select(cell => cell.X).Distinct().Count();

        private static int InferLength(
            IEnumerable<DungeonCell> cells,
            CardinalDirection direction) =>
            direction == CardinalDirection.East || direction == CardinalDirection.West
                ? cells.Select(cell => cell.X).Distinct().Count()
                : cells.Select(cell => cell.Y).Distinct().Count();
    }

    public sealed class DungeonFloorGeometryPlan
    {
        private readonly Dictionary<string, DungeonRoomGeometryPlan> _roomsById;
        private readonly List<DungeonRoomGeometryPlan> _rooms;
        private readonly List<DungeonCorridorPlan> _corridors;
        private readonly HashSet<DungeonCell> _floorCells;
        private readonly HashSet<DungeonCell> _pitCells;
        private readonly HashSet<DungeonCell> _interiorWallCells;
        private readonly HashSet<DungeonCell> _wallCells;
        private readonly HashSet<DungeonCell> _walkableCells;

        public DungeonFloorGeometryPlan(
            IEnumerable<DungeonRoomGeometryPlan> rooms,
            IEnumerable<DungeonCorridorPlan> corridors)
        {
            _rooms = rooms?.ToList() ?? throw new ArgumentNullException(nameof(rooms));
            _corridors = corridors?.ToList() ?? throw new ArgumentNullException(nameof(corridors));
            _roomsById = _rooms.ToDictionary(room => room.RoomId, StringComparer.Ordinal);
            _floorCells = new HashSet<DungeonCell>(_rooms.SelectMany(room => room.BaseFloorCells));
            foreach (DungeonCorridorPlan corridor in _corridors)
            {
                _floorCells.UnionWith(corridor.FloorCells);
            }

            _pitCells = new HashSet<DungeonCell>(_rooms.SelectMany(room => room.Pits).SelectMany(rect => rect.Cells));
            _interiorWallCells = new HashSet<DungeonCell>(
                _rooms.SelectMany(room => room.InteriorWalls).SelectMany(rect => rect.Cells));
            _walkableCells = new HashSet<DungeonCell>(_floorCells);
            _walkableCells.ExceptWith(_pitCells);
            _walkableCells.ExceptWith(_interiorWallCells);

            _wallCells = new HashSet<DungeonCell>(_interiorWallCells);
            foreach (DungeonCell floor in _floorCells)
            {
                AddBoundaryWall(floor.Offset(1, 0));
                AddBoundaryWall(floor.Offset(-1, 0));
                AddBoundaryWall(floor.Offset(0, 1));
                AddBoundaryWall(floor.Offset(0, -1));
            }

            WorldBounds = DungeonCellRect.Encapsulate(_floorCells.Concat(_wallCells));
        }

        public IReadOnlyList<DungeonRoomGeometryPlan> Rooms => _rooms;
        public IReadOnlyList<DungeonCorridorPlan> Corridors => _corridors;
        public IReadOnlyCollection<DungeonCell> FloorCells => _floorCells;
        public IReadOnlyCollection<DungeonCell> WallCells => _wallCells;
        public IReadOnlyCollection<DungeonCell> PitCells => _pitCells;
        public IReadOnlyCollection<DungeonCell> WalkableCells => _walkableCells;
        public DungeonCellRect WorldBounds { get; }

        public DungeonRoomGeometryPlan RoomById(string roomId)
        {
            if (string.IsNullOrEmpty(roomId) || !_roomsById.TryGetValue(roomId, out DungeonRoomGeometryPlan room))
            {
                throw new ArgumentException("The room does not belong to this geometry plan.", nameof(roomId));
            }

            return room;
        }

        public bool IsWalkable(DungeonCell cell) => _walkableCells.Contains(cell);

        public bool IsFloorCell(DungeonCell cell) => _floorCells.Contains(cell);

        public bool IsPitCell(DungeonCell cell) => _pitCells.Contains(cell);

        public bool IsWallCell(DungeonCell cell) => _wallCells.Contains(cell);

        private void AddBoundaryWall(DungeonCell cell)
        {
            if (!_floorCells.Contains(cell))
            {
                _wallCells.Add(cell);
            }
        }
    }
}
