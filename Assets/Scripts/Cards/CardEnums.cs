namespace Game.Cards
{
    /// <summary>
    /// 카드가 담당하는 주된 전투 역할이다.
    /// </summary>
    public enum CardType
    {
        // Explicit values preserve existing serialized CardData assets.
        Attack = 0,
        Defense = 1,
        Utility = 2,
        Debuff = 3,

        // Permanent-deck placeholder. Slot cards must be resolved before DeckRuntime.
        Slot = 4
    }

    /// <summary>
    /// 카드 사용 시 선택해야 하는 대상 범위다.
    /// </summary>
    public enum CardTargetType
    {
        SingleEnemy,
        Self,
        AllEnemies
    }

    /// <summary>
    /// MVP에서 사용하는 카드 획득 희귀도다.
    /// </summary>
    public enum CardRarity
    {
        Common,
        Rare
    }

    /// <summary>
    /// 카드 Resolver가 해석할 개별 효과의 종류다.
    /// </summary>
    public enum CardEffectType
    {
        Damage = 0,
        GainBlock = 1,
        Draw = 2,
        ApplyStatus = 3,
        ModifyActionMode = 4,
        DamageFromBlock = 5,
        ConsumeBlock = 6,
        ExtendBlockLifetime = 7,
        ArmAttackReaction = 8,
        DrawIfStatusPresentAtStart = 9,
        TriggerStatus = 10,
        ConsumeStatusForDamage = 11
    }

    /// <summary>
    /// 개별 카드 효과가 적용되는 대상을 지정한다.
    /// </summary>
    public enum CardTargetRule
    {
        SelectedTarget,
        Self,
        AllEnemies
    }
}
