namespace Game.Enemies
{
    /// <summary>
    /// 고정 포탑형 골렘 표현 컴포넌트 — 로직은 EnemySpriteVisual 공통.
    /// 골렘은 Rigidbody2D가 없어 flipX 미러링이 동작하지 않는다 (항상 정면).
    /// </summary>
    public sealed class GolemTurretVisual : EnemySpriteVisual
    {
    }
}
