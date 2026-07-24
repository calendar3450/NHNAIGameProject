using System;
using Game.Weapons;

namespace Game.Items
{
    /// <summary>
    /// 총기 아이템 — <see cref="WeaponData"/>를 획득 가능한 아이템으로 감싼다 (CONTENT_DATA 9.1).
    /// 플레이어 무기 교체 지점이 아직 없어(<c>PlayerActionController.Initialize</c>가 1회 주입뿐)
    /// <see cref="TryApply"/>는 후속 마일스톤까지 실패를 반환하는 스텁이다.
    /// </summary>
    public sealed class GunItem : IItem
    {
        public GunItem(WeaponData weapon)
        {
            Weapon = weapon != null ? weapon : throw new ArgumentNullException(nameof(weapon));
        }

        public WeaponData Weapon { get; }

        public string Id => Weapon.Id;

        public string DisplayName => Weapon.DisplayName;

        public bool TryApply(ItemApplyContext context, out string error)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            error = "무기 교체는 후속 마일스톤에서 구현한다 (총기 획득 미구현).";
            return false;
        }
    }
}
