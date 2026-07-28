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

        public bool IsRunning => Session != null;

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
            System.Collections.Generic.IReadOnlyList<CardData> carried =
                RunProgress.ConsumeCarriedDeck();
            _playerDeck = carried != null
                ? new PlayerDeck(carried)
                : new PlayerDeck(_deckComposition ?? Array.Empty<CardData>());
        }

        /// <summary>
        /// Starts a duel using dependencies owned by the surrounding battle composition.
        /// The runner never creates a second DamageResolver or weapon authority.
        /// </summary>
        public bool StartDuel(
            BattleContext context,
            EnemyState target,
            EnemyActionData enemyAction,
            WeaponInventory weaponInventory,
            DamageResolver damageResolver,
            BasicAttackCardCatalog basicAttackCardCatalog,
            BasicAttackDeckResolver basicAttackDeckResolver,
            BlockRuntime playerBlockRuntime)
        {
            if (weaponInventory == null
                || damageResolver == null
                || basicAttackCardCatalog == null
                || basicAttackDeckResolver == null
                || playerBlockRuntime == null)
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
                weaponInventory,
                damageResolver,
                basicAttackCardCatalog,
                basicAttackDeckResolver,
                playerBlockRuntime);
        }

        private bool StartDuelCore(
            BattleContext context,
            EnemyState target,
            EnemyActionData enemyAction,
            WeaponInventory weaponInventory,
            DamageResolver damageResolver,
            BasicAttackCardCatalog basicAttackCardCatalog,
            BasicAttackDeckResolver basicAttackDeckResolver,
            BlockRuntime playerBlockRuntime)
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
                session = initializer.Create(
                    context,
                    _playerDeck.Cards,
                    weaponInventory,
                    target,
                    enemyAction,
                    new SessionRandomProvider(),
                    playerBlockRuntime);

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
            Session?.Dispose();
            Session = null;
        }

        private void OnDisable()
        {
            EndDuel();
        }
    }
}
