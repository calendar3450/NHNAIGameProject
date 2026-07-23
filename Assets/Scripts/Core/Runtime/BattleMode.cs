namespace Game.Core.Runtime
{
    /// <summary>
    /// 전투 상태 머신의 상태 값 (TECH_ARCHITECTURE 7.1).
    /// M1에서는 값 정의만 사용하며 상태 전환 로직은 M4~M5에서 구현한다.
    /// </summary>
    public enum BattleMode
    {
        BattleInitializing,
        ActionMode,
        CardTargetSelection,
        ModeTransitionToCard,
        CardMode,
        ModeTransitionToAction,
        BattleResolving,
        BattleEnded
    }
}
