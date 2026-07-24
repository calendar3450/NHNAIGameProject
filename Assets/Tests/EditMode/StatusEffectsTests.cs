using Game.Core.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class StatusEffectsTests
    {
        [Test]
        public void Slow_LastForTwoCompletedEnemyTurns()
        {
            var enemy = new EnemyState("enemy", 20);

            StatusEffects.ApplySlow(enemy, 2, "card.slow");
            Assert.That(StatusEffects.HasSlow(enemy), Is.True);

            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(StatusEffects.HasSlow(enemy), Is.True);

            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(StatusEffects.HasSlow(enemy), Is.False);
        }

        [Test]
        public void Slow_ReapplicationAddsRemainingTurns()
        {
            var enemy = new EnemyState("enemy", 20);
            StatusEffects.ApplySlow(enemy, 1, "first");
            StatusEffects.ApplySlow(enemy, 2, "second");

            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(StatusEffects.HasSlow(enemy), Is.True);
            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(StatusEffects.HasSlow(enemy), Is.True);
            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(StatusEffects.HasSlow(enemy), Is.False);
        }
    }
}
