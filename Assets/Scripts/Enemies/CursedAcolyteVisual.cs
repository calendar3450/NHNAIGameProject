namespace Game.Enemies
{
    /// <summary>
    /// 저주받은 수행자 표현 컴포넌트 — 로직은 EnemySpriteVisual 공통.
    /// 후드 아래 호박색 눈이 빛나는 정면 대칭 실루엣이라 시트 1장으로
    /// 모든 이동 방향을 커버하고, 수평 이동 시 flipX로 권총 방향만 미러링된다.
    /// </summary>
    public sealed class CursedAcolyteVisual : EnemySpriteVisual
    {
    }
}
