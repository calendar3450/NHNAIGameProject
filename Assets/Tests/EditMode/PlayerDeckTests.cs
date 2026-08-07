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

        [Test]
        public void RemovalTransaction_DuplicateReference_AppliesAndRollsBackExactIndex()
        {
            CardData slot = CreateSlot();
            CardData duplicate = CreateCard("duplicate");
            CardData tail = CreateCard("tail");
            var deck = new PlayerDeck(
                new[] { slot, duplicate, duplicate, tail });

            Assert.That(
                deck.TryPrepareRemoveAt(
                    2,
                    duplicate,
                    out PlayerDeck.PreparedRemoval transaction,
                    out PermanentDeckRemovalFailureReason prepareFailure),
                Is.True,
                prepareFailure.ToString());
            Assert.That(deck.TryApplyRemoval(transaction, out _), Is.True);
            Assert.That(deck.Cards,
                Is.EqualTo(new[] { slot, duplicate, tail }));

            Assert.That(deck.TryRollbackRemoval(transaction, out _), Is.True);
            Assert.That(deck.Cards,
                Is.EqualTo(new[] { slot, duplicate, duplicate, tail }));
            Assert.That(deck.Cards[2], Is.SameAs(duplicate));
        }

        [Test]
        public void TryRemoveAt_LastSlotOrExpectedMismatch_DoesNotMutateDeck()
        {
            CardData slot = CreateSlot();
            CardData keep = CreateCard("keep");
            CardData foreign = CreateCard("foreign");
            var deck = new PlayerDeck(new[] { slot, keep });

            Assert.That(
                deck.TryRemoveAt(
                    0,
                    slot,
                    out _,
                    out PermanentDeckRemovalFailureReason slotFailure),
                Is.False);
            Assert.That(slotFailure,
                Is.EqualTo(PermanentDeckRemovalFailureReason.LastBasicAttackSlot));
            Assert.That(
                deck.TryRemoveAt(
                    1,
                    foreign,
                    out _,
                    out PermanentDeckRemovalFailureReason mismatchFailure),
                Is.False);
            Assert.That(mismatchFailure,
                Is.EqualTo(PermanentDeckRemovalFailureReason.ExpectedCardMismatch));
            Assert.That(deck.Cards, Is.EqualTo(new[] { slot, keep }));
        }

        [Test]
        public void AppliedRemoval_RejectsAddAndStillRollsBackOriginalOrder()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var deck = new PlayerDeck(new[] { slot, removable });
            Assert.That(
                deck.TryPrepareRemoveAt(
                    1,
                    removable,
                    out PlayerDeck.PreparedRemoval transaction,
                    out _),
                Is.True);
            Assert.That(deck.TryApplyRemoval(transaction, out _), Is.True);

            CardData added = CreateCard("added");
            Assert.Throws<InvalidOperationException>(() => deck.Add(added));
            Assert.That(deck.Cards, Is.EqualTo(new[] { slot }));

            Assert.That(deck.TryRollbackRemoval(transaction, out _), Is.True);
            Assert.That(deck.Cards, Is.EqualTo(new[] { slot, removable }));
            Assert.DoesNotThrow(() => deck.Add(added));
            Assert.That(deck.Cards, Is.EqualTo(new[] { slot, removable, added }));
        }

        [Test]
        public void PreparedRemoval_IsSingleOwnerAndRollbackReleasesMutationLock()
        {
            CardData slot = CreateSlot();
            CardData first = CreateCard("first");
            CardData second = CreateCard("second");
            var deck = new PlayerDeck(new[] { slot, first, second });
            Assert.That(
                deck.TryPrepareRemoveAt(
                    1,
                    first,
                    out PlayerDeck.PreparedRemoval transaction,
                    out _),
                Is.True);

            Assert.That(
                deck.TryPrepareRemoveAt(2, second, out _, out _),
                Is.False);
            Assert.Throws<InvalidOperationException>(() =>
                deck.Add(CreateCard("blocked")));

            Assert.That(deck.TryRollbackRemoval(transaction, out _), Is.True);
            Assert.DoesNotThrow(() => deck.Add(CreateCard("allowed")));
        }

        private CardData CreateCard(string id)
        {
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = CardEffectType.GainBlock;
            effect.TargetRule = CardTargetRule.Self;
            effect.BaseValue = 1;
            _createdObjects.Add(effect);

            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = id;
            card.DisplayName = id;
            card.CardType = CardType.Defense;
            card.TargetType = CardTargetType.Self;
            card.Effects = new[] { effect };
            card.Tags = Array.Empty<string>();
            _createdObjects.Add(card);
            return card;
        }

        private CardData CreateSlot()
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = BasicAttackCardCatalog.SlotCardId;
            card.DisplayName = "Basic Attack Slot";
            card.Cost = 0;
            card.CardType = CardType.Slot;
            card.TargetType = CardTargetType.Self;
            card.Effects = Array.Empty<CardEffectData>();
            _createdObjects.Add(card);
            return card;
        }
    }
}
