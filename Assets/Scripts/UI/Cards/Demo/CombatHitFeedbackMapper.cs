using Game.Core.Runtime;

namespace Game.UI.Cards.Demo
{
    /// <summary>
    /// Converts an already-resolved attack into presentation data. It never
    /// recalculates or reapplies damage.
    /// </summary>
    public static class CombatHitFeedbackMapper
    {
        public static CombatHitFeedback Map(AttackResolvedEventArgs args)
        {
            if (args == null || args.Request.Cause != DamageCause.Attack)
            {
                return default;
            }

            DamageResult result = args.Result;
            bool hasBlockedDamage = result.BlockedDamage > 0;
            bool hasHealthDamage = result.HealthDamage > 0;
            return new CombatHitFeedback(
                args.HitIndex,
                result.BlockedDamage,
                result.HealthDamage,
                shake: hasBlockedDamage || hasHealthDamage,
                flashHealth: hasHealthDamage);
        }
    }
}
