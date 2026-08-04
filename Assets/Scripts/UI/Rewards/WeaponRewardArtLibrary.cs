using System.Collections.Generic;
using Game.Weapons;
using UnityEngine;

namespace Game.UI.Rewards
{
    /// <summary>
    /// 무기 Id → 보상 아트워크 스프라이트 매핑.
    /// 스프라이트는 Resources/Sprites/Rewards에서 지연 로드하고 캐시한다.
    /// </summary>
    public static class WeaponRewardArtLibrary
    {
        private const string ResourceFolder = "Sprites/Rewards/";

        // Weapon_Basic은 Id가 weapon.pistol이지만 실제 데이터는 저격총이라 sniper 아트에 매핑한다.
        private static readonly Dictionary<string, string> FileByWeaponId =
            new Dictionary<string, string>
            {
                { StandardWeaponIds.Pistol, "art_reward_weapon_sniper" },
                { StandardWeaponIds.Rifle, "art_reward_weapon_ak47" },
                { StandardWeaponIds.Shotgun, "art_reward_weapon_shotgun" },
                { StandardWeaponIds.Flamethrower, "art_reward_weapon_flamethrower" },
                { StandardWeaponIds.GrenadeLauncher, "art_reward_weapon_grenade_launcher" },
            };

        private static readonly Dictionary<string, Sprite> Cache =
            new Dictionary<string, Sprite>();

        /// <summary>매핑이 없거나 로드에 실패하면 null을 반환한다 (호출부는 아트워크를 숨긴다).</summary>
        public static Sprite Resolve(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)
                || !FileByWeaponId.TryGetValue(weaponId, out string fileName))
            {
                return null;
            }

            if (Cache.TryGetValue(fileName, out Sprite cached))
            {
                return cached;
            }

            Sprite sprite = Resources.Load<Sprite>(ResourceFolder + fileName);
            if (sprite == null)
            {
                Debug.LogWarning(
                    $"[WeaponRewardArtLibrary] 보상 아트워크를 찾지 못했습니다: '{ResourceFolder}{fileName}'.");
            }

            Cache[fileName] = sprite;
            return sprite;
        }
    }
}
