using System;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using Game.UI.Cards;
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

        [Tooltip("카드 모드 진입마다 이 구성으로 새 덱을 만든다 (중복 참조 = 같은 카드 여러 장)")]
        [SerializeField] private CardData[] _deckComposition;

        public bool IsRunning => Session != null;

        public CardModeSession Session { get; private set; }

        public DeckRuntime Deck =>
            Session != null ? Session.DeckRuntime : null;

        public CardTurnController TurnController =>
            Session != null ? Session.CardTurnController : null;

        public bool StartDuel(
            BattleContext context,
            EnemyActionData enemyAction)
        {
            return StartDuel(
                context,
                context != null ? context.SelectedCardTarget : null,
                enemyAction);
        }

        public bool StartDuel(
            BattleContext context,
            EnemyState target,
            EnemyActionData enemyAction)
        {
            if (context == null || target == null || enemyAction == null)
            {
                Debug.LogError(
                    "[CardDuelRunner] context, target 또는 EnemyActionData가 없습니다",
                    this);
                return false;
            }

            if (_hud == null
                || _deckComposition == null
                || _deckComposition.Length < CardTurnController.CardsPerTurn)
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
                var initializer = new CardModeSessionInitializer();
                session = initializer.Create(
                    context,
                    _deckComposition,
                    target,
                    enemyAction,
                    new UnityRandomProvider());

                if (!_hud.Bind(
                        context,
                        session.DeckRuntime,
                        session.CardBattleController,
                        session.CardTurnController))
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
