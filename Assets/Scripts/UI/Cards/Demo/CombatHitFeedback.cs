using System;

namespace Game.UI.Cards.Demo
{
    public readonly struct CombatHitFeedback
    {
        public CombatHitFeedback(
            int hitIndex,
            int blockedDamage,
            int healthDamage,
            bool shake,
            bool flashHealth)
        {
            HitIndex = hitIndex;
            BlockedDamage = blockedDamage;
            HealthDamage = healthDamage;
            Shake = shake;
            FlashHealth = flashHealth;
        }

        public int HitIndex { get; }
        public int BlockedDamage { get; }
        public int HealthDamage { get; }
        public bool Shake { get; }
        public bool FlashHealth { get; }
        public bool HasVisual => Shake || FlashHealth || BlockedDamage > 0 || HealthDamage > 0;

        /// <summary>
        /// Combines hits resolved in one combat step so their total remains readable
        /// without extending the one-second enemy presentation gate per hit.
        /// </summary>
        public CombatHitFeedback Combine(CombatHitFeedback next)
        {
            return new CombatHitFeedback(
                next.HitIndex,
                BlockedDamage + next.BlockedDamage,
                HealthDamage + next.HealthDamage,
                Shake || next.Shake,
                FlashHealth || next.FlashHealth);
        }
    }
}
