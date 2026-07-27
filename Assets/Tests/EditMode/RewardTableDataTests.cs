using System.Collections.Generic;
using Game.Cards;
using Game.Rewards;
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
        public void TryValidate_ProbabilityOutOfRange_Fails()
        {
            RewardTableData table = CreateValidTable();
            table.CardProbability = 1.5f;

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
        [TestCase(BasicAttackCardCatalog.PistolCardId)]
        [TestCase(BasicAttackCardCatalog.RifleCardId)]
        [TestCase(BasicAttackCardCatalog.FlamethrowerCardId)]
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
