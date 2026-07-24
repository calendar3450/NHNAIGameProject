using System;
using Game.Core.Runtime;

namespace Game.Items
{
    /// <summary>
    /// 아이템 적용에 필요한 대상 상태 묶음.
    /// 무기 교체 훅은 총기 획득 마일스톤에서 이 컨텍스트에 추가한다 (확장 시임).
    /// </summary>
    public sealed class ItemApplyContext
    {
        public ItemApplyContext(PlayerState playerState)
        {
            PlayerState = playerState ?? throw new ArgumentNullException(nameof(playerState));
        }

        public PlayerState PlayerState { get; }
    }
}
