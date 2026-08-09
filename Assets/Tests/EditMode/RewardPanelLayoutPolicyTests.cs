using Game.UI.Rewards;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class RewardPanelLayoutPolicyTests
    {
        [TestCase(1920f, 3)]
        [TestCase(1920f, 5)]
        [TestCase(1280f, 3)]
        [TestCase(1280f, 5)]
        public void Calculate_KeepsSlotsCenteredInsideMarginsWithoutOverlap(
            float width,
            int count)
        {
            RewardPanelLayout layout = RewardPanelLayoutPolicy.Calculate(width, count);

            Assert.That(layout.VisibleCount, Is.EqualTo(count));
            Assert.That(
                layout.SlotWidth,
                Is.EqualTo(RewardPanelLayoutPolicy.PreferredSlotWidth));
            Assert.That(layout.LeftEdge, Is.GreaterThanOrEqualTo(-width * 0.5f + 24f));
            Assert.That(layout.RightEdge, Is.LessThanOrEqualTo(width * 0.5f - 24f));
            Assert.That(layout.CenterX(0), Is.EqualTo(-layout.CenterX(count - 1)).Within(0.01f));
            for (int index = 1; index < count; index++)
            {
                float gap = layout.CenterX(index) - layout.CenterX(index - 1)
                    - layout.SlotWidth;
                Assert.That(gap, Is.EqualTo(12f).Within(0.01f));
            }
        }

        [TestCase(0f, 3)]
        [TestCase(1280f, 0)]
        [TestCase(-1f, 5)]
        public void Calculate_InvalidInput_ReturnsEmpty(float width, int count)
        {
            RewardPanelLayout layout = RewardPanelLayoutPolicy.Calculate(width, count);

            Assert.That(layout.VisibleCount, Is.Zero);
            Assert.That(layout.SlotWidth, Is.Zero);
        }
    }
}
