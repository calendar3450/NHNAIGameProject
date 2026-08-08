using Game.Cards;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class PlayerAttackCardBalanceTests
    {
        [TestCase(0, 1.5f, 0)]
        [TestCase(3, 1.5f, 4)]
        [TestCase(5, 1.5f, 7)]
        [TestCase(20, 1f, 20)]
        [TestCase(20, 0f, 20)]
        public void FinalDirectDamage_UsesFloorAndLegacyIdentity(
            int cardSpecificDamage,
            float multiplier,
            int expectedDamage)
        {
            bool success = CardEffectResolver.TryCalculateFinalDirectDamage(
                cardSpecificDamage,
                multiplier,
                out int damage);

            Assert.That(success, Is.True);
            Assert.That(damage, Is.EqualTo(expectedDamage));
        }

        [TestCase(-1, 1f)]
        [TestCase(1, -1f)]
        [TestCase(2147483647, 2f)]
        public void FinalDirectDamage_RejectsInvalidOrOverflowingValues(
            int cardSpecificDamage,
            float multiplier)
        {
            Assert.That(
                CardEffectResolver.TryCalculateFinalDirectDamage(
                    cardSpecificDamage,
                    multiplier,
                    out _),
                Is.False);
        }

        [Test]
        public void FinalDirectDamage_RejectsNonFiniteMultipliers()
        {
            Assert.That(
                CardEffectResolver.TryCalculateFinalDirectDamage(
                    1,
                    float.NaN,
                    out _),
                Is.False);
            Assert.That(
                CardEffectResolver.TryCalculateFinalDirectDamage(
                    1,
                    float.PositiveInfinity,
                    out _),
                Is.False);
        }

        [TestCase(0, 3)]
        [TestCase(2, 5)]
        [TestCase(5, 8)]
        [TestCase(12, 15)]
        public void ShieldBash_AddsThreeToCurrentBlock(int block, int expectedDamage)
        {
            Assert.That(
                CardEffectResolver.TryCalculateFinalDirectDamage(
                    3 + block,
                    1f,
                    out int finalDamage),
                Is.True);
            Assert.That(finalDamage, Is.EqualTo(expectedDamage));
        }

        [TestCase(1, 2)]
        [TestCase(2, 4)]
        [TestCase(5, 10)]
        [TestCase(12, 24)]
        public void ShieldThrow_DoublesCurrentBlock(int block, int expectedDamage)
        {
            Assert.That(
                CardEffectResolver.TryCalculateFinalDirectDamage(
                    block * 2,
                    1f,
                    out int finalDamage),
                Is.True);
            Assert.That(finalDamage, Is.EqualTo(expectedDamage));
        }

        [TestCase(1, 7)]
        [TestCase(2, 15)]
        [TestCase(3, 22)]
        [TestCase(4, 30)]
        [TestCase(5, 37)]
        public void Incinerate_UsesApprovedBurnBoundaries(
            int burnStacks,
            int expectedDamage)
        {
            Assert.That(
                CardEffectResolver.TryCalculateFinalDirectDamage(
                    burnStacks * 5,
                    1.5f,
                    out int finalDamage),
                Is.True);
            Assert.That(finalDamage, Is.EqualTo(expectedDamage));
        }

        [Test]
        public void CardEffectData_FinalMultiplierValidationAcceptsLegacyZero()
        {
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            try
            {
                effect.EffectType = CardEffectType.Damage;
                effect.TargetRule = CardTargetRule.SelectedTarget;
                effect.BaseValue = 1;
                effect.StackCount = 1;
                effect.FinalDamageMultiplier = 0f;

                Assert.That(effect.TryValidate(out string error), Is.True, error);

                effect.FinalDamageMultiplier = -0.1f;
                Assert.That(effect.TryValidate(out error), Is.False);
                Assert.That(error, Does.Contain("FinalDamageMultiplier"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(effect);
            }
        }
    }
}
