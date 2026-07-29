using System;
using Game.Core.Runtime;
using Game.Weapons;

namespace Game.Items
{
    /// <summary>
    /// 아이템 적용에 필요한 대상 상태 묶음.
    /// 무기 장착 훅은 총기 보상(CONTENT_DATA 9.2)이 사용한다 — 없으면 총기 적용은 실패한다.
    /// </summary>
    public sealed class ItemApplyContext
    {
        public ItemApplyContext(
            PlayerState playerState,
            Func<WeaponData, bool> weaponEquipper = null)
        {
            PlayerState = playerState ?? throw new ArgumentNullException(nameof(playerState));
            WeaponEquipper = weaponEquipper;
        }

        public PlayerState PlayerState { get; }

        /// <summary>무기 등록·장착·전투 실체 교체를 수행하는 훅 (ActionBattleController.TryEquipWeapon).</summary>
        public Func<WeaponData, bool> WeaponEquipper { get; }
    }
}
