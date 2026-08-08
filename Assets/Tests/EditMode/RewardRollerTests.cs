using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;
using Game.Infrastructure.Randomness;
using Game.Rewards;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// CONTENT_DATA 9.1 보상 롤 검증: 슬롯별 카드 75%/총기 25%, 세트 내 카드 중복 불가,
    /// 빈 총기 슬롯(획득 가능한 총기 미구현), 풀 소진 시 강등.
    /// </summary>
    public sealed class RewardRollerTests
    {
        private readonly List<ScriptableObject> _createdObjects = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject createdObject in _createdObjects)
            {
                if (createdObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObject);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void Roll_ReturnsExactlySlotCountCandidates()
        {
            RewardRoller roller = CreateRoller(poolSize: 5, slotCount: 3, new FakeRandomProvider());

            IReadOnlyList<RewardCandidate> candidates = roller.Roll();

            Assert.That(candidates.Count, Is.EqualTo(3));
        }

        [Test]
        public void Roll_WithRemoval_ReturnsOneSelectableRemovalAndKeepsSlotCount()
        {
            var random = new FakeRandomProvider(
                values: new[] { 0f, 0f },
                rangeValues: new[] { 1, 0, 0 });
            RewardRoller roller = CreateRoller(poolSize: 3, slotCount: 3, random);

            IReadOnlyList<RewardCandidate> candidates = roller.Roll(includeRemoval: true);

            Assert.That(candidates.Count, Is.EqualTo(3));
            Assert.That(candidates[1].Kind, Is.EqualTo(RewardSlotKind.CardRemoval));
            Assert.That(candidates[1].Card, Is.Null);
            Assert.That(candidates[1].Item, Is.Null);
            Assert.That(candidates[1].IsSelectable, Is.True);
            Assert.That(
                candidates.Count(candidate => candidate.Kind == RewardSlotKind.CardRemoval),
                Is.EqualTo(1));
        }

        [Test]
        public void Roll_WithoutRemoval_HasNoRemovalCandidate()
        {
            RewardRoller roller = CreateRoller(
                poolSize: 3,
                slotCount: 3,
                new FakeRandomProvider());

            IReadOnlyList<RewardCandidate> candidates = roller.Roll(includeRemoval: false);

            Assert.That(
                candidates.Count(candidate => candidate.Kind == RewardSlotKind.CardRemoval),
                Is.Zero);
        }

        [Test]
        public void Roll_ValueBelowProbabilityIsCard_AtOrAboveIsGun()
        {
            // 0.74 → 카드, 0.75 → 총, 0.76 → 총 (경계: Value < 0.75)
            var random = new FakeRandomProvider(
                values: new[] { 0.74f, 0.75f, 0.76f },
                rangeValues: new[] { 0 });
            RewardRoller roller = CreateRoller(poolSize: 5, slotCount: 3, random);

            IReadOnlyList<RewardCandidate> candidates = roller.Roll();

            Assert.That(candidates[0].Kind, Is.EqualTo(RewardSlotKind.Card));
            Assert.That(candidates[1].Kind, Is.EqualTo(RewardSlotKind.Gun));
            Assert.That(candidates[2].Kind, Is.EqualTo(RewardSlotKind.Gun));
        }

        [Test]
        public void Roll_AllCards_NoDuplicateCardWithinOneSet()
        {
            var random = new FakeRandomProvider(
                values: new[] { 0f, 0f, 0f },
                rangeValues: new[] { 0, 0, 0 });
            RewardRoller roller = CreateRoller(poolSize: 5, slotCount: 3, random);

            IReadOnlyList<RewardCandidate> candidates = roller.Roll();

            var seen = new HashSet<CardData>();
            for (int i = 0; i < candidates.Count; i++)
            {
                Assert.That(candidates[i].Kind, Is.EqualTo(RewardSlotKind.Card));
                Assert.That(seen.Add(candidates[i].Card), Is.True, $"슬롯 [{i}]의 카드가 중복되었습니다.");
            }
        }

        [Test]
        public void Roll_GunSlot_IsBlankAndNotSelectable()
        {
            var random = new FakeRandomProvider(values: new[] { 1f, 1f, 1f });
            RewardRoller roller = CreateRoller(poolSize: 5, slotCount: 3, random);

            IReadOnlyList<RewardCandidate> candidates = roller.Roll();

            for (int i = 0; i < candidates.Count; i++)
            {
                Assert.That(candidates[i].Kind, Is.EqualTo(RewardSlotKind.Gun));
                Assert.That(candidates[i].Item, Is.Null);
                Assert.That(candidates[i].Card, Is.Null);
                Assert.That(candidates[i].IsSelectable, Is.False);
            }
        }

        [Test]
        public void Roll_CardPoolExhausted_DegradesRemainingSlotsToBlankGun()
        {
            var random = new FakeRandomProvider(
                values: new[] { 0f, 0f, 0f },
                rangeValues: new[] { 0, 0 });
            RewardRoller roller = CreateRoller(poolSize: 2, slotCount: 3, random);

            IReadOnlyList<RewardCandidate> candidates = roller.Roll();

            Assert.That(candidates[0].Kind, Is.EqualTo(RewardSlotKind.Card));
            Assert.That(candidates[1].Kind, Is.EqualTo(RewardSlotKind.Card));
            Assert.That(candidates[2].Kind, Is.EqualTo(RewardSlotKind.Gun));
            Assert.That(candidates[2].IsSelectable, Is.False);
        }

        [Test]
        public void Roll_SameRandomSequence_ProducesSameCandidates()
        {
            List<CardData> pool = CreatePool(4);
            var firstRandom = new FakeRandomProvider(
                values: new[] { 0.5f, 0.9f, 0.1f },
                rangeValues: new[] { 1, 0 });
            var secondRandom = new FakeRandomProvider(
                values: new[] { 0.5f, 0.9f, 0.1f },
                rangeValues: new[] { 1, 0 });

            IReadOnlyList<RewardCandidate> first =
                new RewardRoller(firstRandom, pool, 0.75f, 3).Roll();
            IReadOnlyList<RewardCandidate> second =
                new RewardRoller(secondRandom, pool, 0.75f, 3).Roll();

            Assert.That(first.Count, Is.EqualTo(second.Count));
            for (int i = 0; i < first.Count; i++)
            {
                Assert.That(first[i].Kind, Is.EqualTo(second[i].Kind));
                Assert.That(first[i].Card, Is.SameAs(second[i].Card));
            }
        }

        [Test]
        public void Constructor_InvalidArguments_Throw()
        {
            List<CardData> pool = CreatePool(2);
            var random = new FakeRandomProvider();

            Assert.That(
                () => new RewardRoller(null, pool, 0.75f, 3),
                Throws.TypeOf<ArgumentNullException>());
            Assert.That(
                () => new RewardRoller(random, null, 0.75f, 3),
                Throws.TypeOf<ArgumentNullException>());
            Assert.That(
                () => new RewardRoller(random, new List<CardData>(), 0.75f, 3),
                Throws.TypeOf<ArgumentException>());
            Assert.That(
                () => new RewardRoller(random, new List<CardData> { null }, 0.75f, 3),
                Throws.TypeOf<ArgumentException>());
            Assert.That(
                () => new RewardRoller(random, pool, -0.01f, 3),
                Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(
                () => new RewardRoller(random, pool, 1.01f, 3),
                Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(
                () => new RewardRoller(random, pool, 0.75f, 0),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Constructor_NonFiniteCardProbability_Throws(float probability)
        {
            Assert.That(
                () => new RewardRoller(
                    new FakeRandomProvider(),
                    CreatePool(2),
                    probability,
                    3),
                Throws.TypeOf<ArgumentOutOfRangeException>()
                    .With.Property(nameof(ArgumentOutOfRangeException.ParamName))
                    .EqualTo("cardProbability"));
        }

        [Test]
        public void Constructor_DuplicateCardReference_Throws()
        {
            List<CardData> pool = CreatePool(2);
            pool[1] = pool[0];

            Assert.That(
                () => new RewardRoller(new FakeRandomProvider(), pool, 0.75f, 2),
                Throws.TypeOf<ArgumentException>()
                    .With.Property(nameof(ArgumentException.ParamName))
                    .EqualTo("cardPool"));
        }

        [Test]
        public void Constructor_DistinctCardsWithSameId_Throws()
        {
            List<CardData> pool = CreatePool(2);
            pool[1].Id = pool[0].Id;

            Assert.That(
                () => new RewardRoller(new FakeRandomProvider(), pool, 0.75f, 2),
                Throws.TypeOf<ArgumentException>()
                    .With.Property(nameof(ArgumentException.ParamName))
                    .EqualTo("cardPool"));
        }

        [TestCase(BasicAttackCardCatalog.SlotCardId)]
        [TestCase("card.basic_attack")]
        [TestCase("card-basicattack")]
        [TestCase(BasicAttackCardCatalog.SniperCardId)]
        [TestCase(BasicAttackCardCatalog.RifleCardId)]
        [TestCase(BasicAttackCardCatalog.FlamethrowerCardId)]
        [TestCase(BasicAttackCardCatalog.ShotgunCardId)]
        [TestCase(BasicAttackCardCatalog.GrenadeLauncherCardId)]
        [TestCase(BasicAttackCardCatalog.HandgunCardId)]
        [TestCase("card.basic_defense")]
        public void Constructor_ForbiddenRewardContent_Throws(string cardId)
        {
            List<CardData> pool = CreatePool(1);
            pool[0].Id = cardId;
            if (cardId == BasicAttackCardCatalog.SlotCardId)
            {
                pool[0].CardType = CardType.Slot;
            }

            Assert.That(
                () => new RewardRoller(
                    new FakeRandomProvider(),
                    pool,
                    0.75f,
                    1),
                Throws.TypeOf<ArgumentException>());
        }

        [Test]
        public void Roll_OutOfRangeRandomResult_Throws()
        {
            var random = new FakeRandomProvider(
                values: new[] { 0f },
                rangeValues: new[] { 9 });
            RewardRoller roller = CreateRoller(poolSize: 3, slotCount: 1, random);

            Assert.That(
                () => roller.Roll(),
                Throws.TypeOf<InvalidOperationException>().With.Message.Contains("[0, 3)"));
        }

        private RewardRoller CreateRoller(int poolSize, int slotCount, IRandomProvider random)
        {
            return new RewardRoller(random, CreatePool(poolSize), 0.75f, slotCount);
        }

        private List<CardData> CreatePool(int count)
        {
            var pool = new List<CardData>();
            for (int index = 0; index < count; index++)
            {
                CardData card = ScriptableObject.CreateInstance<CardData>();
                card.Id = $"card-{index}";
                card.DisplayName = $"card-{index}";
                _createdObjects.Add(card);
                pool.Add(card);
            }

            return pool;
        }

        /// <summary>Value와 Range 결과를 순서대로 재생하는 결정적 난수 대역.</summary>
        private sealed class FakeRandomProvider : IRandomProvider
        {
            private readonly Queue<float> _values;
            private readonly Queue<int> _rangeValues;

            public FakeRandomProvider(float[] values = null, int[] rangeValues = null)
            {
                _values = new Queue<float>(values ?? Array.Empty<float>());
                _rangeValues = new Queue<int>(rangeValues ?? Array.Empty<int>());
            }

            public int Range(int minInclusive, int maxExclusive)
            {
                return _rangeValues.Count > 0 ? _rangeValues.Dequeue() : minInclusive;
            }

            public float Value => _values.Count > 0 ? _values.Dequeue() : 0f;
        }
    }
}
