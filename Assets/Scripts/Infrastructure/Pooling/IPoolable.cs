namespace Game.Infrastructure.Pooling
{
    /// <summary>풀에서 꺼내지고 반환될 때 상태를 초기화하기 위한 계약 (TECH_ARCHITECTURE 17.2).</summary>
    public interface IPoolable
    {
        void OnSpawned();

        void OnDespawned();
    }
}
