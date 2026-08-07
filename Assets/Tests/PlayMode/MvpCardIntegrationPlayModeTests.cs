#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.Battle;
using Game.Cards;
using Game.Cards.Presentation;
using Game.Core.Runtime;
using Game.Development;
using Game.Enemies;
using Game.GameFlow;
using Game.Rewards;
using Game.UI.Cards;
using Game.UI.Cards.Demo;
using Game.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class MvpCardIntegrationPlayModeTests
    {
        private const string ScenePath =
            "Assets/Scenes/Development/Dev_CardGame.unity";

        private InputSettings.BackgroundBehavior previousBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode
            previousEditorInputBehavior;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SceneManager.sceneLoaded -= RemoveStaleRewardCoordinator;
            SceneManager.sceneLoaded += RemoveStaleRewardCoordinator;
            RunProgress.ResetRun();
            Time.timeScale = 1f;
            previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            previousEditorInputBehavior =
                InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior =
                InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode
                    .AllDeviceInputAlwaysGoesToGameView;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SceneManager.sceneLoaded -= RemoveStaleRewardCoordinator;
            Time.timeScale = 1f;
            InputSystem.settings.backgroundBehavior = previousBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                previousEditorInputBehavior;
            RunProgress.ResetRun();
            yield return null;
        }

        [UnityTest]
        public IEnumerator CarriedProfile_RestoresVisibleLockedSummary()
        {
            CardDeckProfileData profile =
                AssetDatabase.LoadAssetAtPath<CardDeckProfileData>(
                    "Assets/ScriptableObjects/CardDeckProfiles/deck.starter.block.asset");
            Assert.That(profile, Is.Not.Null);
            Assert.That(
                CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out CardDeckProfileSnapshot snapshot,
                    out string error),
                Is.True,
                error);
            RunProgress.AdvanceFloor(
                snapshot.Cards,
                deckProfileId: snapshot.ProfileId);

            Scene scene = LoadCardHarnessScene();
            yield return null;
            yield return null;

            Assert.That(scene.IsValid(), Is.True);
            CardDuelRunner runner = Find<CardDuelRunner>();
            CardDeckProfileSelector selector = Find<CardDeckProfileSelector>();
            Component status = ReadPrivateField<Component>(selector, "_statusText");
            PropertyInfo textProperty = status.GetType().GetProperty("text");
            Assert.That(textProperty, Is.Not.Null);
            Assert.That(runner.SelectedDeckProfileId, Is.EqualTo(snapshot.ProfileId));
            Assert.That(runner.CanChooseStarterDeckProfile, Is.False);
            Assert.That(
                (string)textProperty.GetValue(status),
                Does.Contain(profile.DisplayName));
            Assert.That(
                ReadPrivateField<Button>(selector, "_blockButton").interactable,
                Is.False);
            Assert.That(
                ReadPrivateField<Button>(selector, "_burnButton").interactable,
                Is.False);
        }

        [UnityTest]
        public IEnumerator RealPointer_SelectsProfileAndLocksArchetypeButtons()
        {
            Mouse mouse = null;
            InputActionAsset uiInputActions = null;
            try
            {
                Scene scene = LoadCardHarnessScene();
                yield return null;
                Assert.That(scene.IsValid(), Is.True);

                CardDeckProfileSelector selector = Find<CardDeckProfileSelector>();
                CardDuelRunner runner = Find<CardDuelRunner>();
                Button blockButton = ReadPrivateField<Button>(selector, "_blockButton");
                Button burnButton = ReadPrivateField<Button>(selector, "_burnButton");
                Button resetButton = ReadPrivateField<Button>(selector, "_resetButton");
                Assert.That(runner.CanStartDuel, Is.False);
                Assert.That(blockButton.interactable, Is.True);
                Assert.That(burnButton.interactable, Is.True);

                mouse = InputSystem.AddDevice<Mouse>();
                mouse.MakeCurrent();
                InputSystemUIInputModule uiInputModule =
                    EventSystem.current.currentInputModule as InputSystemUIInputModule;
                Assert.That(uiInputModule, Is.Not.Null);
                uiInputActions = uiInputModule.actionsAsset;
                Assert.That(uiInputActions, Is.Not.Null);
                uiInputActions.devices = new InputDevice[] { mouse };
                InputSystem.ResetDevice(mouse);
                yield return null;

                IEnumerator click = ClickButton(mouse, blockButton);
                while (click.MoveNext())
                {
                    yield return click.Current;
                }

                Assert.That(
                    runner.SelectedDeckProfileId,
                    Is.EqualTo("deck.starter.block"));
                Assert.That(runner.CanStartDuel, Is.True);
                Assert.That(blockButton.interactable, Is.False);
                Assert.That(burnButton.interactable, Is.False);

                CardDuelRunner selectedRunner = runner;
                click = ClickButton(mouse, resetButton);
                while (click.MoveNext())
                {
                    yield return click.Current;
                }
                for (int frame = 0; frame < 30; frame++)
                {
                    runner = Find<CardDuelRunner>();
                    if (runner != null && runner != selectedRunner)
                    {
                        break;
                    }

                    yield return null;
                }

                selector = Find<CardDeckProfileSelector>();
                Assert.That(runner, Is.Not.Null);
                Assert.That(runner, Is.Not.SameAs(selectedRunner));
                Assert.That(runner.SelectedDeckProfileId, Is.Empty);
                Assert.That(runner.CanStartDuel, Is.False);
                Assert.That(
                    ReadPrivateField<Button>(selector, "_blockButton").interactable,
                    Is.True);
                Assert.That(
                    ReadPrivateField<Button>(selector, "_burnButton").interactable,
                    Is.True);
            }
            finally
            {
                if (uiInputActions != null)
                {
                    uiInputActions.devices = null;
                }
                RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator RealInput_CardUseAndAutomaticEnemyTurn_StartsNextTurn()
        {
            Keyboard keyboard = null;
            Mouse mouse = null;
            BattleModeController mode = null;
            EnemyController target = null;
            InputActionAsset modeInputActions = null;
            InputActionAsset uiInputActions = null;
            InputAction requestCardMode = null;
            int requestCardModeCount = 0;
            System.Action<InputAction.CallbackContext> recordCardModeRequest =
                context => requestCardModeCount++;
            InputAction confirmTarget = null;
            int confirmCount = 0;
            Vector2 confirmedPoint = default;
            Vector3 cameraAtConfirm = default;
            Vector3 targetAtConfirm = default;
            Vector3 targetViewportAtConfirm = default;
            System.Action<InputAction.CallbackContext> recordConfirm = context =>
            {
                confirmCount++;
                confirmedPoint = ReadPrivateField<InputAction>(
                    mode,
                    "_point").ReadValue<Vector2>();
                cameraAtConfirm = Camera.main.transform.position;
                targetAtConfirm = target.transform.position;
                targetViewportAtConfirm = Camera.main.WorldToViewportPoint(
                    targetAtConfirm);
            };
            try
            {
                yield return LoadScene();
                ActionBattleController battle = Find<ActionBattleController>();
                mode = Find<BattleModeController>();
                yield return WaitForBattleContext(battle);

                keyboard = InputSystem.AddDevice<Keyboard>();
                mouse = InputSystem.AddDevice<Mouse>();
                keyboard.MakeCurrent();
                mouse.MakeCurrent();
                modeInputActions = ReadPrivateField<InputActionAsset>(
                    mode,
                    "_inputActions");
                modeInputActions.devices = new InputDevice[] { keyboard, mouse };
                InputActionMap actionMap = ReadPrivateField<InputActionMap>(
                    mode,
                    "_actionMap");
                actionMap.Disable();
                actionMap.Enable();
                requestCardMode = ReadPrivateField<InputAction>(
                    mode,
                    "_requestCardMode");
                requestCardMode.performed += recordCardModeRequest;
                InputSystemUIInputModule uiInputModule =
                    EventSystem.current.currentInputModule
                        as InputSystemUIInputModule;
                Assert.That(uiInputModule, Is.Not.Null);
                uiInputActions = uiInputModule.actionsAsset;
                Assert.That(uiInputActions, Is.Not.Null);
                uiInputActions.devices = new InputDevice[] { keyboard, mouse };
                InputSystem.ResetDevice(keyboard);
                InputSystem.ResetDevice(mouse);
                yield return null;

                target = battle.ActiveRoom.Enemies[0];
                Time.timeScale = 0f;
                target.transform.position =
                    battle.Player.transform.position + Vector3.right;
                Physics2D.SyncTransforms();
                yield return WaitForTargetOnScreen(target);
                Assert.That(target.State.IsDead, Is.False);
                Assert.That(
                    Vector2.Distance(
                        battle.Player.transform.position,
                        target.transform.position),
                    Is.LessThan(8f));

                InputSystem.QueueStateEvent(
                    keyboard,
                    new KeyboardState(Key.Tab));
                yield return null;
                Assert.That(
                    requestCardModeCount,
                    Is.GreaterThan(0),
                    "Synthetic Tab did not perform RequestCardMode.");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.That(
                    battle.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.CardTargetSelection));
                confirmTarget = ReadPrivateField<InputAction>(
                    mode,
                    "_confirmTarget");
                confirmTarget.performed += recordConfirm;

                Vector2 targetScreen = Camera.main.WorldToScreenPoint(
                    target.transform.position);
                InputSystem.QueueDeltaStateEvent(mouse.position, targetScreen);
                yield return null;
                targetScreen = Camera.main.WorldToScreenPoint(
                    target.transform.position);
                InputSystem.QueueDeltaStateEvent(mouse.position, targetScreen);
                InputSystem.QueueStateEvent(
                    mouse,
                    new MouseState { position = targetScreen, buttons = 1 });
                yield return null;
                targetScreen = Camera.main.WorldToScreenPoint(
                    target.transform.position);
                InputSystem.QueueStateEvent(
                    mouse,
                    new MouseState { position = targetScreen });
                yield return null;

                CardDuelRunner runner = Find<CardDuelRunner>();
                for (int frame = 0; frame < 5 && runner.Session == null; frame++)
                {
                    yield return null;
                }
                Assert.That(confirmCount, Is.GreaterThan(0),
                    "Synthetic left click did not perform ConfirmTarget.");
                Assert.That(
                    runner.Session,
                    Is.Not.Null,
                    $"Enemy click did not start a duel. "
                    + $"Mode={battle.Context.CurrentBattleMode}, "
                    + $"Point={confirmedPoint}, TargetAtConfirm={targetAtConfirm}, "
                    + $"ViewportAtConfirm={targetViewportAtConfirm}, "
                    + $"CameraAtConfirm={cameraAtConfirm}, "
                    + $"Target={target.transform.position}, "
                    + $"Player={battle.Player.transform.position}, "
                    + $"Camera={Camera.main.transform.position}, "
                    + $"PixelRect={Camera.main.pixelRect}, "
                    + $"Ortho={Camera.main.orthographic}, "
                    + $"OrthoSize={Camera.main.orthographicSize}.");
                Assert.That(
                    battle.Context.SelectedCardTarget,
                    Is.SameAs(target.State));
                Assert.That(runner.Deck.Hand, Has.Count.EqualTo(5));
                Assert.That(runner.Deck.DrawPile, Has.Count.EqualTo(9));

                CardBattleHudPresenter hud = FindActiveHud();
                CardEnemyTurnPresentationCoordinator coordinator =
                    ReadPrivateField<CardEnemyTurnPresentationCoordinator>(
                        hud,
                        "enemyTurnCoordinator");
                Assert.That(
                    coordinator.Bind(
                        runner.TurnController,
                        new FixedDeltaPresentationClock(10f)),
                    Is.True);
                CardHandPresenter hand = ReadPrivateField<CardHandPresenter>(
                    hud,
                    "handPresenter");
                CardView playableCard = FindPlayableCard(hand);
                int energyBefore = runner.Deck.CurrentEnergy;
                int discardBefore = runner.Deck.DiscardPile.Count;
                int cardCost = playableCard.BoundCard.Data.Cost;

                yield return ClickButton(
                    mouse,
                    ReadPrivateField<Button>(playableCard, "playButton"));
                Assert.That(
                    runner.Deck.CurrentEnergy,
                    Is.EqualTo(energyBefore - cardCost));
                Assert.That(
                    runner.Deck.DiscardPile.Count,
                    Is.EqualTo(discardBefore + 1));

                yield return ClickButton(
                    mouse,
                    ReadPrivateField<Button>(hud, "endTurnButton"));
                Assert.That(
                    runner.TurnController.Phase,
                    Is.EqualTo(CardTurnPhase.EnemyActionPhase));

                for (int frame = 0;
                    frame < 5
                    && runner.TurnController.Phase != CardTurnPhase.PlayerCardPhase;
                    frame++)
                {
                    yield return null;
                }

                Assert.That(
                    runner.TurnController.Phase,
                    Is.EqualTo(CardTurnPhase.PlayerCardPhase));
                Assert.That(battle.Context.CardModeCompletedTurns, Is.EqualTo(1));
                Assert.That(battle.Context.IsCardTurnResolving, Is.False);
                Assert.That(runner.Deck.CurrentEnergy, Is.EqualTo(3));
                Assert.That(runner.Deck.Hand, Has.Count.EqualTo(5));
            }
            finally
            {
                if (confirmTarget != null)
                {
                    confirmTarget.performed -= recordConfirm;
                }
                if (requestCardMode != null)
                {
                    requestCardMode.performed -= recordCardModeRequest;
                }
                if (modeInputActions != null)
                {
                    modeInputActions.devices = null;
                }
                if (uiInputActions != null)
                {
                    uiInputActions.devices = null;
                }
                RemoveDevice(mouse);
                RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator AllEnemiesDie_VictoryCleansSessionAndRemainsStable()
        {
            yield return LoadScene();
            ActionBattleController battle = Find<ActionBattleController>();
            BattleModeController mode = Find<BattleModeController>();
            CardDuelRunner runner = Find<CardDuelRunner>();
            yield return WaitForBattleContext(battle);

            IReadOnlyList<EnemyController> enemies = battle.ActiveRoom.Enemies;
            for (int index = 0; index < enemies.Count; index++)
            {
                EnemyController enemy = enemies[index];
                if (enemy.State.IsDead)
                {
                    continue;
                }

                EnterCardMode(mode, enemy);
                Assert.That(runner.Session, Is.Not.Null);
                Assert.That(mode.HasActiveCardSession, Is.True);
                enemy.State.ApplyDamage(enemy.State.CurrentHealth);
                yield return null;
                yield return null;
            }

            Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.Victory));
            Assert.That(runner.Session, Is.Null);
            yield return AssertTerminalStateRemainsStable(
                battle,
                mode,
                BattleResult.Victory);
        }

        [UnityTest]
        public IEnumerator BlockProfile_EntersWithResolvedFourAttackSlots()
        {
            IEnumerator routine = AssertArchetypeSession(
                selectBurn: false,
                expectedCardId: "card.shield_bash");
            while (routine.MoveNext())
            {
                yield return routine.Current;
            }
        }

        [UnityTest]
        public IEnumerator BurnProfile_EntersWithResolvedFourAttackSlots()
        {
            IEnumerator routine = AssertArchetypeSession(
                selectBurn: true,
                expectedCardId: "card.incendiary_round");
            while (routine.MoveNext())
            {
                yield return routine.Current;
            }
        }

        [UnityTest]
        public IEnumerator FixedComparisonSeed_RepeatsOpeningDeckOrder()
        {
            List<string> firstOrder = null;
            for (int run = 0; run < 2; run++)
            {
                yield return LoadScene();
                ActionBattleController battle = Find<ActionBattleController>();
                BattleModeController mode = Find<BattleModeController>();
                CardDuelRunner runner = Find<CardDuelRunner>();
                yield return WaitForBattleContext(battle);

                runner.ConfigureComparisonSeed(true, 12345);
                EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);
                Assert.That(runner.Session, Is.Not.Null);
                List<string> currentOrder = CaptureRuntimeDeckOrder(runner.Deck);
                if (firstOrder == null)
                {
                    firstOrder = currentOrder;
                }
                else
                {
                    Assert.That(currentOrder, Is.EqualTo(firstOrder));
                }
            }
        }

        [UnityTest]
        public IEnumerator PermanentRemoval_RebuildsTheNextCardSessionWithoutRemovedCard()
        {
            yield return LoadScene();
            ActionBattleController battle = Find<ActionBattleController>();
            BattleModeController mode = Find<BattleModeController>();
            CardDuelRunner runner = Find<CardDuelRunner>();
            yield return WaitForBattleContext(battle);

            EnemyController target = battle.ActiveRoom.Enemies[0];
            EnterCardMode(mode, target);
            Assert.That(runner.Session, Is.Not.Null);

            int removalIndex = -1;
            CardData removedCandidate = null;
            for (int index = 0; index < runner.PlayerDeck.Cards.Count; index++)
            {
                CardData candidate = runner.PlayerDeck.Cards[index];
                if (candidate != null
                    && candidate.Id != BasicAttackCardCatalog.SlotCardId
                    && CountCards(runner.PlayerDeck.Cards, candidate.Id) == 1)
                {
                    removalIndex = index;
                    removedCandidate = candidate;
                    break;
                }
            }

            Assert.That(removedCandidate, Is.Not.Null);
            CardModeSession firstSession = runner.Session;
            BlockRuntime playerBlock = ReadNonPublicProperty<BlockRuntime>(
                firstSession,
                "PlayerBlockRuntime");
            BlockRuntime enemyBlock = ReadNonPublicProperty<BlockRuntime>(
                firstSession,
                "EnemyBlockRuntime");
            EnemyActionData enemyAction = target.CurrentAction != null
                ? target.CurrentAction
                : target.Data.ActionList[0];

            runner.EndDuel();
            Assert.That(
                runner.PlayerDeck.TryRemoveAt(
                    removalIndex,
                    removedCandidate,
                    out CardData removedCard,
                    out PermanentDeckRemovalFailureReason failureReason),
                Is.True,
                failureReason.ToString());
            Assert.That(removedCard, Is.SameAs(removedCandidate));

            Assert.That(
                runner.StartDuel(
                    battle.Context,
                    target.State,
                    enemyAction,
                    target.Data.CardPattern,
                    battle.WeaponInventory,
                    battle.DamageResolver,
                    ReadPrivateField<BasicAttackCardCatalog>(
                        mode,
                        "_basicAttackCardCatalog"),
                    ReadPrivateField<BasicAttackDeckResolver>(
                        mode,
                        "_basicAttackDeckResolver"),
                    playerBlock,
                    enemyBlock),
                Is.True);

            Assert.That(runner.Session, Is.Not.Null);
            Assert.That(
                CountRuntimeCards(runner.Deck, removedCandidate.Id),
                Is.Zero);
            Assert.That(
                CaptureRuntimeDeckOrder(runner.Deck),
                Has.Count.EqualTo(runner.PlayerDeck.Cards.Count));
        }

        [UnityTest]
        public IEnumerator PlayerDies_DefeatCleansSessionAndRemainsStable()
        {
            yield return LoadScene();
            ActionBattleController battle = Find<ActionBattleController>();
            BattleModeController mode = Find<BattleModeController>();
            CardDuelRunner runner = Find<CardDuelRunner>();
            yield return WaitForBattleContext(battle);

            EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);
            Assert.That(runner.Session, Is.Not.Null);
            Assert.That(mode.HasActiveCardSession, Is.True);
            battle.Context.PlayerState.ApplyDamage(
                battle.Context.PlayerState.CurrentHealth);
            yield return null;
            yield return null;

            Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.Defeat));
            Assert.That(runner.Session, Is.Null);
            yield return AssertTerminalStateRemainsStable(
                battle,
                mode,
                BattleResult.Defeat);
        }

        private static IEnumerator LoadScene(bool selectBurn = false)
        {
            Scene scene = LoadCardHarnessScene();
            yield return null;
            Assert.That(scene.IsValid(), Is.True);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Dev_CardGame"));
            CardDeckProfileSelector selector = Find<CardDeckProfileSelector>();
            Assert.That(selector, Is.Not.Null);
            if (selectBurn)
            {
                selector.SelectBurnProfile();
            }
            else
            {
                selector.SelectBlockProfile();
            }
        }

        private static IEnumerator AssertArchetypeSession(
            bool selectBurn,
            string expectedCardId)
        {
            yield return LoadScene(selectBurn);
            ActionBattleController battle = Find<ActionBattleController>();
            BattleModeController mode = Find<BattleModeController>();
            CardDuelRunner runner = Find<CardDuelRunner>();
            yield return WaitForBattleContext(battle);

            EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);
            Assert.That(runner.Session, Is.Not.Null);
            Assert.That(runner.PlayerDeck.Cards, Has.Count.EqualTo(14));
            Assert.That(CountCards(runner.PlayerDeck.Cards, expectedCardId), Is.EqualTo(1));
            Assert.That(
                CountRuntimeCards(
                    runner.Deck,
                    BasicAttackCardCatalog.SlotCardId),
                Is.Zero);
            Assert.That(
                runner.Session.EffectiveWeaponId,
                Is.EqualTo(StandardWeaponIds.GrenadeLauncher));
            Assert.That(
                CountRuntimeCards(
                    runner.Deck,
                    BasicAttackCardCatalog.GrenadeLauncherCardId),
                Is.EqualTo(4));

            CardDeckProfileSelector selector = Find<CardDeckProfileSelector>();
            CardDeckProfileData otherProfile = ReadPrivateField<CardDeckProfileData>(
                selector,
                selectBurn ? "_blockProfile" : "_burnProfile");
            Assert.That(
                runner.TrySelectStarterDeckProfile(
                    otherProfile,
                    out string selectionError),
                Is.False);
            Assert.That(selectionError, Does.Contain("active card session"));
        }

        private static Scene LoadCardHarnessScene()
        {
            return EditorSceneManager.LoadSceneInPlayMode(
                ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
        }

        private static void RemoveStaleRewardCoordinator(
            Scene loadedScene,
            LoadSceneMode _)
        {
            if (loadedScene.path != ScenePath)
            {
                return;
            }

            // Dev_CardGame remains a focused card-combat harness. Game.unity owns
            // final reward wiring, so stale coordinators must not start in this fixture.
            var rewardFlows = new List<RewardFlowController>();
            GameObject[] roots = loadedScene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                rewardFlows.AddRange(
                    roots[rootIndex]
                        .GetComponentsInChildren<RewardFlowController>(true));
            }

            Assert.That(
                rewardFlows.Count,
                Is.EqualTo(1),
                "Dev_CardGame must contain exactly one stale reward coordinator.");
            for (int index = 0; index < rewardFlows.Count; index++)
            {
                Object.DestroyImmediate(rewardFlows[index]);
            }
        }

        private static int CountCards(
            IReadOnlyList<CardData> cards,
            string id)
        {
            int count = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null && cards[i].Id == id)
                {
                    count++;
                }
            }

            return count;
        }

        private static int CountRuntimeCards(DeckRuntime deck, string id)
        {
            return CountRuntimeCards(deck.DrawPile, id)
                + CountRuntimeCards(deck.Hand, id)
                + CountRuntimeCards(deck.DiscardPile, id)
                + CountRuntimeCards(deck.ExhaustPile, id);
        }

        private static int CountRuntimeCards(
            IReadOnlyList<CardRuntime> cards,
            string id)
        {
            int count = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].Data.Id == id)
                {
                    count++;
                }
            }

            return count;
        }

        private static List<string> CaptureRuntimeDeckOrder(DeckRuntime deck)
        {
            var order = new List<string>();
            AppendCardIds(deck.Hand, order);
            AppendCardIds(deck.DrawPile, order);
            AppendCardIds(deck.DiscardPile, order);
            return order;
        }

        private static void AppendCardIds(
            IReadOnlyList<CardRuntime> cards,
            List<string> destination)
        {
            for (int index = 0; index < cards.Count; index++)
            {
                destination.Add(cards[index].Data.Id);
            }
        }

        private static IEnumerator WaitForBattleContext(
            ActionBattleController battle)
        {
            Room room = FindRoom2();
            Assert.That(room, Is.Not.Null, "Dev_CardGame has no Room2.");
            BoxCollider2D roomTrigger = room.GetComponent<BoxCollider2D>();
            Assert.That(roomTrigger, Is.Not.Null, "Room2 has no trigger collider.");

            Vector3 outside = roomTrigger.bounds.center
                + Vector3.right * (roomTrigger.bounds.extents.x + 2f);
            battle.Player.transform.position = outside;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            battle.Player.transform.position = roomTrigger.bounds.center;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();

            for (int frame = 0; frame < 120 && battle.Context == null; frame++)
            {
                yield return null;
            }

            Assert.That(battle.Context, Is.Not.Null);
            Assert.That(battle.ActiveRoom, Is.Not.Null);
        }

        private static IEnumerator WaitForTargetOnScreen(EnemyController target)
        {
            Camera camera = Camera.main;
            Assert.That(camera, Is.Not.Null);
            int consecutiveVisibleFrames = 0;
            for (int frame = 0; frame < 240; frame++)
            {
                Vector3 viewport = camera.WorldToViewportPoint(
                    target.transform.position);
                if (viewport.z > 0f
                    && viewport.x >= 0.1f
                    && viewport.x <= 0.9f
                    && viewport.y >= 0.1f
                    && viewport.y <= 0.9f)
                {
                    consecutiveVisibleFrames++;
                    if (consecutiveVisibleFrames >= 15)
                    {
                        yield break;
                    }
                }
                else
                {
                    consecutiveVisibleFrames = 0;
                }

                yield return null;
            }

            Assert.Fail("Camera did not frame the selected enemy.");
        }

        private static CardBattleHudPresenter FindActiveHud()
        {
            GameObject panel = GameObject.Find("M3CardBattlePanel");
            Assert.That(panel, Is.Not.Null);
            CardBattleHudPresenter hud = panel.GetComponent<CardBattleHudPresenter>();
            Assert.That(hud, Is.Not.Null);
            return hud;
        }

        private static T Find<T>() where T : Component
        {
            T component = Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
            Assert.That(component, Is.Not.Null, typeof(T).Name + " is missing.");
            return component;
        }

        private static Room FindRoom2()
        {
            Room[] rooms = Object.FindObjectsByType<Room>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            foreach (Room room in rooms)
            {
                if (room.name == "Room2")
                {
                    return room;
                }
            }

            return null;
        }

        private static CardView FindPlayableCard(CardHandPresenter hand)
        {
            for (int index = 0; index < hand.VisibleCardCount; index++)
            {
                CardView view = hand.GetVisibleCardView(index);
                Button button = ReadPrivateField<Button>(view, "playButton");
                if (view.BoundCard != null && button.interactable)
                {
                    return view;
                }
            }

            Assert.Fail("The opening hand has no interactable card.");
            return null;
        }

        private static IEnumerator ClickButton(Mouse mouse, Button button)
        {
            Assert.That(button.interactable, Is.True);
            RectTransform rect = button.transform as RectTransform;
            Canvas canvas = button.GetComponentInParent<Canvas>();
            Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
            Canvas.ForceUpdateCanvases();
            Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(
                eventCamera,
                rect.TransformPoint(rect.rect.center));
            InputSystemUIInputModule inputModule =
                EventSystem.current.currentInputModule as InputSystemUIInputModule;
            Assert.That(inputModule, Is.Not.Null);

            InputSystem.QueueDeltaStateEvent(mouse.position, screenPosition);
            yield return null;
            InputSystem.QueueStateEvent(
                mouse,
                new MouseState { position = screenPosition, buttons = 1 });
            yield return null;
            InputSystem.QueueStateEvent(
                mouse,
                new MouseState { position = screenPosition });
            yield return null;
        }

        private static IEnumerator AssertTerminalStateRemainsStable(
            ActionBattleController battle,
            BattleModeController mode,
            BattleResult expectedResult)
        {
            yield return null;
            for (int frame = 0; frame < 10; frame++)
            {
                yield return null;
                Assert.That(battle.Context.BattleResult, Is.EqualTo(expectedResult));
                Assert.That(
                    battle.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.BattleResolving));
                Assert.That(battle.IsTerminalSimulationLatched, Is.True);
                Assert.That(mode.HasActiveCardSession, Is.False);
                Assert.That(mode.SuppressionLeaseCount, Is.Zero);
                Assert.That(battle.Context.SelectedCardTarget, Is.Null);
                Assert.That(battle.Context.IsCardDuelActive, Is.False);
                Assert.That(battle.Context.IsCardTurnResolving, Is.False);
            }
        }

        private static void EnterCardMode(
            BattleModeController mode,
            EnemyController target)
        {
            MethodInfo method = typeof(BattleModeController).GetMethod(
                "EnterCardMode",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(mode, new object[] { target });
        }

        private static T ReadPrivateField<T>(object owner, string fieldName)
            where T : class
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName + " is missing.");
            return field.GetValue(owner) as T;
        }

        private static T ReadNonPublicProperty<T>(object owner, string propertyName)
            where T : class
        {
            PropertyInfo property = owner.GetType().GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(property, Is.Not.Null, propertyName + " is missing.");
            return property.GetValue(owner) as T;
        }

        private static void RemoveDevice(InputDevice device)
        {
            if (device != null && device.added)
            {
                InputSystem.RemoveDevice(device);
            }
        }

        private sealed class FixedDeltaPresentationClock : ICardPresentationClock
        {
            public FixedDeltaPresentationClock(float deltaTime)
            {
                DeltaTime = deltaTime;
            }

            public float DeltaTime { get; }
        }
    }
}
#endif
