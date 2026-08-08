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
        public void TryGenerate_DamageUsesFinalMultiplierAndLegacyZeroIsIdentity()
        {
            CardEffectData multiplied = CreateEffect(
                CardEffectType.Damage,
                5,
                CardTargetRule.SelectedTarget);
            multiplied.FinalDamageMultiplier = 1.5f;
            CardEffectData legacy = CreateEffect(
                CardEffectType.Damage,
                6,
                CardTargetRule.SelectedTarget);
            legacy.FinalDamageMultiplier = 0f;
            _card.Effects = new[] { multiplied, legacy };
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
                    + "앞선 피해 후 대상이 살아남으면, 적에게 6 피해를 줍니다."));
        }

        [Test]
        public void TryGenerate_DecisiveShotUsesApprovedPlayerFacingDescription()
        {
            _card.Id = "card.snipe";
            _card.Effects = new[]
            {
                CreateEffect(
                    CardEffectType.Damage,
                    20,
                    CardTargetRule.SelectedTarget)
            };
            var generator = new CardEffectDescriptionGenerator(_catalog);

            bool success = generator.TryGenerate(
                _card,
                out string description,
                out string error);

            Assert.That(success, Is.True, error);
            Assert.That(
                description,
                Is.EqualTo("신중하게 노린 한 발로 피해를 20 줍니다."));
        }

        [Test]
        public void TryGenerate_NonDefaultBlockIncludesCapAndMinimumLifetime()
        {
            CardEffectData block = CreateEffect(
                CardEffectType.GainBlock,
                5,
                CardTargetRule.Self);
            block.BlockCap = 12;
            block.BlockLifetimeUnits = 2;
            _card.Effects = new[] { block };
            var generator = new CardEffectDescriptionGenerator(_catalog);

            bool success = generator.TryGenerate(
                _card,
                out string description,
                out string error);

            Assert.That(success, Is.True, error);
            Assert.That(
                description,
                Is.EqualTo(
                    "방어도를 최대 12까지 5 얻고, 방어도 수명을 최소 2단위로 갱신합니다."));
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
        public void TryGenerate_BurnUsesStackCountOnly()
        {
            CardEffectData burn = CreateEffect(
                CardEffectType.ApplyStatus,
                0,
                CardTargetRule.SelectedTarget);
            burn.StatusEffectId = StatusEffects.BurnId;
            burn.StackCount = 4;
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
                    "적에게 화상<sprite name=\"status_burn\">을 4 부여합니다."));
        }

        [Test]
        public void TryGenerate_TargetEffectAfterDamageStatesSurvivalCondition()
        {
            CardEffectData damage = CreateEffect(
                CardEffectType.Damage,
                3,
                CardTargetRule.SelectedTarget);
            CardEffectData burn = CreateEffect(
                CardEffectType.ApplyStatus,
                0,
                CardTargetRule.SelectedTarget);
            burn.StatusEffectId = StatusEffects.BurnId;
            burn.StackCount = 1;
            _card.Effects = new[] { damage, burn };
            var generator = new CardEffectDescriptionGenerator(_catalog);

            bool success = generator.TryGenerate(
                _card,
                out string description,
                out string error);

            Assert.That(success, Is.True, error);
            Assert.That(
                description,
                Is.EqualTo(
                    "적에게 3 피해를 줍니다.\n"
                    + "앞선 피해 후 대상이 살아남으면, 적에게 화상"
                    + "<sprite name=\"status_burn\">을 1 부여합니다."));
        }

        [Test]
        public void TryGenerate_AdvancedMvpOperations_UsesOrderedKoreanFormats()
        {
            CardEffectData blockDamage = CreateEffect(
                CardEffectType.DamageFromBlock,
                3,
                CardTargetRule.SelectedTarget);
            blockDamage.Multiplier = 1f;
            blockDamage.FinalDamageMultiplier = 1f;
            CardEffectData consumeBlock = CreateEffect(
                CardEffectType.ConsumeBlock,
                0,
                CardTargetRule.Self);
            CardEffectData extendBlock = CreateEffect(
                CardEffectType.ExtendBlockLifetime,
                1,
                CardTargetRule.Self);
            extendBlock.Limit = 2;
            CardEffectData reaction = CreateEffect(
                CardEffectType.ArmAttackReaction,
                0,
                CardTargetRule.Self);
            reaction.StatusEffectId = StatusEffects.BurnId;
            reaction.StackCount = 2;
            CardEffectData conditionalDraw = CreateEffect(
                CardEffectType.DrawIfStatusPresentAtStart,
                1,
                CardTargetRule.SelectedTarget);
            conditionalDraw.StatusEffectId = StatusEffects.BurnId;
            CardEffectData trigger = CreateEffect(
                CardEffectType.TriggerStatus,
                0,
                CardTargetRule.SelectedTarget);
            trigger.StatusEffectId = StatusEffects.BurnId;
            CardEffectData consumeBurn = CreateEffect(
                CardEffectType.ConsumeStatusForDamage,
                0,
                CardTargetRule.SelectedTarget);
            consumeBurn.StatusEffectId = StatusEffects.BurnId;
            consumeBurn.Multiplier = 5f;
            consumeBurn.FinalDamageMultiplier = 1.5f;
            _card.Effects = new[]
            {
                blockDamage,
                consumeBlock,
                extendBlock,
                reaction,
                conditionalDraw,
                trigger,
                consumeBurn
            };
            var generator = new CardEffectDescriptionGenerator(_catalog);

            bool success = generator.TryGenerate(
                _card,
                out string description,
                out string error);

            Assert.That(success, Is.True, error);
            Assert.That(description, Does.Contain("3 + 현재 방어도만큼 피해"));
            Assert.That(description, Does.Contain("방어도를 모두 소모"));
            Assert.That(description, Does.Contain("최대 2"));
            Assert.That(description, Does.Contain("공격자에게 화상을 2"));
            Assert.That(description, Does.Contain("사용 전 화상 상태"));
            Assert.That(description, Does.Contain("즉시 한 번 발동"));
            Assert.That(description, Does.Contain("소모한 수치의 5배"));
            Assert.That(
                description,
                Does.Contain("카드 고유 산식 계산 후 1.5배하고 소수점은 버립니다."));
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
