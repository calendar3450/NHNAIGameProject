using Game.Cards;
using Game.Cards.Presentation;
using Game.Core.Runtime;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardEffectDescriptionGeneratorTests
    {
        private CardData _card;
        private StatusEffectPresentationCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _card = ScriptableObject.CreateInstance<CardData>();
            _card.Description = "화면에 표시하면 안 되는 legacy 설명";
            _catalog = ScriptableObject.CreateInstance<
                StatusEffectPresentationCatalog>();
            _catalog.Entries = new[]
            {
                CreatePresentation(
                    StatusEffects.SlowId,
                    "둔화",
                    "status_slow"),
                CreatePresentation(
                    StatusEffects.BurnId,
                    "화상",
                    "status_burn")
            };
        }

        [TearDown]
        public void TearDown()
        {
            if (_card.Effects != null)
            {
                foreach (CardEffectData effect in _card.Effects)
                {
                    Object.DestroyImmediate(effect);
                }
            }

            Object.DestroyImmediate(_card);
            Object.DestroyImmediate(_catalog);
        }

        [Test]
        public void TryGenerate_PreservesEffectOrderAndUsesKoreanFormats()
        {
            _card.Effects = new[]
            {
                CreateEffect(
                    CardEffectType.Damage,
                    7,
                    CardTargetRule.SelectedTarget),
                CreateEffect(
                    CardEffectType.GainBlock,
                    5,
                    CardTargetRule.Self),
                CreateEffect(
                    CardEffectType.Draw,
                    2,
                    CardTargetRule.Self)
            };
            var generator = new CardEffectDescriptionGenerator(_catalog);

            bool success = generator.TryGenerate(
                _card,
                out string description,
                out string error);

            Assert.That(success, Is.True, error);
            Assert.That(
                description,
                Is.EqualTo(
                    "적에게 7 피해를 줍니다.\n"
                    + "방어도를 5 얻습니다.\n"
                    + "카드를 2장 뽑습니다."));
            Assert.That(description, Does.Not.Contain("legacy"));
        }

        [Test]
        public void TryGenerate_SlowUsesDurationOnlyAndSharedCeilingRule()
        {
            CardEffectData slow = CreateEffect(
                CardEffectType.ApplyStatus,
                0,
                CardTargetRule.SelectedTarget);
            slow.StatusEffectId = StatusEffects.SlowId;
            slow.Duration = 2.01f;
            _card.Effects = new[] { slow };
            var generator = new CardEffectDescriptionGenerator(_catalog);

            bool success = generator.TryGenerate(
                _card,
                out string description,
                out string error);

            Assert.That(success, Is.True, error);
            Assert.That(
                description,
                Is.EqualTo(
                    "적에게 둔화<sprite name=\"status_slow\">를 3턴 동안 적용합니다."));
            Assert.That(
                CardStatusEffectRules.TryNormalize(
                    slow,
                    out CardStatusEffectValues values,
                    out string normalizeError),
                Is.True,
                normalizeError);
            Assert.That(values.Strength, Is.Zero);
            Assert.That(values.DurationUnits, Is.EqualTo(3));
        }

        [Test]
        public void TryGenerate_BurnUsesStrengthAndDuration()
        {
            CardEffectData burn = CreateEffect(
                CardEffectType.ApplyStatus,
                4,
                CardTargetRule.SelectedTarget);
            burn.StatusEffectId = StatusEffects.BurnId;
            burn.Duration = 3f;
            _card.Effects = new[] { burn };
            var generator = new CardEffectDescriptionGenerator(_catalog);

            bool success = generator.TryGenerate(
                _card,
                out string description,
                out string error);

            Assert.That(success, Is.True, error);
            Assert.That(
                description,
                Is.EqualTo(
                    "적에게 화상<sprite name=\"status_burn\"> 4를 3턴 동안 적용합니다."));
        }

        [Test]
        public void TryGenerate_MissingStatusMappingAndUnsupportedTypeFail()
        {
            CardEffectData status = CreateEffect(
                CardEffectType.ApplyStatus,
                0,
                CardTargetRule.SelectedTarget);
            status.StatusEffectId = StatusEffects.SlowId;
            status.Duration = 2f;
            _card.Effects = new[] { status };
            _catalog.Entries =
                System.Array.Empty<StatusEffectPresentationData>();
            var generator = new CardEffectDescriptionGenerator(_catalog);

            Assert.That(
                generator.TryGenerate(
                    _card,
                    out string missingDescription,
                    out string missingError),
                Is.False);
            Assert.That(missingDescription, Is.Empty);
            Assert.That(missingError, Does.Contain(StatusEffects.SlowId));

            status.EffectType = CardEffectType.ModifyActionMode;
            Assert.That(
                generator.TryGenerate(
                    _card,
                    out string unsupportedDescription,
                    out string unsupportedError),
                Is.False);
            Assert.That(unsupportedDescription, Is.Empty);
            Assert.That(unsupportedError, Does.Contain("ModifyActionMode"));
        }

        private static StatusEffectPresentationData CreatePresentation(
            string id,
            string displayName,
            string inlineSpriteName)
        {
            return new StatusEffectPresentationData
            {
                StatusEffectId = id,
                DisplayName = displayName,
                Description = displayName,
                Polarity = StatusEffectPolarity.Debuff,
                InlineSpriteName = inlineSpriteName
            };
        }

        private static CardEffectData CreateEffect(
            CardEffectType effectType,
            int baseValue,
            CardTargetRule targetRule)
        {
            CardEffectData effect =
                ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = effectType;
            effect.BaseValue = baseValue;
            effect.TargetRule = targetRule;
            effect.StackCount = 1;
            return effect;
        }
    }
}
