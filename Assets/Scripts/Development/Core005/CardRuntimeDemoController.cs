using System;
using System.Collections.Generic;
using System.Text;
using Game.Battle;
using Game.Cards;
using Game.Core.Events;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using Game.UI;
using Game.UI.Cards;
using Game.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Development
{
    /// <summary>
    /// Wires the shared core state and CARD-001 through CARD-008 runtime rules
    /// to the Dev_CoreCard verification UI.
    /// </summary>
    public sealed class CardRuntimeDemoController : MonoBehaviour
    {
        public const int VerificationDeckCardCount = 10;

        private const int InitialHealth = 100;
        private const int AttackDamage = 5;
        private const int BlockAmount = 5;
        private const int PlayerDamageAmount = 8;
        private const int ProjectileDamageAmount = 10;

        [SerializeField] private HealthHudPresenter playerHealthHud;
        [SerializeField] private HealthHudPresenter enemyHealthHud;
        [SerializeField] private Text blockText;
        [SerializeField] private Text energyText;
        [SerializeField] private Text pileText;
        [SerializeField] private Text handText;
        [SerializeField] private Text resultText;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button shuffleButton;
        [SerializeField] private Button drawButton;
        [SerializeField] private Button playAttackButton;
        [SerializeField] private Button playDefenseButton;
        [SerializeField] private Button discardHandButton;
        [SerializeField] private Button refreshEnergyButton;
        [SerializeField] private Button damagePlayerButton;
        [SerializeField] private Button damageEnemyButton;
        [SerializeField] private Button shieldBreakPreviewButton;
        [SerializeField] private CardBattleHudPresenter cardBattleHud;
        [SerializeField, Min(1)] private int playerBlockDurationTurns = 1;
        [Header("Integrated content")]
        [SerializeField] private CardDeckProfileData commonStarterDeckProfile;
        [SerializeField] private BasicAttackCardCatalog basicAttackCardCatalog;
        [SerializeField] private EnemyData[] enemyDefinitions = Array.Empty<EnemyData>();
        [SerializeField] private Button nextEnemyButton;
        [SerializeField] private Button reenterCardModeButton;
        [SerializeField] private Text selectedEnemyText;

        private readonly DamageResolver damageResolver = new DamageResolver();
        private readonly List<ScriptableObject> runtimeDefinitions =
            new List<ScriptableObject>();
        private IRandomProvider enemyIntentRandomProvider =
            new UnityRandomProvider();
        private EnemyActionData enemyAttackAction;
        private CombatantBlockRuntimeRegistry blockRuntimeRegistry;
        private WeaponInventory weaponInventory;
        private readonly List<EnemyState> enemyStates = new List<EnemyState>();
        private int selectedEnemyIndex;
        private bool isInitialized;
        private bool areButtonListenersRegistered;
        private bool areStateListenersRegistered;

        public PlayerState PlayerState { get; private set; }
        public EnemyState EnemyState { get; private set; }
        public BattleContext BattleContext { get; private set; }
        public CardModeSession CardModeSession { get; private set; }
        public DeckRuntime DeckRuntime { get; private set; }
        public CardBattleController CardBattleController { get; private set; }
        public CardTurnController CardTurnController { get; private set; }
        public string LastResult { get; private set; } = string.Empty;
        public IReadOnlyList<EnemyState> EnemyStates => enemyStates;
        public EnemyData SelectedEnemyDefinition =>
            HasConfiguredContent() ? enemyDefinitions[selectedEnemyIndex] : null;
        public BlockRuntime PlayerBlockRuntime =>
            blockRuntimeRegistry != null && PlayerState != null
                && blockRuntimeRegistry.TryGet(PlayerState, out BlockRuntime runtime)
                    ? runtime
                    : null;
        public BlockRuntime EnemyBlockRuntime =>
            blockRuntimeRegistry != null && EnemyState != null
                && blockRuntimeRegistry.TryGet(EnemyState, out BlockRuntime runtime)
                    ? runtime
                    : null;

        public bool Initialize(
            HealthHudPresenter playerHud,
            HealthHudPresenter enemyHud,
            Text blockValue,
            Text energyValue,
            Text pileValue,
            Text handValue,
            Text resultValue,
            Button reset,
            Button shuffle,
            Button draw,
            Button playAttack,
            Button playDefense,
            Button discardHand,
            Button refreshEnergy,
            Button damagePlayer,
            Button damageEnemy,
            CardBattleHudPresenter battleHud = null,
            IRandomProvider intentRandomProvider = null)
        {
            if (playerHud == null
                || enemyHud == null
                || blockValue == null
                || energyValue == null
                || pileValue == null
                || handValue == null
                || resultValue == null
                || reset == null
                || shuffle == null
                || draw == null
                || playAttack == null
                || playDefense == null
                || discardHand == null
                || refreshEnergy == null
                || damagePlayer == null
                || damageEnemy == null)
            {
                Debug.LogError(
                    "CardRuntimeDemoController requires both health HUDs, all status texts, and all control buttons.",
                    this);
                return false;
            }

            UnregisterButtonListeners();
            UnregisterStateListeners();
            playerHealthHud?.Unbind();
            enemyHealthHud?.Unbind();
            cardBattleHud?.Unbind();

            playerHealthHud = playerHud;
            enemyHealthHud = enemyHud;
            blockText = blockValue;
            energyText = energyValue;
            pileText = pileValue;
            handText = handValue;
            resultText = resultValue;
            resetButton = reset;
            shuffleButton = shuffle;
            drawButton = draw;
            playAttackButton = playAttack;
            playDefenseButton = playDefense;
            discardHandButton = discardHand;
            refreshEnergyButton = refreshEnergy;
            damagePlayerButton = damagePlayer;
            damageEnemyButton = damageEnemy;
            cardBattleHud = battleHud;
            if (intentRandomProvider != null)
            {
                enemyIntentRandomProvider = intentRandomProvider;
            }

            isInitialized = true;
            ResetSession();
            if (isActiveAndEnabled)
            {
                RegisterButtonListeners();
            }

            return true;
        }

        public void ResetSession()
        {
            if (!isInitialized || !HasValidReferences())
            {
                return;
            }

            UnregisterStateListeners();
            cardBattleHud?.Unbind();
            CardModeSession?.Dispose();
            CardModeSession = null;
            blockRuntimeRegistry?.Dispose();
            blockRuntimeRegistry = null;
            enemyStates.Clear();
            DestroyRuntimeDefinitions();

            if (HasConfiguredContent())
            {
                ResetConfiguredSession();
                return;
            }

            PlayerState = new PlayerState(InitialHealth);
            EnemyState = new EnemyState("card-dev-enemy", InitialHealth);
            BattleContext = new BattleContext(PlayerState, new[] { EnemyState })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = EnemyState
            };

            CardData attack = CreateCard(
                BasicAttackCardCatalog.PistolCardId,
                "Basic Attack",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                CardEffectType.Damage,
                CardTargetRule.SelectedTarget,
                AttackDamage);
            CardData rifleAttack = CreateCard(
                BasicAttackCardCatalog.RifleCardId,
                "Rifle Attack",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                CardEffectType.Damage,
                CardTargetRule.SelectedTarget,
                7);
            CardData flamethrowerAttack = CreateCard(
                BasicAttackCardCatalog.FlamethrowerCardId,
                "Flamethrower Attack",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                CardEffectType.Damage,
                CardTargetRule.SelectedTarget,
                2);
            CardData attackSlot = CreateSlotCard();
            CardData defense = CreateCard(
                "card-dev-defense",
                "Basic Defense",
                CardType.Defense,
                CardTargetType.Self,
                CardEffectType.GainBlock,
                CardTargetRule.Self,
                BlockAmount);
            CardData draw = CreateCard(
                "card-dev-draw",
                "Quick Draw",
                CardType.Utility,
                CardTargetType.Self,
                CardEffectType.Draw,
                CardTargetRule.Self,
                2);

            enemyAttackAction = CreateEnemyAttackAction();
            SelectEnemyAttackIntent();
            IReadOnlyList<CardData> starterDeck = cardBattleHud == null
                ? new[] { attackSlot, attackSlot, attackSlot, attackSlot, defense }
                : new[]
                {
                    attackSlot,
                    attackSlot,
                    attackSlot,
                    attackSlot,
                    defense,
                    defense,
                    draw,
                    defense,
                    draw,
                    defense,
                    draw,
                    draw
                };
            BasicAttackCardCatalog catalog =
                ScriptableObject.CreateInstance<BasicAttackCardCatalog>();
            runtimeDefinitions.Add(catalog);
            catalog.BasicAttackSlotCard = attackSlot;
            catalog.WeaponMappings = new[]
            {
                new BasicAttackCardCatalog.WeaponCardMapping
                {
                    WeaponId = StandardWeaponIds.Pistol,
                    AttackCard = attack
                },
                new BasicAttackCardCatalog.WeaponCardMapping
                {
                    WeaponId = StandardWeaponIds.Rifle,
                    AttackCard = rifleAttack
                },
                new BasicAttackCardCatalog.WeaponCardMapping
                {
                    WeaponId = StandardWeaponIds.Flamethrower,
                    AttackCard = flamethrowerAttack
                }
            };
            var weaponInventory = new WeaponInventory();
            weaponInventory.TryRegister(StandardWeaponIds.Pistol);
            weaponInventory.TryRegister(StandardWeaponIds.Rifle);
            weaponInventory.TryRegister(StandardWeaponIds.Flamethrower);
            CardModeSession = new CardModeSessionInitializer(
                    damageResolver,
                    catalog,
                    new BasicAttackDeckResolver(),
                    Mathf.Max(1, playerBlockDurationTurns))
                .Create(
                    BattleContext,
                    starterDeck,
                    weaponInventory,
                    EnemyState,
                    enemyAttackAction,
                    new SessionRandomProvider());
            DeckRuntime = CardModeSession.DeckRuntime;
            CardBattleController = CardModeSession.CardBattleController;
            CardTurnController = CardModeSession.CardTurnController;

            playerHealthHud.Bind(PlayerState);
            enemyHealthHud.Bind(EnemyState);
            RegisterStateListeners();
            SetResult("Session reset.");
            RefreshAllDisplays();

            if (cardBattleHud != null)
            {
                bool hudBound = cardBattleHud.Bind(
                        BattleContext,
                        DeckRuntime,
                        CardBattleController,
                        CardTurnController,
                        damageResolver);
                if (!hudBound)
                {
                    Debug.LogError(
                        "The CARD-008 battle HUD could not bind the demo runtime. "
                        + "Legacy verification controls remain available.",
                        this);
                    SetResult(
                        "Card HUD binding failed. Check Console and Inspector references.");
                }

            }
        }

        /// <summary>
        /// Recreates only the transient card runtime. Battle-owned combatants,
        /// card-pattern cursor, statuses, and Block runtimes remain unchanged.
        /// </summary>
        public void ReenterSelectedEnemy()
        {
            if (!HasConfiguredContent() || BattleContext == null)
            {
                return;
            }

            StartConfiguredSession();
            SetResult($"Re-entered {SelectedEnemyDefinition.DisplayName}.");
        }

        public void SelectNextEnemy()
        {
            if (!HasConfiguredContent() || enemyStates.Count == 0)
            {
                return;
            }

            selectedEnemyIndex = (selectedEnemyIndex + 1) % enemyStates.Count;
            StartConfiguredSession();
            SetResult($"Selected {SelectedEnemyDefinition.DisplayName}.");
        }

        private void ResetConfiguredSession()
        {
            if (!CardDeckProfileSnapshotFactory.TryCreate(
                    commonStarterDeckProfile,
                    out _,
                    out string profileError))
            {
                throw new InvalidOperationException(
                    "The Dev_CoreCard common deck profile is invalid: " + profileError);
            }

            PlayerState = new PlayerState(InitialHealth);
            for (int index = 0; index < enemyDefinitions.Length; index++)
            {
                EnemyData definition = enemyDefinitions[index];
                EnemyCardPatternValidator.EnsureValid(definition.CardPattern);
                enemyStates.Add(
                    new EnemyState(
                        $"core-card-{index}",
                        definition.Id,
                        definition.MaxHealth));
            }

            selectedEnemyIndex = 0;
            EnemyState = enemyStates[selectedEnemyIndex];
            BattleContext = new BattleContext(PlayerState, enemyStates)
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = EnemyState
            };
            blockRuntimeRegistry = new CombatantBlockRuntimeRegistry(BattleContext);
            weaponInventory = new WeaponInventory();
            weaponInventory.TryRegister(StandardWeaponIds.Pistol);

            playerHealthHud.Bind(PlayerState);
            StartConfiguredSession();
            RegisterStateListeners();
            SetResult("Common 10-card pattern session reset.");
            RefreshAllDisplays();
        }

        private void StartConfiguredSession()
        {
            CardModeSession?.Dispose();
            CardModeSession = null;
            cardBattleHud?.Unbind();
            UnregisterStateListeners();

            EnemyState = enemyStates[selectedEnemyIndex];
            EnemyData definition = enemyDefinitions[selectedEnemyIndex];
            EnemyActionData action = definition.ActionList != null
                && definition.ActionList.Length > 0
                ? definition.ActionList[0]
                : null;
            if (action == null)
            {
                throw new InvalidOperationException(
                    $"{definition.name} requires at least one action-mode action "
                    + "for the shared card-session entry contract.");
            }

            if (!CardDeckProfileSnapshotFactory.TryCreate(
                    commonStarterDeckProfile,
                    out CardDeckProfileSnapshot deck,
                    out string deckError))
            {
                throw new InvalidOperationException(
                    "The Dev_CoreCard common deck profile is invalid: " + deckError);
            }

            BattleContext.CurrentBattleMode = BattleMode.CardMode;
            BattleContext.IsCardDuelActive = true;
            BattleContext.SelectedCardTarget = EnemyState;
            CardModeSession = new CardModeSessionInitializer(
                    damageResolver,
                    basicAttackCardCatalog,
                    new BasicAttackDeckResolver(),
                    Mathf.Max(1, playerBlockDurationTurns))
                .Create(
                    BattleContext,
                    deck.Cards,
                    deck.RequiredBasicAttackSlotCount,
                    weaponInventory,
                    EnemyState,
                    action,
                    definition.CardPattern,
                    new SessionRandomProvider(12345 + selectedEnemyIndex),
                    blockRuntimeRegistry.GetOrCreate(PlayerState),
                    blockRuntimeRegistry.GetOrCreate(EnemyState));
            DeckRuntime = CardModeSession.DeckRuntime;
            CardBattleController = CardModeSession.CardBattleController;
            CardTurnController = CardModeSession.CardTurnController;

            enemyHealthHud.Bind(EnemyState);
            RegisterStateListeners();
            RefreshSelectedEnemyDisplay();
            if (cardBattleHud != null
                && !cardBattleHud.Bind(
                    BattleContext,
                    DeckRuntime,
                    CardBattleController,
                    CardTurnController,
                    damageResolver))
            {
                throw new InvalidOperationException(
                    "The Dev_CoreCard modern card HUD could not bind the pattern session.");
            }
        }

        private CardData CreateSlotCard()
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = BasicAttackCardCatalog.SlotCardId;
            card.DisplayName = "Basic Attack Slot";
            card.Cost = 0;
            card.CardType = CardType.Slot;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = Array.Empty<CardEffectData>();
            runtimeDefinitions.Add(card);
            return card;
        }

        public void Shuffle()
        {
            DeckRuntime?.ShuffleDrawPile();
            SetResult("Draw pile shuffled.");
            RefreshCardDisplays();
        }

        public void DrawFive()
        {
            if (DeckRuntime == null)
            {
                return;
            }

            int drawn = DeckRuntime.Draw(5);
            SetResult($"Drew {drawn} card(s).");
            RefreshCardDisplays();
        }

        public void PlayFirstAttack()
        {
            CardRuntime card = FindFirstCardInHand(CardType.Attack);
            if (card == null)
            {
                SetResult("Play Attack failed: no attack card in hand.");
                return;
            }

            CardPlayResult result =
                CardBattleController.TryPlayAttackCard(card, EnemyState);
            if (!result.Succeeded)
            {
                SetResult($"Play Attack failed: {result.FailureReason}.");
            }
        }

        public void PlayFirstDefense()
        {
            CardRuntime card = FindFirstCardInHand(CardType.Defense);
            if (card == null)
            {
                SetResult("Play Defense failed: no defense card in hand.");
                return;
            }

            CardPlayResult result =
                CardBattleController.TryPlayDefenseCard(card);
            if (!result.Succeeded)
            {
                SetResult($"Play Defense failed: {result.FailureReason}.");
            }
        }

        public void DiscardHand()
        {
            if (DeckRuntime == null)
            {
                return;
            }

            int discarded = DeckRuntime.DiscardHand();
            SetResult($"Discarded {discarded} card(s).");
            RefreshCardDisplays();
        }

        public void RefreshEnergy()
        {
            DeckRuntime?.RefreshEnergy();
            SetResult("Energy refreshed.");
            RefreshEnergyDisplay();
        }

        public void DamagePlayer()
        {
            if (PlayerState == null)
            {
                return;
            }

            DamageResult result = damageResolver.Resolve(
                new DamageRequest(
                    "card-dev-enemy-attack",
                    "player",
                    PlayerDamageAmount),
                PlayerState,
                EnemyState);
            SetResult(
                $"Enemy damage: {result.BlockedDamage} blocked, {result.HealthDamage} health.");
        }

        public void DamageEnemy()
        {
            if (EnemyState == null)
            {
                return;
            }

            DamageResult result = damageResolver.Resolve(
                new DamageRequest(
                    "card-dev-projectile",
                    EnemyState.EnemyId,
                    ProjectileDamageAmount),
                EnemyState,
                PlayerState);
            SetResult($"Projectile damage: {result.HealthDamage} health.");
        }

        /// <summary>
        /// Development-only visual fixture for verifying the direct-hit Block
        /// break presentation without relying on the current hand contents.
        /// </summary>
        public void PreviewShieldBreak()
        {
            if (PlayerState == null || PlayerBlockRuntime == null)
            {
                return;
            }

            PlayerBlockRuntime.Grant(BlockAmount, playerBlockDurationTurns);
            DamagePlayer();
        }

        private void Awake()
        {
            if (HasValidReferences())
            {
                isInitialized = true;
                ResetSession();
            }
        }

        private void Start()
        {
            if (!isInitialized)
            {
                Debug.LogError(
                    "CardRuntimeDemoController could not initialize because one or more legacy verification references are missing.",
                    this);
            }
        }

        private void OnEnable()
        {
            if (!isInitialized)
            {
                return;
            }

            RegisterButtonListeners();
            RegisterStateListeners();
            RefreshAllDisplays();
        }

        private void OnDisable()
        {
            UnregisterButtonListeners();
            UnregisterStateListeners();
        }

        private void OnDestroy()
        {
            UnregisterButtonListeners();
            UnregisterStateListeners();
            playerHealthHud?.Unbind();
            enemyHealthHud?.Unbind();
            cardBattleHud?.Unbind();
            CardModeSession?.Dispose();
            CardModeSession = null;
            blockRuntimeRegistry?.Dispose();
            blockRuntimeRegistry = null;
            DestroyRuntimeDefinitions();
        }

        private CardData CreateCard(
            string id,
            string displayName,
            CardType cardType,
            CardTargetType targetType,
            CardEffectType effectType,
            CardTargetRule targetRule,
            int baseValue)
        {
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            effect.name = id + "-effect";
            effect.EffectType = effectType;
            effect.BaseValue = baseValue;
            effect.Duration = 0f;
            effect.StackCount = 1;
            effect.TargetRule = targetRule;
            runtimeDefinitions.Add(effect);

            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.name = id;
            card.Id = id;
            card.DisplayName = displayName;
            card.Description = "Runtime-only verification card.";
            card.Cost = 1;
            card.CardType = cardType;
            card.TargetType = targetType;
            card.Effects = new[] { effect };
            card.Rarity = CardRarity.Common;
            card.Tags = Array.Empty<string>();
            runtimeDefinitions.Add(card);
            return card;
        }

        private EnemyActionData CreateEnemyAttackAction()
        {
            EnemyActionData action =
                ScriptableObject.CreateInstance<EnemyActionData>();
            action.name = "card-dev-enemy-action";
            action.Id = "card-dev-enemy-attack";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = 3;
            action.HitCount = 1;
            action.BlockAmount = 0;
            action.SelectionWeight = 1f;
            runtimeDefinitions.Add(action);
            return action;
        }

        private void SelectEnemyAttackIntent()
        {
            if (enemyAttackAction == null)
            {
                return;
            }

            int hitCount = enemyIntentRandomProvider.Range(1, 4);
            if (hitCount < 1 || hitCount > 3)
            {
                throw new InvalidOperationException(
                    $"The enemy intent random provider returned {hitCount}; "
                    + "expected a value in [1, 4).");
            }

            enemyAttackAction.DamagePerHit = 3;
            enemyAttackAction.HitCount = hitCount;
        }

        private CardRuntime FindFirstCardInHand(CardType type)
        {
            if (DeckRuntime == null)
            {
                return null;
            }

            for (int index = 0; index < DeckRuntime.Hand.Count; index++)
            {
                CardRuntime card = DeckRuntime.Hand[index];
                if (card.Data.CardType == type)
                {
                    return card;
                }
            }

            return null;
        }

        private void RegisterButtonListeners()
        {
            if (areButtonListenersRegistered || !HasValidReferences())
            {
                return;
            }

            resetButton.onClick.AddListener(ResetSession);
            shuffleButton.onClick.AddListener(Shuffle);
            drawButton.onClick.AddListener(DrawFive);
            playAttackButton.onClick.AddListener(PlayFirstAttack);
            playDefenseButton.onClick.AddListener(PlayFirstDefense);
            discardHandButton.onClick.AddListener(DiscardHand);
            refreshEnergyButton.onClick.AddListener(RefreshEnergy);
            damagePlayerButton.onClick.AddListener(DamagePlayer);
            damageEnemyButton.onClick.AddListener(DamageEnemy);
            shieldBreakPreviewButton?.onClick.AddListener(PreviewShieldBreak);
            nextEnemyButton?.onClick.AddListener(SelectNextEnemy);
            reenterCardModeButton?.onClick.AddListener(ReenterSelectedEnemy);
            areButtonListenersRegistered = true;
        }

        private void UnregisterButtonListeners()
        {
            if (!areButtonListenersRegistered)
            {
                return;
            }

            resetButton?.onClick.RemoveListener(ResetSession);
            shuffleButton?.onClick.RemoveListener(Shuffle);
            drawButton?.onClick.RemoveListener(DrawFive);
            playAttackButton?.onClick.RemoveListener(PlayFirstAttack);
            playDefenseButton?.onClick.RemoveListener(PlayFirstDefense);
            discardHandButton?.onClick.RemoveListener(DiscardHand);
            refreshEnergyButton?.onClick.RemoveListener(RefreshEnergy);
            damagePlayerButton?.onClick.RemoveListener(DamagePlayer);
            damageEnemyButton?.onClick.RemoveListener(DamageEnemy);
            shieldBreakPreviewButton?.onClick.RemoveListener(PreviewShieldBreak);
            nextEnemyButton?.onClick.RemoveListener(SelectNextEnemy);
            reenterCardModeButton?.onClick.RemoveListener(ReenterSelectedEnemy);
            areButtonListenersRegistered = false;
        }

        private void RegisterStateListeners()
        {
            if (areStateListenersRegistered
                || PlayerState == null
                || EnemyState == null
                || DeckRuntime == null
                || CardBattleController == null
                || CardTurnController == null)
            {
                return;
            }

            PlayerState.OnHealthChanged += HandleHealthChanged;
            PlayerState.OnBlockChanged += HandleBlockChanged;
            EnemyState.OnHealthChanged += HandleHealthChanged;
            DeckRuntime.OnEnergyChanged += HandleEnergyChanged;
            DeckRuntime.OnCardsChanged += HandleCardsChanged;
            CardBattleController.OnCardPlayed += HandleCardPlayed;
            CardTurnController.OnPhaseChanged += HandleCardTurnPhaseChanged;
            areStateListenersRegistered = true;
        }

        private void UnregisterStateListeners()
        {
            if (!areStateListenersRegistered)
            {
                return;
            }

            if (PlayerState != null)
            {
                PlayerState.OnHealthChanged -= HandleHealthChanged;
                PlayerState.OnBlockChanged -= HandleBlockChanged;
            }

            if (EnemyState != null)
            {
                EnemyState.OnHealthChanged -= HandleHealthChanged;
            }

            if (DeckRuntime != null)
            {
                DeckRuntime.OnEnergyChanged -= HandleEnergyChanged;
                DeckRuntime.OnCardsChanged -= HandleCardsChanged;
            }

            if (CardBattleController != null)
            {
                CardBattleController.OnCardPlayed -= HandleCardPlayed;
            }

            if (CardTurnController != null)
            {
                CardTurnController.OnPhaseChanged -= HandleCardTurnPhaseChanged;
            }

            areStateListenersRegistered = false;
        }

        private void HandleCardTurnPhaseChanged(CardTurnPhase phase)
        {
            if (phase == CardTurnPhase.PlayerCardPhase)
            {
                SelectEnemyAttackIntent();
            }
        }

        private void HandleHealthChanged(HealthChangedEventArgs args)
        {
            RefreshAllDisplays();
        }

        private void HandleBlockChanged(BlockChangedEventArgs args)
        {
            RefreshBlockDisplay();
        }

        private void HandleEnergyChanged(EnergyChangedEventArgs args)
        {
            RefreshEnergyDisplay();
        }

        private void HandleCardsChanged()
        {
            RefreshCardDisplays();
        }

        private void HandleCardPlayed(CardPlayResult result)
        {
            if (result.BlockGained > 0)
            {
                SetResult(
                    $"Played {result.Card.Data.DisplayName}: gained {result.BlockGained} block.");
                return;
            }

            int totalDamage = 0;
            for (int index = 0; index < result.DamageResults.Count; index++)
            {
                totalDamage += result.DamageResults[index].HealthDamage;
            }

            SetResult(
                $"Played {result.Card.Data.DisplayName}: dealt {totalDamage} damage.");
        }

        private void RefreshAllDisplays()
        {
            RefreshBlockDisplay();
            RefreshEnergyDisplay();
            RefreshCardDisplays();
            RefreshSelectedEnemyDisplay();
        }

        private void RefreshSelectedEnemyDisplay()
        {
            if (selectedEnemyText == null)
            {
                return;
            }

            selectedEnemyText.text = SelectedEnemyDefinition == null
                ? "Enemy: runtime placeholder"
                : $"Enemy {selectedEnemyIndex + 1}/{enemyDefinitions.Length}: "
                    + SelectedEnemyDefinition.DisplayName;
        }

        private void RefreshBlockDisplay()
        {
            if (blockText != null)
            {
                blockText.text = $"Block: {PlayerState?.Block ?? 0}";
            }
        }

        private void RefreshEnergyDisplay()
        {
            if (energyText != null)
            {
                energyText.text = DeckRuntime == null
                    ? "0"
                    : DeckRuntime.CurrentEnergy.ToString();
            }
        }

        private void RefreshCardDisplays()
        {
            if (pileText == null || handText == null)
            {
                return;
            }

            if (DeckRuntime == null)
            {
                pileText.text =
                    "Total 0 | Draw 0 | Hand 0 | Discard 0 | Exhaust 0";
                handText.text = "Hand: (empty)";
                return;
            }

            pileText.text =
                $"Total {GetTotalCardCount()} | Draw {DeckRuntime.DrawPile.Count} | "
                + $"Hand {DeckRuntime.Hand.Count} | "
                + $"Discard {DeckRuntime.DiscardPile.Count} | "
                + $"Exhaust {DeckRuntime.ExhaustPile.Count}";

            if (DeckRuntime.Hand.Count == 0)
            {
                handText.text = "Hand: (empty)";
                return;
            }

            var builder = new StringBuilder("Hand: ");
            for (int index = 0; index < DeckRuntime.Hand.Count; index++)
            {
                if (index > 0)
                {
                    builder.Append(" | ");
                }

                CardRuntime card = DeckRuntime.Hand[index];
                builder.Append(card.Data.DisplayName);
                builder.Append(" [");
                builder.Append(card.Data.Cost);
                builder.Append(']');
            }

            handText.text = builder.ToString();
        }

        private int GetTotalCardCount()
        {
            return DeckRuntime == null
                ? 0
                : DeckRuntime.DrawPile.Count
                    + DeckRuntime.Hand.Count
                    + DeckRuntime.DiscardPile.Count
                    + DeckRuntime.ExhaustPile.Count;
        }

        private void SetResult(string message)
        {
            LastResult = message ?? string.Empty;
            if (resultText != null)
            {
                resultText.text = "Result: " + LastResult;
            }
        }

        private void DestroyRuntimeDefinitions()
        {
            for (int index = 0; index < runtimeDefinitions.Count; index++)
            {
                ScriptableObject definition = runtimeDefinitions[index];
                if (definition == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(definition);
                }
                else
                {
                    DestroyImmediate(definition);
                }
            }

            runtimeDefinitions.Clear();
        }

        private bool HasValidReferences()
        {
            return playerHealthHud != null
                && enemyHealthHud != null
                && blockText != null
                && energyText != null
                && pileText != null
                && handText != null
                && resultText != null
                && resetButton != null
                && shuffleButton != null
                && drawButton != null
                && playAttackButton != null
                && playDefenseButton != null
                && discardHandButton != null
                && refreshEnergyButton != null
                && damagePlayerButton != null
                && damageEnemyButton != null;
        }

        private bool HasConfiguredContent()
        {
            if (commonStarterDeckProfile == null
                || basicAttackCardCatalog == null
                || enemyDefinitions == null
                || enemyDefinitions.Length != 11)
            {
                return false;
            }

            for (int index = 0; index < enemyDefinitions.Length; index++)
            {
                EnemyData definition = enemyDefinitions[index];
                if (definition == null
                    || definition.CardPattern == null
                    || definition.ActionList == null
                    || definition.ActionList.Length == 0)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
