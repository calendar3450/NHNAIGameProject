using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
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
            var initializer = new CardModeSessionInitializer();
            IReadOnlyList<CardData> deck = CreateDefenseDeck();
            EnemyActionData enemyAction = CreateEnemyAction();

            context.SelectedCardTarget = target;
            context.IsCardDuelActive = true;
            context.CurrentBattleMode = BattleMode.ModeTransitionToCard;
            using (CardModeSession first = initializer.Create(
                       context,
                       deck,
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

        private BattleContext CreateContext(EnemyState target)
        {
            var context = new BattleContext(
                new PlayerState(),
                new[] { target });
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
            for (int index = 0; index < cards.Length; index++)
            {
                CardEffectData effect =
                    ScriptableObject.CreateInstance<CardEffectData>();
                effect.EffectType = CardEffectType.GainBlock;
                effect.TargetRule = CardTargetRule.Self;
                effect.BaseValue = 5;
                _assets.Add(effect);

                CardData card = ScriptableObject.CreateInstance<CardData>();
                card.Id = "block-duration-" + index;
                card.DisplayName = card.Id;
                card.Cost = 1;
                card.CardType = CardType.Defense;
                card.TargetType = CardTargetType.Self;
                card.Effects = new[] { effect };
                _assets.Add(card);
                cards[index] = card;
            }

            return cards;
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
