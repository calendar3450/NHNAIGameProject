namespace Game.Cards.Presentation
{
    public enum CardEnemyTurnPresentationState
    {
        NotStarted,
        Windup,
        WaitingForGate,
        Completed,
        FailedBeforeImpact,
        FailedAfterImpact,
        Cancelled
    }
}
