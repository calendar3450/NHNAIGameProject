using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Core.Events;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class EnemyCardTurnTransactionTests
    {
        private readonly List<IDisposable> _disposables =
            new List<IDisposable>();
        private readonly List<ScriptableObject> _assets =
            new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _disposables.Count - 1; index >= 0; index--)
            {
                _disposables[index].Dispose();
            }
            _disposables.Clear();
            for (int index = _assets.Count - 1; index >= 0; index--)
            {
                if (_assets[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_assets[index]);
                }
            }
            _assets.Clear();
        }

        [Test]
        public void Execute_InvalidAction_LeavesLiveStateAndReactionUntouched()
        {
            Fixture fixture = CreateFixture();
            fixture.PlayerBlock.Grant(5, 2);
            fixture.EnemyBlock.Grant(4, 2);
            fixture.Reaction.ArmBurn(2);
            StatusEffects.ApplySlow(fixture.Player, 2, "existing.slow");
            var invalid = new EnemyCardPatternStepData
            {
                Id = "invalid.attack",
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = 0,
                HitCount = 1
            };

            Assert.Throws<InvalidOperationException>(() =>
                fixture.Transaction.Execute(
                    null,
                    invalid,
                    fixture.Enemy,
                    fixture.Player,
                    fixture.EnemyBlock,
                    fixture.PlayerBlock,
                    fixture.Reaction,
                    fixture.DamageResolver));

            Assert.That(fixture.Player.CurrentHealth, Is.EqualTo(100));
            Assert.That(fixture.Player.Block, Is.EqualTo(5));
            Assert.That(fixture.PlayerBlock.RemainingUnits, Is.EqualTo(2));
            Assert.That(StatusEffects.HasSlow(fixture.Player), Is.True);
            Assert.That(fixture.Enemy.Block, Is.EqualTo(4));
            Assert.That(fixture.EnemyBlock.RemainingUnits, Is.EqualTo(2));
            Assert.That(fixture.Reaction.IsArmed, Is.True);
        }

        [Test]
        public void Execute_ObserverThrows_CommitsAndContinuesOtherObservers()
        {
            Fixture fixture = CreateFixture();
            int laterObserverCalls = 0;
            fixture.Player.OnHealthChanged += _ =>
                throw new InvalidOperationException("presentation failed");
            fixture.Player.OnHealthChanged += _ => laterObserverCalls++;
            var attack = new EnemyCardPatternStepData
            {
                Id = "attack.once",
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = 4,
                HitCount = 1
            };

            EnemyCardTurnTransactionResult result =
                fixture.Transaction.Execute(
                    null,
                    attack,
                    fixture.Enemy,
                    fixture.Player,
                    fixture.EnemyBlock,
                    fixture.PlayerBlock,
                    fixture.Reaction,
                    fixture.DamageResolver);

            Assert.That(fixture.Player.CurrentHealth, Is.EqualTo(96));
            Assert.That(laterObserverCalls, Is.EqualTo(1));
            Assert.That(result.ObserverExceptions, Has.Count.EqualTo(1));
        }

        [Test]
        public void Execute_ReactionAndEnemyBurnCommitWithinSameWindow()
        {
            Fixture fixture = CreateFixture();
            fixture.Reaction.ArmBurn(2);
            StatusEffects.ApplyBurn(fixture.Enemy, 1, "existing.burn");
            var attack = new EnemyCardPatternStepData
            {
                Id = "attack.reacted",
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = 3,
                HitCount = 1
            };

            EnemyCardTurnTransactionResult result =
                fixture.Transaction.Execute(
                    null,
                    attack,
                    fixture.Enemy,
                    fixture.Player,
                    fixture.EnemyBlock,
                    fixture.PlayerBlock,
                    fixture.Reaction,
                    fixture.DamageResolver);

            Assert.That(result.ActionResult.DamageResults, Has.Count.EqualTo(1));
            Assert.That(result.BurnStacksBeforeTick, Is.EqualTo(3));
            Assert.That(result.ActionEndStatusDamage.HasValue, Is.True);
            Assert.That(result.ActionEndStatusDamage.Value.FinalDamage, Is.EqualTo(9));
            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(91));
            Assert.That(StatusEffects.GetBurnStacks(fixture.Enemy), Is.EqualTo(2));
            Assert.That(fixture.Reaction.IsArmed, Is.False);
            Assert.That(fixture.Reaction.TriggeredInCurrentAction, Is.True);
        }

        [Test]
        public void Execute_CommitStageThrows_RollsBackEveryLiveState()
        {
            Fixture fixture = CreateFixture();
            fixture.PlayerBlock.Grant(5, 2);
            fixture.EnemyBlock.Grant(4, 2);
            fixture.Reaction.ArmBurn(2);
            StatusEffects.ApplySlow(fixture.Player, 2, "existing.slow");
            var transaction = new EnemyCardTurnTransaction(stage =>
            {
                if (stage == EnemyCardTurnCommitStage.PlayerBlockApplied)
                {
                    throw new InvalidOperationException("commit fault");
                }
            });
            var attack = new EnemyCardPatternStepData
            {
                Id = "attack.commit-fault",
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = 7,
                HitCount = 1
            };

            Assert.Throws<InvalidOperationException>(() =>
                transaction.Execute(
                    null,
                    attack,
                    fixture.Enemy,
                    fixture.Player,
                    fixture.EnemyBlock,
                    fixture.PlayerBlock,
                    fixture.Reaction,
                    fixture.DamageResolver));

            Assert.That(fixture.Player.CurrentHealth, Is.EqualTo(100));
            Assert.That(fixture.Player.Block, Is.EqualTo(5));
            Assert.That(fixture.PlayerBlock.RemainingUnits, Is.EqualTo(2));
            Assert.That(StatusEffects.HasSlow(fixture.Player), Is.True);
            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(100));
            Assert.That(fixture.Enemy.Block, Is.EqualTo(4));
            Assert.That(fixture.EnemyBlock.RemainingUnits, Is.EqualTo(2));
            Assert.That(fixture.Reaction.IsArmed, Is.True);
            Assert.That(fixture.Reaction.TriggeredInCurrentAction, Is.False);
        }

        [Test]
        public void Execute_MultiHitLethal_ReplaysExactCombatEventOrder()
        {
            Fixture fixture = CreateFixture(playerHealth: 4);
            fixture.PlayerBlock.Grant(2, 2);
            var events = new List<string>();
            fixture.Player.OnBlockChanged += args =>
                events.Add(
                    $"block:{args.Reason}:{args.Previous}>{args.Current}"
                    + $":live={fixture.Player.Block}");
            fixture.Player.OnHealthChanged += args =>
                events.Add(
                    $"health:{args.Previous}>{args.Current}"
                    + $":live={fixture.Player.CurrentHealth}"
                    + $":dead={fixture.Player.IsDead}");
            fixture.DamageResolver.AttackResolved += args =>
                events.Add(
                    $"attack:{args.HitIndex}:{args.Result.RemainingHealth}"
                    + $":live={args.Target.CurrentHealth}"
                    + $":dead={args.Target.IsDead}");
            fixture.Player.OnDied += () =>
                events.Add($"died:dead={fixture.Player.IsDead}");
            var attack = new EnemyCardPatternStepData
            {
                Id = "attack.multihit-lethal",
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = 3,
                HitCount = 2
            };

            fixture.Transaction.Execute(
                null,
                attack,
                fixture.Enemy,
                fixture.Player,
                fixture.EnemyBlock,
                fixture.PlayerBlock,
                fixture.Reaction,
                fixture.DamageResolver);

            Assert.That(
                events,
                Is.EqualTo(new[]
                {
                    "block:DamageAbsorbed:2>0:live=0",
                    "health:4>3:live=3:dead=False",
                    "attack:0:3:live=3:dead=False",
                    "health:3>0:live=0:dead=False",
                    "attack:1:0:live=0:dead=False",
                    "died:dead=True"
                }));

            Assert.That(fixture.Player.CurrentHealth, Is.Zero);
            Assert.That(fixture.Player.IsDead, Is.True);
        }

        [Test]
        public void Execute_PartialBlock_ReplaysEventLifetimeBeforeFinalAdvance()
        {
            Fixture fixture = CreateFixture(playerHealth: 10);
            fixture.PlayerBlock.Grant(5, 2);
            var events = new List<string>();
            fixture.Player.OnBlockChanged += _ => events.Add(
                $"block:lifetime={fixture.PlayerBlock.RemainingUnits}");
            fixture.DamageResolver.AttackResolved += args => events.Add(
                $"attack:{args.HitIndex}:lifetime="
                + fixture.PlayerBlock.RemainingUnits);
            var attack = new EnemyCardPatternStepData
            {
                Id = "attack.partial-block",
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = 3,
                HitCount = 1
            };

            fixture.Transaction.Execute(
                null,
                attack,
                fixture.Enemy,
                fixture.Player,
                fixture.EnemyBlock,
                fixture.PlayerBlock,
                fixture.Reaction,
                fixture.DamageResolver);

            Assert.That(
                events,
                Is.EqualTo(new[]
                {
                    "block:lifetime=2",
                    "attack:0:lifetime=2"
                }));
            Assert.That(fixture.Player.Block, Is.EqualTo(2));
            Assert.That(fixture.PlayerBlock.RemainingUnits, Is.EqualTo(1));
        }

        [Test]
        public void Execute_ReplaysExactStatusIdAndBlockExpiryReason()
        {
            Fixture fixture = CreateFixture();
            fixture.PlayerBlock.Grant(5, 1);
            var statusEvents = new List<string>();
            var blockReasons = new List<BlockChangeReason>();
            fixture.Player.OnStatusEffectsChanged += args =>
                statusEvents.Add($"{args.Kind}:{args.StatusEffectId}");
            fixture.Player.OnBlockChanged += args => blockReasons.Add(args.Reason);
            var applyBurn = new EnemyCardPatternStepData
            {
                Id = "status.burn",
                ActionType = EnemyCardActionType.ApplyStatus,
                StatusEffectId = StatusEffects.BurnId,
                StatusAmount = 2
            };

            fixture.Transaction.Execute(
                null,
                applyBurn,
                fixture.Enemy,
                fixture.Player,
                fixture.EnemyBlock,
                fixture.PlayerBlock,
                fixture.Reaction,
                fixture.DamageResolver);

            Assert.That(
                statusEvents,
                Is.EqualTo(new[] { "Applied:status.burn" }));
            Assert.That(blockReasons, Is.EqualTo(new[] { BlockChangeReason.Expired }));
        }

        [Test]
        public void Execute_CappedLifetimeRefresh_ReplaysGrantedEvent()
        {
            Fixture fixture = CreateFixture();
            fixture.EnemyBlock.Grant(12, 1, cap: 12);
            var grants = new List<BlockGrantResult>();
            fixture.EnemyBlock.OnGranted += grants.Add;
            var block = new EnemyCardPatternStepData
            {
                Id = "block.refresh",
                ActionType = EnemyCardActionType.Block,
                BlockAmount = 5,
                BlockLifetimeUnits = 2,
                BlockCap = 12
            };

            fixture.Transaction.Execute(
                null,
                block,
                fixture.Enemy,
                fixture.Player,
                fixture.EnemyBlock,
                fixture.PlayerBlock,
                fixture.Reaction,
                fixture.DamageResolver);

            Assert.That(grants, Has.Count.EqualTo(1));
            Assert.That(grants[0].AppliedAmount, Is.Zero);
            Assert.That(grants[0].LifetimeRefreshed, Is.True);
            Assert.That(fixture.EnemyBlock.RemainingUnits, Is.EqualTo(2));
        }

        [Test]
        public void Controller_CommitFaultPreservesCursorCountAndSeal()
        {
            int playerBlockCommitCount = 0;
            var transaction = new EnemyCardTurnTransaction(stage =>
            {
                if (stage == EnemyCardTurnCommitStage.PlayerBlockApplied
                    && ++playerBlockCommitCount == 2)
                {
                    throw new InvalidOperationException("enemy commit fault");
                }
            });
            ControllerFixture fixture = CreateControllerFixture(transaction);
            fixture.Context.CardModeCompletedTurns = 3;
            fixture.Context.ActivateModeSeal(2);
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            Assert.Throws<InvalidOperationException>(
                () => fixture.Controller.ResolveEnemyAction());

            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(3));
            Assert.That(fixture.Enemy.CardPatternCursor, Is.Zero);
            Assert.That(fixture.Enemy.CurrentCardActionId, Is.EqualTo("step.prepare"));
            Assert.That(fixture.Context.IsModeSwitchSealed, Is.True);
            Assert.That(fixture.Context.ModeSealRemainingCardTurns, Is.EqualTo(2));
            Assert.That(fixture.Player.CurrentHealth, Is.EqualTo(100));
        }

        [Test]
        public void Controller_PlayerWindowObserverThrows_RetainsErrorsUntilNextResolution()
        {
            ControllerFixture fixture = CreateControllerFixture(
                new EnemyCardTurnTransaction());
            StatusEffects.ApplyBurn(fixture.Player, 2, "existing.burn");
            var reported = new List<Exception>();
            fixture.Controller.OnObserverException += reported.Add;
            Action<HealthChangedEventArgs> failingObserver = _ =>
                throw new InvalidOperationException("observer failed");
            fixture.Player.OnHealthChanged += failingObserver;
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult first = fixture.Controller.ResolveEnemyAction();
            CardTurnResult duplicate = fixture.Controller.ResolveEnemyAction();

            Assert.That(first.Succeeded, Is.True);
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(fixture.Player.CurrentHealth, Is.EqualTo(94));
            Assert.That(StatusEffects.GetBurnStacks(fixture.Player), Is.EqualTo(1));
            Assert.That(fixture.Controller.LastObserverExceptions, Has.Count.EqualTo(1));
            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0].Message, Is.EqualTo("observer failed"));

            fixture.Controller.CompleteResolvedEnemyTurn();

            Assert.That(fixture.Controller.LastObserverExceptions, Has.Count.EqualTo(1));
            Assert.That(reported, Has.Count.EqualTo(1));

            fixture.Player.OnHealthChanged -= failingObserver;
            fixture.Controller.RequestEndTurn();
            fixture.Controller.ResolveEnemyAction();

            Assert.That(fixture.Controller.LastObserverExceptions, Is.Empty);
            Assert.That(reported, Has.Count.EqualTo(1));
        }

        [Test]
        public void Controller_PlayerWindowObserverThrows_InvalidActionStillReportsOnce()
        {
            ControllerFixture fixture = CreateControllerFixture(
                new EnemyCardTurnTransaction());
            StatusEffects.ApplyBurn(fixture.Player, 2, "existing.burn");
            var reported = new List<Exception>();
            fixture.Controller.OnObserverException += reported.Add;
            fixture.Player.OnHealthChanged += _ =>
                throw new InvalidOperationException("observer failed");
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();
            EnemyCardPatternStepData prepare =
                fixture.Controller.CurrentCardAction;
            prepare.DamagePerHit = 1;
            prepare.HitCount = 1;

            CardTurnResult failed = fixture.Controller.ResolveEnemyAction();

            Assert.That(failed.Succeeded, Is.False);
            Assert.That(fixture.Player.CurrentHealth, Is.EqualTo(94));
            Assert.That(StatusEffects.GetBurnStacks(fixture.Player), Is.EqualTo(1));
            Assert.That(fixture.Controller.LastObserverExceptions, Has.Count.EqualTo(1));
            Assert.That(reported, Has.Count.EqualTo(1));

            prepare.DamagePerHit = 0;
            prepare.HitCount = 0;
            CardTurnResult retry = fixture.Controller.ResolveEnemyAction();

            Assert.That(retry.Succeeded, Is.True);
            Assert.That(fixture.Player.CurrentHealth, Is.EqualTo(94));
            Assert.That(StatusEffects.GetBurnStacks(fixture.Player), Is.EqualTo(1));
            Assert.That(fixture.Controller.LastObserverExceptions, Has.Count.EqualTo(1));
            Assert.That(reported, Has.Count.EqualTo(1));
        }

        [Test]
        public void Controller_ObserverReporterCannotReenterEnemyResolution()
        {
            ControllerFixture fixture = CreateControllerFixture(
                new EnemyCardTurnTransaction());
            StatusEffects.ApplyBurn(fixture.Player, 2, "existing.burn");
            fixture.Player.OnHealthChanged += _ =>
                throw new InvalidOperationException("observer failed");
            int reportCount = 0;
            CardTurnResult nested = null;
            fixture.Controller.OnObserverException += _ =>
            {
                reportCount++;
                nested = fixture.Controller.ResolveEnemyAction();
            };
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult outer = fixture.Controller.ResolveEnemyAction();

            Assert.That(outer.Succeeded, Is.True);
            Assert.That(nested, Is.Not.Null);
            Assert.That(nested.Succeeded, Is.False);
            Assert.That(
                nested.FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidPhase));
            Assert.That(reportCount, Is.EqualTo(1));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(fixture.Enemy.CardPatternCursor, Is.EqualTo(1));
            Assert.That(fixture.Player.CurrentHealth, Is.EqualTo(94));
            Assert.That(StatusEffects.GetBurnStacks(fixture.Player), Is.EqualTo(1));
        }

        private Fixture CreateFixture(int playerHealth = 100)
        {
            var player = new PlayerState(playerHealth);
            var enemy = new EnemyState("enemy", 100);
            var playerBlock = new BlockRuntime(player, 1);
            var enemyBlock = new BlockRuntime(enemy, 1);
            var damageResolver = new DamageResolver();
            var reaction = new CardAttackReactionRuntime(damageResolver);
            _disposables.Add(playerBlock);
            _disposables.Add(enemyBlock);
            _disposables.Add(reaction);
            return new Fixture(
                player,
                enemy,
                playerBlock,
                enemyBlock,
                damageResolver,
                reaction,
                new EnemyCardTurnTransaction());
        }

        private ControllerFixture CreateControllerFixture(
            EnemyCardTurnTransaction transaction)
        {
            var player = new PlayerState(100);
            var enemy = new EnemyState("enemy", 100);
            var context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = enemy
            };
            var cards = new List<CardData>();
            for (int index = 0; index < CardTurnController.CardsPerTurn; index++)
            {
                CardEffectData effect =
                    ScriptableObject.CreateInstance<CardEffectData>();
                effect.EffectType = CardEffectType.Damage;
                effect.TargetRule = CardTargetRule.SelectedTarget;
                effect.BaseValue = 1;
                _assets.Add(effect);
                CardData card = ScriptableObject.CreateInstance<CardData>();
                card.Id = $"card.{index}";
                card.DisplayName = card.Id;
                card.CardType = CardType.Attack;
                card.TargetType = CardTargetType.SingleEnemy;
                card.Effects = new[] { effect };
                cards.Add(card);
                _assets.Add(card);
            }
            var deck = new DeckRuntime(cards, new FixedRandomProvider());
            EnemyActionData legacy = ScriptableObject.CreateInstance<EnemyActionData>();
            legacy.Id = "legacy.prepare";
            legacy.IntentType = IntentType.Defend;
            legacy.BlockAmount = 1;
            _assets.Add(legacy);
            EnemyCardPatternData pattern =
                ScriptableObject.CreateInstance<EnemyCardPatternData>();
            pattern.Id = "pattern.test";
            pattern.Steps = new[]
            {
                new EnemyCardPatternStepData
                {
                    Id = "step.prepare",
                    ActionType = EnemyCardActionType.Prepare
                },
                new EnemyCardPatternStepData
                {
                    Id = "step.attack",
                    ActionType = EnemyCardActionType.Attack,
                    DamagePerHit = 1,
                    HitCount = 1
                }
            };
            _assets.Add(pattern);
            var patternRuntime = new EnemyCardPatternRuntime(pattern, enemy);
            var playerBlock = new BlockRuntime(player, 1);
            var enemyBlock = new BlockRuntime(enemy, 1);
            var damageResolver = new DamageResolver();
            var controller = new CardTurnController(
                context,
                deck,
                legacy,
                patternRuntime,
                new EnemyCardActionResolver(damageResolver),
                playerBlock,
                enemyBlock,
                damageResolver,
                attackReactionRuntime: null,
                enemyTurnTransaction: transaction);
            _disposables.Add(controller);
            _disposables.Add(playerBlock);
            _disposables.Add(enemyBlock);
            return new ControllerFixture(player, enemy, context, controller);
        }

        private sealed class FixedRandomProvider : IRandomProvider
        {
            public int Range(int minInclusive, int maxExclusive)
            {
                return minInclusive;
            }

            public float Value => 0f;
        }

        private sealed class ControllerFixture
        {
            public ControllerFixture(
                PlayerState player,
                EnemyState enemy,
                BattleContext context,
                CardTurnController controller)
            {
                Player = player;
                Enemy = enemy;
                Context = context;
                Controller = controller;
            }

            public PlayerState Player { get; }
            public EnemyState Enemy { get; }
            public BattleContext Context { get; }
            public CardTurnController Controller { get; }
        }

        private sealed class Fixture
        {
            public Fixture(
                PlayerState player,
                EnemyState enemy,
                BlockRuntime playerBlock,
                BlockRuntime enemyBlock,
                DamageResolver damageResolver,
                CardAttackReactionRuntime reaction,
                EnemyCardTurnTransaction transaction)
            {
                Player = player;
                Enemy = enemy;
                PlayerBlock = playerBlock;
                EnemyBlock = enemyBlock;
                DamageResolver = damageResolver;
                Reaction = reaction;
                Transaction = transaction;
            }

            public PlayerState Player { get; }
            public EnemyState Enemy { get; }
            public BlockRuntime PlayerBlock { get; }
            public BlockRuntime EnemyBlock { get; }
            public DamageResolver DamageResolver { get; }
            public CardAttackReactionRuntime Reaction { get; }
            public EnemyCardTurnTransaction Transaction { get; }
        }
    }
}
