using System;
using System.Linq;
using UnityEngine.Tilemaps;

namespace Game.GameFlow.ProceduralLevel
{
    public sealed class ProceduralRoomPresentation
    {
        private readonly Tilemap _fog;

        public ProceduralRoomPresentation(string roomId, Tilemap fog)
        {
            RoomId = roomId ?? throw new ArgumentNullException(nameof(roomId));
            _fog = fog;
        }

        public string RoomId { get; }

        public void Apply(RoomExplorationState exploration)
        {
            if (_fog == null || exploration == null)
            {
                return;
            }

            _fog.gameObject.SetActive(!exploration.VisitedRoomIds.Contains(RoomId));
        }
    }
}
