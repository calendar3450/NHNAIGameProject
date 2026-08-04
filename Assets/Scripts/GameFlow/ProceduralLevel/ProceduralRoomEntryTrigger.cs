using Game.ActionMode;
using Game.Core.Runtime;
using Game.GameFlow;
using UnityEngine;

namespace Game.GameFlow.ProceduralLevel
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class ProceduralRoomEntryTrigger : MonoBehaviour
    {
        private ProceduralLevelCoordinator _coordinator;
        private Room _room;
        private string _roomId;
        private int _generationVersion;

        public void Configure(
            ProceduralLevelCoordinator coordinator,
            string roomId,
            Vector2 triggerSize,
            int generationVersion)
        {
            _coordinator = coordinator;
            _room = null;
            _roomId = roomId;
            _generationVersion = generationVersion;
            BoxCollider2D trigger = GetComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = triggerSize;
        }

        public void Configure(Room room, Vector2 triggerSize)
        {
            _room = room;
            _coordinator = null;
            _roomId = null;
            _generationVersion = 0;
            BoxCollider2D trigger = GetComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = triggerSize;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.TryGetComponent(out CombatantBinder binder)
                || binder.State == null
                || binder.Team != ProjectileTeam.Player)
            {
                return;
            }

            if (_room != null)
            {
                _room.NotifyProceduralEntry(other);
                return;
            }

            _coordinator?.EnterPassiveRoom(_roomId, _generationVersion);
        }
    }
}
