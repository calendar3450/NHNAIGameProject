using System;

namespace Game.Cards
{
    /// <summary>
    /// Owns the transient runtime objects created for one card-mode entry.
    /// It deliberately does not own the surrounding battle mode, target selection, or UI.
    /// </summary>
    public sealed class CardModeSession : IDisposable
    {
        private bool _isDisposed;

        internal CardModeSession(
            DeckRuntime deckRuntime,
            CardBattleController cardBattleController,
            CardTurnController cardTurnController)
        {
            DeckRuntime = deckRuntime ?? throw new ArgumentNullException(nameof(deckRuntime));
            CardBattleController = cardBattleController
                ?? throw new ArgumentNullException(nameof(cardBattleController));
            CardTurnController = cardTurnController
                ?? throw new ArgumentNullException(nameof(cardTurnController));
        }

        public DeckRuntime DeckRuntime { get; }

        public CardBattleController CardBattleController { get; }

        public CardTurnController CardTurnController { get; }

        public bool IsDisposed => _isDisposed;

        /// <summary>
        /// Releases subscriptions owned by the transient card turn runtime.
        /// This is idempotent and does not alter mode, target, or battle-result fields.
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            CardTurnController.Dispose();
            _isDisposed = true;
        }
    }
}
