namespace Game.Enemies
{
    /// <summary>
    /// 부유형 감시 코어 표현 컴포넌트 — 로직은 EnemySpriteVisual 공통.
    /// 전방향 대칭 스프라이트라 시트 1장으로 모든 이동 방향을 커버하고,
    /// 수평 이동 시 flipX로 녹 얼룩만 미러링된다.
    /// </summary>
    public sealed class WatcherCoreVisual : EnemySpriteVisual
    {
    }
}
