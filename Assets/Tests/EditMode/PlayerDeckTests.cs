using System;
using System.Collections.Generic;
using Game.Cards;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>M7 영구 덱: 시드 복사 격리, 보상 카드 누적, null 방어를 검증한다.</summary>
    public sealed class PlayerDeckTests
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
        public void Constructor_CopiesSeed_SourceMutationDoesNotAffectDeck()
        {
            var seed = new List<CardData> { CreateCard("a"), CreateCard("b") };
            var deck = new PlayerDeck(seed);

            seed.Clear();

            Assert.That(deck.Cards, Has.Count.EqualTo(2));
            Assert.That(deck.Cards[0].Id, Is.EqualTo("a"));
            Assert.That(deck.Cards[1].Id, Is.EqualTo("b"));
        }

        [Test]
        public void Add_AppendsCard_VisibleInCards()
        {
            var deck = new PlayerDeck(new[] { CreateCard("start") });
            CardData reward = CreateCard("reward");

            deck.Add(reward);

            Assert.That(deck.Cards, Has.Count.EqualTo(2));
            Assert.That(deck.Cards[1], Is.SameAs(reward));
        }

        [Test]
        public void NullArguments_Throw()
        {
            Assert.That(
                () => new PlayerDeck(null),
                Throws.TypeOf<ArgumentNullException>());

            var deck = new PlayerDeck(Array.Empty<CardData>());
            Assert.That(
                () => deck.Add(null),
                Throws.TypeOf<ArgumentNullException>());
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
