namespace Game.ActionMode
{
    /// <summary>
    /// 탄환 피격 통지의 수신자. 구현체(ActionBattleController)만이 DamageRequest를 생성한다 —
    /// 탄환 자신은 체력을 수정하지 않는다 (TECH_ARCHITECTURE 14.2).
    /// </summary>
    public interface IProjectileHitSink
    {
        void HandleHit(Projectile projectile, CombatantBinder target);
    }
}
