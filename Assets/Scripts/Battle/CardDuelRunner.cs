using System;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using Game.Infrastructure.Randomness;
using Game.UI.Cards;
using Game.Weapons;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// Scene-facing facade for the reusable card-mode session lifecycle.
    /// It owns exactly one CardModeSession and one HUD binding at a time.
    /// </summary>
    public sealed class CardDuelRunner : MonoBehaviour
    {
        [SerializeField] private CardBattleHudPresenter _hud;

        [Tooltip("시작 덱 구성 — 런 시작 시 PlayerDeck의 시드가 되며, 이후 보상 카드가 누적된다 (중복 참조 = 같은 카드 여러 장)")]
        [SerializeField] private CardData[] _deckComposition;

        [SerializeField] private CardDeckProfileData _starterDeckProfile;

        [Tooltip("Use a repeatable shuffle seed in development comparison Scenes.")]
        [SerializeField] private bool _useFixedSessionSeed;

        [SerializeField] private int _fixedSessionSeed = 12345;

        public bool IsRunning => Session != null;
        public bool CanChooseStarterDeckProfile =>
            Session == null
            && RunProgress.CurrentFloor == 1
            && string.IsNullOrWhiteSpace(SelectedDeckProfileId);
        public bool CanStartDuel =>
            !IsRunning
            && _playerDeck != null
            && _playerDeck.Cards.Count >= CardTurnController.CardsPerTurn;
        public string SelectedDeckProfileId { get; private set; } = string.Empty;
        public int RequiredBasicAttackSlotCount { get; private set; }

        public CardModeSession Session { get; private set; }

        public DeckRuntime Deck =>
            Session != null ? Session.DeckRuntime : null;

        public CardTurnController TurnController =>
            Session != null ? Session.CardTurnController : null;

        /// <summary>런 전체에서 유지되는 보유 카드 목록. 보상 카드는 여기에 추가된다 (M7).</summary>
        public PlayerDeck PlayerDeck => _playerDeck;

        private PlayerDeck _playerDeck;

        private void Awake()
        {
            // 층 이동(씬 재로드) 시 RunProgress에 실려 온 덱이 있으면 이어받는다 — 없으면 시작 덱 시드 (M7)
            CarriedDeckState carried = RunProgress.ConsumeCarriedDeckState();
            if (carried != null)
            {
                _playerDeck = new PlayerDeck(carried.Cards);
                SelectedDeckProfileId = carried.ProfileId;
                RequiredBasicAttackSlotCount =
                    carried.RequiredBasicAttackSlotCount;
                return;
            }

            string profileError = string.Empty;
            if (_starterDeckProfile != null
                && TryApplyProfile(_starterDeckProfile, out profileError))
            {
                return;
            }

            if (_starterDeckProfile != null)
            {
                Debug.LogError(
                    "[CardDuelRunner] Starter profile is invalid: " + profileError,
                    this);
            }

            _playerDeck = new PlayerDeck(
                _deckComposition ?? Array.Empty<CardData>());
        }

        public bool TrySelectStarterDeckProfile(
            CardDeckProfileData profile,
            out string error)
        {
            if (Session != null)
            {
                error = "A deck profile cannot change during an active card session.";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(SelectedDeckProfileId))
            {
                if (profile != null
                    && profile.Id == SelectedDeckProfileId)
                {
                    error = string.Empty;
                    return true;
                }

                error = "The selected deck profile is immutable for the current run.";
                return false;
            }

            if (!CanChooseStarterDeckProfile)
            {
                error = "A deck profile can only be selected at the start of a run.";
                return false;
            }

            return TryApplyProfile(profile, out error);
        }

        public void ConfigureComparisonSeed(bool useFixedSeed, int seed)
        {
            if (Session != null)
            {
                throw new InvalidOperationException(
                    "The comparison seed cannot change during an active card session.");
            }

            _useFixedSessionSeed = useFixedSeed;
            _fixedSessionSeed = seed;
        }

        private bool TryApplyProfile(
            CardDeckProfileData profile,
            out string error)
        {
            if (profile == null)
            {
                error = "Deck profile is required.";
                return false;
            }

            if (!CardDeckProfileSnapshotFactory.TryCreate(
                    profile,
                    out CardDeckProfileSnapshot snapshot,
                    out error))
            {
                return false;
            }

            _playerDeck = new PlayerDeck(snapshot.Cards);
            SelectedDeckProfileId = snapshot.ProfileId;
            RequiredBasicAttackSlotCount =
                snapshot.RequiredBasicAttackSlotCount;
            return true;
        }

        /// <summary>
        /// Starts a duel using dependencies owned by the surrounding battle composition.
        /// The runner never creates a second DamageResolver or weapon authority.
        /// </summary>
        public bool StartDuel(
            BattleContext context,
            EnemyState target,
            EnemyActionData enemyAction,
            EnemyCardPatternData enemyCardPattern,
            WeaponInventory weaponInventory,
            DamageResolver damageResolver,
            BasicAttackCardCatalog basicAttackCardCatalog,
            BasicAttackDeckResolver basicAttackDeckResolver,
            BlockRuntime playerBlockRuntime,
            BlockRuntime enemyBlockRuntime)
        {
            if (weaponInventory == null
                || damageResolver == null
                || basicAttackCardCatalog == null
                || basicAttackDeckResolver == null
                || playerBlockRuntime == null
                || enemyBlockRuntime == null)
            {
                Debug.LogError(
                    "[CardDuelRunner] Weapon, damage, catalog, deck resolver, "
                    + "or player block dependency is not assigned.",
                    this);
                return false;
            }

            return StartDuelCore(
                context,
                target,
                enemyAction,
                enemyCardPattern,
                weaponInventory,
                damageResolver,
                basicAttackCardCatalog,
                basicAttackDeckResolver,
                playerBlockRuntime,
                enemyBlockRuntime);
        }

        private bool StartDuelCore(
            BattleContext context,
            EnemyState target,
            EnemyActionData enemyAction,
            EnemyCardPatternData enemyCardPattern,
            WeaponInventory weaponInventory,
            DamageResolver damageResolver,
            BasicAttackCardCatalog basicAttackCardCatalog,
            BasicAttackDeckResolver basicAttackDeckResolver,
            BlockRuntime playerBlockRuntime,
            BlockRuntime enemyBlockRuntime)
        {
            if (context == null || target == null || enemyAction == null)
            {
                Debug.LogError(
                    "[CardDuelRunner] context, target 또는 EnemyActionData가 없습니다",
                    this);
                return false;
            }

            if (_hud == null
                || _playerDeck == null
                || _playerDeck.Cards.Count < CardTurnController.CardsPerTurn)
            {
                Debug.LogError(
                    "[CardDuelRunner] HUD 또는 시작 덱 구성이 올바르지 않습니다",
                    this);
                return false;
            }

            EndDuel();
            CardModeSession session = null;
            try
            {
                var initializer = new CardModeSessionInitializer(
                    damageResolver,
                    basicAttackCardCatalog,
                    basicAttackDeckResolver);
                IRandomProvider randomProvider = _useFixedSessionSeed
                    ? new SessionRandomProvider(_fixedSessionSeed)
                    : new SessionRandomProvider();
                session = RequiredBasicAttackSlotCount > 0
                    ? enemyCardPattern != null
                        ? initializer.Create(
                            context,
                            _playerDeck.Cards,
                            RequiredBasicAttackSlotCount,
                            weaponInventory,
                            target,
                            enemyAction,
                            enemyCardPattern,
                            randomProvider,
                            playerBlockRuntime,
                            enemyBlockRuntime)
                        : initializer.Create(
                            context,
                            _playerDeck.Cards,
                            RequiredBasicAttackSlotCount,
                            weaponInventory,
                            target,
                            enemyAction,
                            randomProvider,
                            playerBlockRuntime,
                            enemyBlockRuntime)
                    : enemyCardPattern != null
                        ? initializer.Create(
                            context,
                            _playerDeck.Cards,
                            weaponInventory,
                            target,
                            enemyAction,
                            enemyCardPattern,
                            randomProvider,
                            playerBlockRuntime,
                            enemyBlockRuntime)
                        : initializer.Create(
                            context,
                            _playerDeck.Cards,
                            weaponInventory,
                            target,
                            enemyAction,
                            randomProvider,
                            playerBlockRuntime,
                            enemyBlockRuntime);

                if (!_hud.Bind(
                        context,
                        session.DeckRuntime,
                        session.CardBattleController,
                        session.CardTurnController,
                        damageResolver))
                {
                    throw new InvalidOperationException(
                        "Card battle HUD could not bind to the new session.");
                }

                session.CardTurnController.OnObserverException +=
                    HandleObserverException;
                Session = session;
                return true;
            }
            catch (Exception exception)
            {
                _hud.Unbind();
                session?.Dispose();
                Debug.LogException(exception, this);
                return false;
            }
        }

        public bool TrySpendReturnCost(int energyCost)
        {
            return Deck != null && Deck.TrySpendEnergy(energyCost);
        }

        public void EndDuel()
        {
            _hud?.Unbind();
            if (Session != null)
            {
                Session.CardTurnController.OnObserverException -=
                    HandleObserverException;
            }
            Session?.Dispose();
            Session = null;
        }

        private void HandleObserverException(Exception exception)
        {
            Debug.LogException(exception, this);
        }

        private void OnDisable()
        {
            EndDuel();
        }
    }
}
