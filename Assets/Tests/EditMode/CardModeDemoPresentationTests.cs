using System.Collections.Generic;
using Game.Cards;
using Game.Core.Events;
using Game.Core.Runtime;
using Game.Enemies;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardModeDemoPresentationTests
    {
        [Test]
        public void CombatForecast_SlowUsesFormulaDamageWithoutBlockReduction()
        {
            var player = new PlayerState();
            var enemy = new EnemyState("enemy", 100);
            player.GainBlock(8);
            StatusEffects.ApplyBurn(enemy, stacks: 3, sourceId: "test.burn");
            StatusEffects.ApplySlow(player, turns: 1, sourceId: "test.slow");
            CardData card = ScriptableObject.CreateInstance<CardData>();
            CardEffectData blockDamage =
                ScriptableObject.CreateInstance<CardEffectData>();
            blockDamage.EffectType = CardEffectType.DamageFromBlock;
            blockDamage.BaseValue = 2;
            blockDamage.Multiplier = 1f;
            blockDamage.FinalDamageMultiplier = 1.5f;
            CardEffectData burnDamage =
                ScriptableObject.CreateInstance<CardEffectData>();
            burnDamage.EffectType = CardEffectType.ConsumeStatusForDamage;
            burnDamage.Multiplier = 2f;
            burnDamage.FinalDamageMultiplier = 1.5f;
            card.CardType = CardType.Attack;
            card.Effects = new[] { blockDamage, burnDamage };

            bool created = CardCombatForecast.TryCreateSlowAttackPreview(
                card,
                player,
                enemy,
                out CardCombatPreviewForecast forecast);

            Assert.That(created, Is.True);
            Assert.That(
                forecast.AdjustedDirectDamageHits,
                Is.EqualTo(new[] { 11, 6 }));

            Object.DestroyImmediate(burnDamage);
            Object.DestroyImmediate(blockDamage);
            Object.DestroyImmediate(card);
        }

        [Test]
        public void CombatForecast_BurnReportsRawLethalDamage()
        {
            var player = new PlayerState(maxHealth: 10);
            player.ApplyDamage(4);
            StatusEffects.ApplyBurn(player, stacks: 3, sourceId: "test.burn");

            CardEndTurnStatusForecast forecast =
                CardCombatForecast.CreateEndTurnStatus(player);

            Assert.That(forecast.RawDamage, Is.EqualTo(9));
            Assert.That(forecast.IsLethal, Is.True);
        }

        [Test]
        public void IntentMapper_AttackAndDefense_ReturnPlayerFacingValues()
        {
            Sprite icon = CreateSprite();
            IntentPresentationCatalog catalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            catalog.Configure(
                fallback: null,
                new List<IntentPresentationCatalog.Entry>
                {
                    new IntentPresentationCatalog.Entry(
                        IntentType.Attack,
                        IntentPresentationCategory.Attack,
                        icon),
                    new IntentPresentationCatalog.Entry(
                        IntentType.Defend,
                        IntentPresentationCategory.Defense,
                        icon)
                });

            EnemyActionData attack = ScriptableObject.CreateInstance<EnemyActionData>();
            attack.IntentType = IntentType.Attack;
            attack.DamagePerHit = 4;
            attack.HitCount = 3;
            EnemyActionData defense = ScriptableObject.CreateInstance<EnemyActionData>();
            defense.IntentType = IntentType.Defend;
            defense.BlockAmount = 7;

            IntentPresentationItem attackItem =
                IntentPresentationMapper.Map(attack, catalog);
            IntentPresentationItem defenseItem =
                IntentPresentationMapper.Map(defense, catalog);

            Assert.That(attackItem.Value, Is.EqualTo("4 × 3"));
            Assert.That(
                attackItem.Tooltip,
                Is.EqualTo("적이 피해 수치 12으로 공격하려 합니다."));
            Assert.That(attackItem.IsContentComplete, Is.True);
            Assert.That(defenseItem.Value, Is.EqualTo("+7"));
            Assert.That(
                defenseItem.Tooltip,
                Is.EqualTo("적이 방어를 준비 중입니다."));

            Object.DestroyImmediate(attack);
            Object.DestroyImmediate(defense);
            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(icon.texture);
        }

        [Test]
        public void IntentMapper_UsesConciseTooltipsAndSingleLineVisibleValues()
        {
            Sprite icon = CreateSprite();
            IntentPresentationCatalog catalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            catalog.Configure(
                fallback: null,
                new[]
                {
                    new IntentPresentationCatalog.Entry(
                        IntentType.Attack,
                        IntentPresentationCategory.Attack,
                        icon),
                    new IntentPresentationCatalog.Entry(
                        IntentType.Defend,
                        IntentPresentationCategory.Defense,
                        icon),
                    new IntentPresentationCatalog.Entry(
                        IntentType.ApplyStatus,
                        IntentPresentationCategory.HarmfulStatus,
                        icon),
                    new IntentPresentationCatalog.Entry(
                        IntentPresentationKey.Prepare,
                        IntentPresentationCategory.Prepare,
                        icon)
                });

            var attack = new EnemyCardPatternStepData
            {
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = 3,
                HitCount = 2
            };
            var attackForecast = new EnemyIntentForecast(
                attack, 3, 2, 6, 0, 0, 0, 0, 0, false);
            IntentPresentationItem attackItem =
                IntentPresentationMapper.Map(attack, attackForecast, catalog);

            var block = new EnemyCardPatternStepData
            {
                ActionType = EnemyCardActionType.Block,
                BlockAmount = 7,
                BlockCap = 12,
                BlockLifetimeUnits = 2
            };
            var blockForecast = new EnemyIntentForecast(
                block, 0, 0, 0, 5, 12, 2, 12, 0, false);
            IntentPresentationItem blockItem =
                IntentPresentationMapper.Map(block, blockForecast, catalog);

            var prepare = new EnemyCardPatternStepData
            {
                ActionType = EnemyCardActionType.Prepare
            };
            var prepareForecast = new EnemyIntentForecast(
                prepare, 0, 0, 0, 0, 0, 0, 0, 0, false);
            IntentPresentationItem prepareItem =
                IntentPresentationMapper.Map(prepare, prepareForecast, catalog);

            var status = new EnemyCardPatternStepData
            {
                ActionType = EnemyCardActionType.ApplyStatus,
                StatusEffectId = StatusEffects.SlowId,
                StatusAmount = 2
            };
            var statusForecast = new EnemyIntentForecast(
                status, 0, 0, 0, 0, 0, 0, 0, 0, false);
            IntentPresentationItem statusItem =
                IntentPresentationMapper.Map(status, statusForecast, catalog);

            Assert.That(attackItem.Value, Is.EqualTo("3 × 2"));
            Assert.That(
                attackItem.Tooltip,
                Is.EqualTo("적이 피해 수치 6으로 공격하려 합니다."));
            Assert.That(blockItem.Value, Is.EqualTo("+5"));
            Assert.That(blockItem.Tooltip, Is.EqualTo("적이 방어를 준비 중입니다."));
            Assert.That(prepareItem.Value, Is.EqualTo("준비 중"));
            Assert.That(
                prepareItem.Tooltip,
                Is.EqualTo("적이 다음 행동을 준비 중입니다."));
            Assert.That(statusItem.Value, Is.EqualTo("둔화 · 2"));
            Assert.That(attackItem.DisplayName, Is.Empty);
            Assert.That(blockItem.DisplayName, Is.Empty);
            Assert.That(prepareItem.DisplayName, Is.Empty);
            Assert.That(statusItem.DisplayName, Is.Empty);
            Assert.That(
                statusItem.Tooltip,
                Is.EqualTo("적이 둔화를 적용하려 합니다."));

            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(icon.texture);
        }

        [Test]
        public void IntentMapper_MissingCatalogEntry_UsesFallbackAndFailsContentGate()
        {
            Sprite fallback = CreateSprite();
            IntentPresentationCatalog catalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            catalog.Configure(fallback, new List<IntentPresentationCatalog.Entry>());
            EnemyActionData action = ScriptableObject.CreateInstance<EnemyActionData>();
            action.IntentType = IntentType.ApplyStatus;

            IntentPresentationItem item =
                IntentPresentationMapper.Map(action, catalog);

            Assert.That(item.Icon, Is.SameAs(fallback));
            Assert.That(item.Category, Is.EqualTo(IntentPresentationCategory.Unknown));
            Assert.That(item.IsContentComplete, Is.False);
            Assert.That(item.Value, Is.Empty);

            Object.DestroyImmediate(action);
            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(fallback.texture);
        }

        [Test]
        public void CardIntentMapper_MissingSemanticMapping_ClearsVisibleValuesForFallback()
        {
            Sprite fallback = CreateSprite();
            IntentPresentationCatalog catalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            catalog.Configure(fallback, new List<IntentPresentationCatalog.Entry>());
            var action = new EnemyCardPatternStepData
            {
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = 3,
                HitCount = 2
            };
            var forecast = new EnemyIntentForecast(
                action, 3, 2, 6, 0, 0, 0, 0, 0, false);

            IntentPresentationItem item =
                IntentPresentationMapper.Map(action, forecast, catalog);

            Assert.That(item.Icon, Is.SameAs(fallback));
            Assert.That(item.IsContentComplete, Is.False);
            Assert.That(item.Value, Is.Empty);
            Assert.That(item.SecondaryIcon, Is.Null);
            Assert.That(item.SecondaryValue, Is.Empty);
            Assert.That(
                item.Tooltip,
                Is.EqualTo("적의 다음 행동을 확인할 수 없습니다."));

            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(fallback.texture);
        }

        [Test]
        public void IntentCatalog_ResolvesPrepareSlowAndBurnAsDistinctSemanticCategories()
        {
            Sprite prepareIcon = CreateSprite();
            Sprite slowIcon = CreateSprite();
            Sprite burnIcon = CreateSprite();
            IntentPresentationCatalog catalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            catalog.Configure(
                fallback: null,
                new[]
                {
                    new IntentPresentationCatalog.Entry(
                        IntentPresentationKey.Prepare,
                        IntentPresentationCategory.Prepare,
                        prepareIcon),
                    new IntentPresentationCatalog.Entry(
                        IntentPresentationKey.Slow,
                        IntentPresentationCategory.Slow,
                        slowIcon),
                    new IntentPresentationCatalog.Entry(
                        IntentPresentationKey.Burn,
                        IntentPresentationCategory.Burn,
                        burnIcon)
                });

            Assert.That(
                catalog.TryResolve(
                    IntentPresentationKey.Prepare,
                    out IntentPresentationCategory prepareCategory,
                    out Sprite resolvedPrepare),
                Is.True);
            Assert.That(prepareCategory, Is.EqualTo(IntentPresentationCategory.Prepare));
            Assert.That(resolvedPrepare, Is.SameAs(prepareIcon));

            Assert.That(
                catalog.TryResolve(
                    IntentPresentationKey.Slow,
                    out IntentPresentationCategory slowCategory,
                    out Sprite resolvedSlow),
                Is.True);
            Assert.That(slowCategory, Is.EqualTo(IntentPresentationCategory.Slow));
            Assert.That(resolvedSlow, Is.SameAs(slowIcon));

            Assert.That(
                catalog.TryResolve(
                    IntentPresentationKey.Burn,
                    out IntentPresentationCategory burnCategory,
                    out Sprite resolvedBurn),
                Is.True);
            Assert.That(burnCategory, Is.EqualTo(IntentPresentationCategory.Burn));
            Assert.That(resolvedBurn, Is.SameAs(burnIcon));

            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(prepareIcon.texture);
            Object.DestroyImmediate(slowIcon.texture);
            Object.DestroyImmediate(burnIcon.texture);
        }

        [Test]
        public void CardIntentMapper_ShowsAdjustedMultiHitAndExcludesPlayerBlock()
        {
            Sprite icon = CreateSprite();
            IntentPresentationCatalog catalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            catalog.Configure(
                fallback: null,
                new[]
                {
                    new IntentPresentationCatalog.Entry(
                        IntentType.Attack,
                        IntentPresentationCategory.Attack,
                        icon)
                });
            var action = new EnemyCardPatternStepData();
            action.ActionType = EnemyCardActionType.Attack;
            action.DamagePerHit = 1;
            action.HitCount = 5;
            var forecast = new EnemyIntentForecast(
                action,
                damagePerHit: 0,
                hitCount: 5,
                totalDamage: 0,
                blockGained: 0,
                finalBlock: 0,
                blockLifetimeUnits: 0,
                blockCap: 0,
                playerBurnDamage: 0,
                playerBurnIsLethal: false);

            IntentPresentationItem item =
                IntentPresentationMapper.Map(action, forecast, catalog);

            Assert.That(item.Value, Is.EqualTo("0 × 5"));
            Assert.That(
                item.Tooltip,
                Is.EqualTo("적이 피해 수치 0으로 공격하려 합니다."));

            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(icon.texture);
        }

        [Test]
        public void CardIntentMapper_PrepareHidesFollowingValues()
        {
            var action = new EnemyCardPatternStepData();
            action.ActionType = EnemyCardActionType.Prepare;
            var forecast = new EnemyIntentForecast(
                action,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                playerBurnDamage: 6,
                playerBurnIsLethal: true);

            IntentPresentationItem item =
                IntentPresentationMapper.Map(action, forecast, catalog: null);

            Assert.That(item.Value, Is.EqualTo("준비 중"));
            Assert.That(item.Tooltip, Is.EqualTo("적이 다음 행동을 준비 중입니다."));
            StringAssert.DoesNotContain("공격", item.Tooltip);

        }

        [Test]
        public void CardIntentMapper_AttackThenStatus_ShowsOrderedAttackAndStatus()
        {
            Sprite attackIcon = CreateSprite();
            Sprite statusIcon = CreateSprite();
            IntentPresentationCatalog intentCatalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            intentCatalog.Configure(
                fallback: null,
                new List<IntentPresentationCatalog.Entry>
                {
                    new IntentPresentationCatalog.Entry(
                        IntentType.Attack,
                        IntentPresentationCategory.Attack,
                        attackIcon),
                    new IntentPresentationCatalog.Entry(
                        IntentType.ApplyStatus,
                        IntentPresentationCategory.HarmfulStatus,
                        statusIcon)
                });
            var action = new EnemyCardPatternStepData
            {
                ActionType = EnemyCardActionType.AttackThenStatus,
                StatusEffectId = StatusEffects.SlowId,
                StatusAmount = 1
            };
            var forecast = new EnemyIntentForecast(
                action,
                damagePerHit: 3,
                hitCount: 2,
                totalDamage: 6,
                blockGained: 0,
                finalBlock: 0,
                blockLifetimeUnits: 0,
                blockCap: 0,
                playerBurnDamage: 0,
                playerBurnIsLethal: false);

            IntentPresentationItem item =
                IntentPresentationMapper.Map(action, forecast, intentCatalog);

            Assert.That(item.Value, Is.EqualTo("3 × 2"));
            Assert.That(item.SecondaryIcon, Is.SameAs(statusIcon));
            Assert.That(item.SecondaryValue, Is.EqualTo("둔화 · 1"));
            Assert.That(item.IsContentComplete, Is.True);
            Assert.That(
                item.Tooltip,
                Is.EqualTo("적이 피해 수치 6으로 공격하고 둔화를 적용하려 합니다."));
            Object.DestroyImmediate(intentCatalog);
            Object.DestroyImmediate(statusIcon.texture);
            Object.DestroyImmediate(statusIcon);
            Object.DestroyImmediate(attackIcon.texture);
            Object.DestroyImmediate(attackIcon);
        }

        [TestCase(12, 0, "+5")]
        [TestCase(12, 12, "+2")]
        public void CardIntentMapper_Block_ShowsOnlyGainedAmount(
            int finalBlock,
            int blockCap,
            string expectedValue)
        {
            var action = new EnemyCardPatternStepData
            {
                ActionType = EnemyCardActionType.Block,
                BlockLifetimeUnits = 2,
                BlockCap = blockCap
            };
            int gained = blockCap > 0 ? 2 : 5;
            var forecast = new EnemyIntentForecast(
                action,
                damagePerHit: 0,
                hitCount: 0,
                totalDamage: 0,
                blockGained: gained,
                finalBlock: finalBlock,
                blockLifetimeUnits: 2,
                blockCap: blockCap,
                playerBurnDamage: 0,
                playerBurnIsLethal: false);

            IntentPresentationItem item =
                IntentPresentationMapper.Map(action, forecast, catalog: null);

            Assert.That(item.Value, Is.EqualTo(expectedValue));
            Assert.That(item.Tooltip, Is.EqualTo("적이 방어를 준비 중입니다."));
        }

        [TestCase(StatusEffects.SlowId, "둔화 · 1", "적이 둔화를 적용하려 합니다.")]
        [TestCase(StatusEffects.BurnId, "화상 · 2", "적이 화상을 적용하려 합니다.")]
        public void CardIntentMapper_Status_ShowsSupportedStatusNameAndAmount(
            string statusId,
            string expectedValue,
            string expectedTooltip)
        {
            int amount = statusId == StatusEffects.BurnId ? 2 : 1;
            var action = new EnemyCardPatternStepData
            {
                ActionType = EnemyCardActionType.ApplyStatus,
                StatusEffectId = statusId,
                StatusAmount = amount
            };
            var forecast = new EnemyIntentForecast(
                action,
                damagePerHit: 0,
                hitCount: 0,
                totalDamage: 0,
                blockGained: 0,
                finalBlock: 0,
                blockLifetimeUnits: 0,
                blockCap: 0,
                playerBurnDamage: 0,
                playerBurnIsLethal: false);

            IntentPresentationItem item =
                IntentPresentationMapper.Map(action, forecast, catalog: null);

            Assert.That(item.Value, Is.EqualTo(expectedValue));
            Assert.That(item.Tooltip, Is.EqualTo(expectedTooltip));
        }

        [Test]
        public void CardIntentMapper_ModeSeal_ShowsNameDurationTooltipAndCatalogMapping()
        {
            Sprite icon = CreateSprite();
            IntentPresentationCatalog catalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            catalog.Configure(
                fallback: null,
                new[]
                {
                    new IntentPresentationCatalog.Entry(
                        IntentPresentationKey.ModeSeal,
                        IntentPresentationCategory.ModeSeal,
                        icon)
                });
            var action = new EnemyCardPatternStepData
            {
                Id = "boss.warlord.mode-seal",
                DisplayName = "모드 전환 봉인",
                ActionType = EnemyCardActionType.ModeSeal,
                ModeSealCardTurns = 2
            };
            EnemyIntentForecast forecast = new EnemyIntentForecast(
                action, 0, 0, 0, 0, 0, 0, 0, 0, false);

            IntentPresentationItem item =
                IntentPresentationMapper.Map(action, forecast, catalog);

            Assert.That(item.DisplayName, Is.EqualTo("모드 전환 봉인"));
            Assert.That(item.Value, Is.EqualTo("2턴"));
            Assert.That(
                item.Tooltip,
                Is.EqualTo("2회의 적 행동 동안 액션 모드 전환을 봉인합니다."));
            Assert.That(item.Category, Is.EqualTo(IntentPresentationCategory.ModeSeal));
            Assert.That(item.Icon, Is.SameAs(icon));
            Assert.That(item.IsContentComplete, Is.True);
            Assert.That(
                catalog.TryResolve(
                    IntentPresentationKey.ModeSeal,
                    out IntentPresentationCategory category,
                    out Sprite resolvedIcon),
                Is.True);
            Assert.That(category, Is.EqualTo(IntentPresentationCategory.ModeSeal));
            Assert.That(resolvedIcon, Is.SameAs(icon));

            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(icon.texture);
        }

        [Test]
        public void CardIntentMapper_ModeSealMissingMapping_RemainsContentIncompleteFallback()
        {
            Sprite fallback = CreateSprite();
            IntentPresentationCatalog catalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            catalog.Configure(fallback, new List<IntentPresentationCatalog.Entry>());
            var action = new EnemyCardPatternStepData
            {
                DisplayName = "모드 전환 봉인",
                ActionType = EnemyCardActionType.ModeSeal,
                ModeSealCardTurns = 2
            };
            EnemyIntentForecast forecast = new EnemyIntentForecast(
                action, 0, 0, 0, 0, 0, 0, 0, 0, false);

            IntentPresentationItem item =
                IntentPresentationMapper.Map(action, forecast, catalog);

            Assert.That(item.Category, Is.EqualTo(IntentPresentationCategory.Unknown));
            Assert.That(item.Icon, Is.SameAs(fallback));
            Assert.That(item.DisplayName, Is.Empty);
            Assert.That(item.Value, Is.Empty);
            Assert.That(item.IsContentComplete, Is.False);
            Assert.That(
                item.Tooltip,
                Is.EqualTo("적의 다음 행동을 확인할 수 없습니다."));

            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(fallback.texture);
        }

        [TestCase(
            0,
            5,
            BlockChangeReason.Gain,
            BlockPresentationSignalType.Created,
            5)]
        [TestCase(
            5,
            8,
            BlockChangeReason.Gain,
            BlockPresentationSignalType.Reinforced,
            3)]
        [TestCase(
            8,
            3,
            BlockChangeReason.DamageAbsorbed,
            BlockPresentationSignalType.Absorbed,
            -5)]
        public void BlockMapper_ReturnsDeterministicSignals(
            int previous,
            int current,
            BlockChangeReason reason,
            BlockPresentationSignalType expectedType,
            int expectedPopup)
        {
            BlockPresentationSignal signal = BlockPresentationMapper.Map(
                new BlockChangedEventArgs(previous, current, reason));

            Assert.That(signal.Type, Is.EqualTo(expectedType));
            Assert.That(signal.PopupAmount, Is.EqualTo(expectedPopup));
            Assert.That(signal.IsVisible, Is.EqualTo(current > 0));
        }

        [Test]
        public void BlockMapper_ExpiryProducesSilentRefresh()
        {
            BlockPresentationSignal signal = BlockPresentationMapper.Map(
                new BlockChangedEventArgs(
                    5,
                    0,
                    BlockChangeReason.Expired));

            Assert.That(signal.Type, Is.EqualTo(BlockPresentationSignalType.None));
            Assert.That(signal.PopupAmount, Is.Zero);
            Assert.That(signal.IsVisible, Is.False);
            Assert.That(signal.TransitionText, Is.EqualTo("0"));
        }

        [Test]
        public void EnemyCatalog_UnknownIdReturnsFallbackWithoutPassingGate()
        {
            Sprite fallback = CreateSprite();
            EnemyCardViewCatalog catalog =
                ScriptableObject.CreateInstance<EnemyCardViewCatalog>();
            catalog.Configure(fallback, new List<EnemyCardViewCatalog.Entry>());

            bool resolved = catalog.TryResolve("enemy-missing", out Sprite portrait);

            Assert.That(resolved, Is.False);
            Assert.That(portrait, Is.SameAs(fallback));

            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(fallback.texture);
        }

        [Test]
        public void EnemyCatalog_DefinitionIdResolvesRuntimeEnemyPortrait()
        {
            Sprite fallback = CreateSprite();
            Sprite mappedPortrait = CreateSprite();
            EnemyCardViewCatalog catalog =
                ScriptableObject.CreateInstance<EnemyCardViewCatalog>();
            catalog.Configure(
                fallback,
                new List<EnemyCardViewCatalog.Entry>
                {
                    new EnemyCardViewCatalog.Entry(
                        "enemy-normal-1",
                        mappedPortrait)
                });
            var enemy = new EnemyState(
                "Room2:enemy-normal-1#0",
                "enemy-normal-1",
                80);

            bool definitionResolved =
                catalog.TryResolve(enemy.DefinitionId, out Sprite portrait);
            bool runtimeIdResolved =
                catalog.TryResolve(enemy.EnemyId, out Sprite fallbackPortrait);

            Assert.That(definitionResolved, Is.True);
            Assert.That(portrait, Is.SameAs(mappedPortrait));
            Assert.That(
                runtimeIdResolved,
                Is.False,
                "런타임 인스턴스 ID를 콘텐츠 catalog key로 사용해서는 안 된다.");
            Assert.That(fallbackPortrait, Is.SameAs(fallback));

            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(mappedPortrait.texture);
            Object.DestroyImmediate(fallback.texture);
        }

        private static Sprite CreateSprite()
        {
            Texture2D texture = new Texture2D(2, 2);
            return Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
        }
    }
}
