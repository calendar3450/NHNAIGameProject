namespace Game.Core.Runtime
{
    /// <summary>
    /// 전투 통계 (TECH_ARCHITECTURE 8.2).
    /// M1에서는 자리만 두며 집계 연결은 후속 마일스톤에서 수행한다.
    /// </summary>
    public sealed class BattleStatistics
    {
        public int TotalDamageDealt { get; set; }

        public int TotalDamageTaken { get; set; }
    }
}
