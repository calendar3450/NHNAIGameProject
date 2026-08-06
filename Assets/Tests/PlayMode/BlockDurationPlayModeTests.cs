using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using Game.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    public sealed class BlockDurationPlayModeTests
    {
        private readonly List<ScriptableObject> _assets =
            new List<ScriptableObject>();
        private GameObject _root;
        private BattleModeController _modeController;
        private ActionBattleController _battleController;

        [SetUp]
        public void SetUp()
        {
            // Keep the object inactive so the scene-facing Awake path does not require
            // InputActions; these tests invoke the injected timing seam directly.
            _root = new GameObject("BlockDurationPlayModeTests");
            _root.SetActive(false);
            _battleController = _root.AddComponent<ActionBattleController>();
            _modeController = _root.AddComponent<BattleModeController>();
            WriteField(_modeController, "_battle", _battleController);
            Invoke(_modeController, "SubscribeToActionTime");
        }

        [TearDown]
        public void TearDown()
        {
            if (_modeController != null)
            {
                Invoke(_modeController, "UnsubscribeFromActionTime");
                Invoke(_modeController, "ReleaseSharedPlayerBlockRuntime");
            }

            if (_root != null)
            {
                UnityEngine.Object.DestroyImmediate(_root);
            }

            for (int index = 0; index < _assets.Count; index++)
            {
                UnityEngine.Object.DestroyImmediate(_assets[index]);
            }

            _assets.Clear();
        }

        [Test]
        public void DefenseCard_BlockPersistsAcrossTwoSessionsUntilActionBoundary()
        {
            EnemyState target = new EnemyState("target", 100);
            BattleContext context = CreateContext(target);
            BlockRuntime sharedRuntime = EnsureRuntime(context);
            BasicAttackCardCatalog catalog = CreateCatalog();
            var inventory = new WeaponInventory();
            inventory.TryRegister(StandardWeaponIds.Sniper);
            inventory.TryRegister(StandardWeaponIds.Rifle);
            inventory.TryRegister(StandardWeaponIds.Flamethrower);
            var initializer = new CardModeSessionInitializer(
                new DamageResolver(),
                catalog,
                new BasicAttackDeckResolver());
            IReadOnlyList<CardData> deck = CreateDefenseDeck();
            EnemyActionData enemyAction = CreateEnemyAction();

            context.SelectedCardTarget = target;
            context.IsCardDuelActive = true;
            context.CurrentBattleMode = BattleMode.ModeTransitionToCard;
            using (CardModeSession first = initializer.Create(
                       context,
                       deck,
                       inventory,
                       target,
                       enemyAction,
                       new FixedRandom(),
                       sharedRuntime))
            {
                context.CurrentBattleMode = BattleMode.CardMode;
                CardRuntime defense = FindDefenseCard(first.DeckRuntime.Hand);
                CardPlayResult result =
                    first.CardBattleController.TryPlayDefenseCard(defense);

                Assert.That(result.Succeeded, Is.True);
                Assert.That(context.PlayerState.Block, Is.EqualTo(5));
                Assert.That(
                    first.CardTurnController.PlayerBlockRuntime,
                    Is.SameAs(sharedRuntime));
            }

            context.IsCardDuelActive = false;
            context.SelectedCardTarget = null;
            context.CurrentBattleMode = BattleMode.ActionMode;
            Advance(2.9f, isGamePaused: false);
            Assert.That(context.PlayerState.Block, Is.EqualTo(5));
            Assert.That(
                sharedRuntime.UnitProgressSeconds,
                Is.EqualTo(2.9f).Within(0.0001f));

            context.SelectedCardTarget = target;
            context.IsCardDuelActive = true;
            context.CurrentBattleMode = BattleMode.ModeTransitionToCard;
            using (CardModeSession second = initializer.Create(
                       context,
                       deck,
                       inventory,
                       target,
                       enemyAction,
                       new FixedRandom(),
                       sharedRuntime))
            {
                Assert.That(
                    second.CardTurnController.PlayerBlockRuntime,
                    Is.SameAs(sharedRuntime));
                Assert.That(context.PlayerState.Block, Is.EqualTo(5));
                Assert.That(
                    sharedRuntime.UnitProgressSeconds,
                    Is.EqualTo(2.9f).Within(0.0001f));
            }

            context.IsCardDuelActive = false;
            context.SelectedCardTarget = null;
            context.CurrentBattleMode = BattleMode.ActionMode;
            Advance(0.1f, isGamePaused: false);

            Assert.That(context.PlayerState.Block, Is.Zero);
            Assert.That(sharedRuntime.RemainingUnits, Is.Zero);
            Assert.That(sharedRuntime.UnitProgressSeconds, Is.Zero);
        }

        [Test]
        public void TimingGate_AdvancesOnlyLiveUnpausedActionMode()
        {
            EnemyState target = new EnemyState("target", 100);
            BattleContext context = CreateContext(target);
            BlockRuntime runtime = EnsureRuntime(context);
            context.PlayerState.GainBlock(5);
            StatusEffects.ApplySlow(target, 2, "block-gate-test");

            BattleMode[] stoppedModes =
            {
                BattleMode.CardTargetSelection,
                BattleMode.CardMode,
                BattleMode.ModeTransitionToCard,
                BattleMode.ModeTransitionToAction
            };
            for (int index = 0; index < stoppedModes.Length; index++)
            {
                context.CurrentBattleMode = stoppedModes[index];
                Advance(0.4f, isGamePaused: false);
            }

            context.CurrentBattleMode = BattleMode.ActionMode;
            Advance(0.4f, isGamePaused: true);

            Assert.That(runtime.UnitProgressSeconds, Is.Zero);
            Assert.That(context.PlayerState.Block, Is.EqualTo(5));
            Assert.That(context.ActionModeElapsedTime, Is.Zero);
            Assert.That(
                target.StatusEffects[0].UnitProgressSeconds,
                Is.Zero);

            Advance(0.4f, isGamePaused: false);
            Assert.That(
                runtime.UnitProgressSeconds,
                Is.EqualTo(0.4f).Within(0.0001f));
            Assert.That(
                context.ActionModeElapsedTime,
                Is.EqualTo(0.4f).Within(0.0001f));
            Assert.That(
                target.StatusEffects[0].UnitProgressSeconds,
                Is.EqualTo(0.4f).Within(0.0001f));

            target.ApplyDamage(target.CurrentHealth);
            context.EvaluateBattleResult();
            Advance(2.6f, isGamePaused: false);

            Assert.That(context.BattleResult, Is.EqualTo(BattleResult.Victory));
            Assert.That(context.PlayerState.Block, Is.EqualTo(5));
            Assert.That(
                runtime.UnitProgressSeconds,
                Is.EqualTo(0.4f).Within(0.0001f));
            Assert.That(
                context.ActionModeElapsedTime,
                Is.EqualTo(0.4f).Within(0.0001f));
            Assert.That(
                target.StatusEffects[0].UnitProgressSeconds,
                Is.EqualTo(0.4f).Within(0.0001f));
        }

        [Test]
        public void Registry_PlayerAndEnemies_AreIndependentAndAdvanceTogether()
        {
            EnemyState firstEnemy = new EnemyState("first", 100);
            EnemyState secondEnemy = new EnemyState("second", 100);
            BattleContext context = CreateContext(firstEnemy, secondEnemy);
            BlockRuntime player = EnsureRuntime(context);
            BlockRuntime first = EnsureEnemyRuntime(context, firstEnemy);
            BlockRuntime second = EnsureEnemyRuntime(context, secondEnemy);

            Assert.That(EnsureRuntime(context), Is.SameAs(player));
            Assert.That(
                EnsureEnemyRuntime(context, firstEnemy),
                Is.SameAs(first));
            Assert.That(first, Is.Not.SameAs(second));

            player.Grant(3, declaredLifetimeUnits: 2);
            first.Grant(5, declaredLifetimeUnits: 2);
            second.Grant(7, declaredLifetimeUnits: 2);
            context.CurrentBattleMode = BattleMode.ActionMode;

            Advance(0.4f, isGamePaused: false);

            Assert.That(player.CurrentAmount, Is.EqualTo(3));
            Assert.That(first.CurrentAmount, Is.EqualTo(5));
            Assert.That(second.CurrentAmount, Is.EqualTo(7));
            Assert.That(player.UnitProgressSeconds, Is.EqualTo(0.4f));
            Assert.That(first.UnitProgressSeconds, Is.EqualTo(0.4f));
            Assert.That(second.UnitProgressSeconds, Is.EqualTo(0.4f));
        }

        private BattleContext CreateContext(EnemyState target)
        {
            return CreateContext(new[] { target });
        }

        private BattleContext CreateContext(params EnemyState[] enemies)
        {
            var context = new BattleContext(
                new PlayerState(),
                enemies);
            typeof(ActionBattleController)
                .GetProperty(
                    nameof(ActionBattleController.Context),
                    BindingFlags.Instance | BindingFlags.Public)
                ?.SetValue(_battleController, context);
            return context;
        }

        private BlockRuntime EnsureRuntime(BattleContext context)
        {
            return (BlockRuntime)Invoke(
                _modeController,
                "EnsureSharedPlayerBlockRuntime",
                context);
        }

        private BlockRuntime EnsureEnemyRuntime(
            BattleContext context,
            EnemyState enemy)
        {
            return (BlockRuntime)Invoke(
                _modeController,
                "EnsureSharedEnemyBlockRuntime",
                context,
                enemy);
        }

        private void Advance(float deltaSeconds, bool isGamePaused)
        {
            Invoke(
                _battleController,
                "AdvanceActionSimulation",
                deltaSeconds,
                isGamePaused);
        }

        private IReadOnlyList<CardData> CreateDefenseDeck()
        {
            var cards = new CardData[CardTurnController.CardsPerTurn];
            for (int index = 0; index < 4; index++)
            {
                CardData card = ScriptableObject.CreateInstance<CardData>();
                card.Id = BasicAttackCardCatalog.SlotCardId;
                card.DisplayName = card.Id;
                card.Cost = 0;
                card.CardType = CardType.Slot;
                card.TargetType = CardTargetType.SingleEnemy;
                card.Effects = Array.Empty<CardEffectData>();
                _assets.Add(card);
                cards[index] = card;
            }

            cards[4] = CreateCard(
                "block-duration-defense",
                CardType.Defense,
                CardTargetType.Self,
                CardEffectType.GainBlock,
                CardTargetRule.Self,
                5);
            return cards;
        }

        private BasicAttackCardCatalog CreateCatalog()
        {
            BasicAttackCardCatalog catalog =
                ScriptableObject.CreateInstance<BasicAttackCardCatalog>();
            _assets.Add(catalog);
            catalog.BasicAttackSlotCard = CreateCard(
                BasicAttackCardCatalog.SlotCardId,
                CardType.Slot,
                CardTargetType.SingleEnemy,
                CardEffectType.Damage,
                CardTargetRule.SelectedTarget,
                0);
            catalog.BasicAttackSlotCard.Cost = 0;
            catalog.BasicAttackSlotCard.Effects = Array.Empty<CardEffectData>();
            catalog.WeaponMappings = new[]
            {
                CreateMapping(StandardWeaponIds.Sniper, BasicAttackCardCatalog.SniperCardId),
                CreateMapping(StandardWeaponIds.Rifle, BasicAttackCardCatalog.RifleCardId),
                CreateMapping(
                    StandardWeaponIds.Flamethrower,
                    BasicAttackCardCatalog.FlamethrowerCardId),
                CreateMapping(StandardWeaponIds.Shotgun, BasicAttackCardCatalog.ShotgunCardId),
                CreateMapping(
                    StandardWeaponIds.GrenadeLauncher,
                    BasicAttackCardCatalog.GrenadeLauncherCardId)
            };
            return catalog;
        }

        private BasicAttackCardCatalog.WeaponCardMapping CreateMapping(
            string weaponId,
            string cardId)
        {
            return new BasicAttackCardCatalog.WeaponCardMapping
            {
                WeaponId = weaponId,
                AttackCard = CreateCard(
                    cardId,
                    CardType.Attack,
                    CardTargetType.SingleEnemy,
                    CardEffectType.Damage,
                    CardTargetRule.SelectedTarget,
                    4)
            };
        }

        private CardData CreateCard(
            string id,
            CardType type,
            CardTargetType targetType,
            CardEffectType effectType,
            CardTargetRule targetRule,
            int value)
        {
            CardEffectData effect =
                ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = effectType;
            effect.TargetRule = targetRule;
            effect.BaseValue = value;
            _assets.Add(effect);
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = id;
            card.DisplayName = id;
            card.Cost = 1;
            card.CardType = type;
            card.TargetType = targetType;
            card.Effects = new[] { effect };
            _assets.Add(card);
            return card;
        }

        private EnemyActionData CreateEnemyAction()
        {
            EnemyActionData action =
                ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = "block-duration-enemy-action";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = 3;
            action.HitCount = 1;
            _assets.Add(action);
            return action;
        }

        private static CardRuntime FindDefenseCard(
            IReadOnlyList<CardRuntime> hand)
        {
            for (int index = 0; index < hand.Count; index++)
            {
                if (hand[index].Data.CardType == CardType.Defense)
                {
                    return hand[index];
                }
            }

            Assert.Fail("Expected a defense card in the opening hand.");
            return null;
        }

        private static object Invoke(
            object target,
            string methodName,
            params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, methodName);
            try
            {
                return method.Invoke(target, arguments);
            }
            catch (TargetInvocationException exception)
            {
                throw exception.InnerException ?? exception;
            }
        }

        private static void WriteField(
            object target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(target, value);
        }

        private sealed class FixedRandom : IRandomProvider
        {
            public int Range(int minInclusive, int maxExclusive) =>
                minInclusive;

            public float Value => 0f;
        }
    }
}
