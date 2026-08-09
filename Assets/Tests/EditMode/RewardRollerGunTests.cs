using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Infrastructure.Randomness;
using Game.Items;
using Game.Rewards;
using Game.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// CONTENT_DATA 9.2 보스 보상 롤 검증: 확정 총기 슬롯의 무작위 배치, 총기 풀 세트 내
    /// 중복 불가, 카드 풀 소진 시 총기 강등, 총기 풀 소진 시 카드 강등(두 풀 모두
    /// 소진된 경우에만 빈칸).
    /// </summary>
    public sealed class RewardRollerGunTests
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
        public void Roll_GuaranteedGunSlot_PlacedAtRandomSlotWithSelectableGun()
        {
            List<WeaponData> guns = CreateGuns(2);
            // Range 소비 순서: 확정 슬롯 위치(1) → 슬롯0 카드(0) → 확정 슬롯 총기(0) → 슬롯2 카드(0)
            var random = new FakeRandomProvider(
                values: new[] { 0f, 0f },
                rangeValues: new[] { 1, 0, 0, 0 });
            RewardRoller roller = CreateRoller(
                poolSize: 3, slotCount: 3, random, guns, guaranteedGunSlots: 1);

            IReadOnlyList<RewardCandidate> candidates = roller.Roll();

            Assert.That(candidates[0].Kind, Is.EqualTo(RewardSlotKind.Card));
            Assert.That(candidates[1].Kind, Is.EqualTo(RewardSlotKind.Gun));
            Assert.That(candidates[1].Item, Is.Not.Null);
            Assert.That(candidates[1].IsSelectable, Is.True);
            Assert.That(((GunItem)candidates[1].Item).Weapon, Is.SameAs(guns[0]));
            Assert.That(candidates[2].Kind, Is.EqualTo(RewardSlotKind.Card));
        }

        [Test]
        public void Roll_GunSlots_NoDuplicateGunWithinOneSet_AndCardWhenExhausted()
        {
            List<WeaponData> guns = CreateGuns(2);
            // 세 슬롯 모두 총 굴림(1f) — 총기 2정 소진 후 마지막 슬롯은 카드로 강등 (??? 빈칸 금지)
            var random = new FakeRandomProvider(
                values: new[] { 1f, 1f, 1f },
                rangeValues: new[] { 0, 0, 0 });
            RewardRoller roller = CreateRoller(
                poolSize: 3, slotCount: 3, random, guns, guaranteedGunSlots: 0);

            IReadOnlyList<RewardCandidate> candidates = roller.Roll();

            Assert.That(((GunItem)candidates[0].Item).Weapon, Is.SameAs(guns[0]));
            Assert.That(((GunItem)candidates[1].Item).Weapon, Is.SameAs(guns[1]));
            Assert.That(candidates[2].Kind, Is.EqualTo(RewardSlotKind.Card));
            Assert.That(candidates[2].Card, Is.Not.Null);
            Assert.That(candidates[2].IsSelectable, Is.True);
        }

        [Test]
        public void Roll_CardPoolExhausted_FallsBackToGunWhenAvailable()
        {
            List<WeaponData> guns = CreateGuns(1);
            // 세 슬롯 모두 카드 굴림(0f) — 카드 1장 소진 후 총기 강등, 총기도 소진되면 빈칸
            var random = new FakeRandomProvider(
                values: new[] { 0f, 0f, 0f },
                rangeValues: new[] { 0, 0 });
            RewardRoller roller = CreateRoller(
                poolSize: 1, slotCount: 3, random, guns, guaranteedGunSlots: 0);

            IReadOnlyList<RewardCandidate> candidates = roller.Roll();

            Assert.That(candidates[0].Kind, Is.EqualTo(RewardSlotKind.Card));
            Assert.That(candidates[1].Kind, Is.EqualTo(RewardSlotKind.Gun));
            Assert.That(candidates[1].Item, Is.Not.Null);
            Assert.That(candidates[2].Kind, Is.EqualTo(RewardSlotKind.Gun));
            Assert.That(candidates[2].Item, Is.Null);
        }

        [Test]
        public void Constructor_GuaranteedGunWithoutGunPool_Throws()
        {
            Assert.That(
                () => CreateRoller(
                    poolSize: 3, slotCount: 3, new FakeRandomProvider(),
                    guns: new List<WeaponData>(), guaranteedGunSlots: 1),
                Throws.TypeOf<ArgumentException>());

            Assert.That(
                () => new RewardRoller(
                    new FakeRandomProvider(), CreatePool(3), 0.75f, 3,
                    gunPool: null, guaranteedGunSlots: 1),
                Throws.TypeOf<ArgumentException>());
        }

        [Test]
        public void Constructor_GuaranteedGunSlotsAboveSlotCount_Throws()
        {
            Assert.That(
                () => CreateRoller(
                    poolSize: 3, slotCount: 3, new FakeRandomProvider(),
                    guns: CreateGuns(2), guaranteedGunSlots: 4),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void Roll_RemovalAndGuaranteedGun_UseDifferentSlots()
        {
            List<WeaponData> guns = CreateGuns(1);
            var random = new FakeRandomProvider(
                values: new[] { 0f, 0f, 0f },
                rangeValues: new[] { 1, 1, 0, 0, 0 });
            RewardRoller roller = CreateRoller(
                poolSize: 3,
                slotCount: 3,
                random,
                guns,
                guaranteedGunSlots: 1);

            IReadOnlyList<RewardCandidate> candidates = roller.Roll(includeRemoval: true);

            Assert.That(candidates.Count, Is.EqualTo(3));
            Assert.That(candidates[1].Kind, Is.EqualTo(RewardSlotKind.CardRemoval));
            Assert.That(candidates[2].Kind, Is.EqualTo(RewardSlotKind.Gun));
            Assert.That(candidates[2].Item, Is.Not.Null);
        }

        [Test]
        public void Roll_ReservedSlotSumAboveSlotCount_Throws()
        {
            RewardRoller roller = CreateRoller(
                poolSize: 3,
                slotCount: 1,
                new FakeRandomProvider(),
                CreateGuns(1),
                guaranteedGunSlots: 1);

            Assert.That(
                () => roller.Roll(includeRemoval: true),
                Throws.TypeOf<InvalidOperationException>());
        }

        private RewardRoller CreateRoller(
            int poolSize,
            int slotCount,
            IRandomProvider random,
            List<WeaponData> guns,
            int guaranteedGunSlots)
        {
            return new RewardRoller(
                random, CreatePool(poolSize), 0.75f, slotCount, guns, guaranteedGunSlots);
        }

        private List<CardData> CreatePool(int size)
        {
            var pool = new List<CardData>(size);
            for (int i = 0; i < size; i++)
            {
                CardData card = ScriptableObject.CreateInstance<CardData>();
                card.Id = $"card-{i}";
                card.DisplayName = $"card-{i}";
                _createdObjects.Add(card);
                pool.Add(card);
            }

            return pool;
        }

        private List<WeaponData> CreateGuns(int count)
        {
            var guns = new List<WeaponData>(count);
            for (int i = 0; i < count; i++)
            {
                WeaponData weapon = ScriptableObject.CreateInstance<WeaponData>();
                weapon.Id = $"weapon-{i}";
                weapon.DisplayName = $"weapon-{i}";
                _createdObjects.Add(weapon);
                guns.Add(weapon);
            }

            return guns;
        }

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
