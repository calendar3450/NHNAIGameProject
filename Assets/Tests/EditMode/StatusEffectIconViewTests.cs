using Game.Core.Runtime;
using Game.UI.Cards.Demo;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    [Category("UI")]
    public sealed class StatusEffectIconViewTests
    {
        [Test]
        public void FormatCounter_SlowUsesDuration_BurnUsesStrengthAndDuration()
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
                new StatusEffectRuntime(StatusEffects.BurnId, 4, 3, "source"),
                new StatusEffectPresentationData
                {
                    DisplayName = "화상",
                    CounterDisplayMode =
                        StatusEffectCounterDisplayMode.StrengthAndDuration
                },
                isFallback: false);

            Assert.That(StatusEffectIconView.FormatCounter(slow), Is.EqualTo("× 2"));
            Assert.That(StatusEffectIconView.FormatCounter(burn), Is.EqualTo("4 × 3"));
        }
    }
}
