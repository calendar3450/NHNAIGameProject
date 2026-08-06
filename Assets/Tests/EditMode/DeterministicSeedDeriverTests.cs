using System;
using Game.GameFlow.ProceduralLevel;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class DeterministicSeedDeriverTests
    {
        [TestCase(0L)]
        [TestCase(-1L)]
        [TestCase(long.MaxValue)]
        [TestCase(long.MinValue)]
        public void SameStableKey_AlwaysReturnsSameSeeds(long dungeonSeed)
        {
            ulong first = DeterministicSeedDeriver.DeriveCompositionSeed(
                dungeonSeed,
                "room.ordinal.07",
                2);
            ulong second = DeterministicSeedDeriver.DeriveCompositionSeed(
                dungeonSeed,
                "room.ordinal.07",
                2);

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void CompositionAndPlacementDomains_AreSeparated()
        {
            ulong composition = DeterministicSeedDeriver.DeriveCompositionSeed(
                42,
                "room.ordinal.03",
                1);
            ulong placement = DeterministicSeedDeriver.DerivePlacementSeed(
                42,
                "room.ordinal.03",
                1,
                0);

            Assert.That(placement, Is.Not.EqualTo(composition));
        }

        [Test]
        public void StableRoomWaveAndSpawnParts_ChangeDerivedSeed()
        {
            ulong baseline = DeterministicSeedDeriver.DerivePlacementSeed(
                123,
                "room.ordinal.01",
                0,
                0);

            Assert.That(
                DeterministicSeedDeriver.DerivePlacementSeed(
                    123,
                    "room.ordinal.02",
                    0,
                    0),
                Is.Not.EqualTo(baseline));
            Assert.That(
                DeterministicSeedDeriver.DerivePlacementSeed(
                    123,
                    "room.ordinal.01",
                    1,
                    0),
                Is.Not.EqualTo(baseline));
            Assert.That(
                DeterministicSeedDeriver.DerivePlacementSeed(
                    123,
                    "room.ordinal.01",
                    0,
                    1),
                Is.Not.EqualTo(baseline));
        }

        [Test]
        public void BlankStableRoomId_IsRejected()
        {
            Assert.Throws<ArgumentException>(
                () => DeterministicSeedDeriver.DeriveCompositionSeed(0, " ", 0));
        }

        [Test]
        public void FixedArityMixers_PreserveEstablishedOutputs()
        {
            Assert.That(
                DeterministicSeedDeriver.DeriveCompositionSeed(
                    42,
                    "room.ordinal.03",
                    1),
                Is.EqualTo(6158167988692875909UL));
            Assert.That(
                DeterministicSeedDeriver.DerivePlacementSeed(
                    42,
                    "room.ordinal.03",
                    1,
                    0),
                Is.EqualTo(8913531743456975176UL));
            Assert.That(
                DeterministicSeedDeriver.DeriveCandidateRank(
                    123UL,
                    "enemy.a",
                    2),
                Is.EqualTo(1616404186160518299UL));
        }
    }
}
