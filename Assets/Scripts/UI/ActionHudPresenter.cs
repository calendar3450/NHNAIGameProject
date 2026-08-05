using Game.Core.Events;
using Game.Core.Runtime;
using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 액션 HUD (체력바 + 탄창 픽셀 HUD): 상태 이벤트를 구독해 표시만 갱신한다.
    /// UI는 상태를 수정하지 않으며 (TECH 19.1), 문자열 생성은 이벤트 발생 시에만 한다 (TECH 22.1).
    /// Update는 연출(고스트 바 감쇠·재장전 게이지·저체력 펄스)에만 쓰며, 연출 시간은
    /// unscaled time을 사용한다 — 불릿타임 중에도 HUD 연출은 정상 속도 (TECH 19.1).
    /// 재장전 게이지는 진행률 이벤트가 없어 IsReloading 동안에만 WeaponRuntime을 읽는다.
    /// </summary>
    public sealed class ActionHudPresenter : MonoBehaviour
    {
        private const float LowHealthFraction = 0.3f;
        private const float LowAmmoFraction = 0.25f;
        private const float GhostDrainPerSecond = 0.9f;
        private const float PulseSpeed = 6f;
        private const float PulseScaleAmplitude = 0.1f;
        private const float ReloadingBulletRowAlpha = 0.35f;

        [Header("패널 루트")]
        [SerializeField] private GameObject _healthPanel;
        [SerializeField] private GameObject _ammoPanel;

        [Header("체력")]
        [SerializeField] private Image _healthFill;
        [SerializeField] private Image _healthGhostFill;
        [SerializeField] private TMP_Text _healthText;
        [SerializeField] private RectTransform _heartIcon;

        [Header("탄약")]
        [SerializeField] private Image[] _bulletIcons;
        [SerializeField] private Sprite _bulletFullSprite;
        [SerializeField] private Sprite _bulletEmptySprite;
        [SerializeField] private TMP_Text _magazineText;
        [SerializeField] private TMP_Text _ammoText;
        [SerializeField] private CanvasGroup _bulletRowGroup;

        [Tooltip("무기별 탄약 표시 그룹 — 장착 무기 ID로 선택된다. 비어 있으면 위의 단일 핍 줄 사용")]
        [SerializeField] private AmmoHudProfile[] _ammoProfiles;

        [Header("재장전")]
        [SerializeField] private GameObject _reloadGroup;
        [SerializeField] private Image _reloadFill;

        [Header("색상")]
        [SerializeField] private Color _normalTextColor = new Color32(0xF5, 0xEF, 0xE0, 0xFF);
        [SerializeField] private Color _dangerTextColor = new Color32(0xFF, 0x6B, 0x4A, 0xFF);

        private PlayerState _player;
        private WeaponRuntime _weapon;
        private AmmoHudProfile _activeAmmoProfile;
        private int _visiblePipCount;
        private int _magazineCapacity;
        private float _targetHealthFraction = 1f;
        private bool _isLowHealth;
        private bool _isReloading;

        /// <summary>
        /// Shows only the action-mode combat stats. The shared ActionHUD Canvas also
        /// owns the card panel, so the Canvas itself must remain active.
        /// </summary>
        public void SetActionStatsVisible(bool visible)
        {
            if (_healthPanel != null)
            {
                _healthPanel.SetActive(visible);
            }

            if (_ammoPanel != null)
            {
                _ammoPanel.SetActive(visible);
            }

            // 패널이 배선되지 않은 레거시 씬 호환 + 통합 테스트가 텍스트의 activeSelf를 검사한다.
            if (_healthText != null)
            {
                _healthText.gameObject.SetActive(visible);
            }

            if (_ammoText != null)
            {
                _ammoText.gameObject.SetActive(visible);
            }
        }

        /// <summary>
        /// 장착 무기에 맞는 탄약 표시 그룹을 선택한다 (Bind 이전에 호출).
        /// 전용 프로필이 없는 무기(구형 씬의 미배선 무기)는 첫 번째 핍 프로필을 범용 탄환
        /// 줄로 재사용한다 — 레거시 핍 줄이 프로필 Root 안에 있어, 전부 끄면 탄약
        /// 표시가 사라지기 때문이다. 핍 수는 ConfigureAmmoDisplay가 탄창 용량으로 맞춘다.
        /// </summary>
        public void SetAmmoProfile(string weaponId)
        {
            _activeAmmoProfile = null;
            if (_ammoProfiles != null)
            {
                for (int i = 0; i < _ammoProfiles.Length; i++)
                {
                    AmmoHudProfile profile = _ammoProfiles[i];
                    if (profile == null || profile.Root == null)
                    {
                        continue;
                    }

                    if (_activeAmmoProfile == null
                        && string.Equals(profile.WeaponId, weaponId, System.StringComparison.Ordinal))
                    {
                        _activeAmmoProfile = profile;
                    }
                }

                if (_activeAmmoProfile == null)
                {
                    for (int i = 0; i < _ammoProfiles.Length; i++)
                    {
                        AmmoHudProfile profile = _ammoProfiles[i];
                        if (profile != null
                            && profile.Root != null
                            && profile.GaugeFill == null
                            && profile.Pips != null
                            && profile.Pips.Length > 0)
                        {
                            _activeAmmoProfile = profile;
                            break;
                        }
                    }
                }

                for (int i = 0; i < _ammoProfiles.Length; i++)
                {
                    AmmoHudProfile profile = _ammoProfiles[i];
                    if (profile == null || profile.Root == null)
                    {
                        continue;
                    }

                    profile.Root.SetActive(profile == _activeAmmoProfile);
                    if (profile.Group != null)
                    {
                        profile.Group.alpha = 1f;
                    }
                }
            }

            if (_weapon != null)
            {
                ConfigureAmmoDisplay(_weapon.Stats.MagazineCapacity);
                RefreshAmmo(_weapon.CurrentMagazineAmmo, _weapon.CurrentReserveAmmo);
                ApplyReloadState(_weapon.IsReloading);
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
                SnapGhostToFill();
            }

            if (_weapon != null)
            {
                _weapon.OnAmmoChanged += HandleAmmoChanged;
                _weapon.OnReloadStateChanged += HandleReloadStateChanged;
                ConfigureAmmoDisplay(_weapon.Stats.MagazineCapacity);
                RefreshAmmo(_weapon.CurrentMagazineAmmo, _weapon.CurrentReserveAmmo);
                ApplyReloadState(_weapon.IsReloading);
            }
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Update()
        {
            float deltaTime = Time.unscaledDeltaTime;

            if (_healthGhostFill != null && _healthGhostFill.fillAmount > _targetHealthFraction)
            {
                _healthGhostFill.fillAmount = Mathf.MoveTowards(
                    _healthGhostFill.fillAmount,
                    _targetHealthFraction,
                    GhostDrainPerSecond * deltaTime);
            }

            if (_isReloading && _weapon != null && _reloadFill != null)
            {
                float duration = _weapon.Stats.ReloadTime;
                _reloadFill.fillAmount = duration > 0f
                    ? Mathf.Clamp01(_weapon.ReloadElapsedTime / duration)
                    : 1f;
            }

            if (_isLowHealth && _heartIcon != null)
            {
                float scale = 1f + Mathf.Sin(Time.unscaledTime * PulseSpeed) * PulseScaleAmplitude;
                _heartIcon.localScale = new Vector3(scale, scale, 1f);
            }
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
            ApplyReloadState(isReloading);
        }

        private void RefreshHealth(int current, int max)
        {
            _targetHealthFraction = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;

            if (_healthFill != null)
            {
                _healthFill.fillAmount = _targetHealthFraction;
            }

            // 회복은 즉시 반영: 고스트 바는 잃은 체력만 뒤따라 감쇠한다.
            if (_healthGhostFill != null && _healthGhostFill.fillAmount < _targetHealthFraction)
            {
                _healthGhostFill.fillAmount = _targetHealthFraction;
            }

            bool wasLowHealth = _isLowHealth;
            _isLowHealth = current > 0 && _targetHealthFraction <= LowHealthFraction;
            if (wasLowHealth && !_isLowHealth && _heartIcon != null)
            {
                _heartIcon.localScale = Vector3.one;
            }

            if (_healthText != null)
            {
                _healthText.text = $"{current}/{max}";
                _healthText.color = _isLowHealth ? _dangerTextColor : _normalTextColor;
            }
        }

        private void RefreshAmmo(int magazine, int reserve)
        {
            if (_activeAmmoProfile != null && _activeAmmoProfile.GaugeFill != null)
            {
                _activeAmmoProfile.GaugeFill.fillAmount = _magazineCapacity > 0
                    ? Mathf.Clamp01((float)magazine / _magazineCapacity)
                    : 0f;
            }
            else if (_activeAmmoProfile != null && _activeAmmoProfile.Pips != null)
            {
                for (int i = 0; i < _visiblePipCount; i++)
                {
                    if (_activeAmmoProfile.Pips[i] != null)
                    {
                        _activeAmmoProfile.Pips[i].sprite = i < magazine
                            ? _activeAmmoProfile.PipFullSprite
                            : _activeAmmoProfile.PipEmptySprite;
                    }
                }
            }
            else
            {
                for (int i = 0; i < _visiblePipCount; i++)
                {
                    if (_bulletIcons[i] != null)
                    {
                        _bulletIcons[i].sprite = i < magazine ? _bulletFullSprite : _bulletEmptySprite;
                    }
                }
            }

            bool isLowAmmo = _magazineCapacity > 0
                && magazine <= Mathf.CeilToInt(_magazineCapacity * LowAmmoFraction);

            if (_magazineText != null)
            {
                _magazineText.text = magazine.ToString();
                _magazineText.color = isLowAmmo ? _dangerTextColor : _normalTextColor;
            }

            if (_ammoText != null)
            {
                // 새 레이아웃에서는 예비 탄약만, 탄창 텍스트가 없는 레거시 씬에서는 전체를 표시한다.
                _ammoText.text = _magazineText != null
                    ? $"/ {reserve}"
                    : $"{magazine} / {reserve}";
            }
        }

        private void ApplyReloadState(bool isReloading)
        {
            _isReloading = isReloading;

            if (_reloadGroup != null)
            {
                _reloadGroup.SetActive(isReloading);
            }

            if (_reloadFill != null)
            {
                _reloadFill.fillAmount = 0f;
            }

            CanvasGroup dimGroup =
                _activeAmmoProfile != null && _activeAmmoProfile.Group != null
                    ? _activeAmmoProfile.Group
                    : _bulletRowGroup;
            if (dimGroup != null)
            {
                dimGroup.alpha = isReloading ? ReloadingBulletRowAlpha : 1f;
            }
        }

        private void ConfigureAmmoDisplay(int magazineCapacity)
        {
            _magazineCapacity = magazineCapacity;

            Image[] pips = _activeAmmoProfile != null && _activeAmmoProfile.GaugeFill == null
                ? _activeAmmoProfile.Pips
                : _activeAmmoProfile == null ? _bulletIcons : null;

            int pipSlots = pips != null ? pips.Length : 0;
            _visiblePipCount = Mathf.Min(magazineCapacity, pipSlots);

            for (int i = 0; i < pipSlots; i++)
            {
                if (pips[i] != null)
                {
                    pips[i].gameObject.SetActive(i < _visiblePipCount);
                }
            }
        }

        private void SnapGhostToFill()
        {
            if (_healthGhostFill != null)
            {
                _healthGhostFill.fillAmount = _targetHealthFraction;
            }
        }
    }
}
