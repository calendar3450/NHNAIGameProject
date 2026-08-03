using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class NormalEnemyEncounterPolicyTests
    {
        [TestCase(0)]
        [TestCase(3)]
        public void EarlyRange_AllowsOnlyEarly(int completedRewardOpportunityCount)
        {
            NormalEnemyEncounterBand eligible =
                NormalEnemyEncounterPolicy.GetEligibleBands(completedRewardOpportunityCount);

            Assert.That(eligible, Is.EqualTo(NormalEnemyEncounterBand.Early));
        }

        [TestCase(4)]
        [TestCase(7)]
        public void MidRange_AllowsEarlyAndMid(int completedRewardOpportunityCount)
        {
            NormalEnemyEncounterBand eligible =
                NormalEnemyEncounterPolicy.GetEligibleBands(completedRewardOpportunityCount);

            Assert.That(
                eligible,
                Is.EqualTo(NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid));
        }

        [TestCase(8)]
        [TestCase(100)]
        public void LateRange_AllowsAllBands(int completedRewardOpportunityCount)
        {
            NormalEnemyEncounterBand eligible =
                NormalEnemyEncounterPolicy.GetEligibleBands(completedRewardOpportunityCount);

            Assert.That(
                eligible,
                Is.EqualTo(
                    NormalEnemyEncounterBand.Early
                    | NormalEnemyEncounterBand.Mid
                    | NormalEnemyEncounterBand.Late));
        }

        [Test]
        public void NegativeCompletionCount_IsRejected()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(
                () => NormalEnemyEncounterPolicy.GetEligibleBands(-1));
        }

        [Test]
        public void IsEligible_RequiresSingleConcreteBand()
        {
            Assert.That(NormalEnemyEncounterPolicy.IsEligible(NormalEnemyEncounterBand.Early, 0), Is.True);
            Assert.That(NormalEnemyEncounterPolicy.IsEligible(NormalEnemyEncounterBand.Mid, 3), Is.False);
            Assert.That(NormalEnemyEncounterPolicy.IsEligible(NormalEnemyEncounterBand.Mid, 4), Is.True);
            Assert.That(NormalEnemyEncounterPolicy.IsEligible(NormalEnemyEncounterBand.Late, 7), Is.False);
            Assert.That(NormalEnemyEncounterPolicy.IsEligible(NormalEnemyEncounterBand.Late, 8), Is.True);
            Assert.That(NormalEnemyEncounterPolicy.IsEligible(NormalEnemyEncounterBand.None, 8), Is.False);
            Assert.That(
                NormalEnemyEncounterPolicy.IsEligible(
                    NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid,
                    8),
                Is.False);
        }
    }
}
