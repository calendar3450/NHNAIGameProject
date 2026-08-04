using Game.ActionMode;
using Game.Core.Runtime;
using UnityEngine;

namespace Game.GameFlow.ProceduralLevel
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class ProceduralRoomEntryTrigger : MonoBehaviour
    {
        private ProceduralLevelCoordinator _coordinator;
        private string _roomId;
        private int _generationVersion;

        public void Configure(
            ProceduralLevelCoordinator coordinator,
            string roomId,
            Vector2 triggerSize,
            int generationVersion)
        {
            _coordinator = coordinator;
            _roomId = roomId;
            _generationVersion = generationVersion;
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

            _coordinator?.EnterPassiveRoom(_roomId, _generationVersion);
        }
    }
}
