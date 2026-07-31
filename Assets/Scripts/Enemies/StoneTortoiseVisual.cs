namespace Game.Enemies
{
    /// <summary>
    /// 석조 현무 표현 컴포넌트 — 로직은 EnemySpriteVisual 공통.
    /// 정면 대칭 석상이라 시트 1장으로 모든 이동 방향을 커버하고,
    /// 수평 이동 시 flipX로 이끼/녹 자국만 미러링된다.
    /// 발사 시 등껍질의 파문 룬이 타오르며 충격파가 물결처럼 퍼진다.
    /// </summary>
    public sealed class StoneTortoiseVisual : EnemySpriteVisual
    {
    }
}
