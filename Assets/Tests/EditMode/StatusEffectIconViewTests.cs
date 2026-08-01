using Game.Core.Runtime;
using Game.UI.Cards.Demo;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    [Category("UI")]
    public sealed class StatusEffectIconViewTests
    {
        [Test]
        public void FormatCounter_SlowUsesDuration_BurnUsesStackCount()
        {
            var slow = new StatusEffectDisplayModel(
                new StatusEffectRuntime(StatusEffects.SlowId, 2, "source"),
                new StatusEffectPresentationData
                {
                    DisplayName = "둔화",
                    CounterDisplayMode = StatusEffectCounterDisplayMode.Duration
                },
                isFallback: false);
            var burn = new StatusEffectDisplayModel(
                new StatusEffectRuntime(
                    StatusEffects.BurnId,
                    strength: 0,
                    remainingUnits: 0,
                    stackCount: 4,
                    sourceId: "source"),
                new StatusEffectPresentationData
                {
                    DisplayName = "화상",
                    CounterDisplayMode = StatusEffectCounterDisplayMode.Strength
                },
                isFallback: false);

            Assert.That(StatusEffectIconView.FormatCounter(slow), Is.EqualTo("× 2"));
            Assert.That(StatusEffectIconView.FormatCounter(burn), Is.EqualTo("4"));
        }
    }
}
