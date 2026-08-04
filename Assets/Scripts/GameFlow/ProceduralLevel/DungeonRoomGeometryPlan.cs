using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.GameFlow.ProceduralLevel
{
    public sealed class DungeonRoomGeometryPlan
    {
        private readonly Dictionary<CardinalDirection, DungeonCellRect> _doorSockets;
        private readonly List<DungeonCellRect> _interiorWalls;
        private readonly List<DungeonCellRect> _pits;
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
        {
            RoomId = roomId ?? throw new ArgumentNullException(nameof(roomId));
            Bounds = bounds;
            _doorSockets = doorSockets != null
                ? new Dictionary<CardinalDirection, DungeonCellRect>(doorSockets)
                : throw new ArgumentNullException(nameof(doorSockets));
            _interiorWalls = interiorWalls?.ToList() ?? throw new ArgumentNullException(nameof(interiorWalls));
            _pits = pits?.ToList() ?? throw new ArgumentNullException(nameof(pits));
            CenterAnchor = centerAnchor;
            _initialSpawnAnchors = initialSpawnAnchors?.ToList()
                ?? throw new ArgumentNullException(nameof(initialSpawnAnchors));
            _reinforcementSpawnAnchors = reinforcementSpawnAnchors?.ToList()
                ?? throw new ArgumentNullException(nameof(reinforcementSpawnAnchors));
            ChestAnchor = chestAnchor;
        }

        public string RoomId { get; }
        public DungeonCellRect Bounds { get; }
        public IReadOnlyDictionary<CardinalDirection, DungeonCellRect> DoorSockets => _doorSockets;
        public IReadOnlyList<DungeonCellRect> InteriorWalls => _interiorWalls;
        public IReadOnlyList<DungeonCellRect> Pits => _pits;
        public DungeonCell CenterAnchor { get; }
        public IReadOnlyList<DungeonCell> InitialSpawnAnchors => _initialSpawnAnchors;
        public IReadOnlyList<DungeonCell> ReinforcementSpawnAnchors => _reinforcementSpawnAnchors;
        public DungeonCell? ChestAnchor { get; }
    }

    public sealed class DungeonCorridorPlan
    {
        private readonly List<DungeonCell> _floorCells;

        public DungeonCorridorPlan(
            string firstRoomId,
            string secondRoomId,
            CardinalDirection directionFromFirst,
            IEnumerable<DungeonCell> floorCells)
        {
            FirstRoomId = firstRoomId ?? throw new ArgumentNullException(nameof(firstRoomId));
            SecondRoomId = secondRoomId ?? throw new ArgumentNullException(nameof(secondRoomId));
            DirectionFromFirst = directionFromFirst;
            _floorCells = floorCells?.Distinct().OrderBy(cell => cell).ToList()
                ?? throw new ArgumentNullException(nameof(floorCells));
        }

        public string FirstRoomId { get; }
        public string SecondRoomId { get; }
        public CardinalDirection DirectionFromFirst { get; }
        public IReadOnlyList<DungeonCell> FloorCells => _floorCells;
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
            _floorCells = new HashSet<DungeonCell>(_rooms.SelectMany(room => room.Bounds.Cells));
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

        private void AddBoundaryWall(DungeonCell cell)
        {
            if (!_floorCells.Contains(cell))
            {
                _wallCells.Add(cell);
            }
        }
    }
}
