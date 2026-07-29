using System;
using Game.Weapons;

namespace Game.Items
{
    /// <summary>
    /// 총기 아이템 — <see cref="WeaponData"/>를 획득 가능한 아이템으로 감싼다 (CONTENT_DATA 9.1/9.2).
    /// 적용은 컨텍스트의 무기 장착 훅(ActionBattleController.TryEquipWeapon)에 위임한다.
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

            if (context.WeaponEquipper == null)
            {
                error = "무기 장착 훅이 없어 총기를 적용할 수 없습니다.";
                return false;
            }

            if (!context.WeaponEquipper(Weapon))
            {
                error = $"무기 장착에 실패했습니다: '{Weapon.Id}'.";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
