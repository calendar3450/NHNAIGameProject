using Game.GameFlow.ProceduralLevel;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class ProceduralFloorPacingTests
    {
        [Test]
        public void DirectCardSelections_FromTenCardDeck_ReachSixteen()
        {
            Assert.That(ProceduralFloorPacing.CardCountAfterSelections(10, 6), Is.EqualTo(16));
        }

        [Test]
        public void EighteenCards_RequiresTwoOptionalCardSelectionsAfterDirectRoute()
        {
            Assert.That(
                ProceduralFloorPacing.RequiredOptionalCardSelections(10, 18, 6),
                Is.EqualTo(2));
        }

        [Test]
        public void GunAndSkipRewards_DoNotIncreaseCardCount()
        {
            Assert.That(
                ProceduralFloorPacing.CardCountAfterRewards(
                    startingCards: 10,
                    cardSelections: 6,
                    gunSelections: 3,
                    skippedRewards: 4),
                Is.EqualTo(16));
        }
    }
}
