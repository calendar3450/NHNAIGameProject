using Game.Core.Runtime;

namespace Game.Cards
{
    public sealed class CardTurnResult
    {
        internal CardTurnResult(
            CardTurnFailureReason failureReason,
            int cardsDrawn = 0,
            int cardsDiscarded = 0,
            EnemyActionResult enemyActionResult = null,
            int completedTurns = 0,
            BattleResult battleResult = BattleResult.None)
        {
            FailureReason = failureReason;
            CardsDrawn = cardsDrawn;
            CardsDiscarded = cardsDiscarded;
            EnemyActionResult = enemyActionResult;
            CompletedTurns = completedTurns;
            BattleResult = battleResult;
        }

        public bool Succeeded => FailureReason == CardTurnFailureReason.None;
        public CardTurnFailureReason FailureReason { get; }
        public int CardsDrawn { get; }
        public int CardsDiscarded { get; }
        public EnemyActionResult EnemyActionResult { get; }
        public int CompletedTurns { get; }
        public BattleResult BattleResult { get; }
    }
}
