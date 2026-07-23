namespace Game.Cards
{
    /// <summary>
    /// Describes why an attack card request was rejected without changing battle state.
    /// </summary>
    public enum CardPlayFailureReason
    {
        None,
        BattleEnded,
        PlayerDead,
        NotInCardMode,
        CardDuelInactive,
        CardMissing,
        CardNotInHand,
        UnsupportedCard,
        UnsupportedEffect,
        TargetMissing,
        TargetNotSelected,
        TargetDead,
        InsufficientEnergy,
        CardTurnLocked
    }
}
