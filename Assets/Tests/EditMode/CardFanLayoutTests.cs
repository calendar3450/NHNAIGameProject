using Game.UI.Cards;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    [Category("UI")]
    public sealed class CardFanLayoutTests
    {
        [Test]
        public void Calculate_FiveCards_IsCenteredAndIncreasesOverlapWhenNarrow()
        {
            var wide = CardFanLayout.Calculate(5, 800f, 230f, 150f, 4f, 8f);
            var narrow = CardFanLayout.Calculate(5, 600f, 230f, 150f, 4f, 8f);

            Assert.That(wide[2].Position.x, Is.Zero.Within(0.001f));
            Assert.That(wide[2].RotationDegrees, Is.Zero.Within(0.001f));
            Assert.That(wide[0].Position.x, Is.EqualTo(-wide[4].Position.x).Within(0.001f));
            Assert.That(wide[0].RotationDegrees, Is.EqualTo(-wide[4].RotationDegrees).Within(0.001f));
            Assert.That(
                System.Math.Abs(narrow[1].Position.x - narrow[0].Position.x),
                Is.LessThan(System.Math.Abs(wide[1].Position.x - wide[0].Position.x)));
        }

        [Test]
        public void Calculate_EmptyHand_ReturnsNoPoses()
        {
            Assert.That(
                CardFanLayout.Calculate(0, 800f, 230f, 150f, 4f, 8f),
                Is.Empty);
        }
    }
}
