using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class NormalEnemyEncounterPolicyTests
    {
        [Test]
        public void EarlyBand_AllowsOnlyEarly()
        {
            NormalEnemyEncounterBand eligible =
                NormalEnemyEncounterPolicy.GetEligibleBands(NormalEnemyEncounterBand.Early);

            Assert.That(eligible, Is.EqualTo(NormalEnemyEncounterBand.Early));
        }

        [Test]
        public void MidBand_AllowsEarlyAndMid()
        {
            NormalEnemyEncounterBand eligible =
                NormalEnemyEncounterPolicy.GetEligibleBands(NormalEnemyEncounterBand.Mid);

            Assert.That(
                eligible,
                Is.EqualTo(NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid));
        }

        [Test]
        public void LateBand_AllowsAllBands()
        {
            NormalEnemyEncounterBand eligible =
                NormalEnemyEncounterPolicy.GetEligibleBands(NormalEnemyEncounterBand.Late);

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
                () => NormalEnemyEncounterPolicy.CreatePlan(0, NormalEnemyEncounterBand.Early));
        }

        [Test]
        public void LateBandBeyondDirectRoute_UsesLateComposition()
        {
            RoomEncounterPlan plan = NormalEnemyEncounterPolicy.CreatePlan(
                9,
                NormalEnemyEncounterBand.Late);

            Assert.That(plan.GraphDistance, Is.EqualTo(9));
            Assert.That(plan.EliteBand, Is.EqualTo(NormalEnemyEncounterBand.Late));
            Assert.That(plan.TotalWeakEnemyCount, Is.EqualTo(4));
        }

        [Test]
        public void EncounterPlan_UsesAssignedBandForWeakCountsAndReinforcement()
        {
            RoomEncounterPlan early = NormalEnemyEncounterPolicy.CreatePlan(
                2,
                NormalEnemyEncounterBand.Early);
            RoomEncounterPlan mid = NormalEnemyEncounterPolicy.CreatePlan(
                4,
                NormalEnemyEncounterBand.Mid);
            RoomEncounterPlan late = NormalEnemyEncounterPolicy.CreatePlan(
                6,
                NormalEnemyEncounterBand.Late);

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

        [Test]
        public void EncounterPlan_UsesAssignedBandInsteadOfFixedDistanceThresholds()
        {
            RoomEncounterPlan plan = NormalEnemyEncounterPolicy.CreatePlan(
                5,
                NormalEnemyEncounterBand.Mid);

            Assert.That(plan.GraphDistance, Is.EqualTo(5));
            Assert.That(plan.EliteBand, Is.EqualTo(NormalEnemyEncounterBand.Mid));
            Assert.That(plan.TotalWeakEnemyCount, Is.EqualTo(3));
            Assert.That(
                plan.EligibleBands,
                Is.EqualTo(NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid));
        }

        [TestCase(NormalEnemyEncounterBand.None)]
        [TestCase(NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid)]
        public void EncounterPlan_RejectsNonTierBand(NormalEnemyEncounterBand band)
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(
                () => NormalEnemyEncounterPolicy.CreatePlan(3, band));
        }
    }
}
