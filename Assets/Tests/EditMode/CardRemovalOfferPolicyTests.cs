using System;
using System.Collections.Generic;
using Game.Infrastructure.Randomness;
using Game.Rewards;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardRemovalOfferPolicyTests
    {
        private RewardRemovalPolicyData _data;

        [SetUp]
        public void SetUp()
        {
            _data = ScriptableObject.CreateInstance<RewardRemovalPolicyData>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_data);
        }

        [TestCase(0.1499f, true)]
        [TestCase(0.15f, false)]
        [TestCase(0.1501f, false)]
        public void ShouldInclude_NormalCombat_UsesStrictFifteenPercentBoundary(
            float value,
            bool expected)
        {
            var random = new CountingRandomProvider(value);
            var policy = new CardRemovalOfferPolicy(random, _data);

            Assert.That(
                policy.ShouldInclude(RewardSourceKind.NormalCombat, hasEligibleCard: true),
                Is.EqualTo(expected));
            Assert.That(random.ValueCallCount, Is.EqualTo(1));
        }

        [TestCase(0.4999f, true)]
        [TestCase(0.5f, false)]
        [TestCase(0.5001f, false)]
        public void ShouldInclude_SafeChest_UsesStrictFiftyPercentBoundary(
            float value,
            bool expected)
        {
            var random = new CountingRandomProvider(value);
            var policy = new CardRemovalOfferPolicy(random, _data);

            Assert.That(
                policy.ShouldInclude(RewardSourceKind.SafeChest, hasEligibleCard: true),
                Is.EqualTo(expected));
            Assert.That(random.ValueCallCount, Is.EqualTo(1));
        }

        [Test]
        public void ShouldInclude_BossCombatEligible_AlwaysIncludesWithoutProbabilityRoll()
        {
            var random = new CountingRandomProvider(1f);
            var policy = new CardRemovalOfferPolicy(random, _data);

            Assert.That(
                policy.ShouldInclude(RewardSourceKind.BossCombat, hasEligibleCard: true),
                Is.True);
            Assert.That(random.ValueCallCount, Is.Zero);
            Assert.That(random.RangeCallCount, Is.Zero);
        }

        [TestCase(RewardSourceKind.NormalCombat)]
        [TestCase(RewardSourceKind.BossCombat)]
        [TestCase(RewardSourceKind.SafeChest)]
        public void ShouldInclude_Ineligible_DoesNotConsumeRandom(
            RewardSourceKind source)
        {
            var random = new CountingRandomProvider(0f);
            var policy = new CardRemovalOfferPolicy(random, _data);

            Assert.That(policy.ShouldInclude(source, hasEligibleCard: false), Is.False);
            Assert.That(random.ValueCallCount, Is.Zero);
            Assert.That(random.RangeCallCount, Is.Zero);
        }

        [Test]
        public void PolicyData_DefaultsAndValidationMatchApprovedProbabilities()
        {
            Assert.That(_data.NormalCombatProbability, Is.EqualTo(0.15f));
            Assert.That(_data.BossCombatProbability, Is.EqualTo(1f));
            Assert.That(_data.SafeChestProbability, Is.EqualTo(0.5f));
            Assert.That(_data.TryValidate(out string error), Is.True, error);
        }

        [TestCase(-0.0001f)]
        [TestCase(1.0001f)]
        [TestCase(float.NaN)]
        public void PolicyData_ProbabilityOutsideUnitInterval_FailsValidation(float value)
        {
            _data.NormalCombatProbability = value;

            Assert.That(_data.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain(nameof(_data.NormalCombatProbability)));
        }

        private sealed class CountingRandomProvider : IRandomProvider
        {
            private readonly Queue<float> _values;

            public CountingRandomProvider(params float[] values)
            {
                _values = new Queue<float>(values ?? Array.Empty<float>());
            }

            public int ValueCallCount { get; private set; }

            public int RangeCallCount { get; private set; }

            public int Range(int minInclusive, int maxExclusive)
            {
                RangeCallCount++;
                return minInclusive;
            }

            public float Value
            {
                get
                {
                    ValueCallCount++;
                    return _values.Count > 0 ? _values.Dequeue() : 0f;
                }
            }
        }
    }
}
