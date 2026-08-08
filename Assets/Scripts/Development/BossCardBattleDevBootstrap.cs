using Game.Battle;
using Game.Enemies;
using Game.GameFlow;
using UnityEngine;

namespace Game.Development
{
    /// <summary>
    /// Holds the development boss encounter until an approved deck is selected,
    /// then grants the one-shot card-mode cooldown bypass used by this harness.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class BossCardBattleDevBootstrap : MonoBehaviour
    {
        [SerializeField] private CardDeckProfileSelector _deckSelector;
        [SerializeField] private ActionBattleController _battle;
        [SerializeField] private EnemyController _boss;

        private bool _explicitDeckSelectionMade;

        public bool HasStartedEncounter { get; private set; }

        private void Awake()
        {
            RunProgress.ResetRun();
            if (_boss != null)
            {
                _boss.gameObject.SetActive(false);
            }

            if (_deckSelector != null)
            {
                _deckSelector.ProfileSelected += HandleProfileSelected;
            }
        }

        private void OnDestroy()
        {
            if (_deckSelector != null)
            {
                _deckSelector.ProfileSelected -= HandleProfileSelected;
            }
        }

        private void Update()
        {
            if (HasStartedEncounter
                || !_explicitDeckSelectionMade
                || _battle == null
                || _boss == null
                || _battle.Context == null)
            {
                return;
            }

            _battle.Context.GrantCardModeCooldownBypass();
            _boss.gameObject.SetActive(true);
            HasStartedEncounter = true;
            enabled = false;
        }

        private void HandleProfileSelected(string profileId)
        {
            _explicitDeckSelectionMade = !string.IsNullOrWhiteSpace(profileId);
        }
    }
}
