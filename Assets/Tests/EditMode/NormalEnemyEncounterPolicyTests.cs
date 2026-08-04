using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class NormalEnemyEncounterPolicyTests
    {
        [TestCase(1)]
        [TestCase(2)]
        public void EarlyDistance_AllowsOnlyEarly(int graphDistance)
        {
            NormalEnemyEncounterBand eligible =
                NormalEnemyEncounterPolicy.GetEligibleBandsForGraphDistance(graphDistance);

            Assert.That(eligible, Is.EqualTo(NormalEnemyEncounterBand.Early));
        }

        [TestCase(3)]
        [TestCase(4)]
        public void MidDistance_AllowsEarlyAndMid(int graphDistance)
        {
            NormalEnemyEncounterBand eligible =
                NormalEnemyEncounterPolicy.GetEligibleBandsForGraphDistance(graphDistance);

            Assert.That(
                eligible,
                Is.EqualTo(NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid));
        }

        [TestCase(5)]
        [TestCase(6)]
        public void LateDistance_AllowsAllBands(int graphDistance)
        {
            NormalEnemyEncounterBand eligible =
                NormalEnemyEncounterPolicy.GetEligibleBandsForGraphDistance(graphDistance);

            Assert.That(
                eligible,
                Is.EqualTo(
                    NormalEnemyEncounterBand.Early
                    | NormalEnemyEncounterBand.Mid
                    | NormalEnemyEncounterBand.Late));
        }

        [Test]
        public void NonPositiveNormalCombatDistance_IsRejected()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(
                () => NormalEnemyEncounterPolicy.GetEligibleBandsForGraphDistance(0));
        }

        [Test]
        public void DistanceBeyondDirectRoute_RemainsInLateBand()
        {
            RoomEncounterPlan plan = NormalEnemyEncounterPolicy.CreatePlan(9);

            Assert.That(plan.GraphDistance, Is.EqualTo(9));
            Assert.That(plan.EliteBand, Is.EqualTo(NormalEnemyEncounterBand.Late));
            Assert.That(plan.TotalWeakEnemyCount, Is.EqualTo(4));
        }

        [Test]
        public void EncounterPlan_UsesOnlyGraphDistanceForBandsWeakCountsAndReinforcement()
        {
            RoomEncounterPlan early = NormalEnemyEncounterPolicy.CreatePlan(2);
            RoomEncounterPlan mid = NormalEnemyEncounterPolicy.CreatePlan(4);
            RoomEncounterPlan late = NormalEnemyEncounterPolicy.CreatePlan(6);

            Assert.That(early.TotalWeakEnemyCount, Is.EqualTo(2));
            Assert.That(mid.TotalWeakEnemyCount, Is.EqualTo(3));
            Assert.That(late.TotalWeakEnemyCount, Is.EqualTo(4));
            Assert.That(early.ReinforcementWeakEnemyCount, Is.Zero);
            Assert.That(mid.ReinforcementWeakEnemyCount, Is.EqualTo(1));
            Assert.That(late.ReinforcementWeakEnemyCount, Is.EqualTo(1));
            Assert.That(mid.EliteBand, Is.EqualTo(NormalEnemyEncounterBand.Mid));
            Assert.That(late.EliteBand, Is.EqualTo(NormalEnemyEncounterBand.Late));
            Assert.That(
                (mid.EligibleBands & NormalEnemyEncounterBand.Late),
                Is.EqualTo(NormalEnemyEncounterBand.None));
        }
    }
}
