using System.Collections.Generic;
using Game.Cards;
using Game.GameFlow;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>층 전환 시 유지되는 런 상태(층 수·보유 덱 운반)를 검증한다 (GAME_STATE_FLOW 22).</summary>
    public sealed class RunProgressTests
    {
        private readonly List<ScriptableObject> _createdObjects = new List<ScriptableObject>();

        [SetUp]
        public void SetUp()
        {
            RunProgress.ResetRun();
        }

        [TearDown]
        public void TearDown()
        {
            RunProgress.ResetRun();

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
        public void NewRun_StartsAtFloorOne_WithNoCarriedDeck()
        {
            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(1));
            Assert.That(RunProgress.ConsumeCarriedDeck(), Is.Null);
        }

        [Test]
        public void AdvanceFloor_IncrementsFloor_AndCarriesDeckCopy()
        {
            var deck = new List<CardData> { CreateCard("a"), CreateCard("b") };

            RunProgress.AdvanceFloor(deck);
            deck.Clear();   // 원본 변형이 운반본에 영향을 주면 안 된다

            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(2));
            IReadOnlyList<CardData> carried = RunProgress.ConsumeCarriedDeck();
            Assert.That(carried, Has.Count.EqualTo(2));
            Assert.That(carried[0].Id, Is.EqualTo("a"));
        }

        [Test]
        public void ConsumeCarriedDeck_IsSingleUse()
        {
            RunProgress.AdvanceFloor(new[] { CreateCard("a") });

            Assert.That(RunProgress.ConsumeCarriedDeck(), Is.Not.Null);
            Assert.That(RunProgress.ConsumeCarriedDeck(), Is.Null);
        }

        [Test]
        public void AdvanceFloor_NullDeck_LeavesNoCarriedDeck()
        {
            RunProgress.AdvanceFloor(null);

            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(2));
            Assert.That(RunProgress.ConsumeCarriedDeck(), Is.Null);
        }

        [Test]
        public void ResetRun_RestoresInitialState()
        {
            RunProgress.AdvanceFloor(new[] { CreateCard("a") });

            RunProgress.ResetRun();

            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(1));
            Assert.That(RunProgress.ConsumeCarriedDeck(), Is.Null);
        }

        private CardData CreateCard(string id)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = id;
            card.DisplayName = id;
            _createdObjects.Add(card);
            return card;
        }
    }
}
