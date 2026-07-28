using Game.Core.Runtime;
using Game.UI.Cards.Demo;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    [Category("UI")]
    public sealed class CombatHitFeedbackMapperTests
    {
        [Test]
        public void Map_HealthDamage_ShakesAndFlashes()
        {
            AttackResolvedEventArgs args = CreateArgs(
                blocked: 0,
                health: 4,
                finalDamage: 4);

            CombatHitFeedback feedback = CombatHitFeedbackMapper.Map(args);

            Assert.That(feedback.Shake, Is.True);
            Assert.That(feedback.FlashHealth, Is.True);
            Assert.That(feedback.HealthDamage, Is.EqualTo(4));
        }

        [Test]
        public void Map_FullBlock_ShakesWithoutHealthFlash()
        {
            AttackResolvedEventArgs args = CreateArgs(
                blocked: 4,
                health: 0,
                finalDamage: 4);

            CombatHitFeedback feedback = CombatHitFeedbackMapper.Map(args);

            Assert.That(feedback.Shake, Is.True);
            Assert.That(feedback.FlashHealth, Is.False);
            Assert.That(feedback.BlockedDamage, Is.EqualTo(4));
        }

        [Test]
        public void Map_ZeroResolvedDamage_ProducesNoVisual()
        {
            AttackResolvedEventArgs args = CreateArgs(
                blocked: 0,
                health: 0,
                finalDamage: 0);

            Assert.That(CombatHitFeedbackMapper.Map(args).HasVisual, Is.False);
        }

        private static AttackResolvedEventArgs CreateArgs(
            int blocked,
            int health,
            int finalDamage)
        {
            var target = new EnemyState("enemy", 10);
            var request = new DamageRequest("source", "enemy", 4);
            var result = new DamageResult(
                4,
                finalDamage,
                blocked,
                health,
                10 - health,
                isKilled: false);
            return new AttackResolvedEventArgs(
                source: null,
                target,
                hitIndex: 0,
                request,
                result);
        }
    }
}
