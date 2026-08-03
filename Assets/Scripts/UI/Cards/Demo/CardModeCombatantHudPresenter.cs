using Game.Core.Events;
using Game.Core.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Binds one card-mode combatant portrait and health HUD to the shared runtime
    /// state. Rebinding always removes listeners from the previous combatant.
    /// </summary>
    public sealed class CardModeCombatantHudPresenter : MonoBehaviour
    {
        [SerializeField] private Image portraitImage;
        [SerializeField] private Slider healthBar;
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private BlockHudPresenter blockPresenter;

        private CombatantState owner;

        public CombatantState Owner => owner;

        public void Initialize(
            Image portrait,
            Slider bar,
            TMP_Text health,
            BlockHudPresenter block)
        {
            portraitImage = portrait;
            healthBar = bar;
            healthText = health;
            blockPresenter = block;
            RefreshHealth();
        }

        public bool Bind(
            CombatantState combatant,
            Sprite portrait,
            DamageResolver damageResolver = null)
        {
            if (combatant == null
                || portraitImage == null
                || healthBar == null
                || healthText == null
                || blockPresenter == null)
            {
                return false;
            }

            Unbind();
            owner = combatant;
            owner.OnHealthChanged += HandleHealthChanged;
            portraitImage.sprite = portrait;
            portraitImage.enabled = portrait != null;
            if (!blockPresenter.Bind(owner, damageResolver))
            {
                Unbind();
                return false;
            }

            RefreshHealth();
            return true;
        }

        public void Unbind()
        {
            if (owner != null)
            {
                owner.OnHealthChanged -= HandleHealthChanged;
                owner = null;
            }

            blockPresenter?.Unbind();
            if (portraitImage != null)
            {
                portraitImage.sprite = null;
                portraitImage.enabled = false;
            }

            RefreshHealth();
        }

        private void OnDisable()
        {
            Unbind();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void HandleHealthChanged(HealthChangedEventArgs args)
        {
            RefreshHealth();
        }

        private void RefreshHealth()
        {
            int current = owner?.CurrentHealth ?? 0;
            int maximum = owner?.MaxHealth ?? 0;
            if (healthText != null)
            {
                healthText.text = owner == null
                    ? "- / -"
                    : $"{current} / {maximum}";
            }

            if (healthBar != null)
            {
                healthBar.wholeNumbers = true;
                healthBar.minValue = 0f;
                healthBar.maxValue = Mathf.Max(1, maximum);
                healthBar.value = Mathf.Clamp(current, 0, maximum);
            }
        }
    }
}
