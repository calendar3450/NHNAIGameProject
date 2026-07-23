using System;
using System.Collections.Generic;
using Game.Cards;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Verifies CARD-002 card instance construction and validation boundaries.
    /// </summary>
    public sealed class CardRuntimeTests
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
        public void Constructor_ValidCard_PreservesDefinitionReference()
        {
            CardData card = CreateValidCard("attack");

            CardRuntime runtime = new CardRuntime(card);

            Assert.That(runtime.Data, Is.SameAs(card));
        }

        [Test]
        public void Constructor_NullCard_ThrowsArgumentNullException()
        {
            Assert.That(
                () => new CardRuntime(null),
                Throws.TypeOf<ArgumentNullException>()
                    .With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("data"));
        }

        [Test]
        public void Constructor_InvalidCard_ThrowsArgumentExceptionWithValidationReason()
        {
            CardData card = CreateValidCard("invalid");
            card.Effects = Array.Empty<CardEffectData>();

            Assert.That(
                () => new CardRuntime(card),
                Throws.TypeOf<ArgumentException>()
                    .With.Message.Contains("Effects"));
        }

        private CardData CreateValidCard(string id)
        {
            CardEffectData effect = Create<CardEffectData>();
            effect.EffectType = CardEffectType.Damage;
            effect.BaseValue = 5;
            effect.Duration = 0f;
            effect.StackCount = 1;
            effect.TargetRule = CardTargetRule.SelectedTarget;

            CardData card = Create<CardData>();
            card.Id = id;
            card.DisplayName = id;
            card.Cost = 1;
            card.CardType = CardType.Attack;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = new[] { effect };
            card.Rarity = CardRarity.Common;
            card.Tags = Array.Empty<string>();
            return card;
        }

        private T Create<T>() where T : ScriptableObject
        {
            T instance = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(instance);
            return instance;
        }
    }
}
