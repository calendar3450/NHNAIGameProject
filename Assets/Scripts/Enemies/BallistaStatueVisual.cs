namespace Game.Enemies
{
    /// <summary>
    /// 고정 저격형 발리스타 석상 표현 컴포넌트 — 로직은 EnemySpriteVisual 공통.
    /// 석상은 Rigidbody2D가 없어 flipX 미러링이 동작하지 않는다 (항상 정면).
    /// 붉은 조준 렌즈가 레이저 조준선 색 언어와 맞춰져 있다.
    /// </summary>
    public sealed class BallistaStatueVisual : EnemySpriteVisual
    {
    }
}
