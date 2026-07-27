using System;
using System.Collections.Generic;
using Game.Cards;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// CARD-001 정적 데이터 계약과 콘텐츠 검증 규칙을 확인한다.
    /// </summary>
    public sealed class CardDataTests
    {
        private readonly List<ScriptableObject> _createdObjects = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            // EditMode 테스트가 만든 임시 ScriptableObject를 테스트마다 정리한다.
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
        public void TryValidate_ValidAttackCard_Succeeds()
        {
            CardData card = CreateValidCard();

            bool isValid = card.TryValidate(out string error);

            Assert.That(isValid, Is.True);
            Assert.That(error, Is.Empty);
        }

        [Test]
        public void TryValidate_CardWithMultipleEffects_Succeeds()
        {
            CardData card = CreateValidCard();
            card.Effects = new[]
            {
                CreateEffect(CardEffectType.Damage, 5, CardTargetRule.SelectedTarget),
                CreateEffect(CardEffectType.Draw, 2, CardTargetRule.Self)
            };

            Assert.That(card.TryValidate(out string error), Is.True, error);
        }

        [TestCase(0, true)]
        [TestCase(3, true)]
        [TestCase(-1, false)]
        [TestCase(4, false)]
        public void TryValidate_CostBoundary_ReturnsExpectedResult(int cost, bool expected)
        {
            CardData card = CreateValidCard();
            card.Cost = cost;

            Assert.That(card.TryValidate(out _), Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void TryValidate_EmptyId_Fails(string id)
        {
            CardData card = CreateValidCard();
            card.Id = id;

            Assert.That(card.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("Id"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void TryValidate_EmptyDisplayName_Fails(string displayName)
        {
            CardData card = CreateValidCard();
            card.DisplayName = displayName;

            Assert.That(card.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("DisplayName"));
        }

        [Test]
        public void TryValidate_NullEffects_FailsWithoutException()
        {
            CardData card = CreateValidCard();
            card.Effects = null;

            Assert.DoesNotThrow(() => Assert.That(card.TryValidate(out _), Is.False));
        }

        [Test]
        public void TryValidate_EmptyEffects_Fails()
        {
            CardData card = CreateValidCard();
            card.Effects = Array.Empty<CardEffectData>();

            Assert.That(card.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("Effects"));
        }

        [Test]
        public void TryValidate_NullEffect_FailsWithArrayIndex()
        {
            CardData card = CreateValidCard();
            card.Effects = new CardEffectData[] { CreateEffect(), null };

            Assert.That(card.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("Effects[1]"));
        }

        [Test]
        public void TryValidate_InvalidNestedEffect_FailsWithArrayIndex()
        {
            CardData card = CreateValidCard();
            CardEffectData invalidEffect = CreateEffect();
            invalidEffect.StackCount = 0;
            card.Effects = new[] { invalidEffect };

            Assert.That(card.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("Effects[0]"));
            Assert.That(error, Does.Contain("StackCount"));
        }

        [Test]
        public void TryValidate_NullTags_FailsWithoutException()
        {
            CardData card = CreateValidCard();
            card.Tags = null;

            Assert.DoesNotThrow(() => Assert.That(card.TryValidate(out _), Is.False));
        }

        [Test]
        public void NewCard_HasNonNullEmptyArrays()
        {
            CardData card = Create<CardData>();

            Assert.That(card.Effects, Is.Not.Null.And.Empty);
            Assert.That(card.Tags, Is.Not.Null.And.Empty);
        }

        [TestCase(-1, 0f, 1, "BaseValue")]
        [TestCase(0, -0.1f, 1, "Duration")]
        [TestCase(0, 0f, 0, "StackCount")]
        [TestCase(0, 0f, -1, "StackCount")]
        public void EffectTryValidate_InvalidNumericValue_Fails(
            int baseValue,
            float duration,
            int stackCount,
            string expectedErrorField)
        {
            CardEffectData effect = CreateEffect();
            effect.BaseValue = baseValue;
            effect.Duration = duration;
            effect.StackCount = stackCount;

            Assert.That(effect.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain(expectedErrorField));
        }

        [Test]
        public void EffectTryValidate_NonFiniteDuration_Fails()
        {
            CardEffectData effect = CreateEffect();

            effect.Duration = float.NaN;
            Assert.That(effect.TryValidate(out string nanError), Is.False);
            Assert.That(nanError, Does.Contain("Duration"));

            effect.Duration = float.PositiveInfinity;
            Assert.That(effect.TryValidate(out string infinityError), Is.False);
            Assert.That(infinityError, Does.Contain("Duration"));
        }

        [Test]
        public void TryValidate_UndefinedCardEnums_Fail()
        {
            CardData card = CreateValidCard();
            card.CardType = (CardType)999;
            Assert.That(card.TryValidate(out string cardTypeError), Is.False);
            Assert.That(cardTypeError, Does.Contain("CardType"));

            card = CreateValidCard();
            card.TargetType = (CardTargetType)999;
            Assert.That(card.TryValidate(out string targetTypeError), Is.False);
            Assert.That(targetTypeError, Does.Contain("TargetType"));

            card = CreateValidCard();
            card.Rarity = (CardRarity)999;
            Assert.That(card.TryValidate(out string rarityError), Is.False);
            Assert.That(rarityError, Does.Contain("Rarity"));
        }

        [Test]
        public void TryValidate_UndefinedEffectEnums_Fail()
        {
            CardEffectData effect = CreateEffect();
            effect.EffectType = (CardEffectType)999;
            Assert.That(effect.TryValidate(out string effectTypeError), Is.False);
            Assert.That(effectTypeError, Does.Contain("EffectType"));

            effect = CreateEffect();
            effect.TargetRule = (CardTargetRule)999;
            Assert.That(effect.TryValidate(out string targetRuleError), Is.False);
            Assert.That(targetRuleError, Does.Contain("TargetRule"));
        }

        [Test]
        public void AllEffectTypes_RoundTripThroughJsonWithoutStatusEffectData()
        {
            foreach (CardEffectType effectType in Enum.GetValues(typeof(CardEffectType)))
            {
                CardEffectData source = CreateEffect(effectType);
                if (effectType == CardEffectType.ApplyStatus)
                {
                    source.StatusEffectId = "status.slow";
                    source.Duration = 2f;
                }
                CardEffectData destination = Create<CardEffectData>();

                string json = JsonUtility.ToJson(source);
                JsonUtility.FromJsonOverwrite(json, destination);

                Assert.That(destination.EffectType, Is.EqualTo(effectType));
                Assert.That(destination.TryValidate(out string error), Is.True, error);
            }
        }

        private CardData CreateValidCard()
        {
            CardData card = Create<CardData>();
            card.Id = "basic-attack";
            card.DisplayName = "기본 공격";
            card.Description = string.Empty;
            card.Cost = 1;
            card.CardType = CardType.Attack;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = new[]
            {
                CreateEffect(CardEffectType.Damage, 5, CardTargetRule.SelectedTarget)
            };
            card.Rarity = CardRarity.Common;
            card.Tags = Array.Empty<string>();
            card.Artwork = null;
            return card;
        }

        private CardEffectData CreateEffect(
            CardEffectType effectType = CardEffectType.Damage,
            int baseValue = 0,
            CardTargetRule targetRule = CardTargetRule.SelectedTarget)
        {
            CardEffectData effect = Create<CardEffectData>();
            effect.EffectType = effectType;
            effect.BaseValue = baseValue;
            effect.Duration = 0f;
            effect.StackCount = 1;
            effect.TargetRule = targetRule;
            return effect;
        }

        private T Create<T>() where T : ScriptableObject
        {
            T instance = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(instance);
            return instance;
        }
    }
}
