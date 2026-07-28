namespace Game.Enemies
{
    /// <summary>
    /// 성화 혼불 표현 컴포넌트 — 로직은 EnemySpriteVisual 공통.
    /// 전방향 대칭 불꽃이라 시트 1장으로 모든 이동 방향을 커버하고,
    /// 수평 이동 시 flipX로 눈 위치만 미러링된다.
    /// </summary>
    public sealed class FlameWispVisual : EnemySpriteVisual
    {
    }
}
