namespace Game.Cards
{
    public enum CardTurnFailureReason
    {
        None,
        BattleEnded,
        PlayerDead,
        NotInCardMode,
        CardDuelInactive,
        TargetMissing,
        TargetNotSelected,
        TargetDead,
        InvalidPhase,
        InvalidEnemyAction
    }
}
