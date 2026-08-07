using System;
using System.Collections.Generic;
using Game.Cards;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class PermanentDeckRemovalPolicyTests
    {
        private readonly List<ScriptableObject> _assets =
            new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            for (int index = 0; index < _assets.Count; index++)
            {
                UnityEngine.Object.DestroyImmediate(_assets[index]);
            }

            _assets.Clear();
        }

        [Test]
        public void Evaluate_NonBasicCard_IsEligible()
        {
            CardData slot = CreateSlot();
            CardData defense = CreateCard("card.defense", CardType.Defense);

            PermanentDeckRemovalEvaluation result =
                PermanentDeckRemovalPolicy.Evaluate(
                    new[] { slot, defense },
                    1,
                    defense);

            Assert.That(result.IsEligible, Is.True);
            Assert.That(result.FailureReason,
                Is.EqualTo(PermanentDeckRemovalFailureReason.None));
        }

        [Test]
        public void Evaluate_OneOfMultipleBasicSlots_IsEligible()
        {
            CardData slot = CreateSlot();

            PermanentDeckRemovalEvaluation result =
                PermanentDeckRemovalPolicy.Evaluate(
                    new[] { slot, slot },
                    1,
                    slot);

            Assert.That(result.IsEligible, Is.True);
            Assert.That(result.Index, Is.EqualTo(1));
            Assert.That(result.Card, Is.SameAs(slot));
        }

        [Test]
        public void Evaluate_DuplicateReference_PreservesRequestedIndex()
        {
            CardData slot = CreateSlot();
            CardData duplicate = CreateCard("card.duplicate", CardType.Defense);
            CardData tail = CreateCard("card.tail", CardType.Defense);

            PermanentDeckRemovalEvaluation result =
                PermanentDeckRemovalPolicy.Evaluate(
                    new[] { slot, duplicate, duplicate, tail },
                    2,
                    duplicate);

            Assert.That(result.IsEligible, Is.True);
            Assert.That(result.Index, Is.EqualTo(2));
            Assert.That(result.Card, Is.SameAs(duplicate));
        }

        [TestCase(-1)]
        [TestCase(2)]
        public void Evaluate_OutOfRange_IsRejected(int index)
        {
            CardData slot = CreateSlot();

            PermanentDeckRemovalEvaluation result =
                PermanentDeckRemovalPolicy.Evaluate(
                    new[] { slot, CreateCard("card.keep", CardType.Defense) },
                    index);

            Assert.That(result.IsEligible, Is.False);
            Assert.That(result.FailureReason,
                Is.EqualTo(PermanentDeckRemovalFailureReason.IndexOutOfRange));
            Assert.That(result.Card, Is.Null);
        }

        [Test]
        public void Evaluate_ExpectedReferenceMismatch_IsRejected()
        {
            CardData slot = CreateSlot();
            CardData actual = CreateCard("card.actual", CardType.Defense);
            CardData expected = CreateCard("card.expected", CardType.Defense);

            PermanentDeckRemovalEvaluation result =
                PermanentDeckRemovalPolicy.Evaluate(
                    new[] { slot, actual },
                    1,
                    expected);

            Assert.That(result.IsEligible, Is.False);
            Assert.That(result.FailureReason,
                Is.EqualTo(PermanentDeckRemovalFailureReason.ExpectedCardMismatch));
            Assert.That(result.Card, Is.SameAs(actual));
        }

        [Test]
        public void Evaluate_LastBasicAttackSlot_IsRejected()
        {
            CardData slot = CreateSlot();

            PermanentDeckRemovalEvaluation result =
                PermanentDeckRemovalPolicy.Evaluate(
                    new[] { slot, CreateCard("card.keep", CardType.Defense) },
                    0,
                    slot);

            Assert.That(result.IsEligible, Is.False);
            Assert.That(result.FailureReason,
                Is.EqualTo(PermanentDeckRemovalFailureReason.LastBasicAttackSlot));
            Assert.That(result.Card, Is.SameAs(slot));
        }

        [Test]
        public void Evaluate_SingleBasicAttackSlot_IsRejectedAsLastBasicAttackSlot()
        {
            CardData slot = CreateSlot();

            PermanentDeckRemovalEvaluation result =
                PermanentDeckRemovalPolicy.Evaluate(new[] { slot }, 0, slot);

            Assert.That(result.IsEligible, Is.False);
            Assert.That(result.FailureReason,
                Is.EqualTo(PermanentDeckRemovalFailureReason.LastBasicAttackSlot));
            Assert.That(result.Card, Is.SameAs(slot));
        }

        [Test]
        public void Evaluate_NullOrEmptyOrNullCardDeck_IsRejectedStably()
        {
            Assert.That(
                PermanentDeckRemovalPolicy.Evaluate(null, 0).FailureReason,
                Is.EqualTo(PermanentDeckRemovalFailureReason.DeckMissing));
            Assert.That(
                PermanentDeckRemovalPolicy.Evaluate(Array.Empty<CardData>(), 0)
                    .FailureReason,
                Is.EqualTo(PermanentDeckRemovalFailureReason.DeckEmpty));

            CardData slot = CreateSlot();
            PermanentDeckRemovalEvaluation damagedOther =
                PermanentDeckRemovalPolicy.Evaluate(
                    new CardData[] { slot, null },
                    0);
            Assert.That(damagedOther.FailureReason,
                Is.EqualTo(PermanentDeckRemovalFailureReason.NullCard));
            Assert.That(damagedOther.Card, Is.SameAs(slot));

            PermanentDeckRemovalEvaluation nullCandidate =
                PermanentDeckRemovalPolicy.Evaluate(
                    new CardData[] { slot, null },
                    1);
            Assert.That(nullCandidate.FailureReason,
                Is.EqualTo(PermanentDeckRemovalFailureReason.NullCard));
            Assert.That(nullCandidate.Card, Is.Null);
        }

        [Test]
        public void Evaluate_DeckWithNoBasicAttackSlot_IsRejectedAsDamaged()
        {
            CardData first = CreateCard("card.first", CardType.Defense);
            CardData second = CreateCard("card.second", CardType.Defense);

            PermanentDeckRemovalEvaluation result =
                PermanentDeckRemovalPolicy.Evaluate(
                    new[] { first, second },
                    0,
                    first);

            Assert.That(result.IsEligible, Is.False);
            Assert.That(result.FailureReason,
                Is.EqualTo(PermanentDeckRemovalFailureReason.NoBasicAttackSlot));
        }

        [Test]
        public void Evaluate_SingleNonBasicCard_IsRejectedAsDamagedDeck()
        {
            CardData card = CreateCard("card.only", CardType.Defense);

            PermanentDeckRemovalEvaluation result =
                PermanentDeckRemovalPolicy.Evaluate(new[] { card }, 0, card);

            Assert.That(result.IsEligible, Is.False);
            Assert.That(result.FailureReason,
                Is.EqualTo(PermanentDeckRemovalFailureReason.NoBasicAttackSlot));
            Assert.That(result.Card, Is.SameAs(card));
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
            card.Tags = Array.Empty<string>();
            _assets.Add(card);
            return card;
        }

        private CardData CreateCard(string id, CardType type)
        {
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = type == CardType.Defense
                ? CardEffectType.GainBlock
                : CardEffectType.Damage;
            effect.TargetRule = type == CardType.Defense
                ? CardTargetRule.Self
                : CardTargetRule.SelectedTarget;
            effect.BaseValue = 1;
            _assets.Add(effect);

            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = id;
            card.DisplayName = id;
            card.CardType = type;
            card.TargetType = type == CardType.Defense
                ? CardTargetType.Self
                : CardTargetType.SingleEnemy;
            card.Effects = new[] { effect };
            card.Tags = Array.Empty<string>();
            _assets.Add(card);
            return card;
        }
    }
}
