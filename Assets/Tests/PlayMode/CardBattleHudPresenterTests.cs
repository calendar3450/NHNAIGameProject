using System.Collections.Generic;
using System.Reflection;
using Game.Battle;
using Game.Cards;
using Game.Cards.Presentation;
using Game.Core.Runtime;
using Game.Enemies;
using Game.UI.Cards;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace Game.Tests.PlayMode
{
    [Category("UI")]
    public sealed class CardBattleHudPresenterTests
    {
        private readonly List<Object> createdObjects = new List<Object>();
        private GameObject root;
        private CardBattleHudPresenter hud;
        private CardHandPresenter hand;
        private Text playerHealthText;
        private Slider playerHealthBar;
        private Text blockText;
        private Text enemyHealthText;
        private Slider enemyHealthBar;
        private Text energyText;
        private Text pileText;
        private Text phaseText;
        private Text turnsText;
        private Text intentText;
        private Text resultText;
        private Button endTurnButton;
        private Button completeEnemyTurnButton;
        private PlayerState player;
        private EnemyState enemy;
        private BattleContext context;
        private DeckRuntime deck;
        private CardBattleController battleController;
        private CardTurnController turnController;
        private BlockRuntime playerBlockRuntime;

        [Test]
        public void EnemyTurnPresentationFailure_WithNoResult_StillRequestsRecovery()
        {
            bool recoveryRequested = false;
            hud.OnEnemyTurnPresentationFailed += (_, __) =>
                recoveryRequested = true;
            MethodInfo handler = typeof(CardBattleHudPresenter).GetMethod(
                "HandleEnemyTurnPresentationFailed",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(handler, Is.Not.Null);
            Assert.DoesNotThrow(
                () => handler.Invoke(
                    hud,
                    new object[]
                    {
                        CardEnemyTurnPresentationState.FailedBeforeImpact,
                        null
                    }));
            Assert.That(recoveryRequested, Is.True);
            StringAssert.Contains("failed", resultText.text);
        }

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("CardBattleHudPresenterTestRoot");
            createdObjects.Add(root);
            hand = CreateHandPresenter();
            playerHealthText = CreateText("PlayerHealth");
            playerHealthBar = CreateSlider("PlayerHealthBar");
            blockText = CreateText("Block");
            enemyHealthText = CreateText("EnemyHealth");
            enemyHealthBar = CreateSlider("EnemyHealthBar");
            energyText = CreateText("Energy");
            pileText = CreateText("Piles");
            phaseText = CreateText("Phase");
            turnsText = CreateText("Turns");
            intentText = CreateText("Intent");
            resultText = CreateText("Result");
            endTurnButton = CreateButton("EndTurn");
            completeEnemyTurnButton = CreateButton("CompleteEnemyTurn");
            hud = root.AddComponent<CardBattleHudPresenter>();
            Assert.That(
                hud.Initialize(
                    hand,
                    playerHealthText,
                    playerHealthBar,
                    blockText,
                    enemyHealthText,
                    enemyHealthBar,
                    energyText,
                    pileText,
                    phaseText,
                    turnsText,
                    intentText,
                    resultText,
                    endTurnButton,
                    completeEnemyTurnButton),
                Is.True);
            CreateRuntime(enemyDamage: 3);
        }

        [TearDown]
        public void TearDown()
        {
            turnController?.Dispose();
            playerBlockRuntime?.Dispose();
            for (int index = createdObjects.Count - 1; index >= 0; index--)
            {
                Object item = createdObjects[index];
                if (item != null)
                {
                    Object.DestroyImmediate(item);
                }
            }

            createdObjects.Clear();
        }

        [Test]
        public void StartAndCardClick_UpdateHandEnergyIntentAndSharedState()
        {
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);

            CardTurnResult start = turnController.StartTurn();

            Assert.That(start.Succeeded, Is.True);
            Assert.That(hand.VisibleCardCount, Is.EqualTo(5));
            Assert.That(energyText.text, Is.EqualTo("3"));
            Assert.That(
                pileText.text,
                Is.EqualTo(
                    "Total 12 | Draw 7 | Hand 5 | Discard 0 | Exhaust 0"));
            Assert.That(
                phaseText.text,
                Is.EqualTo("Phase: PlayerCardPhase"));
            Assert.That(intentText.text, Is.EqualTo("Intent: Attack 3 x 1"));
            Assert.That(endTurnButton.interactable, Is.True);
            Assert.That(completeEnemyTurnButton.interactable, Is.False);
            Assert.That(playerHealthText.text, Is.EqualTo("Player HP: 100 / 100"));
            Assert.That(playerHealthBar.value, Is.EqualTo(100));
            Assert.That(blockText.text, Is.EqualTo("Block: 0"));
            Assert.That(enemyHealthText.text, Is.EqualTo("Enemy HP: 100 / 100"));
            Assert.That(enemyHealthBar.value, Is.EqualTo(100));

            CardView attackView = FindVisibleView(CardType.Attack);
            attackView.GetComponent<Button>().onClick.Invoke();

            Assert.That(enemy.CurrentHealth, Is.EqualTo(95));
            Assert.That(enemyHealthText.text, Is.EqualTo("Enemy HP: 95 / 100"));
            Assert.That(enemyHealthBar.value, Is.EqualTo(95));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(2));
            Assert.That(hand.VisibleCardCount, Is.EqualTo(4));
            Assert.That(deck.DiscardPile.Count, Is.EqualTo(1));
            StringAssert.Contains("dealt 5 damage", resultText.text);
        }

        [Test]
        public void TurnButtons_PreserveTwoStageFlowAndRefreshNextTurn()
        {
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();

            endTurnButton.onClick.Invoke();

            Assert.That(
                turnController.Phase,
                Is.EqualTo(CardTurnPhase.EnemyActionPhase));
            Assert.That(hand.VisibleCardCount, Is.Zero);
            Assert.That(endTurnButton.interactable, Is.False);
            Assert.That(completeEnemyTurnButton.interactable, Is.True);

            completeEnemyTurnButton.onClick.Invoke();

            Assert.That(player.CurrentHealth, Is.EqualTo(97));
            Assert.That(context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(
                turnController.Phase,
                Is.EqualTo(CardTurnPhase.PlayerCardPhase));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(hand.VisibleCardCount, Is.EqualTo(5));
            Assert.That(turnsText.text, Is.EqualTo("현재 턴 2"));
            Assert.That(endTurnButton.interactable, Is.True);
            Assert.That(completeEnemyTurnButton.interactable, Is.False);
        }

        [Test]
        public void CardClicks_RouteDefenseAndDrawThroughBattleController()
        {
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();

            CardView defenseView = FindVisibleView(CardType.Defense);
            defenseView.GetComponent<Button>().onClick.Invoke();

            Assert.That(player.Block, Is.EqualTo(5));
            Assert.That(blockText.text, Is.EqualTo("Block: 5"));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(2));
            Assert.That(deck.Hand.Count, Is.EqualTo(4));
            Assert.That(deck.DiscardPile.Count, Is.EqualTo(1));

            CardView drawView = FindVisibleView(CardType.Utility);
            drawView.GetComponent<Button>().onClick.Invoke();

            Assert.That(deck.CurrentEnergy, Is.EqualTo(1));
            Assert.That(deck.DrawPile, Has.Count.EqualTo(5));
            Assert.That(deck.Hand.Count, Is.EqualTo(5));
            Assert.That(deck.DiscardPile.Count, Is.EqualTo(2));
            Assert.That(hand.VisibleCardCount, Is.EqualTo(5));
            StringAssert.Contains("drew 2 card(s)", resultText.text);
        }

        [Test]
        public void SlowCardClick_AppliesStatusAndRefreshesStatusAndIntent()
        {
            hud.Unbind();
            CreateRuntime(enemyDamage: 3, includeSlow: true);
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();

            CardView slowView = FindVisibleView(CardType.Debuff);
            slowView.GetComponent<Button>().onClick.Invoke();

            Assert.That(StatusEffects.HasSlow(enemy), Is.True);
            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(2));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(2));
            Assert.That(deck.Hand.Count, Is.EqualTo(4));
            Assert.That(deck.DiscardPile.Count, Is.EqualTo(1));
            StringAssert.Contains(
                "Slow: 2 turn(s), -25% direct damage",
                enemyHealthText.text);
            StringAssert.Contains("Attack 3 x 1", intentText.text);
            StringAssert.Contains("Slow 2 x 1", intentText.text);

            endTurnButton.onClick.Invoke();
            completeEnemyTurnButton.onClick.Invoke();
            Assert.That(player.CurrentHealth, Is.EqualTo(98));
        }

        [Test]
        public void PlayerSlow_AddsFixedLabelAndPostModifierMultiHitTooltip()
        {
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();
            CardView attackView = FindVisibleView(CardType.Attack);
            var effects = new CardEffectData[5];
            for (int index = 0; index < effects.Length; index++)
            {
                effects[index] = CreateEffect(
                    CardEffectType.Damage,
                    CardTargetRule.SelectedTarget,
                    value: 1);
            }
            attackView.BoundCard.Data.Effects = effects;

            StatusEffects.ApplySlow(player, turns: 1, sourceId: "test.slow");

            Assert.That(attackView.CombatPreviewLabel, Is.EqualTo("둔화 적용"));
            StringAssert.Contains("0 × 5", attackView.CombatPreviewTooltip);
            StringAssert.Contains("Block 계산은 제외", attackView.CombatPreviewTooltip);
        }

        [Test]
        public void PlayerBurn_ShowsRawEndTurnDamageAndLethalWarning()
        {
            Text burnWarning = CreateText("EndTurnBurnWarning");
            SetPrivateField(hud, "endTurnStatusText", burnWarning);
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();
            player.ApplyDamage(94);

            StatusEffects.ApplyBurn(player, stacks: 3, sourceId: "test.burn");

            Assert.That(hud.EndTurnWarningText, Is.EqualTo("화상 예정 피해 9 · 치명 가능"));
            Assert.That(burnWarning.text, Is.EqualTo(hud.EndTurnWarningText));
        }

        [Test]
        public void ActionReturn_ShowsProgressAndSpecificDisabledReasons()
        {
            Button actionButton = CreateButton("ActionModeReturn");
            TMP_Text requirement = CreateChild<TextMeshProUGUI>(
                root.transform,
                "ActionModeRequirement");
            SetPrivateField(hud, "actionModeButton", actionButton);
            SetPrivateField(hud, "actionModeRequirementText", requirement);
            hud.ConfigureActionModeReturn(
                new BattleModePolicy(
                    actionSecondsBeforeCardMode: 20f,
                    cardTurnsBeforeActionMode: 3,
                    actionModeEnergyCost: 3),
                () => true);
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();

            StringAssert.Contains("진행도 0 / 3", requirement.text);
            Assert.That(hud.ActionModeDisabledReason, Is.EqualTo("턴 수가 부족합니다"));

            context.CardModeCompletedTurns = 3;
            Assert.That(deck.TrySpendEnergy(1), Is.True);
            Assert.That(hud.ActionModeDisabledReason, Is.EqualTo("에너지가 부족합니다"));

            deck.RefreshEnergy();
            context.ActivateModeSeal(cardTurnDuration: 0);
            hud.ConfigureActionModeReturn(
                new BattleModePolicy(20f, 3, 3),
                () => true);
            Assert.That(hud.ActionModeDisabledReason, Is.EqualTo("전환이 잠겨 있습니다"));

            context.ActivateModeSeal(cardTurnDuration: 2);
            hud.ConfigureActionModeReturn(
                new BattleModePolicy(20f, 3, 3),
                () => true);
            Assert.That(
                hud.ActionModeDisabledReason,
                Is.EqualTo("모드 전환 봉인 · 2턴"));
            Assert.That(requirement.text, Is.EqualTo("모드 전환 봉인 · 2턴"));

            context.ClearModeSeal();
            endTurnButton.onClick.Invoke();
            Assert.That(hud.ActionModeDisabledReason, Is.EqualTo("행동 해결 중입니다"));
        }

        [Test]
        public void HudTooltips_ShowDisabledReturnReasonAndEnergyDetail()
        {
            Button actionButton = CreateButton("ActionModeReturn");
            GameObject actionTooltipFocus = new GameObject(
                "TooltipFocusTarget",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            actionTooltipFocus.transform.SetParent(actionButton.transform, false);
            createdObjects.Add(actionTooltipFocus);
            Button actionTooltipSelectable =
                actionTooltipFocus.GetComponent<Button>();
            actionTooltipSelectable.targetGraphic =
                actionTooltipFocus.GetComponent<Image>();
            GameObject energyBadge = new GameObject(
                "EnergyBadge",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            energyBadge.transform.SetParent(root.transform, false);
            createdObjects.Add(energyBadge);
            energyText.transform.SetParent(energyBadge.transform, false);
            TMP_Text requirement = CreateChild<TextMeshProUGUI>(
                root.transform,
                "ActionModeRequirement");
            GameObject tooltipHost = new GameObject(
                "TooltipHost",
                typeof(RectTransform));
            tooltipHost.transform.SetParent(root.transform, false);
            GameObject tooltipRoot = new GameObject(
                "TooltipRoot",
                typeof(RectTransform));
            tooltipRoot.transform.SetParent(tooltipHost.transform, false);
            TMP_Text tooltipText = CreateChild<TextMeshProUGUI>(
                tooltipRoot.transform,
                "TooltipText");
            TooltipPresenter tooltip = tooltipHost.AddComponent<TooltipPresenter>();
            tooltip.Initialize(
                tooltipRoot.GetComponent<RectTransform>(),
                tooltipText,
                showDelay: 0f);
            SetPrivateField(hud, "actionModeButton", actionButton);
            SetPrivateField(
                hud,
                "actionModeTooltipTarget",
                actionTooltipSelectable);
            SetPrivateField(hud, "actionModeRequirementText", requirement);
            SetPrivateField(hud, "cardTooltip", tooltip);
            hud.ConfigureActionModeReturn(
                new BattleModePolicy(20f, 3, 3),
                () => true);
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();

            InvokeTrigger(actionTooltipFocus, EventTriggerType.PointerEnter);

            Assert.That(tooltipRoot.activeSelf, Is.True);
            Assert.That(tooltipText.text, Is.EqualTo("턴 수가 부족합니다"));

            InvokeTrigger(actionTooltipFocus, EventTriggerType.PointerExit);
            Assert.That(tooltipRoot.activeSelf, Is.False);

            EventSystem eventSystem = new GameObject(
                "EventSystem",
                typeof(EventSystem)).GetComponent<EventSystem>();
            createdObjects.Add(eventSystem.gameObject);
            eventSystem.SetSelectedGameObject(actionTooltipFocus);
            Assert.That(tooltipRoot.activeSelf, Is.True);
            eventSystem.SetSelectedGameObject(null);
            Assert.That(tooltipRoot.activeSelf, Is.False);

            Assert.That(energyText.GetComponent<EventTrigger>(), Is.Null);
            InvokeTrigger(energyBadge, EventTriggerType.PointerEnter);
            Assert.That(tooltipRoot.activeSelf, Is.True);
            Assert.That(tooltipText.text, Is.EqualTo("에너지 3 / 3"));

            context.CardModeCompletedTurns = 3;
            InvokePrivate(hud, "RefreshActionModeReturn");
            Assert.That(
                tooltipRoot.activeSelf,
                Is.True,
                "Enabling action return must not hide another HUD element's tooltip.");

            InvokeTrigger(energyBadge, EventTriggerType.PointerExit);
            Assert.That(tooltipRoot.activeSelf, Is.False);

            eventSystem.SetSelectedGameObject(energyBadge);
            Assert.That(tooltipRoot.activeSelf, Is.True);
            eventSystem.SetSelectedGameObject(null);
            Assert.That(tooltipRoot.activeSelf, Is.False);
        }

        [Test]
        public void CombatantEvents_RefreshHealthAndBlockImmediately()
        {
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);

            player.GainBlock(7);
            player.ApplyDamage(10);
            enemy.ApplyDamage(12);

            Assert.That(blockText.text, Is.EqualTo("Block: 0"));
            Assert.That(playerHealthText.text, Is.EqualTo("Player HP: 97 / 100"));
            Assert.That(playerHealthBar.value, Is.EqualTo(97));
            Assert.That(enemyHealthText.text, Is.EqualTo("Enemy HP: 88 / 100"));
            Assert.That(enemyHealthBar.value, Is.EqualTo(88));
        }

        [Test]
        public void DisableAndUnbind_StopUpdatesAndReenableRefreshesCurrentState()
        {
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);

            root.SetActive(false);
            player.ApplyDamage(10);
            enemy.ApplyDamage(20);

            Assert.That(playerHealthText.text, Is.EqualTo("Player HP: 100 / 100"));
            Assert.That(enemyHealthText.text, Is.EqualTo("Enemy HP: 100 / 100"));

            root.SetActive(true);
            Assert.That(playerHealthText.text, Is.EqualTo("Player HP: 90 / 100"));
            Assert.That(enemyHealthText.text, Is.EqualTo("Enemy HP: 80 / 100"));

            hud.Unbind();
            player.ApplyDamage(10);
            enemy.ApplyDamage(10);
            Assert.That(playerHealthText.text, Is.EqualTo("Player HP: -"));
            Assert.That(enemyHealthText.text, Is.EqualTo("Enemy HP: -"));
            Assert.That(blockText.text, Is.EqualTo("Block: 0"));
        }

        [Test]
        public void Destroy_UnregistersCombatantAndHandListenersSafely()
        {
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();
            Button previouslyVisibleCardButton =
                hand.GetVisibleCardView(0).GetComponent<Button>();

            Object.DestroyImmediate(hud);

            Assert.That(hand.VisibleCardCount, Is.Zero);
            Assert.That(previouslyVisibleCardButton.gameObject.activeSelf, Is.False);
            Assert.DoesNotThrow(() =>
            {
                player.GainBlock(3);
                player.ApplyDamage(2);
                enemy.ApplyDamage(2);
                deck.DiscardHand();
                deck.Draw(1);
                previouslyVisibleCardButton.onClick.Invoke();
            });
            Assert.That(hand.VisibleCardCount, Is.Zero);
        }

        [Test]
        public void CardZones_KeepAllTwelveInstancesAcrossTurnAndRecycle()
        {
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();
            AssertCardCountConserved(12, draw: 7, handCount: 5, discard: 0);

            FindVisibleView(CardType.Attack)
                .GetComponent<Button>()
                .onClick
                .Invoke();
            AssertCardCountConserved(12, draw: 7, handCount: 4, discard: 1);

            endTurnButton.onClick.Invoke();
            AssertCardCountConserved(12, draw: 7, handCount: 0, discard: 5);

            completeEnemyTurnButton.onClick.Invoke();
            AssertCardCountConserved(12, draw: 2, handCount: 5, discard: 5);

            endTurnButton.onClick.Invoke();
            completeEnemyTurnButton.onClick.Invoke();
            AssertCardCountConserved(12, draw: 7, handCount: 5, discard: 0);
            StringAssert.StartsWith("Total 12 |", pileText.text);
        }

        [Test]
        public void EnergyAndEnemyPhase_DisableCardInteraction()
        {
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();
            Assert.That(deck.TrySpendEnergy(3), Is.True);

            for (int index = 0; index < hand.VisibleCardCount; index++)
            {
                Assert.That(
                    hand.GetVisibleCardView(index).GetComponent<Button>().interactable,
                    Is.False);
            }

            deck.RefreshEnergy();
            endTurnButton.onClick.Invoke();
            for (int index = 0; index < hand.VisibleCardCount; index++)
            {
                Assert.That(
                    hand.GetVisibleCardView(index).GetComponent<Button>().interactable,
                    Is.False);
            }
        }

        [Test]
        public void DisableAndEnable_DoesNotDuplicateTurnButtonRequests()
        {
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();

            root.SetActive(false);
            root.SetActive(true);
            endTurnButton.onClick.Invoke();

            Assert.That(
                turnController.Phase,
                Is.EqualTo(CardTurnPhase.EnemyActionPhase));
            StringAssert.Contains("End turn requested", resultText.text);
        }

        [Test]
        public void LethalEnemyTurn_DisablesAllCardAndTurnInput()
        {
            hud.Unbind();
            CreateRuntime(enemyDamage: 100);
            Assert.That(hud.Bind(
                context, deck, battleController, turnController), Is.True);
            turnController.StartTurn();

            endTurnButton.onClick.Invoke();
            completeEnemyTurnButton.onClick.Invoke();

            Assert.That(player.IsDead, Is.True);
            Assert.That(
                turnController.Phase,
                Is.EqualTo(CardTurnPhase.BattleEnded));
            Assert.That(hand.VisibleCardCount, Is.Zero);
            Assert.That(endTurnButton.interactable, Is.False);
            Assert.That(completeEnemyTurnButton.interactable, Is.False);
            Assert.That(intentText.text, Is.EqualTo("Intent: -"));
        }

        private void CreateRuntime(int enemyDamage, bool includeSlow = false)
        {
            turnController?.Dispose();
            playerBlockRuntime?.Dispose();
            player = new PlayerState(100);
            enemy = new EnemyState("ui-enemy", 100);
            context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = enemy
            };

            CardData attack = CreateCard(
                "attack",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                CardEffectType.Damage,
                CardTargetRule.SelectedTarget,
                5);
            CardData defense = CreateCard(
                "defense",
                CardType.Defense,
                CardTargetType.Self,
                CardEffectType.GainBlock,
                CardTargetRule.Self,
                5);
            CardData draw = CreateCard(
                "draw",
                CardType.Utility,
                CardTargetType.Self,
                CardEffectType.Draw,
                CardTargetRule.Self,
                2);
            CardData lastCard = includeSlow ? CreateSlowCard() : defense;
            deck = new DeckRuntime(
                new[]
                {
                    attack,
                    attack,
                    attack,
                    attack,
                    defense,
                    defense,
                    draw,
                    attack,
                    defense,
                    draw,
                    attack,
                    lastCard
                });
            var damageResolver = new DamageResolver();
            playerBlockRuntime = new BlockRuntime(
                player,
                CardTurnController.DefaultPlayerBlockDurationTurns);
            battleController = new CardBattleController(
                context,
                deck,
                new CardEffectResolver(damageResolver, playerBlockRuntime));

            EnemyActionData action =
                ScriptableObject.CreateInstance<EnemyActionData>();
            createdObjects.Add(action);
            action.Id = "ui-enemy-action";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = enemyDamage;
            action.HitCount = 1;
            action.BlockAmount = 0;
            action.SelectionWeight = 1f;
            turnController = new CardTurnController(
                context,
                deck,
                action,
                new EnemyCardActionResolver(damageResolver),
                playerBlockRuntime,
                damageResolver);
        }

        private CardData CreateSlowCard()
        {
            CardData card = CreateCard(
                "slow",
                CardType.Debuff,
                CardTargetType.SingleEnemy,
                CardEffectType.ApplyStatus,
                CardTargetRule.SelectedTarget,
                0);
            card.Effects[0].Duration = 2f;
            card.Effects[0].StatusEffectId = StatusEffects.SlowId;
            return card;
        }

        private void AssertCardCountConserved(
            int total,
            int draw,
            int handCount,
            int discard)
        {
            Assert.That(deck.DrawPile.Count, Is.EqualTo(draw));
            Assert.That(deck.Hand.Count, Is.EqualTo(handCount));
            Assert.That(deck.DiscardPile.Count, Is.EqualTo(discard));
            Assert.That(deck.ExhaustPile, Is.Empty);
            Assert.That(
                deck.DrawPile.Count
                    + deck.Hand.Count
                    + deck.DiscardPile.Count
                    + deck.ExhaustPile.Count,
                Is.EqualTo(total));
        }

        private CardData CreateCard(
            string id,
            CardType type,
            CardTargetType targetType,
            CardEffectType effectType,
            CardTargetRule targetRule,
            int value)
        {
            CardEffectData effect = CreateEffect(effectType, targetRule, value);

            CardData data = ScriptableObject.CreateInstance<CardData>();
            createdObjects.Add(data);
            data.Id = id;
            data.DisplayName = id;
            data.Description = id + " description";
            data.Cost = 1;
            data.CardType = type;
            data.TargetType = targetType;
            data.Effects = new[] { effect };
            data.Rarity = CardRarity.Common;
            data.Tags = System.Array.Empty<string>();
            return data;
        }

        private CardEffectData CreateEffect(
            CardEffectType effectType,
            CardTargetRule targetRule,
            int value)
        {
            CardEffectData effect =
                ScriptableObject.CreateInstance<CardEffectData>();
            createdObjects.Add(effect);
            effect.EffectType = effectType;
            effect.BaseValue = value;
            effect.Duration = 0f;
            effect.StackCount = 1;
            effect.TargetRule = targetRule;
            return effect;
        }

        private static void SetPrivateField(
            object owner,
            string fieldName,
            object value)
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(owner, value);
        }

        private static void InvokeTrigger(
            GameObject target,
            EventTriggerType eventType)
        {
            EventTrigger trigger = target.GetComponent<EventTrigger>();
            Assert.That(trigger, Is.Not.Null);
            EventTrigger.Entry entry = trigger.triggers.Find(
                candidate => candidate.eventID == eventType);
            Assert.That(entry, Is.Not.Null);
            entry.callback.Invoke(null);
        }

        private static void InvokePrivate(object owner, string methodName)
        {
            MethodInfo method = owner.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(owner, null);
        }

        private CardView FindVisibleView(CardType type)
        {
            for (int index = 0; index < hand.VisibleCardCount; index++)
            {
                CardView view = hand.GetVisibleCardView(index);
                if (view.BoundCard.Data.CardType == type)
                {
                    return view;
                }
            }

            Assert.Fail($"No visible card with type {type}.");
            return null;
        }

        private CardHandPresenter CreateHandPresenter()
        {
            RectTransform container = new GameObject(
                "HandContainer",
                typeof(RectTransform)).GetComponent<RectTransform>();
            container.transform.SetParent(root.transform, false);
            CardView prefab = CreateCardViewPrefab();
            prefab.gameObject.SetActive(false);

            CardHandPresenter presenter =
                new GameObject("HandPresenter")
                    .AddComponent<CardHandPresenter>();
            presenter.transform.SetParent(root.transform, false);
            Assert.That(presenter.Initialize(container, prefab), Is.True);
            return presenter;
        }

        private CardView CreateCardViewPrefab()
        {
            var viewObject = new GameObject(
                "CardViewPrefab",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button),
                typeof(CardView));
            viewObject.transform.SetParent(root.transform, false);
            CardView view = viewObject.GetComponent<CardView>();
            Assert.That(
                view.Initialize(
                    viewObject.GetComponent<Button>(),
                    CreateChild<Image>(viewObject.transform, "Artwork"),
                    CreateChild<Text>(viewObject.transform, "Cost"),
                    CreateChild<Text>(viewObject.transform, "Name"),
                    CreateChild<Text>(viewObject.transform, "Description"),
                    CreateChild<Text>(viewObject.transform, "Type")),
                Is.True);
            return view;
        }

        private Text CreateText(string objectName)
        {
            return CreateChild<Text>(root.transform, objectName);
        }

        private Button CreateButton(string objectName)
        {
            var target = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            target.transform.SetParent(root.transform, false);
            return target.GetComponent<Button>();
        }

        private Slider CreateSlider(string objectName)
        {
            var target = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(Slider));
            target.transform.SetParent(root.transform, false);
            return target.GetComponent<Slider>();
        }

        private static T CreateChild<T>(Transform parent, string objectName)
            where T : Component
        {
            var target = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(T));
            target.transform.SetParent(parent, false);
            return target.GetComponent<T>();
        }
    }
}
