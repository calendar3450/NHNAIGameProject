using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardTurnControllerTests
    {
        private sealed class IncompleteCompletionGate : IBattleCompletionGate
        {
            public bool IsComplete => false;
        }

        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private readonly List<BlockRuntime> _borrowedBlockRuntimes =
            new List<BlockRuntime>();

        [TearDown]
        public void TearDown()
        {
            foreach (BlockRuntime runtime in _borrowedBlockRuntimes)
            {
                runtime.Dispose();
            }
            _borrowedBlockRuntimes.Clear();
            foreach (ScriptableObject asset in _assets)
            {
                Object.DestroyImmediate(asset);
            }
            _assets.Clear();
        }

        [Test]
        public void FullTurn_DiscardsThenCompletesAndStartsNextTurn()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            List<CardTurnPhase> phases = new List<CardTurnPhase>();
            fixture.Controller.OnPhaseChanged += phase => phases.Add(phase);

            CardTurnResult start = fixture.Controller.StartTurn();
            fixture.Deck.TrySpendEnergy(2);
            CardTurnResult end = fixture.Controller.RequestEndTurn();

            Assert.That(start.CardsDrawn, Is.EqualTo(5));
            Assert.That(fixture.Controller.CurrentIntent, Is.Not.Null);
            Assert.That(fixture.Enemy.CurrentCardActionId, Is.EqualTo("enemy-attack"));
            Assert.That(fixture.Enemy.CurrentActionId, Is.Null);
            Assert.That(end.CardsDiscarded, Is.EqualTo(5));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
            Assert.That(fixture.Context.IsCardTurnResolving, Is.True);
            Assert.That(fixture.Deck.Hand, Is.Empty);
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.EnemyActionPhase));

            CardTurnResult complete = fixture.Controller.CompleteEnemyTurn();

            Assert.That(complete.Succeeded, Is.True);
            Assert.That(complete.EnemyActionResult.DamageResults, Has.Count.EqualTo(1));
            Assert.That(complete.CompletedTurns, Is.EqualTo(1));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(fixture.Deck.Hand, Has.Count.EqualTo(5));
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.PlayerCardPhase));
            Assert.That(phases, Is.EqualTo(new[]
            {
                CardTurnPhase.PlayerCardPhase,
                CardTurnPhase.EnemyActionPhase,
                CardTurnPhase.PlayerCardPhase
            }));
        }

        [Test]
        public void CompleteEnemyTurn_ResolvesEnemyActionBeforeBurnTick()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            var resolutionOrder = new List<string>();
            fixture.Context.PlayerState.OnHealthChanged += _ =>
                resolutionOrder.Add("enemy-action");
            fixture.Enemy.OnHealthChanged += _ => resolutionOrder.Add("burn");
            StatusEffects.ApplyBurn(
                fixture.Enemy,
                stacks: 2,
                sourceId: "card.flamethrower");
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult result = fixture.Controller.CompleteEnemyTurn();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(
                resolutionOrder,
                Is.EqualTo(new[] { "enemy-action", "burn" }));
            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(96));
            Assert.That(fixture.Enemy.StatusEffects[0].StackCount, Is.EqualTo(1));
        }

        [Test]
        public void CompleteEnemyTurn_RaisesCompletionBeforeNextTurnPreparation()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();
            CardRuntime discardedCard = fixture.Deck.Hand[0];
            CardBattleController cardController = new CardBattleController(
                fixture.Context,
                fixture.Deck,
                new CardEffectResolver(new DamageResolver()));
            fixture.Deck.TrySpendEnergy(2);
            fixture.Controller.RequestEndTurn();
            int energyAtCompletion = -1;
            int handAtCompletion = -1;
            CardTurnPhase phaseAtCompletion = CardTurnPhase.NotStarted;
            CardPlayFailureReason playAtCompletion = CardPlayFailureReason.None;
            fixture.Controller.OnTurnCompleted += _ =>
            {
                energyAtCompletion = fixture.Deck.CurrentEnergy;
                handAtCompletion = fixture.Deck.Hand.Count;
                phaseAtCompletion = fixture.Controller.Phase;
                Assert.That(fixture.Context.IsCardTurnResolving, Is.True);
                playAtCompletion = cardController.TryPlayAttackCard(
                    discardedCard, fixture.Enemy).FailureReason;
            };

            fixture.Controller.CompleteEnemyTurn();

            Assert.That(energyAtCompletion, Is.EqualTo(1));
            Assert.That(handAtCompletion, Is.Zero);
            Assert.That(phaseAtCompletion, Is.EqualTo(CardTurnPhase.EnemyActionPhase));
            Assert.That(playAtCompletion, Is.EqualTo(CardPlayFailureReason.CardTurnLocked));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(fixture.Deck.Hand, Has.Count.EqualTo(5));
        }

        [Test]
        public void ResolveEnemyAction_KeepsTurnLockedUntilExplicitCompletion()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult resolution = fixture.Controller.ResolveEnemyAction();

            Assert.That(resolution.Succeeded, Is.True);
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.True);
            Assert.That(fixture.Controller.HasResolvedEnemyAction, Is.True);
            Assert.That(
                fixture.Controller.Phase,
                Is.EqualTo(CardTurnPhase.EnemyActionPhase));
            Assert.That(fixture.Deck.Hand, Is.Empty);

            CardTurnResult completion =
                fixture.Controller.CompleteResolvedEnemyTurn();

            Assert.That(completion, Is.SameAs(resolution));
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(fixture.Controller.HasResolvedEnemyAction, Is.False);
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(
                fixture.Controller.Phase,
                Is.EqualTo(CardTurnPhase.PlayerCardPhase));
            Assert.That(fixture.Deck.Hand, Has.Count.EqualTo(5));
        }

        [Test]
        public void ResolveEnemyAction_DuplicateRequest_DoesNotApplyDamageAgain()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult first = fixture.Controller.ResolveEnemyAction();
            CardTurnResult duplicate = fixture.Controller.ResolveEnemyAction();

            Assert.That(first.Succeeded, Is.True);
            Assert.That(
                duplicate.FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidPhase));
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
        }

        [Test]
        public void TurnPreparation_KeepsCardPlayLockedUntilPlayerPhaseEvent()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            CardBattleController cardController = new CardBattleController(
                fixture.Context,
                fixture.Deck,
                new CardEffectResolver(new DamageResolver()));
            fixture.Deck.TrySpendEnergy(1);
            CardRuntime cardBeforeDraw = fixture.Deck.DrawPile[0];
            List<CardPlayFailureReason> preparationAttempts =
                new List<CardPlayFailureReason>();
            fixture.Deck.OnEnergyChanged += _ =>
            {
                if (fixture.Context.IsCardTurnResolving)
                {
                    preparationAttempts.Add(
                        cardController.TryPlayAttackCard(
                            cardBeforeDraw, fixture.Enemy).FailureReason);
                }
            };
            bool observedPreparation = false;
            fixture.Deck.OnCardsChanged += () =>
            {
                if (fixture.Context.IsCardTurnResolving
                    && !observedPreparation
                    && fixture.Deck.Hand.Count > 0)
                {
                    observedPreparation = true;
                    preparationAttempts.Add(
                        cardController.TryPlayAttackCard(
                            fixture.Deck.Hand[0], fixture.Enemy).FailureReason);
                }
            };
            fixture.Controller.OnEnemyIntentChanged += _ =>
            {
                if (fixture.Context.IsCardTurnResolving)
                {
                    preparationAttempts.Add(
                        cardController.TryPlayAttackCard(
                            fixture.Deck.Hand[0], fixture.Enemy).FailureReason);
                }
            };
            CardPlayFailureReason phaseAttempt = CardPlayFailureReason.CardTurnLocked;
            fixture.Controller.OnPhaseChanged += phase =>
            {
                if (phase == CardTurnPhase.PlayerCardPhase
                    && fixture.Deck.Hand.Count > 0)
                {
                    phaseAttempt = cardController.TryPlayAttackCard(
                        fixture.Deck.Hand[0], fixture.Enemy).FailureReason;
                }
            };

            fixture.Controller.StartTurn();

            Assert.That(preparationAttempts,
                Is.EqualTo(new[]
                {
                    CardPlayFailureReason.CardTurnLocked,
                    CardPlayFailureReason.CardTurnLocked,
                    CardPlayFailureReason.CardTurnLocked
                }));
            Assert.That(phaseAttempt, Is.EqualTo(CardPlayFailureReason.None));
        }

        [Test]
        public void ThreeCompletedTurns_CountExactlyOncePerCompletion()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();

            for (int expected = 1; expected <= 3; expected++)
            {
                fixture.Controller.RequestEndTurn();
                Assert.That(
                    fixture.Context.CardModeCompletedTurns,
                    Is.EqualTo(expected - 1));
                fixture.Controller.CompleteEnemyTurn();
                Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(expected));
            }
        }

        [Test]
        public void NextTurn_WithSmallDeck_DrawsOnlyAvailableCards()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 2);
            Assert.That(fixture.Controller.StartTurn().CardsDrawn, Is.EqualTo(2));
            fixture.Controller.RequestEndTurn();

            fixture.Controller.CompleteEnemyTurn();

            Assert.That(fixture.Deck.Hand, Has.Count.EqualTo(2));
            Assert.That(fixture.Deck.DrawPile, Is.Empty);
            Assert.That(fixture.Deck.DiscardPile, Is.Empty);
        }

        [Test]
        public void ResolveEnemyAction_ExpiresPlayerBlockBeforeCompletionEvent()
        {
            Fixture fixture = CreateFixture(
                CreateAttackAction(3, 1),
                cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Context.PlayerState.GainBlock(5);
            int blockAtCompletion = -1;
            int blockAtNextPlayerPhase = -1;
            fixture.Controller.OnTurnCompleted += _ =>
                blockAtCompletion = fixture.Context.PlayerState.Block;
            fixture.Controller.OnPhaseChanged += phase =>
            {
                if (phase == CardTurnPhase.PlayerCardPhase
                    && fixture.Context.CardModeCompletedTurns == 1)
                {
                    blockAtNextPlayerPhase = fixture.Context.PlayerState.Block;
                }
            };

            fixture.Controller.RequestEndTurn();
            fixture.Controller.CompleteEnemyTurn();

            Assert.That(blockAtCompletion, Is.Zero);
            Assert.That(blockAtNextPlayerPhase, Is.Zero);
            Assert.That(fixture.Context.PlayerState.Block, Is.Zero);
            Assert.That(
                fixture.Controller.PlayerBlockRuntime.RemainingUnits,
                Is.Zero);
        }

        [Test]
        public void PlayerBlock_CustomDuration_DoesNotExtendOrdinaryGain()
        {
            Fixture fixture = CreateFixture(
                CreateAttackAction(3, 1),
                cardCount: 5,
                blockDurationTurns: 2);
            fixture.Controller.StartTurn();
            fixture.Context.PlayerState.GainBlock(5);

            fixture.Controller.RequestEndTurn();
            fixture.Controller.CompleteEnemyTurn();

            Assert.That(fixture.Context.PlayerState.Block, Is.Zero);
            Assert.That(
                fixture.Controller.PlayerBlockRuntime.RemainingUnits,
                Is.Zero);
        }

        [Test]
        public void PlayerBlock_AdditionalGain_PreservesCurrentLifetime()
        {
            Fixture fixture = CreateFixture(
                CreateAttackAction(3, 1),
                cardCount: 5,
                blockDurationTurns: 2);
            fixture.Controller.StartTurn();
            fixture.Controller.PlayerBlockRuntime.Grant(
                5,
                declaredLifetimeUnits: 2);
            fixture.Controller.RequestEndTurn();
            fixture.Controller.CompleteEnemyTurn();

            fixture.Controller.PlayerBlockRuntime.Grant(
                2,
                declaredLifetimeUnits: 1);
            Assert.That(fixture.Context.PlayerState.Block, Is.EqualTo(4));
            Assert.That(
                fixture.Controller.PlayerBlockRuntime.RemainingUnits,
                Is.EqualTo(1));

            fixture.Controller.RequestEndTurn();
            fixture.Controller.CompleteEnemyTurn();

            Assert.That(fixture.Context.PlayerState.Block, Is.Zero);
            Assert.That(
                fixture.Controller.PlayerBlockRuntime.RemainingUnits,
                Is.Zero);
        }

        [Test]
        public void RequestEndTurn_ExpiresEnemyBlockExactlyOnce()
        {
            Fixture fixture = CreateFixture(
                CreateAttackAction(3, 1),
                cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Controller.EnemyBlockRuntime.Grant(
                5,
                declaredLifetimeUnits: 1);

            CardTurnResult first = fixture.Controller.RequestEndTurn();
            CardTurnResult duplicate = fixture.Controller.RequestEndTurn();

            Assert.That(first.Succeeded, Is.True);
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(fixture.Context.SelectedCardTarget.Block, Is.Zero);
            Assert.That(
                fixture.Controller.EnemyBlockRuntime.RemainingUnits,
                Is.Zero);
        }

        [Test]
        public void CardPattern_SuccessAdvancesCursorAndCountExactlyOnce()
        {
            Fixture fixture = CreatePatternFixture(
                new EnemyCardPatternStepData
                {
                    Id = "step.prepare",
                    ActionType = EnemyCardActionType.Prepare
                },
                new EnemyCardPatternStepData
                {
                    Id = "step.attack",
                    ActionType = EnemyCardActionType.Attack,
                    DamagePerHit = 4,
                    HitCount = 1
                });
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult resolved = fixture.Controller.ResolveEnemyAction();
            CardTurnResult duplicate = fixture.Controller.ResolveEnemyAction();

            Assert.That(resolved.Succeeded, Is.True);
            Assert.That(resolved.EnemyActionResult.CardAction.Id, Is.EqualTo("step.prepare"));
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(fixture.Enemy.CardPatternCursor, Is.EqualTo(1));
            Assert.That(fixture.Enemy.CurrentCardActionId, Is.EqualTo("step.attack"));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
        }

        [Test]
        public void ModeSealPattern_ExcludesCastTurnAndTicksTwoFollowingActions()
        {
            Fixture fixture = CreatePatternFixture(
                new EnemyCardPatternStepData
                {
                    Id = "step.seal",
                    ActionType = EnemyCardActionType.ModeSeal,
                    ModeSealCardTurns = 2
                },
                new EnemyCardPatternStepData
                {
                    Id = "step.attack-1",
                    ActionType = EnemyCardActionType.Attack,
                    DamagePerHit = 1,
                    HitCount = 1
                },
                new EnemyCardPatternStepData
                {
                    Id = "step.attack-2",
                    ActionType = EnemyCardActionType.Attack,
                    DamagePerHit = 1,
                    HitCount = 1
                });

            CompletePatternTurn(fixture.Controller);
            Assert.That(fixture.Context.IsModeSwitchSealed, Is.True);
            Assert.That(fixture.Context.ModeSealRemainingCardTurns, Is.EqualTo(2));

            CompletePatternTurn(fixture.Controller);
            Assert.That(fixture.Context.IsModeSwitchSealed, Is.True);
            Assert.That(fixture.Context.ModeSealRemainingCardTurns, Is.EqualTo(1));

            CompletePatternTurn(fixture.Controller);
            Assert.That(fixture.Context.IsModeSwitchSealed, Is.False);
            Assert.That(fixture.Context.ModeSealRemainingCardTurns, Is.Zero);
        }

        [Test]
        public void Dispose_ClearsCardOwnedSealButPreservesExternalSeal()
        {
            Fixture cardOwned = CreatePatternFixture(
                new EnemyCardPatternStepData
                {
                    Id = "step.seal",
                    ActionType = EnemyCardActionType.ModeSeal,
                    ModeSealCardTurns = 2
                },
                new EnemyCardPatternStepData
                {
                    Id = "step.prepare",
                    ActionType = EnemyCardActionType.Prepare
                });
            CompletePatternTurn(cardOwned.Controller);

            cardOwned.Controller.Dispose();

            Assert.That(cardOwned.Context.IsModeSwitchSealed, Is.False);
            Assert.That(cardOwned.Context.ModeSealRemainingCardTurns, Is.Zero);

            Fixture external = CreatePatternFixture(
                new EnemyCardPatternStepData
                {
                    Id = "step.prepare-1",
                    ActionType = EnemyCardActionType.Prepare
                },
                new EnemyCardPatternStepData
                {
                    Id = "step.prepare-2",
                    ActionType = EnemyCardActionType.Prepare
                });
            external.Context.ActivateModeSeal(0);

            external.Controller.Dispose();

            Assert.That(external.Context.IsModeSwitchSealed, Is.True);
            Assert.That(external.Context.ModeSealRemainingCardTurns, Is.Zero);
        }

        [Test]
        public void PlayerBurnLethal_PreventsEnemyActionAndCursorAdvance()
        {
            Fixture fixture = CreatePatternFixture(
                new EnemyCardPatternStepData
                {
                    Id = "step.attack",
                    ActionType = EnemyCardActionType.Attack,
                    DamagePerHit = 5,
                    HitCount = 1
                },
                new EnemyCardPatternStepData
                {
                    Id = "step.prepare",
                    ActionType = EnemyCardActionType.Prepare
                });
            fixture.Context.PlayerState.ApplyDamage(99);
            StatusEffects.ApplyBurn(
                fixture.Context.PlayerState,
                1,
                "player.burn");
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult resolved = fixture.Controller.ResolveEnemyAction();

            Assert.That(resolved.Succeeded, Is.True);
            Assert.That(fixture.Context.PlayerState.IsDead, Is.True);
            Assert.That(resolved.EnemyActionResult.DamageResults, Is.Empty);
            Assert.That(fixture.Enemy.CardPatternCursor, Is.Zero);
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
        }

        [Test]
        public void PlayerBurnAppliedByEnemy_DoesNotTickDuringSameAction()
        {
            Fixture fixture = CreatePatternFixture(
                new EnemyCardPatternStepData
                {
                    Id = "step.burn",
                    ActionType = EnemyCardActionType.ApplyStatus,
                    StatusEffectId = StatusEffects.BurnId,
                    StatusAmount = 2
                },
                new EnemyCardPatternStepData
                {
                    Id = "step.prepare",
                    ActionType = EnemyCardActionType.Prepare
                });
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            fixture.Controller.ResolveEnemyAction();

            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(100));
            Assert.That(
                StatusEffects.GetBurnStacks(fixture.Context.PlayerState),
                Is.EqualTo(2));
            Assert.That(fixture.Enemy.CardPatternCursor, Is.EqualTo(1));
        }

        [Test]
        public void ExpiringPlayerBurnThenEnemyReapply_PublishesRemovalBeforeNewSource()
        {
            Fixture fixture = CreatePatternFixture(
                new EnemyCardPatternStepData
                {
                    Id = "step.burn",
                    ActionType = EnemyCardActionType.ApplyStatus,
                    StatusEffectId = StatusEffects.BurnId,
                    StatusAmount = 1
                },
                new EnemyCardPatternStepData
                {
                    Id = "step.prepare",
                    ActionType = EnemyCardActionType.Prepare
                });
            StatusEffects.ApplyBurn(
                fixture.Context.PlayerState,
                1,
                "existing.burn");
            var statusEvents = new List<string>();
            fixture.Context.PlayerState.OnStatusEffectsChanged += args =>
                statusEvents.Add($"{args.Kind}:{args.StatusEffectId}");
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult result = fixture.Controller.ResolveEnemyAction();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(
                statusEvents,
                Is.EqualTo(new[]
                {
                    "Removed:status.burn",
                    "Applied:status.burn"
                }));
            Assert.That(
                StatusEffects.GetBurnStacks(fixture.Context.PlayerState),
                Is.EqualTo(1));
            Assert.That(
                fixture.Context.PlayerState.StatusEffects[0].SourceId,
                Is.EqualTo("step.burn"));
        }

        [Test]
        public void InvalidEnemyStep_PreservesPlayerWindowStatusAdvanceButNotCursor()
        {
            EnemyCardPatternStepData first = new EnemyCardPatternStepData
            {
                Id = "step.attack",
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = 3,
                HitCount = 1
            };
            Fixture fixture = CreatePatternFixture(
                first,
                new EnemyCardPatternStepData
                {
                    Id = "step.prepare",
                    ActionType = EnemyCardActionType.Prepare
                });
            StatusEffects.ApplySlow(
                fixture.Context.PlayerState,
                1,
                "player.slow");
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();
            first.DamagePerHit = 0;

            CardTurnResult result = fixture.Controller.ResolveEnemyAction();

            Assert.That(result.Succeeded, Is.False);
            Assert.That(StatusEffects.HasSlow(fixture.Context.PlayerState), Is.False);
            Assert.That(fixture.Enemy.CardPatternCursor, Is.Zero);
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
        }

        [TestCase(4)]
        [TestCase(0)]
        public void BlockStepMutatedAfterEntry_InvalidCapDoesNotCommit(int invalidCap)
        {
            var block = new EnemyCardPatternStepData
            {
                Id = "step.block",
                ActionType = EnemyCardActionType.Block,
                BlockAmount = 5,
                BlockLifetimeUnits = 2,
                BlockCap = 12
            };
            Fixture fixture = CreatePatternFixture(
                block,
                new EnemyCardPatternStepData
                {
                    Id = "step.prepare",
                    ActionType = EnemyCardActionType.Prepare
                });
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();
            block.BlockCap = invalidCap;

            CardTurnResult result = fixture.Controller.ResolveEnemyAction();

            Assert.That(result.Succeeded, Is.False);
            Assert.That(fixture.Enemy.Block, Is.Zero);
            Assert.That(fixture.Enemy.CardPatternCursor, Is.Zero);
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
        }

        [Test]
        public void PlayerBlock_ConsumedByEnemyDamage_DoesNotRaiseExpiryEvent()
        {
            Fixture fixture = CreateFixture(
                CreateAttackAction(3, 1),
                cardCount: 5);
            fixture.Controller.StartTurn();
            List<(int Previous, int Current)> changes =
                new List<(int Previous, int Current)>();
            fixture.Context.PlayerState.OnBlockChanged += args =>
                changes.Add((args.Previous, args.Current));
            fixture.Context.PlayerState.GainBlock(2);

            fixture.Controller.RequestEndTurn();
            fixture.Controller.CompleteEnemyTurn();

            Assert.That(
                changes,
                Is.EqualTo(new[] { (0, 2), (2, 0) }));
            Assert.That(fixture.Context.PlayerState.Block, Is.Zero);
            Assert.That(
                fixture.Controller.PlayerBlockRuntime.RemainingUnits,
                Is.Zero);
        }

        [Test]
        public void Constructor_InvalidBlockDuration_RejectsConfiguration()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(
                () => CreateFixture(
                    CreateAttackAction(3, 1),
                    cardCount: 5,
                    blockDurationTurns: 0));
        }

        [Test]
        public void LethalEnemyAction_CompletesTurnWithoutStartingAnother()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(100, 2), cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult result = fixture.Controller.CompleteEnemyTurn();

            Assert.That(result.BattleResult, Is.EqualTo(BattleResult.Defeat));
            Assert.That(result.EnemyActionResult.DamageResults, Has.Count.EqualTo(1));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.BattleEnded));
            Assert.That(fixture.Deck.Hand, Is.Empty);
        }

        [Test]
        public void AutomaticNextTurn_ShuffleFails_TerminatesWithoutDuplicateAction()
        {
            Fixture fixture = CreateFixture(
                CreateAttackAction(3, 1),
                cardCount: 5,
                randomProvider: new InvalidRandom());
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            Assert.Throws<System.InvalidOperationException>(
                () => fixture.Controller.CompleteEnemyTurn());

            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.BattleEnded));
            Assert.That(fixture.Controller.CurrentIntent, Is.Null);
            Assert.That(fixture.Enemy.CurrentCardActionId, Is.Null);
            Assert.That(fixture.Enemy.CurrentActionId, Is.Null);

            Assert.That(fixture.Controller.CompleteEnemyTurn().FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidPhase));
            Assert.That(fixture.Controller.RequestEndTurn().FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidPhase));
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
        }

        [Test]
        public void EnemyActionPhase_LocksCardPlayAndDuplicateRequests()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();
            CardRuntime card = fixture.Deck.Hand[0];
            CardBattleController cardController = new CardBattleController(
                fixture.Context,
                fixture.Deck,
                new CardEffectResolver(new DamageResolver()));
            fixture.Controller.RequestEndTurn();

            CardTurnResult duplicate = fixture.Controller.RequestEndTurn();
            CardPlayResult play =
                cardController.TryPlayAttackCard(card, fixture.Enemy);

            Assert.That(duplicate.FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidPhase));
            Assert.That(play.FailureReason,
                Is.EqualTo(CardPlayFailureReason.CardTurnLocked));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
        }

        [Test]
        public void InvalidAction_IsRejectedBeforeHandOrLockChanges()
        {
            EnemyActionData action = CreateAttackAction(0, 1);
            Fixture fixture = CreateFixture(action, cardCount: 5);

            CardTurnResult result = fixture.Controller.StartTurn();

            Assert.That(result.FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidEnemyAction));
            Assert.That(fixture.Deck.DrawPile, Has.Count.EqualTo(5));
            Assert.That(fixture.Deck.Hand, Is.Empty);
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.NotStarted));
        }

        [Test]
        public void CompleteEnemyTurn_ActionBecomesInvalid_RemainsLockedForRetry()
        {
            EnemyActionData action = CreateAttackAction(3, 1);
            Fixture fixture = CreateFixture(action, cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();
            action.DamagePerHit = 0;

            CardTurnResult result = fixture.Controller.CompleteEnemyTurn();

            Assert.That(result.FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidEnemyAction));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.True);
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(100));
            Assert.That(fixture.Controller.Phase,
                Is.EqualTo(CardTurnPhase.EnemyActionPhase));

            action.DamagePerHit = 3;
            CardTurnResult retry = fixture.Controller.CompleteEnemyTurn();
            Assert.That(retry.Succeeded, Is.True);
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
        }

        [Test]
        public void CompleteEnemyTurn_PlayerDiesExternally_AbortsToBattleEnded()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();
            fixture.Context.PlayerState.ApplyDamage(100);

            CardTurnResult result = fixture.Controller.CompleteEnemyTurn();

            Assert.That(result.FailureReason, Is.EqualTo(CardTurnFailureReason.PlayerDead));
            Assert.That(result.BattleResult, Is.EqualTo(BattleResult.Defeat));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.BattleEnded));
            Assert.That(fixture.Controller.CurrentIntent, Is.Null);
            Assert.That(fixture.Enemy.CurrentCardActionId, Is.Null);
            Assert.That(fixture.Enemy.CurrentActionId, Is.Null);
        }

        [TestCase(CardTurnFailureReason.NotInCardMode)]
        [TestCase(CardTurnFailureReason.CardDuelInactive)]
        [TestCase(CardTurnFailureReason.TargetMissing)]
        [TestCase(CardTurnFailureReason.TargetDead)]
        [TestCase(CardTurnFailureReason.PlayerDead)]
        [TestCase(CardTurnFailureReason.BattleEnded)]
        [TestCase(CardTurnFailureReason.TargetNotSelected)]
        public void StartTurn_InvalidBattleState_DoesNotMutate(
            CardTurnFailureReason expected)
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            switch (expected)
            {
                case CardTurnFailureReason.NotInCardMode:
                    fixture.Context.CurrentBattleMode = BattleMode.ActionMode;
                    break;
                case CardTurnFailureReason.CardDuelInactive:
                    fixture.Context.IsCardDuelActive = false;
                    break;
                case CardTurnFailureReason.TargetMissing:
                    fixture.Context.SelectedCardTarget = null;
                    break;
                case CardTurnFailureReason.TargetDead:
                    fixture.Enemy.ApplyDamage(100);
                    break;
                case CardTurnFailureReason.PlayerDead:
                    fixture.Context.PlayerState.ApplyDamage(100);
                    break;
                case CardTurnFailureReason.BattleEnded:
                    fixture.Context.PlayerState.ApplyDamage(100);
                    fixture.Context.EvaluateBattleResult();
                    break;
                case CardTurnFailureReason.TargetNotSelected:
                    fixture.Context.SelectedCardTarget =
                        new EnemyState("outside", 100);
                    break;
            }

            CardTurnResult result = fixture.Controller.StartTurn();

            Assert.That(result.FailureReason, Is.EqualTo(expected));
            Assert.That(fixture.Deck.Hand, Is.Empty);
            Assert.That(fixture.Deck.DrawPile, Has.Count.EqualTo(5));
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.NotStarted));
        }

        private Fixture CreateFixture(
            EnemyActionData action,
            int cardCount,
            IRandomProvider randomProvider = null,
            int blockDurationTurns =
                CardTurnController.DefaultPlayerBlockDurationTurns)
        {
            List<CardData> cards = new List<CardData>();
            for (int i = 0; i < cardCount; i++)
            {
                cards.Add(CreateAttackCard($"card-{i}"));
            }

            DeckRuntime deck = new DeckRuntime(
                cards, randomProvider ?? new FixedRandom());
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            BattleContext context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = enemy
            };
            var damageResolver = new DamageResolver();
            CardTurnController controller = new CardTurnController(
                context,
                deck,
                action,
                new EnemyCardActionResolver(damageResolver),
                blockDurationTurns,
                damageResolver);
            return new Fixture(deck, context, enemy, controller);
        }

        [Test]
        public void CardModeEnemyDeath_WithIncompleteEncounterGate_DoesNotDeclareVictory()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Context.AttachBattleCompletionGate(new IncompleteCompletionGate());
            fixture.Enemy.ApplyDamage(fixture.Enemy.MaxHealth);

            BattleResult result = fixture.Context.EvaluateBattleResult();

            Assert.That(result, Is.EqualTo(BattleResult.None));
            Assert.That(fixture.Context.BattleResult, Is.EqualTo(BattleResult.None));
        }

        private Fixture CreatePatternFixture(
            params EnemyCardPatternStepData[] steps)
        {
            List<CardData> cards = new List<CardData>();
            for (int i = 0; i < CardTurnController.CardsPerTurn; i++)
            {
                cards.Add(CreateAttackCard($"pattern-card-{i}"));
            }

            var deck = new DeckRuntime(cards, new FixedRandom());
            var player = new PlayerState();
            var enemy = new EnemyState("enemy", 100);
            var context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = enemy
            };
            EnemyCardPatternData pattern =
                ScriptableObject.CreateInstance<EnemyCardPatternData>();
            pattern.Id = "pattern.test";
            pattern.Steps = steps;
            _assets.Add(pattern);
            var patternRuntime = new EnemyCardPatternRuntime(pattern, enemy);
            var playerBlockRuntime = new BlockRuntime(player, 1);
            var enemyBlockRuntime = new BlockRuntime(enemy, 1);
            _borrowedBlockRuntimes.Add(playerBlockRuntime);
            _borrowedBlockRuntimes.Add(enemyBlockRuntime);
            var damageResolver = new DamageResolver();
            var controller = new CardTurnController(
                context,
                deck,
                CreateAttackAction(1, 1),
                patternRuntime,
                new EnemyCardActionResolver(damageResolver),
                playerBlockRuntime,
                enemyBlockRuntime,
                damageResolver,
                attackReactionRuntime: null);
            return new Fixture(deck, context, enemy, controller);
        }

        private EnemyActionData CreateAttackAction(int damage, int hits)
        {
            EnemyActionData action = ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = "enemy-attack";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = damage;
            action.HitCount = hits;
            _assets.Add(action);
            return action;
        }

        private static void CompletePatternTurn(CardTurnController controller)
        {
            if (controller.Phase == CardTurnPhase.NotStarted)
            {
                Assert.That(controller.StartTurn().Succeeded, Is.True);
            }
            else
            {
                Assert.That(controller.Phase, Is.EqualTo(CardTurnPhase.PlayerCardPhase));
            }
            Assert.That(controller.RequestEndTurn().Succeeded, Is.True);
            Assert.That(controller.CompleteEnemyTurn().Succeeded, Is.True);
        }

        private CardData CreateAttackCard(string id)
        {
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = CardEffectType.Damage;
            effect.TargetRule = CardTargetRule.SelectedTarget;
            effect.BaseValue = 5;
            _assets.Add(effect);
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = id;
            card.DisplayName = id;
            card.CardType = CardType.Attack;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = new[] { effect };
            _assets.Add(card);
            return card;
        }

        private sealed class FixedRandom : IRandomProvider
        {
            public int Range(int minInclusive, int maxExclusive) => minInclusive;
            public float Value => 0f;
        }

        private sealed class InvalidRandom : IRandomProvider
        {
            public int Range(int minInclusive, int maxExclusive) => maxExclusive;
            public float Value => 0f;
        }

        private sealed class Fixture
        {
            public Fixture(
                DeckRuntime deck, BattleContext context,
                EnemyState enemy, CardTurnController controller)
            {
                Deck = deck;
                Context = context;
                Enemy = enemy;
                Controller = controller;
            }

            public DeckRuntime Deck { get; }
            public BattleContext Context { get; }
            public EnemyState Enemy { get; }
            public CardTurnController Controller { get; }
        }
    }
}
