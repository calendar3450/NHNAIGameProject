using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.Development;
using Game.Enemies;
using Game.GameFlow;
using Game.Rewards;
using Game.UI;
using Game.UI.Cards;
using Game.UI.Cards.Demo;
using Game.UI.Rewards;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class M3IntegrationScenePlayModeTests
    {
        private InputSettings.BackgroundBehavior previousBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode
            previousEditorInputBehavior;
        private bool hasBackgroundBehaviorSnapshot;

        [UnitySetUp]
        public IEnumerator EnableDeterministicBackgroundInput()
        {
            // MCP-driven Test Runner executions do not guarantee Game View focus.
            // Keep real InputAction and UI pointer paths active for this fixture,
            // then restore the project-wide setting in UnityTearDown.
            previousBackgroundBehavior =
                InputSystem.settings.backgroundBehavior;
            previousEditorInputBehavior =
                InputSystem.settings.editorInputBehaviorInPlayMode;
            hasBackgroundBehaviorSnapshot = true;
            InputSystem.settings.backgroundBehavior =
                InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode
                    .AllDeviceInputAlwaysGoesToGameView;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator RestoreGlobalTimeScale()
        {
            // Victory intentionally freezes the reward flow. Keep that assertion local
            // to this fixture so later PlayMode physics tests still receive fixed ticks.
            Time.timeScale = 1f;
            if (hasBackgroundBehaviorSnapshot)
            {
                InputSystem.settings.backgroundBehavior =
                    previousBackgroundBehavior;
                InputSystem.settings.editorInputBehaviorInPlayMode =
                    previousEditorInputBehavior;
                hasBackgroundBehaviorSnapshot = false;
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator IntegrationScene_PixelArtVisualsRenderInsteadOfPlaceholders()
        {
            yield return LoadIntegrationScene();

            Assert.That(
                Object.FindFirstObjectByType<Tilemap>(
                    FindObjectsInactive.Include),
                Is.Not.Null);
            Assert.That(
                Object.FindFirstObjectByType<SoldierAimVisual>(
                    FindObjectsInactive.Include),
                Is.Not.Null);
            // Enemies are spawn-only, so their pixel-art visuals ship on the spawn
            // prefabs instead of scene instances at load time.
            EnemySpawnPoint[] spawnPoints =
                Object.FindObjectsByType<EnemySpawnPoint>(
                    FindObjectsInactive.Include);
            Assert.That(spawnPoints, Has.Length.EqualTo(8));
            Assert.That(CountSpawnVisual<GolemTurretVisual>(spawnPoints), Is.EqualTo(2));
            Assert.That(CountSpawnVisual<WatcherCoreVisual>(spawnPoints), Is.EqualTo(1));
            Assert.That(CountSpawnVisual<BossIdolVisual>(spawnPoints), Is.EqualTo(1));

            SpriteRenderer[] placeholders =
                Object.FindObjectsByType<SpriteRenderer>(
                    FindObjectsInactive.Include);
            for (int index = 0; index < placeholders.Length; index++)
            {
                SpriteRenderer placeholder = placeholders[index];
                Transform owner = placeholder.transform.parent;
                bool isCombatantPlaceholder =
                    placeholder.name == "View"
                    && owner != null
                    && (owner.GetComponent<PlayerActionController>() != null
                        || owner.GetComponent<EnemyController>() != null);
                if (isCombatantPlaceholder)
                {
                    Assert.That(
                        placeholder.enabled,
                        Is.False,
                        owner.name
                        + " still renders its placeholder View.");
                }
            }
        }

        [UnityTest]
        public IEnumerator IntegrationScene_DoorSlideDistanceUsesWorldUnits()
        {
            yield return LoadIntegrationScene();

            DoorCloseVisual closeVisual =
                Object.FindFirstObjectByType<DoorCloseVisual>(
                    FindObjectsInactive.Include);
            Assert.That(closeVisual, Is.Not.Null);
            Transform visual = ReadPrivateField<Transform>(
                closeVisual,
                "_visual");
            Assert.That(visual, Is.Not.Null);

            closeVisual.gameObject.SetActive(true);
            float worldOffset = visual.position.y - closeVisual.transform.position.y;
            Assert.That(
                worldOffset,
                Is.EqualTo(6f).Within(0.01f),
                "Door opening offset must remain six world units under a scaled parent.");
        }

        [UnityTest]
        public IEnumerator SelectedTargetDeath_TransitionsToSurvivorThenVictory()
        {
            yield return LoadIntegrationScene();

            ActionBattleController battle =
                Object.FindFirstObjectByType<ActionBattleController>(
                    FindObjectsInactive.Include);
            BattleModeController mode =
                Object.FindFirstObjectByType<BattleModeController>(
                    FindObjectsInactive.Include);
            Assert.That(battle, Is.Not.Null, "Dev_Integration has no ActionBattleController.");
            Assert.That(mode, Is.Not.Null, "Dev_Integration has no BattleModeController.");
            Assert.That(
                Object.FindFirstObjectByType<CardBattleHudPresenter>(
                    FindObjectsInactive.Include),
                Is.Not.Null);

            yield return WaitForBattleContext(battle);
            IReadOnlyList<EnemyController> enemies = battle.ActiveRoom.Enemies;
            Assert.That(enemies.Count, Is.EqualTo(3));
            Assert.That(battle.Context.EnemyStates.Count, Is.EqualTo(enemies.Count));
            Assert.That(battle.Context.HasCardModeCooldownBypass, Is.True);

            EnterCardMode(mode, enemies[0]);
            Assert.That(battle.Context.HasCardModeCooldownBypass, Is.False);
            Assert.That(mode.HasActiveCardSession, Is.True);
            AssertVisibleCardHudIsBound();
            Assert.That(
                mode.SuppressionLeaseCount,
                Is.EqualTo(battle.Context.EnemyStates.Count - 1));

            enemies[0].State.ApplyDamage(enemies[0].State.CurrentHealth);
            yield return null;

            Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.None));
            Assert.That(
                battle.Context.CurrentBattleMode,
                Is.EqualTo(BattleMode.ActionMode));
            Assert.That(
                battle.Context.ActionModeElapsedTime,
                Is.LessThan(0.2f),
                "The death return should reset the clock before the next action tick.");
            Assert.That(battle.Context.HasCardModeCooldownBypass, Is.True);
            Assert.That(mode.HasActiveCardSession, Is.False);
            Assert.That(mode.SuppressionLeaseCount, Is.Zero);

            Assert.That(CountLivingEnemies(enemies), Is.EqualTo(2));
            for (int index = 0; index < enemies.Count; index++)
            {
                EnemyController survivor = enemies[index];
                if (survivor.State.IsDead)
                {
                    continue;
                }

                EnterCardMode(mode, survivor);
                Assert.That(
                    battle.Context.HasCardModeCooldownBypass,
                    Is.False);
                Assert.That(
                    mode.SuppressionLeaseCount,
                    Is.EqualTo(CountLivingEnemies(enemies) - 1));
                survivor.State.ApplyDamage(survivor.State.CurrentHealth);
                yield return null;
                yield return null;

                if (CountLivingEnemies(enemies) > 0)
                {
                    Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.None));
                    Assert.That(
                        battle.Context.CurrentBattleMode,
                        Is.EqualTo(BattleMode.ActionMode));
                    Assert.That(
                        battle.Context.HasCardModeCooldownBypass,
                        Is.True);
                }
            }

            Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.Victory));
            Assert.That(battle.Context.HasCardModeCooldownBypass, Is.False);
            Assert.That(
                battle.Context.CurrentBattleMode,
                Is.EqualTo(BattleMode.BattleResolving));
            Assert.That(battle.IsTerminalSimulationLatched, Is.True);
            Assert.That(mode.HasActiveCardSession, Is.False);
            Assert.That(mode.SuppressionLeaseCount, Is.Zero);
            yield return AssertTerminalStateRemainsStable(
                battle,
                mode,
                BattleResult.Victory);
        }

        [UnityTest]
        public IEnumerator CardModeEntry_UsesCurrentActionWhenItDiffersFromDataDefault()
        {
            yield return LoadIntegrationScene();
            ActionBattleController battle = FindBattle();
            BattleModeController mode = FindMode();
            yield return WaitForBattleContext(battle);

            IReadOnlyList<EnemyController> enemies = battle.ActiveRoom.Enemies;
            Assert.That(enemies, Is.Not.Empty);
            EnemyController target = enemies[0];
            Assert.That(target, Is.Not.Null);
            Assert.That(target.CurrentAction, Is.Not.Null);

            EnemyActionData currentAction = target.CurrentAction;
            EnemyActionData replacementDefault = null;
            for (int index = 1; index < enemies.Count; index++)
            {
                EnemyController candidate = enemies[index];
                if (candidate != null
                    && candidate.CurrentAction != null
                    && !ReferenceEquals(candidate.CurrentAction, currentAction))
                {
                    replacementDefault = candidate.CurrentAction;
                    break;
                }
            }

            if (replacementDefault == null)
            {
                EnemyActionData[] loadedActions =
                    Resources.FindObjectsOfTypeAll<EnemyActionData>();
                for (int index = 0; index < loadedActions.Length; index++)
                {
                    if (loadedActions[index] != null
                        && !ReferenceEquals(loadedActions[index], currentAction))
                    {
                        replacementDefault = loadedActions[index];
                        break;
                    }
                }
            }

            Assert.That(
                replacementDefault,
                Is.Not.Null,
                "The multi-action enemy needs a distinct non-current action.");

            // Establish the same selection boundary as a cycled enemy without
            // waiting on frame timing or invoking EnemyController internals.
            EnemyActionData[] originalActions = target.Data.ActionList;
            target.Data.ActionList = new[] { replacementDefault };
            try
            {
                Assert.That(
                    target.CurrentAction,
                    Is.SameAs(currentAction));
                Assert.That(
                    target.CurrentAction,
                    Is.Not.SameAs(target.Data.ActionList[0]));

                EnterCardMode(mode, target);
                CardModeSession session = GetCardSession(mode);

                Assert.That(session, Is.Not.Null);
                Assert.That(
                    session.CardTurnController.CurrentIntent,
                    Is.SameAs(currentAction),
                    "Card entry must preserve the target's active action instead of resetting to ActionList[0].");
                Assert.That(
                    session.CardTurnController.CurrentIntent.Id,
                    Is.EqualTo(target.State.CurrentActionId));
            }
            finally
            {
                target.Data.ActionList = originalActions;
            }
        }

        [UnityTest]
        public IEnumerator PlayerDeath_CleansCardSessionAndRemainsTerminal()
        {
            yield return LoadIntegrationScene();

            ActionBattleController battle =
                Object.FindFirstObjectByType<ActionBattleController>(
                    FindObjectsInactive.Include);
            BattleModeController mode =
                Object.FindFirstObjectByType<BattleModeController>(
                    FindObjectsInactive.Include);
            Assert.That(mode, Is.Not.Null, "Dev_Integration has no BattleModeController.");
            yield return WaitForBattleContext(battle);
            EnemyController target = battle.ActiveRoom.Enemies[0];
            Assert.That(target, Is.Not.Null, "Dev_Integration has no active enemy.");

            EnterCardMode(mode, target);
            battle.Context.PlayerState.ApplyDamage(
                battle.Context.PlayerState.CurrentHealth);
            yield return null;
            yield return null;

            Assert.That(battle.Context.BattleResult, Is.EqualTo(BattleResult.Defeat));
            Assert.That(
                battle.Context.CurrentBattleMode,
                Is.EqualTo(BattleMode.BattleResolving));
            Assert.That(battle.IsTerminalSimulationLatched, Is.True);
            Assert.That(mode.HasActiveCardSession, Is.False);
            Assert.That(mode.SuppressionLeaseCount, Is.Zero);
            yield return AssertTerminalStateRemainsStable(
                battle,
                mode,
                BattleResult.Defeat);
        }

        [UnityTest]
        public IEnumerator DevActionEnemy_PistolSessionResolvesAllSlots()
        {
            yield return LoadScene("Dev_ActionEnemy");
            ActionBattleController battle = FindBattle();
            BattleModeController mode = FindMode();
            yield return WaitForBattleContext(battle);

            EnemyController target = battle.ActiveRoom.Enemies[0];
            EnterCardMode(mode, target);

            CardModeSession session = GetCardSession(mode);
            Assert.That(session, Is.Not.Null);
            Assert.That(
                session.EffectiveWeaponId,
                Is.EqualTo(Game.Weapons.StandardWeaponIds.Pistol));
            int pistolCount =
                CountRuntimeCards(
                    session.DeckRuntime.Hand,
                    BasicAttackCardCatalog.PistolCardId)
                + CountRuntimeCards(
                    session.DeckRuntime.DrawPile,
                    BasicAttackCardCatalog.PistolCardId)
                + CountRuntimeCards(
                    session.DeckRuntime.DiscardPile,
                    BasicAttackCardCatalog.PistolCardId)
                + CountRuntimeCards(
                    session.DeckRuntime.ExhaustPile,
                    BasicAttackCardCatalog.PistolCardId);
            Assert.That(pistolCount, Is.EqualTo(4));
            Assert.That(
                CountRuntimeCards(
                    session.DeckRuntime.Hand,
                    BasicAttackCardCatalog.SlotCardId)
                + CountRuntimeCards(
                    session.DeckRuntime.DrawPile,
                    BasicAttackCardCatalog.SlotCardId)
                + CountRuntimeCards(
                    session.DeckRuntime.DiscardPile,
                    BasicAttackCardCatalog.SlotCardId)
                + CountRuntimeCards(
                    session.DeckRuntime.ExhaustPile,
                    BasicAttackCardCatalog.SlotCardId),
                Is.Zero);
        }

        [UnityTest]
        public IEnumerator DevActionEnemy_OpenRoomDoorwayHasNoSolidCollider()
        {
            yield return LoadScene("Dev_ActionEnemy");
            yield return new WaitForFixedUpdate();

            Collider2D[] overlaps = Physics2D.OverlapBoxAll(
                new Vector2(21f, 0f),
                new Vector2(0.5f, 3.5f),
                0f);
            var blockingNames = new List<string>();
            for (int index = 0; index < overlaps.Length; index++)
            {
                Collider2D overlap = overlaps[index];
                if (overlap != null && !overlap.isTrigger)
                {
                    blockingNames.Add(overlap.name);
                }
            }

            Assert.That(
                blockingNames,
                Is.Empty,
                "The open Room1-to-Room2 doorway is blocked by: "
                + string.Join(", ", blockingNames));
        }

        [UnityTest]
        public IEnumerator DebugWeaponHotkeys_EquipAuthorityAndLockDuringCardSession()
        {
            Keyboard keyboard = null;
            try
            {
                yield return LoadIntegrationScene();
                ActionBattleController battle = FindBattle();
                BattleModeController mode = FindMode();
                yield return WaitForBattleContext(battle);

                keyboard = InputSystem.AddDevice<Keyboard>();
                keyboard.MakeCurrent();
                yield return null;
                InputSystem.QueueStateEvent(
                    keyboard,
                    new KeyboardState(Key.Digit2));
                yield return null;
                Assert.That(
                    battle.WeaponInventory.EquippedWeaponId,
                    Is.EqualTo(Game.Weapons.StandardWeaponIds.Rifle),
                    "Digit2 must equip rifle before the card session starts.");
                Assert.That(
                    battle.WeaponInventory.IsRegistered(
                        Game.Weapons.StandardWeaponIds.Rifle),
                    Is.True);

                EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);
                Assert.That(mode.HasActiveCardSession, Is.True);
                CardModeSession session = GetCardSession(mode);
                Assert.That(
                    session.EffectiveWeaponId,
                    Is.EqualTo(Game.Weapons.StandardWeaponIds.Rifle),
                    "The next card session must snapshot the rifle authority.");
                Assert.That(
                    CountSessionCards(
                        session,
                        BasicAttackCardCatalog.RifleCardId),
                    Is.EqualTo(4));

                InputSystem.QueueStateEvent(
                    keyboard,
                    new KeyboardState(Key.Digit3));
                yield return null;
                Assert.That(
                    battle.WeaponInventory.EquippedWeaponId,
                    Is.EqualTo(Game.Weapons.StandardWeaponIds.Rifle),
                    "A running card session must keep its entry weapon snapshot authoritative.");
            }
            finally
            {
                if (keyboard != null && keyboard.added)
                {
                    InputSystem.RemoveDevice(keyboard);
                }
            }
        }

        [UnityTest]
        public IEnumerator DebugWeaponHotkey_FlamethrowerResolvesNextCardSession()
        {
            Keyboard keyboard = null;
            try
            {
                yield return LoadIntegrationScene();
                ActionBattleController battle = FindBattle();
                BattleModeController mode = FindMode();
                yield return WaitForBattleContext(battle);

                keyboard = InputSystem.AddDevice<Keyboard>();
                keyboard.MakeCurrent();
                yield return null;
                InputSystem.QueueStateEvent(
                    keyboard,
                    new KeyboardState(Key.Digit3));
                yield return null;
                Assert.That(
                    battle.WeaponInventory.EquippedWeaponId,
                    Is.EqualTo(Game.Weapons.StandardWeaponIds.Flamethrower));
                Assert.That(
                    battle.WeaponInventory.IsRegistered(
                        Game.Weapons.StandardWeaponIds.Flamethrower),
                    Is.True);

                EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);
                CardModeSession session = GetCardSession(mode);
                Assert.That(
                    session.EffectiveWeaponId,
                    Is.EqualTo(Game.Weapons.StandardWeaponIds.Flamethrower));
                Assert.That(
                    CountSessionCards(
                        session,
                        BasicAttackCardCatalog.FlamethrowerCardId),
                    Is.EqualTo(4));
            }
            finally
            {
                if (keyboard != null && keyboard.added)
                {
                    InputSystem.RemoveDevice(keyboard);
                }
            }
        }

        [UnityTest]
        public IEnumerator DebugWeaponHotkey_PistolRestoresAuthority()
        {
            Keyboard keyboard = null;
            try
            {
                yield return LoadIntegrationScene();
                ActionBattleController battle = FindBattle();
                yield return WaitForBattleContext(battle);

                keyboard = InputSystem.AddDevice<Keyboard>();
                keyboard.MakeCurrent();
                yield return null;
                InputSystem.QueueStateEvent(
                    keyboard,
                    new KeyboardState(Key.Digit2));
                yield return null;
                Assert.That(
                    battle.WeaponInventory.EquippedWeaponId,
                    Is.EqualTo(Game.Weapons.StandardWeaponIds.Rifle));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(
                    keyboard,
                    new KeyboardState(Key.Digit1));
                yield return null;
                Assert.That(
                    battle.WeaponInventory.EquippedWeaponId,
                    Is.EqualTo(Game.Weapons.StandardWeaponIds.Pistol));
            }
            finally
            {
                if (keyboard != null && keyboard.added)
                {
                    InputSystem.RemoveDevice(keyboard);
                }
            }
        }

        [UnityTest]
        public IEnumerator KeyboardAndMouse_StartTenCardIntegrationSession()
        {
            Keyboard keyboard = null;
            Mouse mouse = null;
            InputActionAsset modeInputActions = null;
            InputActionAsset uiInputActions = null;
            ReadOnlyArray<InputDevice>? previousModeDevices = null;
            ReadOnlyArray<InputDevice>? previousUiDevices = null;
            try
            {
                yield return LoadIntegrationScene();

                ActionBattleController battle = FindBattle();
                BattleModeController mode = FindMode();
                yield return WaitForBattleContext(battle);
                // Add synthetic devices only after the scene input maps and UI module
                // have completed their enable cycle so bindings resolve deterministically.
                keyboard = InputSystem.AddDevice<Keyboard>();
                mouse = InputSystem.AddDevice<Mouse>();
                keyboard.MakeCurrent();
                mouse.MakeCurrent();
                modeInputActions =
                    ReadPrivateField<InputActionAsset>(mode, "_inputActions");
                previousModeDevices = modeInputActions.devices;
                modeInputActions.devices = new InputDevice[] { keyboard, mouse };
                InputSystemUIInputModule uiInputModule =
                    EventSystem.current.currentInputModule
                        as InputSystemUIInputModule;
                Assert.That(uiInputModule, Is.Not.Null);
                uiInputActions = uiInputModule.actionsAsset;
                previousUiDevices = uiInputActions.devices;
                uiInputActions.devices = new InputDevice[] { keyboard, mouse };
                yield return null;
                EnemyController target = battle.ActiveRoom.Enemies[0];
                Assert.That(target, Is.Not.Null, "Room2 has no active enemy.");

                // Keep the selected Room2 target inside the controller's configured
                // search radius so the public input path, rather than reflection, opens it.
                target.transform.position =
                    battle.Player.transform.position + Vector3.right;
                Physics2D.SyncTransforms();
                yield return null;
                Assert.That(
                    battle.Context.ActionModeElapsedTime,
                    Is.LessThan(20f));
                Assert.That(
                    battle.Context.HasCardModeCooldownBypass,
                    Is.True);
                InputSystem.ResetDevice(keyboard);
                yield return null;
                Assert.That(
                    ReadPrivateField<InputActionMap>(mode, "_actionMap").enabled,
                    Is.True);
                Assert.That(
                    ReadPrivateField<InputAction>(mode, "_requestCardMode").enabled,
                    Is.True);

                Assert.That(
                    InvokePrivate<int>(mode, "CollectCandidates"),
                    Is.GreaterThan(0));
                InputState.Change(
                    keyboard,
                    new KeyboardState(Key.Tab));
                Assert.That(
                    ReadPrivateField<InputAction>(
                        mode,
                        "_requestCardMode").WasPressedThisFrame(),
                    Is.True);
                InvokePrivateNoArgs(mode, "Update");
                InputState.Change(keyboard, new KeyboardState());
                yield return null;
                Assert.That(
                    battle.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.CardTargetSelection));

                Vector2 targetScreen = Camera.main.WorldToScreenPoint(
                    target.transform.position);
                InputSystem.QueueStateEvent(
                    mouse,
                    new MouseState
                    {
                        position = targetScreen,
                        buttons = 1
                    });
                yield return null;
                InputSystem.QueueStateEvent(
                    mouse,
                    new MouseState { position = targetScreen });
                yield return null;

                CardModeSession session = GetCardSession(mode);
                for (int frame = 0; frame < 5 && session == null; frame++)
                {
                    yield return null;
                    session = GetCardSession(mode);
                }
                Assert.That(session, Is.Not.Null, "Mouse target click did not start card mode.");
                Assert.That(
                    battle.Context.HasCardModeCooldownBypass,
                    Is.False);
                Assert.That(Time.timeScale, Is.Zero);
                Assert.That(session.DeckRuntime.Hand.Count, Is.EqualTo(5));
                Assert.That(session.DeckRuntime.DrawPile.Count, Is.EqualTo(5));
                Assert.That(
                    battle.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.CardMode));
                Assert.That(battle.Context.IsCardDuelActive, Is.True);
                Assert.That(battle.Context.IsCardTurnResolving, Is.False);
                Assert.That(
                    session.CardTurnController.Phase,
                    Is.EqualTo(CardTurnPhase.PlayerCardPhase));
            }
            finally
            {
                if (modeInputActions != null)
                {
                    modeInputActions.devices = previousModeDevices;
                }

                if (uiInputActions != null)
                {
                    uiInputActions.devices = previousUiDevices;
                }

                RemoveDevice(mouse);
                RemoveDevice(keyboard);
                Time.timeScale = 1f;
            }
        }

        [UnityTest]
        public IEnumerator CardSessionStartFailure_RollsBackAtomically()
        {
            yield return LoadIntegrationScene();
            ActionBattleController battle = FindBattle();
            BattleModeController mode = FindMode();
            yield return WaitForBattleContext(battle);
            EnemyController target = battle.ActiveRoom.Enemies[0];
            CardDuelRunner runner = ReadPrivateField<CardDuelRunner>(mode, "_cardDuel");
            SetPrivateField(mode, "_cameraController", null);

            battle.Context.CardModeCompletedTurns = 2;
            SetInternalProperty(
                battle.Context,
                "IsCardTurnResolving",
                true);
            battle.Context.ActionModeElapsedTime = 23f;
            Assert.That(battle.Context.HasCardModeCooldownBypass, Is.True);
            LogAssert.Expect(
                LogType.Exception,
                new System.Text.RegularExpressions.Regex(
                    "NullReferenceException"));

            EnterCardMode(mode, target);

            Assert.That(battle.Context.CurrentBattleMode, Is.EqualTo(BattleMode.ActionMode));
            Assert.That(battle.Context.SelectedCardTarget, Is.Null);
            Assert.That(battle.Context.IsCardDuelActive, Is.False);
            Assert.That(battle.Context.IsCardTurnResolving, Is.True);
            Assert.That(battle.Context.CardModeCompletedTurns, Is.EqualTo(2));
            Assert.That(battle.Context.ActionModeElapsedTime, Is.EqualTo(23f));
            Assert.That(battle.Context.HasCardModeCooldownBypass, Is.True);
            Assert.That(mode.HasActiveCardSession, Is.False);
            Assert.That(mode.SuppressionLeaseCount, Is.Zero);
            Assert.That(runner.Session, Is.Null);
            Assert.That(battle.Context.FrozenNonSelectedEnemies.Count, Is.Zero);
            Assert.That(battle.Player.SuppressCombatInput, Is.False);
            Assert.That(
                ReadPrivateField<InputActionMap>(mode, "_actionMap").enabled,
                Is.True);
            Assert.That(
                ReadPrivateField<InputActionMap>(mode, "_cardMap").enabled,
                Is.False);
            Assert.That(
                ReadPrivateField<GameObject>(mode, "_cardModePanel").activeSelf,
                Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator TargetSelectionCancel_PreservesRoomEntryBypass()
        {
            yield return LoadIntegrationScene();
            ActionBattleController battle = FindBattle();
            BattleModeController mode = FindMode();
            yield return WaitForBattleContext(battle);

            Assert.That(battle.Context.HasCardModeCooldownBypass, Is.True);
            InvokePrivateNoArgs(mode, "BeginTargetSelection");
            Assert.That(
                battle.Context.CurrentBattleMode,
                Is.EqualTo(BattleMode.CardTargetSelection));

            InvokePrivateNoArgs(mode, "CancelTargetSelection");

            Assert.That(
                battle.Context.CurrentBattleMode,
                Is.EqualTo(BattleMode.ActionMode));
            Assert.That(battle.Context.HasCardModeCooldownBypass, Is.True);
        }

        [UnityTest]
        public IEnumerator MissingCardPattern_PreflightReturnsToActionWithoutCost()
        {
            yield return LoadIntegrationScene();
            ActionBattleController battle = FindBattle();
            BattleModeController mode = FindMode();
            yield return WaitForBattleContext(battle);
            EnemyController target = battle.ActiveRoom.Enemies[0];
            EnemyCardPatternData originalPattern = target.Data.CardPattern;

            try
            {
                target.Data.CardPattern = null;
                LogAssert.Expect(
                    LogType.Error,
                    new System.Text.RegularExpressions.Regex(
                        "Card pattern preflight failed.*no card pattern is assigned"));

                EnterCardMode(mode, target);

                Assert.That(
                    battle.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.ActionMode));
                Assert.That(battle.Context.SelectedCardTarget, Is.Null);
                Assert.That(battle.Context.IsCardDuelActive, Is.False);
                Assert.That(battle.Context.HasCardModeCooldownBypass, Is.True);
                Assert.That(mode.HasActiveCardSession, Is.False);
                Assert.That(mode.SuppressionLeaseCount, Is.Zero);
                Assert.That(battle.Player.SuppressCombatInput, Is.False);
            }
            finally
            {
                target.Data.CardPattern = originalPattern;
            }
        }

        [UnityTest]
        public IEnumerator CardModeUi_IsInteractiveBeforeFirstCardAndRestoresActionHud()
        {
            Mouse mouse = null;
            try
            {
            yield return LoadIntegrationScene();
            // Add the synthetic device after scene input modules finish enabling;
            // otherwise their bindings can remain paired to the pre-load device set.
            mouse = InputSystem.AddDevice<Mouse>();
            mouse.MakeCurrent();
            yield return null;
            ActionBattleController battle = FindBattle();
            BattleModeController mode = FindMode();
            yield return WaitForBattleContext(battle);

            ActionHudPresenter actionHud =
                ReadPrivateField<ActionHudPresenter>(mode, "_actionHud");
            Component healthText =
                ReadPrivateField<Component>(actionHud, "_healthText");
            Component ammoText =
                ReadPrivateField<Component>(actionHud, "_ammoText");
            Assert.That(healthText.gameObject.activeSelf, Is.True);
            Assert.That(ammoText.gameObject.activeSelf, Is.True);

            EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);
            // Let the newly enabled card panel register its Graphics with the
            // GraphicRaycaster before the first real pointer click.
            yield return null;
            Assert.That(healthText.gameObject.activeSelf, Is.False);
            Assert.That(ammoText.gameObject.activeSelf, Is.False);

            CardBattleHudPresenter hud = FindCardHud();
            CardPilePresenter drawPile =
                ReadPrivateField<CardPilePresenter>(hud, "drawPilePresenter");
            CardPilePresenter discardPile =
                ReadPrivateField<CardPilePresenter>(hud, "discardPilePresenter");
            Button drawButton =
                ReadPrivateField<Button>(drawPile, "openButton");
            Button discardButton =
                ReadPrivateField<Button>(discardPile, "openButton");
            Assert.That(drawButton.interactable, Is.True);
            Assert.That(discardButton.interactable, Is.True);
            Image discardImage =
                ReadPrivateField<Image>(discardPile, "pileImage");
            Sprite discardPopulated =
                ReadPrivateField<Sprite>(discardPile, "populatedSprite");
            Sprite discardEmpty =
                ReadPrivateField<Sprite>(discardPile, "emptySprite");
            Assert.That(discardImage.sprite, Is.SameAs(discardEmpty));

            CardPileModalPresenter modal =
                ReadPrivateField<CardPileModalPresenter>(hud, "pileModalPresenter");
            // Use the real input module path: synthetic onClick invocation misses
            // full-screen raycast blockers that caused the original regression.
            yield return ClickButtonWithMouse(mouse, drawButton);
            Assert.That(modal.IsOpen, Is.True);
            modal.Close();
            yield return ClickButtonWithMouse(mouse, discardButton);
            Assert.That(modal.IsOpen, Is.True);
            modal.Close();

            CardHandPresenter hand =
                ReadPrivateField<CardHandPresenter>(hud, "handPresenter");
            CardView playableCard = FindPlayableCard(hand);
            CardModeSession session = GetCardSession(mode);
            int energyBefore = session.DeckRuntime.CurrentEnergy;
            int discardBefore = session.DeckRuntime.DiscardPile.Count;
            int cardCost = playableCard.BoundCard.Data.Cost;
            yield return ClickButtonWithMouse(
                mouse,
                ReadPrivateField<Button>(playableCard, "playButton"));
            Assert.That(
                session.DeckRuntime.CurrentEnergy,
                Is.EqualTo(energyBefore - cardCost));
            Assert.That(
                session.DeckRuntime.DiscardPile.Count,
                Is.EqualTo(discardBefore + 1));
            Assert.That(discardImage.sprite, Is.SameAs(discardPopulated));

            EnemyIntentHudPresenter intent =
                ReadPrivateField<EnemyIntentHudPresenter>(hud, "enemyIntentHud");
            GameObject intentRoot =
                ReadPrivateField<GameObject>(intent, "intentRoot");
            CardTurnController turnController =
                ReadPrivateField<CardTurnController>(hud, "cardTurnController");
            Assert.That(turnController.CurrentIntent, Is.Not.Null);
            Assert.That(intentRoot.activeSelf, Is.True);
            Assert.That(
                intent.gameObject,
                Is.SameAs(intentRoot),
                "Intent pointer handlers must not be hosted on the full-screen root.");
            Assert.That(intentRoot.GetComponent<CanvasGroup>(), Is.Not.Null);

            Button endTurn = ReadPrivateField<Button>(hud, "endTurnButton");
            yield return ClickButtonWithMouse(mouse, endTurn);
            Component emptyHand = ReadPrivateField<Component>(
                hand,
                "emptyHandTmpText");
            Assert.That(emptyHand.gameObject.activeSelf, Is.False);
            float deadline = Time.realtimeSinceStartup + 2f;
            while (turnController.Phase != CardTurnPhase.PlayerCardPhase
                && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(battle.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(
                turnController.Phase,
                Is.EqualTo(CardTurnPhase.PlayerCardPhase));
            Assert.That(turnController.CurrentIntent, Is.Not.Null);
            Assert.That(intentRoot.activeSelf, Is.True);

            battle.Context.CardModeCompletedTurns = 3;
            hud.SendMessage("RefreshAll", SendMessageOptions.RequireReceiver);
            Button actionModeButton =
                ReadPrivateField<Button>(hud, "actionModeButton");
            Assert.That(actionModeButton.interactable, Is.True);
            yield return ClickButtonWithMouse(mouse, actionModeButton);
            Assert.That(
                battle.Context.CurrentBattleMode,
                Is.EqualTo(BattleMode.ActionMode));
            Assert.That(healthText.gameObject.activeSelf, Is.True);
            Assert.That(ammoText.gameObject.activeSelf, Is.True);
            }
            finally
            {
                RemoveDevice(mouse);
                Time.timeScale = 1f;
            }
        }

        [UnityTest]
        public IEnumerator PileButtons_AreClickableBeforeAnyCardAcrossFirstThreeTurns()
        {
            Mouse mouse = null;
            InputActionAsset uiInputActions = null;
            ReadOnlyArray<InputDevice>? previousUiDevices = null;
            try
            {
                yield return LoadIntegrationScene();
                // Add the device after the scene input module is active so all
                // clicks travel through the same pointer path as player input.
                mouse = InputSystem.AddDevice<Mouse>();
                mouse.MakeCurrent();
                InputSystemUIInputModule uiInputModule =
                    EventSystem.current.currentInputModule
                        as InputSystemUIInputModule;
                Assert.That(uiInputModule, Is.Not.Null);
                uiInputActions = uiInputModule.actionsAsset;
                previousUiDevices = uiInputActions.devices;
                uiInputActions.devices = new InputDevice[] { mouse };
                InputSystem.ResetDevice(mouse);
                yield return null;

                ActionBattleController battle = FindBattle();
                BattleModeController mode = FindMode();
                yield return WaitForBattleContext(battle);
                EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);
                // The card panel is activated by EnterCardMode. Wait one frame so
                // its Graphics have valid raycast depth before clicking a pile.
                yield return null;

                CardBattleHudPresenter hud = FindCardHud();
                CardTurnController turnController =
                    ReadPrivateField<CardTurnController>(hud, "cardTurnController");
                CardPilePresenter drawPile =
                    ReadPrivateField<CardPilePresenter>(hud, "drawPilePresenter");
                CardPilePresenter discardPile =
                    ReadPrivateField<CardPilePresenter>(hud, "discardPilePresenter");
                Button drawButton =
                    ReadPrivateField<Button>(drawPile, "openButton");
                Button discardButton =
                    ReadPrivateField<Button>(discardPile, "openButton");
                CardPileModalPresenter modal =
                    ReadPrivateField<CardPileModalPresenter>(
                        hud,
                        "pileModalPresenter");
                Button closeButton =
                    ReadPrivateField<Button>(modal, "closeButton");
                Button endTurnButton =
                    ReadPrivateField<Button>(hud, "endTurnButton");
                CardEnemyTurnPresentationCoordinator coordinator =
                    ReadPrivateField<CardEnemyTurnPresentationCoordinator>(
                        hud,
                        "enemyTurnCoordinator");
                int completedPresentationCount = 0;
                coordinator.OnCompleted += () => completedPresentationCount++;

                for (int turnIndex = 0; turnIndex < 3; turnIndex++)
                {
                    Assert.That(
                        turnController.Phase,
                        Is.EqualTo(CardTurnPhase.PlayerCardPhase),
                        $"Turn {turnIndex + 1} did not begin in PlayerCardPhase.");
                    Assert.That(battle.Context.IsCardTurnResolving, Is.False);

                    yield return ClickButtonWithMouse(mouse, drawButton);
                    Assert.That(
                        modal.IsOpen,
                        Is.True,
                        $"Turn {turnIndex + 1} draw pile did not open.");
                    yield return null;
                    yield return ClickButtonWithMouse(mouse, closeButton);
                    Assert.That(
                        modal.IsOpen,
                        Is.False,
                        $"Turn {turnIndex + 1} draw pile modal did not close.");

                    yield return ClickButtonWithMouse(mouse, discardButton);
                    Assert.That(
                        modal.IsOpen,
                        Is.True,
                        $"Turn {turnIndex + 1} discard pile did not open.");
                    yield return null;
                    yield return ClickButtonWithMouse(mouse, closeButton);
                    Assert.That(
                        modal.IsOpen,
                        Is.False,
                        $"Turn {turnIndex + 1} discard pile modal did not close.");

                    if (turnIndex == 2)
                    {
                        break;
                    }

                    yield return ClickButtonWithMouse(mouse, endTurnButton);
                    Assert.That(
                        turnController.Phase,
                        Is.EqualTo(CardTurnPhase.EnemyActionPhase));
                    Assert.That(battle.Context.IsCardTurnResolving, Is.True);
                    Assert.That(drawButton.interactable, Is.False);
                    Assert.That(discardButton.interactable, Is.False);

                    float deadline = Time.realtimeSinceStartup + 3f;
                    while (turnController.Phase != CardTurnPhase.PlayerCardPhase
                        && Time.realtimeSinceStartup < deadline)
                    {
                        yield return null;
                    }

                    Assert.That(
                        battle.Context.CardModeCompletedTurns,
                        Is.EqualTo(turnIndex + 1));
                    // Allow the coordinator to publish its running-to-terminal
                    // completion notification before the next pointer assertion.
                    yield return null;
                    Assert.That(
                        completedPresentationCount,
                        Is.EqualTo(turnIndex + 1),
                        "Each enemy presentation must publish completion exactly once.");
                }
            }
            finally
            {
                if (uiInputActions != null)
                {
                    uiInputActions.devices = previousUiDevices;
                }

                RemoveDevice(mouse);
                Time.timeScale = 1f;
            }
        }

        [UnityTest]
        public IEnumerator CardModeReturn_TabAndButtonRespectThresholdsAndRestoreActionState()
        {
            Keyboard keyboard = null;
            Mouse mouse = null;
            try
            {
                yield return LoadIntegrationScene();
                keyboard = InputSystem.AddDevice<Keyboard>();
                keyboard.MakeCurrent();
                mouse = InputSystem.AddDevice<Mouse>();
                mouse.MakeCurrent();
                yield return null;

                ActionBattleController battle = FindBattle();
                BattleModeController mode = FindMode();
                yield return WaitForBattleContext(battle);
                EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);

                CardModeSession session = GetCardSession(mode);
                CardBattleHudPresenter hud = FindCardHud();
                Button actionModeButton =
                    ReadPrivateField<Button>(hud, "actionModeButton");
                GameObject cardPanel =
                    ReadPrivateField<GameObject>(mode, "_cardModePanel");
                ActionHudPresenter actionHud =
                    ReadPrivateField<ActionHudPresenter>(mode, "_actionHud");
                Component healthText =
                    ReadPrivateField<Component>(actionHud, "_healthText");
                Component ammoText =
                    ReadPrivateField<Component>(actionHud, "_ammoText");
                int fullEnergy = session.DeckRuntime.CurrentEnergy;

                battle.Context.CardModeCompletedTurns = 2;
                hud.SendMessage("RefreshAll", SendMessageOptions.RequireReceiver);
                Assert.That(actionModeButton.interactable, Is.False);
                yield return PressActionModeTab(keyboard, mode);
                yield return ClickButtonWithMouse(
                    mouse,
                    actionModeButton,
                    requireInteractable: false);
                Assert.That(
                    battle.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.CardMode));
                Assert.That(session.DeckRuntime.CurrentEnergy, Is.EqualTo(fullEnergy));

                battle.Context.CardModeCompletedTurns = 3;
                Assert.That(session.DeckRuntime.TrySpendEnergy(1), Is.True);
                Assert.That(actionModeButton.interactable, Is.False);
                yield return PressActionModeTab(keyboard, mode);
                yield return ClickButtonWithMouse(
                    mouse,
                    actionModeButton,
                    requireInteractable: false);
                Assert.That(
                    battle.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.CardMode));
                Assert.That(
                    session.DeckRuntime.CurrentEnergy,
                    Is.EqualTo(fullEnergy - 1));

                session.DeckRuntime.RefreshEnergy();
                Assert.That(actionModeButton.interactable, Is.True);
                yield return PressActionModeTab(keyboard, mode);

                Assert.That(
                    battle.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.ActionMode));
                Assert.That(session.DeckRuntime.CurrentEnergy, Is.EqualTo(0));
                Assert.That(mode.HasActiveCardSession, Is.False);
                Assert.That(cardPanel.activeSelf, Is.False);
                Assert.That(
                    ReadPrivateField<InputActionMap>(mode, "_cardMap").enabled,
                    Is.False);
                Assert.That(
                    ReadPrivateField<InputActionMap>(mode, "_actionMap").enabled,
                    Is.True);
                Assert.That(battle.Player.SuppressCombatInput, Is.False);
                Assert.That(healthText.gameObject.activeSelf, Is.True);
                Assert.That(ammoText.gameObject.activeSelf, Is.True);

                yield return PressTab(keyboard);
                Assert.That(
                    battle.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.ActionMode));
                Assert.That(session.DeckRuntime.CurrentEnergy, Is.EqualTo(0));
                Assert.That(mode.HasActiveCardSession, Is.False);
            }
            finally
            {
                RemoveDevice(mouse);
                RemoveDevice(keyboard);
                Time.timeScale = 1f;
            }
        }

        [UnityTest]
        public IEnumerator IntentTooltip_OnlyIntentRootShowsIntentContent()
        {
            Mouse mouse = null;
            try
            {
                yield return LoadIntegrationScene();
                mouse = InputSystem.AddDevice<Mouse>();
                mouse.MakeCurrent();
                yield return null;

                ActionBattleController battle = FindBattle();
                BattleModeController mode = FindMode();
                yield return WaitForBattleContext(battle);
                EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);

                CardBattleHudPresenter hud = FindCardHud();
                EnemyIntentHudPresenter intent =
                    ReadPrivateField<EnemyIntentHudPresenter>(hud, "enemyIntentHud");
                GameObject intentRoot =
                    ReadPrivateField<GameObject>(intent, "intentRoot");
                TooltipPresenter tooltip =
                    ReadPrivateField<TooltipPresenter>(intent, "tooltip");
                RectTransform tooltipRoot =
                    ReadPrivateField<RectTransform>(tooltip, "tooltipRoot");
                Component tooltipText =
                    ReadPrivateField<Component>(tooltip, "tooltipText");
                string intentContent = intent.CurrentPresentation.Tooltip;

                yield return MoveMouse(mouse, new Vector2(12f, 12f));
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.That(tooltipRoot.gameObject.activeSelf, Is.False);

                CardHandPresenter hand =
                    ReadPrivateField<CardHandPresenter>(hud, "handPresenter");
                yield return MoveMouseToRect(
                    mouse,
                    hand.GetVisibleCardView(0).transform as RectTransform);
                yield return new WaitForSecondsRealtime(0.3f);
                AssertIntentTooltipNotShown(
                    tooltipRoot,
                    tooltipText,
                    intentContent);

                CombatantStatusHudPresenter enemyStatus =
                    ReadPrivateField<CombatantStatusHudPresenter>(
                        hud,
                        "enemyStatusHud");
                StatusEffects.ApplySlow(
                    battle.Context.SelectedCardTarget,
                    2,
                    "intent-tooltip-test");
                yield return null;
                intentContent = intent.CurrentPresentation.Tooltip;
                System.Collections.IList statusPool =
                    ReadPrivateField<System.Collections.IList>(
                        enemyStatus,
                        "pool");
                Assert.That(statusPool.Count, Is.GreaterThan(0));
                var statusView = statusPool[0] as StatusEffectIconView;
                Assert.That(statusView, Is.Not.Null);
                yield return MoveMouseToRect(
                    mouse,
                    statusView.transform as RectTransform);
                yield return new WaitForSecondsRealtime(0.3f);
                AssertIntentTooltipNotShown(
                    tooltipRoot,
                    tooltipText,
                    intentContent);

                CardPilePresenter drawPile =
                    ReadPrivateField<CardPilePresenter>(hud, "drawPilePresenter");
                Button drawButton =
                    ReadPrivateField<Button>(drawPile, "openButton");
                yield return MoveMouseToRect(
                    mouse,
                    drawButton.transform as RectTransform);
                yield return new WaitForSecondsRealtime(0.3f);
                AssertIntentTooltipNotShown(
                    tooltipRoot,
                    tooltipText,
                    intentContent);

                yield return MoveMouseToRect(
                    mouse,
                    intentRoot.transform as RectTransform);
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.That(tooltipRoot.gameObject.activeSelf, Is.True);
                Assert.That(
                    ReadProperty<string>(tooltipText, "text"),
                    Is.EqualTo(intentContent));

                yield return MoveMouse(mouse, new Vector2(12f, 12f));
                yield return null;
                Assert.That(tooltipRoot.gameObject.activeSelf, Is.False);

                yield return MoveMouseToRect(
                    mouse,
                    intentRoot.transform as RectTransform);
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.That(tooltipRoot.gameObject.activeSelf, Is.True);
                ReadPrivateField<GameObject>(mode, "_cardModePanel").SetActive(false);
                yield return null;
                Assert.That(tooltipRoot.gameObject.activeSelf, Is.False);
            }
            finally
            {
                RemoveDevice(mouse);
                Time.timeScale = 1f;
            }
        }

        [UnityTest]
        public IEnumerator SlowCard_GeneratedPrefabRendersDescriptionAndInlineStatus()
        {
            yield return LoadIntegrationScene();
            ActionBattleController battle = FindBattle();
            BattleModeController mode = FindMode();
            yield return WaitForBattleContext(battle);
            EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);

            CardModeSession session = GetCardSession(mode);
            CardBattleHudPresenter hud = FindCardHud();
            CardHandPresenter hand =
                ReadPrivateField<CardHandPresenter>(hud, "handPresenter");
            CardView slowView = FindVisibleCardById(hand, "card.slow");
            for (int draw = 0; slowView == null && draw < 3; draw++)
            {
                // Cycle the runtime deck through its public operations so the
                // generated CardView prefab eventually presents the real slow card.
                session.DeckRuntime.DiscardHand();
                session.DeckRuntime.Draw(CardTurnController.CardsPerTurn);
                slowView = FindVisibleCardById(hand, "card.slow");
                yield return null;
            }

            Assert.That(slowView, Is.Not.Null, "card.slow was not presented.");
            Component description =
                ReadPrivateField<Component>(
                    slowView,
                    "demoDescriptionText");
            string descriptionText = ReadProperty<string>(description, "text");
            Assert.That(descriptionText, Does.Contain("둔화"));
            Assert.That(
                descriptionText,
                Does.Contain("<sprite name=\"status_slow\">"));
            Assert.That(
                ReadProperty<object>(description, "spriteAsset"),
                Is.Not.Null);
            MethodInfo forceMeshUpdate = description.GetType().GetMethod(
                "ForceMeshUpdate",
                new[] { typeof(bool), typeof(bool) });
            Assert.That(forceMeshUpdate, Is.Not.Null);
            Assert.DoesNotThrow(
                () => forceMeshUpdate.Invoke(
                    description,
                    new object[] { false, false }));
            object textInfo = ReadProperty<object>(description, "textInfo");
            int characterCount =
                ReadPublicField<int>(textInfo, "characterCount");
            System.Array characterInfo =
                ReadPublicField<System.Array>(textInfo, "characterInfo");
            bool hasRenderedSprite = false;
            for (int index = 0; index < characterCount; index++)
            {
                object character = characterInfo.GetValue(index);
                object elementType =
                    ReadPublicField<object>(character, "elementType");
                if (elementType.ToString() == "Sprite")
                {
                    hasRenderedSprite = true;
                    break;
                }
            }

            Assert.That(
                hasRenderedSprite,
                Is.True,
                "The inline slow tag must produce a rendered Sprite element.");
        }

        [UnityTest]
        public IEnumerator ManualReturn_DoesNotGrantBypassOrAllowEarlyReentry()
        {
            Keyboard keyboard = null;
            try
            {
                yield return LoadIntegrationScene();
                ActionBattleController battle = FindBattle();
                BattleModeController mode = FindMode();
                yield return WaitForBattleContext(battle);
                EnemyController target = battle.ActiveRoom.Enemies[0];

                EnterCardMode(mode, target);
                Assert.That(
                    battle.Context.HasCardModeCooldownBypass,
                    Is.False);
                battle.Context.CardModeCompletedTurns = 3;
                Assert.That(mode.TryReturnToActionMode(), Is.True);
                Assert.That(battle.Context.ActionModeElapsedTime, Is.Zero);
                Assert.That(
                    battle.Context.HasCardModeCooldownBypass,
                    Is.False);

                keyboard = InputSystem.AddDevice<Keyboard>();
                battle.Player.transform.position =
                    target.transform.position + Vector3.left;
                yield return null;
                InputSystem.QueueStateEvent(
                    keyboard,
                    new KeyboardState(Key.Tab));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;

                Assert.That(
                    battle.Context.ActionModeElapsedTime,
                    Is.LessThan(20f));
                Assert.That(
                    battle.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.ActionMode));
            }
            finally
            {
                RemoveDevice(keyboard);
                Time.timeScale = 1f;
            }
        }

        [UnityTest]
        public IEnumerator ActiveCardSession_ComponentDisable_CleansRuntimeState()
        {
            yield return LoadIntegrationScene();
            ActionBattleController battle = FindBattle();
            BattleModeController mode = FindMode();
            yield return WaitForBattleContext(battle);
            EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);
            Assert.That(mode.HasActiveCardSession, Is.True);

            mode.enabled = false;
            yield return null;

            AssertCardSessionWasCleaned(battle, mode);
        }

        [UnityTest]
        public IEnumerator ActiveCardSession_ComponentDestroy_CleansRuntimeState()
        {
            yield return LoadIntegrationScene();
            ActionBattleController battle = FindBattle();
            BattleModeController mode = FindMode();
            yield return WaitForBattleContext(battle);
            EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);
            Assert.That(mode.HasActiveCardSession, Is.True);

            Object.Destroy(mode);
            yield return null;

            Assert.That(mode == null, Is.True);
            AssertContextWasCleaned(battle);
        }

        [UnityTest]
        public IEnumerator ActiveCardSession_SceneUnload_CleansRuntimeState()
        {
            yield return LoadIntegrationScene();
            ActionBattleController battle = FindBattle();
            BattleModeController mode = FindMode();
            yield return WaitForBattleContext(battle);
            EnterCardMode(mode, battle.ActiveRoom.Enemies[0]);
            Assert.That(mode.HasActiveCardSession, Is.True);
            BattleContext context = battle.Context;
            Scene integration = SceneManager.GetActiveScene();
            Scene probe = SceneManager.CreateScene("M3CleanupProbe");
            SceneManager.SetActiveScene(probe);

            AsyncOperation unload = SceneManager.UnloadSceneAsync(integration);
            Assert.That(unload, Is.Not.Null);
            while (!unload.isDone)
            {
                yield return null;
            }

            yield return null;
            Assert.That(mode == null, Is.True);
            Assert.That(context.CurrentBattleMode, Is.EqualTo(BattleMode.ActionMode));
            Assert.That(context.SelectedCardTarget, Is.Null);
            Assert.That(context.IsCardDuelActive, Is.False);
            Assert.That(context.IsCardTurnResolving, Is.False);
            Assert.That(context.FrozenNonSelectedEnemies.Count, Is.Zero);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        private static int CountSpawnVisual<T>(EnemySpawnPoint[] spawnPoints)
            where T : Component
        {
            int count = 0;
            for (int index = 0; index < spawnPoints.Length; index++)
            {
                EnemyController prefab = spawnPoints[index].EnemyPrefab;
                if (prefab != null
                    && prefab.GetComponentInChildren<T>(true) != null)
                {
                    count++;
                }
            }

            return count;
        }

        private static IEnumerator LoadIntegrationScene()
        {
            RunProgress.ResetRun();
            IEnumerator load = LoadScene("Dev_Integration");
            while (load.MoveNext())
            {
                yield return load.Current;
            }
        }

        [UnityTest]
        public IEnumerator IntegrationScene_CardRewardPersistsInPlayerDeck()
        {
            yield return LoadIntegrationScene();

            Assert.That(
                Object.FindFirstObjectByType<CardDeckProfileSelector>(
                    FindObjectsInactive.Include),
                Is.Null,
                "Archetype selection belongs only in Dev_CardGame.");
            CardDuelRunner runner =
                Object.FindFirstObjectByType<CardDuelRunner>(
                    FindObjectsInactive.Include);
            RewardFlowController rewardFlow =
                Object.FindFirstObjectByType<RewardFlowController>(
                    FindObjectsInactive.Include);
            RewardPanelPresenter rewardPanel =
                Object.FindFirstObjectByType<RewardPanelPresenter>(
                    FindObjectsInactive.Include);
            Assert.That(runner, Is.Not.Null);
            Assert.That(rewardFlow, Is.Not.Null);
            Assert.That(rewardPanel, Is.Not.Null);
            Assert.That(runner.PlayerDeck.Cards, Has.Count.EqualTo(10));

            RewardTableData table = ReadPrivateField<RewardTableData>(
                rewardFlow,
                "_rewardTable");
            CardData earnedCard = table.CardPool[0];
            RewardTableData deterministicTable =
                ScriptableObject.CreateInstance<RewardTableData>();
            deterministicTable.Id = "test.reward.card-only";
            deterministicTable.CardPool = new[] { earnedCard };
            deterministicTable.CardProbability = 1f;
            deterministicTable.SlotCount = 1;
            deterministicTable.GunPool = System.Array.Empty<Game.Weapons.WeaponData>();
            deterministicTable.GuaranteedGunSlots = 0;
            SetPrivateField(rewardFlow, "_rewardTable", deterministicTable);
            BattleContext abandonedContext = CreateRewardContext("reward-abandoned");
            BattleContext rewardContext = CreateRewardContext("reward-selected");
            MethodInfo spawnChest = typeof(RewardFlowController).GetMethod(
                "SpawnChest",
                BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo handleChestOpened = typeof(RewardFlowController).GetMethod(
                "HandleChestOpened",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(spawnChest, Is.Not.Null);
            Assert.That(handleChestOpened, Is.Not.Null);
            spawnChest.Invoke(rewardFlow, new object[] { abandonedContext });
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
            spawnChest.Invoke(rewardFlow, new object[] { rewardContext });
            Assert.That(
                RunProgress.CompletedRewardOpportunityCount,
                Is.EqualTo(1),
                "Replacing an unopened chest must count exactly one abandoned opportunity.");
            handleChestOpened.Invoke(rewardFlow, null);

            Assert.That(rewardPanel.gameObject.activeInHierarchy, Is.True);

            RewardSlotView[] slots = ReadPrivateField<RewardSlotView[]>(
                rewardPanel,
                "_slots");
            Button selectButton = ReadPrivateField<Button>(
                slots[0],
                "_selectButton");
            selectButton.onClick.Invoke();

            Assert.That(runner.PlayerDeck.Cards, Has.Count.EqualTo(11));
            Assert.That(runner.PlayerDeck.Cards[10], Is.SameAs(earnedCard));
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(2));
            SetPrivateField(rewardFlow, "_rewardTable", table);
            Object.DestroyImmediate(deterministicTable);

            BattleModeController mode =
                Object.FindFirstObjectByType<BattleModeController>(
                    FindObjectsInactive.Include);
            ActionBattleController battle =
                Object.FindFirstObjectByType<ActionBattleController>(
                    FindObjectsInactive.Include);
            BasicAttackCardCatalog catalog =
                ReadPrivateField<BasicAttackCardCatalog>(
                    mode,
                    "_basicAttackCardCatalog");
            var resolver = new BasicAttackDeckResolver();
            Assert.That(
                resolver.TryResolve(
                    runner.PlayerDeck.Cards,
                    battle.WeaponInventory.CreateSnapshot(),
                    catalog,
                    out BasicAttackDeckResolution resolution,
                    out string error),
                Is.True,
                error);
            var nextSessionDeck = new DeckRuntime(resolution.Cards);
            bool foundEarnedCard = false;
            for (int index = 0; index < nextSessionDeck.DrawPile.Count; index++)
            {
                if (nextSessionDeck.DrawPile[index].Data == earnedCard)
                {
                    foundEarnedCard = true;
                    break;
                }
            }
            Assert.That(
                foundEarnedCard,
                Is.True,
                "The earned card must be available to a subsequent card session.");
        }

        [UnityTest]
        public IEnumerator IntegrationScene_RewardTerminalOutcomesCountExactlyOnce()
        {
            yield return LoadIntegrationScene();

            RewardFlowController rewardFlow =
                Object.FindFirstObjectByType<RewardFlowController>(
                    FindObjectsInactive.Include);
            RewardPanelPresenter rewardPanel =
                Object.FindFirstObjectByType<RewardPanelPresenter>(
                    FindObjectsInactive.Include);
            Assert.That(rewardFlow, Is.Not.Null);
            Assert.That(rewardPanel, Is.Not.Null);

            RewardTableData originalTable = ReadPrivateField<RewardTableData>(
                rewardFlow,
                "_rewardTable");
            RewardTableData testTable = ScriptableObject.CreateInstance<RewardTableData>();
            testTable.Id = "test.reward.outcomes";
            testTable.CardPool = new[] { originalTable.CardPool[0] };
            testTable.CardProbability = 1f;
            testTable.SlotCount = 1;
            testTable.GunPool = System.Array.Empty<Game.Weapons.WeaponData>();
            testTable.GuaranteedGunSlots = 0;
            SetPrivateField(rewardFlow, "_rewardTable", testTable);

            MethodInfo spawnChest = typeof(RewardFlowController).GetMethod(
                "SpawnChest",
                BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo handleChestOpened = typeof(RewardFlowController).GetMethod(
                "HandleChestOpened",
                BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo handleSelected = typeof(RewardFlowController).GetMethod(
                "HandleSelected",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(spawnChest, Is.Not.Null);
            Assert.That(handleChestOpened, Is.Not.Null);
            Assert.That(handleSelected, Is.Not.Null);

            spawnChest.Invoke(
                rewardFlow,
                new object[] { CreateRewardContext("reward-skipped") });
            handleChestOpened.Invoke(rewardFlow, null);
            Button skipButton = ReadPrivateField<Button>(rewardPanel, "_skipButton");
            skipButton.onClick.Invoke();
            skipButton.onClick.Invoke();
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(1));

            testTable.CardProbability = 0f;
            spawnChest.Invoke(
                rewardFlow,
                new object[] { CreateRewardContext("reward-empty") });
            handleChestOpened.Invoke(rewardFlow, null);
            Assert.That(
                RunProgress.CompletedRewardOpportunityCount,
                Is.EqualTo(2),
                "An all-empty roll must auto-complete exactly once.");

            testTable.CardProbability = 1f;
            BattleContext technicalFailureContext = CreateRewardContext("reward-technical-failure");
            spawnChest.Invoke(
                rewardFlow,
                new object[] { technicalFailureContext });
            handleChestOpened.Invoke(rewardFlow, null);
            handleSelected.Invoke(rewardFlow, new object[] { default(RewardCandidate) });
            Assert.That(
                RunProgress.CompletedRewardOpportunityCount,
                Is.EqualTo(2),
                "A technical application failure must not count as a resolved reward.");
            Assert.That(technicalFailureContext.RewardGranted, Is.False);
            RewardChest retryChest = ReadPrivateField<RewardChest>(rewardFlow, "_chest");
            Assert.That(retryChest.GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(retryChest.GetComponent<CircleCollider2D>().enabled, Is.True);

            handleChestOpened.Invoke(rewardFlow, null);
            Assert.That(rewardFlow.TrySkipCurrentReward(), Is.True);
            Assert.That(technicalFailureContext.RewardGranted, Is.True);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(3));
            Assert.That(rewardFlow.TrySkipCurrentReward(), Is.False,
                "The resolved retry must not accept a duplicate callback.");

            SetPrivateField(rewardFlow, "_rewardTable", originalTable);
            Object.DestroyImmediate(testTable);
        }

        [UnityTest]
        public IEnumerator IntegrationScene_DestroyingArmedRewardFlowCountsAbandonmentExactlyOnce()
        {
            yield return LoadIntegrationScene();

            RewardFlowController rewardFlow =
                Object.FindFirstObjectByType<RewardFlowController>(
                    FindObjectsInactive.Include);
            Assert.That(rewardFlow, Is.Not.Null);

            RewardChest chest = ReadPrivateField<RewardChest>(
                rewardFlow,
                "_chest");
            MethodInfo spawnChest = typeof(RewardFlowController).GetMethod(
                "SpawnChest",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(chest, Is.Not.Null);
            Assert.That(spawnChest, Is.Not.Null);

            spawnChest.Invoke(
                rewardFlow,
                new object[]
                {
                    CreateRewardContext("reward-destroy-abandoned")
                });

            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
            Assert.That(chest.GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(chest.GetComponent<CircleCollider2D>().enabled, Is.True);

            Object.Destroy(rewardFlow);
            yield return null;

            Assert.That(rewardFlow == null, Is.True);
            Assert.That(
                RunProgress.CompletedRewardOpportunityCount,
                Is.EqualTo(1));
            Assert.That(chest.GetComponent<SpriteRenderer>().enabled, Is.False);
            Assert.That(chest.GetComponent<CircleCollider2D>().enabled, Is.False);

            yield return null;
            Assert.That(
                RunProgress.CompletedRewardOpportunityCount,
                Is.EqualTo(1));
        }

        private static IEnumerator LoadScene(string sceneName)
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(
                sceneName,
                LoadSceneMode.Single);
            Assert.That(load, Is.Not.Null);
            while (!load.isDone)
            {
                yield return null;
            }

            yield return null;
            Assert.That(
                SceneManager.GetActiveScene().name,
                Is.EqualTo(sceneName),
                sceneName + " did not become active.");
        }

        private static BattleContext CreateRewardContext(string enemyId)
        {
            return new BattleContext(
                new PlayerState(),
                new[] { new EnemyState(enemyId, 1) });
        }

        private static IEnumerator WaitForBattleContext(
            ActionBattleController battle)
        {
            Assert.That(
                battle,
                Is.Not.Null,
                SceneManager.GetActiveScene().name
                + " has no ActionBattleController.");
            for (int frame = 0; frame < 5 && battle.Context == null; frame++)
            {
                yield return null;
            }

            if (battle.Context == null)
            {
                Room room = FindRoom2();
                Assert.That(
                    room,
                    Is.Not.Null,
                    SceneManager.GetActiveScene().name
                    + " has no battle room.");
                MethodInfo enterRoom = typeof(ActionBattleController).GetMethod(
                    "HandleRoomEntered",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(
                    enterRoom,
                    Is.Not.Null,
                    "ActionBattleController.HandleRoomEntered was not found.");
                enterRoom.Invoke(battle, new object[] { room });
            }

            for (int frame = 0; frame < 120 && battle.Context == null; frame++)
            {
                yield return null;
            }

            Assert.That(
                battle.Context,
                Is.Not.Null,
                "The development room did not start a battle within 120 frames.");
            Assert.That(
                battle.ActiveRoom,
                Is.Not.Null,
                "The development room is not active.");
        }

        private static ActionBattleController FindBattle()
        {
            ActionBattleController battle =
                Object.FindFirstObjectByType<ActionBattleController>(
                    FindObjectsInactive.Include);
            Assert.That(battle, Is.Not.Null, "Dev_Integration has no ActionBattleController.");
            return battle;
        }

        private static BattleModeController FindMode()
        {
            BattleModeController mode =
                Object.FindFirstObjectByType<BattleModeController>(
                    FindObjectsInactive.Include);
            Assert.That(mode, Is.Not.Null, "Dev_Integration has no BattleModeController.");
            return mode;
        }

        private static CardBattleHudPresenter FindCardHud()
        {
            GameObject panel = GameObject.Find("M3CardBattlePanel");
            Assert.That(
                panel,
                Is.Not.Null,
                "The visible M3 card panel was not activated.");
            CardBattleHudPresenter hud =
                panel.GetComponent<CardBattleHudPresenter>();
            Assert.That(
                hud,
                Is.Not.Null,
                "M3CardBattlePanel has no CardBattleHudPresenter.");
            return hud;
        }

        private static Room FindRoom2()
        {
            Room[] rooms = Object.FindObjectsByType<Room>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int index = 0; index < rooms.Length; index++)
            {
                if (rooms[index].name == "Room2")
                {
                    return rooms[index];
                }
            }

            return null;
        }

        private static void EnterCardMode(
            BattleModeController mode,
            EnemyController target)
        {
            MethodInfo enter = typeof(BattleModeController).GetMethod(
                "EnterCardMode",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(enter, Is.Not.Null);
            enter.Invoke(mode, new object[] { target });
        }

        private static void InvokePrivateNoArgs(
            BattleModeController mode,
            string methodName)
        {
            MethodInfo method = typeof(BattleModeController).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(mode, null);
        }

        private static T InvokePrivate<T>(
            BattleModeController mode,
            string methodName)
        {
            MethodInfo method = typeof(BattleModeController).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return (T)method.Invoke(mode, null);
        }

        private static CardModeSession GetCardSession(BattleModeController mode)
        {
            FieldInfo field = typeof(BattleModeController).GetField(
                "_cardSession",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "BattleModeController._cardSession was not found.");
            return field.GetValue(mode) as CardModeSession;
        }

        private static void AssertVisibleCardHudIsBound()
        {
            GameObject panel = GameObject.Find("M3CardBattlePanel");
            Assert.That(panel, Is.Not.Null, "The visible M3 card panel was not activated.");
            CardBattleHudPresenter hud = panel.GetComponent<CardBattleHudPresenter>();
            Assert.That(hud, Is.Not.Null);

            CardHandPresenter hand = ReadPrivateField<CardHandPresenter>(
                hud,
                "handPresenter");
            Text playerHealth = ReadPrivateField<Text>(hud, "playerHealthText");
            Text enemyHealth = ReadPrivateField<Text>(hud, "enemyHealthText");
            Text phase = ReadPrivateField<Text>(hud, "phaseText");

            Assert.That(hand.VisibleCardCount, Is.EqualTo(5));
            Assert.That(playerHealth.text, Does.Not.Contain("-"));
            Assert.That(enemyHealth.text, Does.Not.Contain("-"));
            Assert.That(phase.text, Does.Not.Contain("NotStarted"));
        }

        private static T ReadPrivateField<T>(object target, string fieldName)
            where T : class
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, target.GetType().Name + "." + fieldName + " was not found.");
            return field.GetValue(target) as T;
        }

        private static T ReadProperty<T>(object target, string propertyName)
        {
            PropertyInfo property = target.GetType().GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(
                property,
                Is.Not.Null,
                target.GetType().Name + "." + propertyName + " was not found.");
            return (T)property.GetValue(target);
        }

        private static T ReadPublicField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(
                field,
                Is.Not.Null,
                target.GetType().Name + "." + fieldName + " was not found.");
            return (T)field.GetValue(target);
        }

        private static void SetPrivateField(
            object target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, target.GetType().Name + "." + fieldName + " was not found.");
            field.SetValue(target, value);
        }

        private static void SetInternalProperty(
            object target,
            string propertyName,
            object value)
        {
            PropertyInfo property = target.GetType().GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(
                property,
                Is.Not.Null,
                target.GetType().Name + "." + propertyName + " was not found.");
            property.SetValue(target, value);
        }

        private static CardView FindPlayableCard(CardHandPresenter hand)
        {
            var diagnostics = new System.Text.StringBuilder();
            for (int index = 0; index < hand.VisibleCardCount; index++)
            {
                CardView view = hand.GetVisibleCardView(index);
                Button button = ReadPrivateField<Button>(view, "playButton");
                if (view.BoundCard != null && button.interactable)
                {
                    return view;
                }

                diagnostics.Append(index)
                    .Append(':')
                    .Append(view.BoundCard?.Data?.Id ?? "<null>")
                    .Append("/cost=")
                    .Append(view.BoundCard?.Data?.Cost ?? -1)
                    .Append("/interactable=")
                    .Append(button.interactable)
                    .Append("; ");
            }

            Assert.Fail(
                "No interactable card was available in the opening hand. "
                + diagnostics);
            return null;
        }

        private static CardView FindVisibleCardById(
            CardHandPresenter hand,
            string cardId)
        {
            for (int index = 0; index < hand.VisibleCardCount; index++)
            {
                CardView view = hand.GetVisibleCardView(index);
                if (view.BoundCard?.Data?.Id == cardId)
                {
                    return view;
                }
            }

            return null;
        }

        private static IEnumerator ClickButtonWithMouse(
            Mouse mouse,
            Button button,
            bool requireInteractable = true)
        {
            Assert.That(mouse, Is.Not.Null);
            Assert.That(button, Is.Not.Null);
            if (requireInteractable)
            {
                Assert.That(
                    button.interactable,
                    Is.True,
                    button.name + " is not interactable.");
            }

            RectTransform rectTransform = button.transform as RectTransform;
            Assert.That(rectTransform, Is.Not.Null);
            Canvas canvas = button.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null, button.name + " has no parent Canvas.");
            Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas.worldCamera != null
                    ? canvas.worldCamera
                    : Camera.main;
            Canvas.ForceUpdateCanvases();
            Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(
                eventCamera,
                rectTransform.TransformPoint(rectTransform.rect.center));
            var inputModule = UnityEngine.EventSystems.EventSystem.current
                ?.currentInputModule
                as UnityEngine.InputSystem.UI.InputSystemUIInputModule;
            Assert.That(
                inputModule,
                Is.Not.Null,
                "The active EventSystem does not use InputSystemUIInputModule.");
            var pointer = new UnityEngine.EventSystems.PointerEventData(
                UnityEngine.EventSystems.EventSystem.current)
            {
                position = screenPosition
            };
            var raycastResults =
                new List<UnityEngine.EventSystems.RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(
                pointer,
                raycastResults);
            bool hitsButton = false;
            var raycastNames = new System.Text.StringBuilder();
            for (int index = 0; index < raycastResults.Count; index++)
            {
                Transform hit = raycastResults[index].gameObject.transform;
                if (hit == button.transform || hit.IsChildOf(button.transform))
                {
                    hitsButton = true;
                }

                if (index < 8)
                {
                    raycastNames.Append(hit.name).Append("; ");
                }
            }

            Assert.That(
                hitsButton,
                Is.True,
                button.name + " was not in the EventSystem raycast results: "
                + raycastNames
                + $" position={screenPosition}"
                + $" screen={Screen.width}x{Screen.height}"
                + $" canvas={canvas.renderMode}"
                + $" active={button.gameObject.activeInHierarchy}");

            // Advance the pointer, press, and release on separate frames so the
            // real UI module observes the same sequence as a player click.
            InputSystem.QueueStateEvent(
                mouse,
                new MouseState { position = screenPosition });
            yield return null;
            InputSystem.QueueStateEvent(
                mouse,
                new MouseState
                {
                    position = screenPosition,
                    buttons = 1
                });
            yield return null;
            InputSystem.QueueStateEvent(
                mouse,
                new MouseState { position = screenPosition });
            yield return null;
        }

        private static IEnumerator PressTab(Keyboard keyboard)
        {
            Assert.That(keyboard, Is.Not.Null);
            InputSystem.QueueStateEvent(
                keyboard,
                new KeyboardState(Key.Tab));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private static IEnumerator PressActionModeTab(
            Keyboard keyboard,
            BattleModeController mode)
        {
            Assert.That(keyboard, Is.Not.Null);
            Assert.That(mode, Is.Not.Null);
            InputSystem.ResetDevice(keyboard);
            yield return null;
            InputState.Change(
                keyboard,
                new KeyboardState(Key.Tab));
            Assert.That(
                ReadPrivateField<InputAction>(
                    mode,
                    "_requestActionMode").WasPressedThisFrame(),
                Is.True,
                "The real RequestActionMode binding did not observe TAB.");
            InvokePrivateNoArgs(mode, "Update");
            InputState.Change(keyboard, new KeyboardState());
            yield return null;
        }

        private static IEnumerator MoveMouseToRect(
            Mouse mouse,
            RectTransform target)
        {
            Assert.That(target, Is.Not.Null);
            Canvas canvas = target.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null, target.name + " has no parent Canvas.");
            Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas.worldCamera != null
                    ? canvas.worldCamera
                    : Camera.main;
            Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(
                eventCamera,
                target.TransformPoint(target.rect.center));
            yield return MoveMouse(mouse, screenPosition);
        }

        private static IEnumerator MoveMouse(Mouse mouse, Vector2 screenPosition)
        {
            Assert.That(mouse, Is.Not.Null);
            InputSystem.QueueStateEvent(
                mouse,
                new MouseState { position = screenPosition });
            yield return null;
        }

        private static void AssertIntentTooltipNotShown(
            RectTransform tooltipRoot,
            Component tooltipText,
            string intentContent)
        {
            if (!tooltipRoot.gameObject.activeSelf)
            {
                return;
            }

            Assert.That(
                ReadProperty<string>(tooltipText, "text"),
                Is.Not.EqualTo(intentContent),
                "A non-intent hover displayed the enemy intent tooltip.");
        }

        private static IEnumerator AssertTerminalStateRemainsStable(
            ActionBattleController battle,
            BattleModeController mode,
            BattleResult expectedResult)
        {
            // RewardFlowController may apply its terminal pause one frame after the
            // battle result commits. Observe stability after that expected handoff.
            yield return null;
            BattleMode expectedMode = battle.Context.CurrentBattleMode;
            float expectedTimeScale = Time.timeScale;
            for (int frame = 0; frame < 10; frame++)
            {
                yield return null;
                Assert.That(battle.Context.BattleResult, Is.EqualTo(expectedResult));
                Assert.That(battle.Context.CurrentBattleMode, Is.EqualTo(expectedMode));
                Assert.That(battle.IsTerminalSimulationLatched, Is.True);
                Assert.That(mode.HasActiveCardSession, Is.False);
                Assert.That(mode.SuppressionLeaseCount, Is.Zero);
                Assert.That(battle.Context.SelectedCardTarget, Is.Null);
                Assert.That(battle.Context.IsCardDuelActive, Is.False);
                Assert.That(battle.Context.IsCardTurnResolving, Is.False);
                Assert.That(Time.timeScale, Is.EqualTo(expectedTimeScale));
            }
        }

        private static void AssertCardSessionWasCleaned(
            ActionBattleController battle,
            BattleModeController mode)
        {
            Assert.That(mode.HasActiveCardSession, Is.False);
            Assert.That(mode.SuppressionLeaseCount, Is.Zero);
            AssertContextWasCleaned(battle);
        }

        private static void AssertContextWasCleaned(ActionBattleController battle)
        {
            Assert.That(battle.Context.CurrentBattleMode, Is.EqualTo(BattleMode.ActionMode));
            Assert.That(battle.Context.SelectedCardTarget, Is.Null);
            Assert.That(battle.Context.IsCardDuelActive, Is.False);
            Assert.That(battle.Context.IsCardTurnResolving, Is.False);
            Assert.That(battle.Context.FrozenNonSelectedEnemies.Count, Is.Zero);
            Assert.That(battle.Player.SuppressCombatInput, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        private static void RemoveDevice(InputDevice device)
        {
            if (device != null && device.added)
            {
                InputSystem.RemoveDevice(device);
            }
        }

        private static int CountLivingEnemies(IReadOnlyList<EnemyController> enemies)
        {
            int count = 0;
            for (int index = 0; index < enemies.Count; index++)
            {
                if (enemies[index] != null
                    && enemies[index].State != null
                    && !enemies[index].State.IsDead)
                {
                    count++;
                }
            }

            return count;
        }

        private static int CountRuntimeCards(
            IReadOnlyList<CardRuntime> cards,
            string cardId)
        {
            int count = 0;
            for (int index = 0; index < cards.Count; index++)
            {
                if (cards[index] != null
                    && cards[index].Data != null
                    && cards[index].Data.Id == cardId)
                {
                    count++;
                }
            }

            return count;
        }

        private static int CountSessionCards(
            CardModeSession session,
            string cardId)
        {
            DeckRuntime deck = session.DeckRuntime;
            return CountRuntimeCards(deck.Hand, cardId)
                + CountRuntimeCards(deck.DrawPile, cardId)
                + CountRuntimeCards(deck.DiscardPile, cardId)
                + CountRuntimeCards(deck.ExhaustPile, cardId);
        }
    }
}
