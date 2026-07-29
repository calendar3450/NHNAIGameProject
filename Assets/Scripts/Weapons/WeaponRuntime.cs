using System;

namespace Game.Weapons
{
    /// <summary>
    /// 총기의 전투 중 상태: 발사 쿨다운, 탄창, 유한 예비 탄약, 재장전 (TECH_ARCHITECTURE 8.6, WEAPON-001).
    /// 시간은 Controller가 <see cref="Tick"/>으로 주입한다 — Unity Time에 직접 접근하지 않는다.
    /// 카드 모드 중 재장전 진행(ACT-003B)은 카드 모드 컨트롤러가 Tick을 계속 호출하는 것으로 M4 이후 해결한다.
    /// </summary>
    public sealed class WeaponRuntime
    {
        private float _fireCooldownRemaining;

        public WeaponRuntime(in WeaponStats stats)
            : this(stats, stats.MagazineCapacity, stats.MaxReserveAmmo)
        {
        }

        /// <summary>층 이월 등 저장된 탄약 상태로 복원한다. 값은 용량 범위로 클램프된다.</summary>
        public WeaponRuntime(in WeaponStats stats, int magazineAmmo, int reserveAmmo)
        {
            Stats = stats;
            CurrentMagazineAmmo = Math.Clamp(magazineAmmo, 0, stats.MagazineCapacity);
            CurrentReserveAmmo = Math.Clamp(reserveAmmo, 0, stats.MaxReserveAmmo);
        }

        public WeaponStats Stats { get; }

        public int CurrentMagazineAmmo { get; private set; }

        public int CurrentReserveAmmo { get; private set; }

        public bool IsReloading { get; private set; }

        public float ReloadElapsedTime { get; private set; }

        public float FireCooldownRemaining => _fireCooldownRemaining;

        public bool CanFire => !IsReloading && _fireCooldownRemaining <= 0f && CurrentMagazineAmmo > 0;

        /// <summary>탄창 또는 예비 탄약이 실제로 변한 경우에만 발행된다.</summary>
        public event Action<AmmoChangedEventArgs> OnAmmoChanged;

        /// <summary>재장전 시작(true)·완료(false) 시 발행된다.</summary>
        public event Action<bool> OnReloadStateChanged;

        /// <summary>쿨다운과 재장전 타이머를 진행한다.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "deltaTime은 음수일 수 없습니다.");
            }

            if (_fireCooldownRemaining > 0f)
            {
                _fireCooldownRemaining = Math.Max(0f, _fireCooldownRemaining - deltaTime);
            }

            if (IsReloading)
            {
                ReloadElapsedTime += deltaTime;
                if (ReloadElapsedTime >= Stats.ReloadTime)
                {
                    CompleteReload();
                }
            }
        }

        /// <summary>발사를 시도한다. 성공 시 탄창 1 감소, 쿨다운 시작.</summary>
        public bool TryFire()
        {
            if (!CanFire)
            {
                return false;
            }

            CurrentMagazineAmmo--;
            _fireCooldownRemaining = Stats.FireCooldownSeconds;
            OnAmmoChanged?.Invoke(new AmmoChangedEventArgs(CurrentMagazineAmmo, CurrentReserveAmmo));
            return true;
        }

        /// <summary>재장전을 시작한다. 탄창이 가득하거나 예비 탄약이 없거나 이미 재장전 중이면 실패.</summary>
        public bool TryStartReload()
        {
            if (IsReloading || CurrentMagazineAmmo == Stats.MagazineCapacity || CurrentReserveAmmo == 0)
            {
                return false;
            }

            IsReloading = true;
            ReloadElapsedTime = 0f;
            OnReloadStateChanged?.Invoke(true);
            return true;
        }

        private void CompleteReload()
        {
            int needed = Stats.MagazineCapacity - CurrentMagazineAmmo;
            int loaded = Math.Min(needed, CurrentReserveAmmo);
            CurrentMagazineAmmo += loaded;
            CurrentReserveAmmo -= loaded;
            IsReloading = false;
            ReloadElapsedTime = 0f;
            OnReloadStateChanged?.Invoke(false);

            if (loaded > 0)
            {
                OnAmmoChanged?.Invoke(new AmmoChangedEventArgs(CurrentMagazineAmmo, CurrentReserveAmmo));
            }
        }
    }
}
