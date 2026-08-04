using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.GameFlow.ProceduralLevel
{
    /// <summary>
    /// Identifies the runtime object that owns one room plan. It contains no room
    /// rules; it is the explicit bridge used by physics and presentation checks.
    /// </summary>
    public sealed class ProceduralRoomRuntime : MonoBehaviour
    {
        public string RoomId { get; private set; }
        public DungeonRoomKind Kind { get; private set; }
        public DungeonCellRect Bounds { get; private set; }
        public IReadOnlyList<DungeonCellRect> EntryVolumeRects { get; private set; }
        public Vector3 RewardAnchor { get; private set; }

        public void Configure(
            DungeonRoomPlan room,
            DungeonRoomGeometryPlan geometry,
            IEnumerable<DungeonCellRect> entryVolumeRects)
        {
            if (room == null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            if (geometry == null || !string.Equals(room.Id, geometry.RoomId, StringComparison.Ordinal))
            {
                throw new ArgumentException("Room plan and geometry identities must match.", nameof(geometry));
            }

            RoomId = room.Id;
            Kind = room.Kind;
            Bounds = geometry.Bounds;
            RewardAnchor = ProceduralGeometryProjection.CellCenter(geometry.CenterAnchor);
            EntryVolumeRects = entryVolumeRects?.ToArray()
                ?? throw new ArgumentNullException(nameof(entryVolumeRects));
        }
    }
}
