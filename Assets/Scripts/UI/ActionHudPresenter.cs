using Game.Core.Events;
using Game.Core.Runtime;
using Game.Weapons;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 액션 HUD 최소판 (CORE-005 + M2 탄약 표시): 상태 이벤트를 구독해 표시만 갱신한다.
    /// UI는 상태를 수정하지 않으며 (TECH 19.1), 문자열 생성은 이벤트 발생 시에만 한다 (TECH 22.1).
    /// </summary>
    public sealed class ActionHudPresenter : MonoBehaviour
    {
        [SerializeField] private TMP_Text _healthText;
        [SerializeField] private TMP_Text _ammoText;

        private PlayerState _player;
        private WeaponRuntime _weapon;

        /// <summary>
        /// Shows only the action-mode combat stats. The shared ActionHUD Canvas also
        /// owns the card panel, so the Canvas itself must remain active.
        /// </summary>
        public void SetActionStatsVisible(bool visible)
        {
            if (_healthText != null)
            {
                _healthText.gameObject.SetActive(visible);
            }

            if (_ammoText != null)
            {
                _ammoText.gameObject.SetActive(visible);
            }
        }

        public void Bind(PlayerState player, WeaponRuntime weapon)
        {
            Unbind();

            _player = player;
            _weapon = weapon;

            if (_player != null)
            {
                _player.OnHealthChanged += HandleHealthChanged;
                RefreshHealth(_player.CurrentHealth, _player.MaxHealth);
            }

            if (_weapon != null)
            {
                _weapon.OnAmmoChanged += HandleAmmoChanged;
                _weapon.OnReloadStateChanged += HandleReloadStateChanged;
                RefreshAmmo(_weapon.CurrentMagazineAmmo, _weapon.CurrentReserveAmmo);
            }
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_player != null)
            {
                _player.OnHealthChanged -= HandleHealthChanged;
                _player = null;
            }

            if (_weapon != null)
            {
                _weapon.OnAmmoChanged -= HandleAmmoChanged;
                _weapon.OnReloadStateChanged -= HandleReloadStateChanged;
                _weapon = null;
            }
        }

        private void HandleHealthChanged(HealthChangedEventArgs args)
        {
            RefreshHealth(args.Current, args.Max);
        }

        private void HandleAmmoChanged(AmmoChangedEventArgs args)
        {
            RefreshAmmo(args.MagazineAmmo, args.ReserveAmmo);
        }

        private void HandleReloadStateChanged(bool isReloading)
        {
            if (isReloading && _ammoText != null)
            {
                _ammoText.text = "RELOADING";
            }
            else if (_weapon != null)
            {
                RefreshAmmo(_weapon.CurrentMagazineAmmo, _weapon.CurrentReserveAmmo);
            }
        }

        private void RefreshHealth(int current, int max)
        {
            if (_healthText != null)
            {
                _healthText.text = $"HP {current}/{max}";
            }
        }

        private void RefreshAmmo(int magazine, int reserve)
        {
            if (_ammoText != null)
            {
                _ammoText.text = $"{magazine} / {reserve}";
            }
        }
    }
}
