using Game.Core.Events;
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

        [TestCase(0, 5, "5")]
        [TestCase(5, 8, "8")]
        [TestCase(10, 4, "4")]
        [TestCase(5, 1, "1")]
        public void BlockTransitionText_ShowsGainOrFinalValueOnly(
            int previous,
            int current,
            string expected)
        {
            BlockChangeReason reason = current > previous
                ? BlockChangeReason.Gain
                : BlockChangeReason.DamageAbsorbed;
            BlockPresentationSignal signal = BlockPresentationMapper.Map(
                new BlockChangedEventArgs(previous, current, reason));

            Assert.That(signal.TransitionText, Is.EqualTo(expected));
        }

        [Test]
        public void BrokenShield_RequiresDirectAttackThatSpillsPastBlock()
        {
            var target = new EnemyState("enemy", 10);
            AttackResolvedEventArgs directOverflow = CreateArgs(
                blocked: 3,
                health: 1,
                finalDamage: 4,
                target: target,
                cause: DamageCause.Attack);
            AttackResolvedEventArgs fullBlock = CreateArgs(
                blocked: 4,
                health: 0,
                finalDamage: 4,
                target: target,
                cause: DamageCause.Attack);
            AttackResolvedEventArgs statusOverflow = CreateArgs(
                blocked: 3,
                health: 1,
                finalDamage: 4,
                target: target,
                cause: DamageCause.Status);

            Assert.That(
                BlockPresentationMapper.ShouldShowBrokenShield(
                    directOverflow,
                    target),
                Is.True);
            Assert.That(
                BlockPresentationMapper.ShouldShowBrokenShield(fullBlock, target),
                Is.False);
            Assert.That(
                BlockPresentationMapper.ShouldShowBrokenShield(
                    statusOverflow,
                    target),
                Is.False);
        }

        [Test]
        public void BrokenShieldClock_EndsExactlyAtConfiguredDuration()
        {
            var state = new BlockBrokenShieldPresentationState();

            state.Begin(0.18f);

            Assert.That(state.IsVisible, Is.True);
            Assert.That(state.Advance(0.179f), Is.True);
            Assert.That(state.IsVisible, Is.True);
            Assert.That(state.Advance(0.001f), Is.False);
            Assert.That(state.IsVisible, Is.False);
        }

        [Test]
        public void VisualStyle_DefaultHitFeedbackFitsEnemyActionGate()
        {
            CardModeVisualStyle style =
                UnityEngine.ScriptableObject.CreateInstance<CardModeVisualStyle>();
            try
            {
                Assert.That(
                    style.HitPopupHoldSeconds,
                    Is.GreaterThanOrEqualTo(
                        CombatHitFeedbackPresenter.MinimumPopupHoldSeconds));
                Assert.That(
                    style.IntentEmphasisSeconds
                        + style.HitPopupHoldSeconds
                        + style.HitPopupFadeSeconds,
                    Is.LessThanOrEqualTo(
                        style.EnemyActionPresentationSeconds));
                Assert.That(
                    style.HitEffectSeconds,
                    Is.LessThan(style.HitPopupHoldSeconds));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(style);
            }
        }

        [Test]
        public void Combine_MultiHitBurstPreservesReadableTotal()
        {
            var first = new CombatHitFeedback(
                hitIndex: 0,
                blockedDamage: 2,
                healthDamage: 1,
                shake: true,
                flashHealth: false);
            var second = new CombatHitFeedback(
                hitIndex: 1,
                blockedDamage: 0,
                healthDamage: 3,
                shake: false,
                flashHealth: true);

            CombatHitFeedback combined = first.Combine(second);

            Assert.That(combined.HitIndex, Is.EqualTo(1));
            Assert.That(combined.BlockedDamage, Is.EqualTo(2));
            Assert.That(combined.HealthDamage, Is.EqualTo(4));
            Assert.That(combined.Shake, Is.True);
            Assert.That(combined.FlashHealth, Is.True);
        }

        private static AttackResolvedEventArgs CreateArgs(
            int blocked,
            int health,
            int finalDamage,
            EnemyState target = null,
            DamageCause cause = DamageCause.Attack)
        {
            target ??= new EnemyState("enemy", 10);
            var request = new DamageRequest(
                "source",
                "enemy",
                4,
                cause: cause);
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
