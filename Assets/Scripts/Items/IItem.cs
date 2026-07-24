namespace Game.Items
{
    /// <summary>
    /// 플레이어가 획득할 수 있는 아이템의 공통 계약 (CONTENT_DATA 9.1, M7).
    /// 현재 구현체는 총기(<see cref="GunItem"/>)뿐이다 — 카드는 CardData 경로를 유지하고
    /// 이 인터페이스를 구현하지 않는다 (보상 시스템 설계 결정).
    /// </summary>
    public interface IItem
    {
        string Id { get; }

        string DisplayName { get; }

        /// <summary>플레이어에게 적용을 시도한다. 실패 시 사유를 반환한다.</summary>
        bool TryApply(ItemApplyContext context, out string error);
    }
}
