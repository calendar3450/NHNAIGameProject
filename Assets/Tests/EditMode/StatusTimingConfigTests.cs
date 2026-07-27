using System;
using Game.Core.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class StatusTimingConfigTests
    {
        [Test]
        public void DefaultConstructor_UsesCombatRuleDefaults()
        {
            var config = new StatusTimingConfig();

            Assert.That(
                config.ActionSecondsPerUnit,
                Is.EqualTo(StatusTimingConfig.DefaultActionSecondsPerUnit));
            Assert.That(config.PauseDuringTransition, Is.True);
            Assert.That(config.PauseDuringGamePause, Is.True);
        }

        [Test]
        public void Constructor_CustomValues_AreExposedReadOnly()
        {
            var config = new StatusTimingConfig(
                actionSecondsPerUnit: 1.5f,
                pauseDuringTransition: false,
                pauseDuringGamePause: false);

            Assert.That(config.ActionSecondsPerUnit, Is.EqualTo(1.5f));
            Assert.That(config.PauseDuringTransition, Is.False);
            Assert.That(config.PauseDuringGamePause, Is.False);
        }

        [TestCase(0f)]
        [TestCase(-0.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Constructor_NonPositiveOrNonFiniteSeconds_Throws(float seconds)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new StatusTimingConfig(seconds, true, true));
        }

        [Test]
        public void BattleContext_DefaultConstructor_CreatesDefaultTimingConfig()
        {
            var context = new BattleContext(
                new PlayerState(),
                new[] { new EnemyState("enemy", 20) });

            Assert.That(context.StatusTimingConfig, Is.Not.Null);
            Assert.That(
                context.StatusTimingConfig.ActionSecondsPerUnit,
                Is.EqualTo(StatusTimingConfig.DefaultActionSecondsPerUnit));
        }

        [Test]
        public void BattleContext_InjectedConstructor_PreservesTimingConfigReference()
        {
            var config = new StatusTimingConfig(4f, false, false);
            var context = new BattleContext(
                new PlayerState(),
                new[] { new EnemyState("enemy", 20) },
                config);

            Assert.That(context.StatusTimingConfig, Is.SameAs(config));
        }

        [Test]
        public void BattleContext_InjectedConstructor_NullTimingConfig_Throws()
        {
            Assert.Throws<ArgumentNullException>(
                () => new BattleContext(
                    new PlayerState(),
                    new[] { new EnemyState("enemy", 20) },
                    null));
        }
    }
}
