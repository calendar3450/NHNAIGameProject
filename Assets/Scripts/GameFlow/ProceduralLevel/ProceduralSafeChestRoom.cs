using Game.ActionMode;
using Game.Core.Runtime;
using UnityEngine;

namespace Game.GameFlow.ProceduralLevel
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class ProceduralSafeChestRoom : MonoBehaviour
    {
        private ProceduralLevelCoordinator _coordinator;
        private string _roomId;
        private Vector3 _chestPosition;
        private int _generationVersion;

        public void Configure(
            ProceduralLevelCoordinator coordinator,
            string roomId,
            Vector3 chestPosition,
            Vector2 triggerSize,
            int generationVersion)
        {
            _coordinator = coordinator;
            _roomId = roomId;
            _chestPosition = chestPosition;
            _generationVersion = generationVersion;
            BoxCollider2D trigger = GetComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = triggerSize;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.TryGetComponent<CombatantBinder>(out CombatantBinder binder)
                || binder.State == null
                || binder.Team != ProjectileTeam.Player)
            {
                return;
            }

            _coordinator?.EnterSafeChestRoom(_roomId, _chestPosition, _generationVersion);
        }
    }
}
