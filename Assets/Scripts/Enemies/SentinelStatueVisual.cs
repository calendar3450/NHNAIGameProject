namespace Game.Enemies
{
    /// <summary>
    /// 수호 석상 표현 컴포넌트 — 로직은 EnemySpriteVisual 공통.
    /// 접지형 석상이라 Rigidbody2D가 없어 flipX 미러링은 자연히 건너뛰고,
    /// 문양 눈 슬릿이 idle에서 맥동하다 발사 시 타오른다.
    /// </summary>
    public sealed class SentinelStatueVisual : EnemySpriteVisual
    {
    }
}
