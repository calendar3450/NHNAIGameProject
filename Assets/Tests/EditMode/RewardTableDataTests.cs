using System.Collections.Generic;
using Game.Cards;
using Game.Rewards;
using Game.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>RewardTableData.TryValidate의 콘텐츠 제작 오류 검출을 검증한다 (CONTENT_DATA 9.1).</summary>
    public sealed class RewardTableDataTests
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
        public void TryValidate_ValidTable_ReturnsTrue()
        {
            RewardTableData table = CreateValidTable();

            bool valid = table.TryValidate(out string error);

            Assert.That(valid, Is.True);
            Assert.That(error, Is.Empty);
        }

        [Test]
        public void TryValidate_EmptyId_Fails()
        {
            RewardTableData table = CreateValidTable();
            table.Id = " ";

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("Id"));
        }

        [Test]
        public void TryValidate_EmptyCardPool_Fails()
        {
            RewardTableData table = CreateValidTable();
            table.CardPool = System.Array.Empty<CardData>();

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("CardPool"));
        }

        [Test]
        public void TryValidate_NullCardPoolEntry_FailsWithIndex()
        {
            RewardTableData table = CreateValidTable();
            table.CardPool = new CardData[] { table.CardPool[0], null };

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("CardPool[1]"));
        }

        [Test]
        public void TryValidate_DuplicateCardReference_Fails()
        {
            RewardTableData table = CreateValidTable();
            CardData card = table.CardPool[0];
            table.CardPool = new[] { card, card };

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("CardPool[1]"));
            Assert.That(error, Does.Contain(card.Id));
        }

        [Test]
        public void TryValidate_DistinctCardsWithSameId_Fails()
        {
            RewardTableData table = CreateValidTable();
            CardData duplicate = ScriptableObject.CreateInstance<CardData>();
            duplicate.Id = table.CardPool[0].Id;
            duplicate.DisplayName = "duplicate";
            _createdObjects.Add(duplicate);
            table.CardPool = new[] { table.CardPool[0], duplicate };

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("CardPool[1]"));
            Assert.That(error, Does.Contain(duplicate.Id));
        }

        [Test]
        public void TryValidate_ProbabilityOutOfRange_Fails()
        {
            RewardTableData table = CreateValidTable();
            table.CardProbability = 1.5f;

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("CardProbability"));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void TryValidate_NonFiniteCardProbability_Fails(float probability)
        {
            RewardTableData table = CreateValidTable();
            table.CardProbability = probability;

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("CardProbability"));
        }

        [Test]
        public void TryValidate_SlotCountBelowOne_Fails()
        {
            RewardTableData table = CreateValidTable();
            table.SlotCount = 0;

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("SlotCount"));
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
        public void TryValidate_ForbiddenBasicAttackContent_Fails(string cardId)
        {
            RewardTableData table = CreateValidTable();
            table.CardPool[0].Id = cardId;
            if (cardId == BasicAttackCardCatalog.SlotCardId)
            {
                table.CardPool[0].CardType = CardType.Slot;
            }

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain(cardId));
        }

        [Test]
        public void TryValidate_OrdinaryCard_ReturnsTrue()
        {
            RewardTableData table = CreateValidTable();
            table.CardPool[0].Id = "card.ordinary.reward";
            table.CardPool[0].CardType = CardType.Attack;

            Assert.That(table.TryValidate(out string error), Is.True, error);
        }

        [Test]
        public void TryValidate_BossTableWithGuaranteedGunAndPool_ReturnsTrue()
        {
            RewardTableData table = CreateValidTable();
            table.SlotCount = 5;
            table.GunPool = new[] { CreateWeapon("weapon.rifle") };
            table.GuaranteedGunSlots = 1;

            Assert.That(table.TryValidate(out string error), Is.True, error);
        }

        [Test]
        public void TryValidate_NullGunPoolEntry_FailsWithIndex()
        {
            RewardTableData table = CreateValidTable();
            table.GunPool = new WeaponData[] { CreateWeapon("weapon.rifle"), null };

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("GunPool[1]"));
        }

        [Test]
        public void TryValidate_GuaranteedGunSlotsExceedSlotCount_Fails()
        {
            RewardTableData table = CreateValidTable();
            table.GunPool = new[] { CreateWeapon("weapon.rifle") };
            table.GuaranteedGunSlots = table.SlotCount + 1;

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("GuaranteedGunSlots"));
        }

        [Test]
        public void TryValidate_GuaranteedGunSlotsLeaveNoRemovalSlot_Fails()
        {
            RewardTableData table = CreateValidTable();
            table.GuaranteedGunSlots = table.SlotCount;

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("제거 예약 슬롯"));
        }

        [Test]
        public void TryValidate_GuaranteedGunWithoutGunPool_Fails()
        {
            RewardTableData table = CreateValidTable();
            table.GunPool = System.Array.Empty<WeaponData>();
            table.GuaranteedGunSlots = 1;

            Assert.That(table.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("GunPool"));
        }

        private WeaponData CreateWeapon(string id)
        {
            WeaponData weapon = ScriptableObject.CreateInstance<WeaponData>();
            weapon.Id = id;
            weapon.DisplayName = id;
            _createdObjects.Add(weapon);
            return weapon;
        }

        private RewardTableData CreateValidTable()
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = "card-0";
            card.DisplayName = "card-0";
            _createdObjects.Add(card);

            RewardTableData table = ScriptableObject.CreateInstance<RewardTableData>();
            table.Id = "reward-normal";
            table.CardPool = new[] { card };
            table.CardProbability = 0.75f;
            table.SlotCount = 3;
            _createdObjects.Add(table);
            return table;
        }
    }
}
