using System;

namespace Game.Weapons
{
    /// <summary>
    /// 총기 수치의 불변 스냅샷 (TECH_ARCHITECTURE 9.5).
    /// 도메인 로직이 WeaponData(ScriptableObject)를 직접 참조하지 않도록 하는 경계다.
    /// </summary>
    public readonly struct WeaponStats
    {
        public WeaponStats(
            int damage,
            float fireRate,
            float projectileSpeed,
            float spread,
            int magazineCapacity,
            int maxReserveAmmo,
            float reloadTime,
            int pelletCount = 1,
            float detonationDistance = 0f,
            float explosionRadius = 0f,
            int pierceCount = 0)
        {
            if (pierceCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pierceCount), pierceCount, "관통 수는 음수일 수 없습니다.");
            }

            if (pelletCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(pelletCount), pelletCount, "발당 탄환 수는 1 이상이어야 합니다.");
            }

            if (detonationDistance < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(detonationDistance), detonationDistance, "자폭 거리는 음수일 수 없습니다.");
            }

            if (explosionRadius < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(explosionRadius), explosionRadius, "폭발 반경은 음수일 수 없습니다.");
            }

            if (damage <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(damage), damage, "피해는 1 이상이어야 합니다.");
            }

            if (fireRate <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(fireRate), fireRate, "연사 속도는 0보다 커야 합니다.");
            }

            if (magazineCapacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(magazineCapacity), magazineCapacity, "탄창 용량은 1 이상이어야 합니다.");
            }

            if (maxReserveAmmo < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxReserveAmmo), maxReserveAmmo, "예비 탄약은 음수일 수 없습니다.");
            }

            if (reloadTime <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(reloadTime), reloadTime, "재장전 시간은 0보다 커야 합니다.");
            }

            Damage = damage;
            FireRate = fireRate;
            ProjectileSpeed = projectileSpeed;
            Spread = spread;
            MagazineCapacity = magazineCapacity;
            MaxReserveAmmo = maxReserveAmmo;
            ReloadTime = reloadTime;
            PelletCount = pelletCount;
            DetonationDistance = detonationDistance;
            ExplosionRadius = explosionRadius;
            PierceCount = pierceCount;
        }

        public int Damage { get; }

        /// <summary>초당 발사 수. 발사 쿨다운은 1/FireRate 초.</summary>
        public float FireRate { get; }

        public float ProjectileSpeed { get; }

        /// <summary>확산 각도(도).</summary>
        public float Spread { get; }

        public int MagazineCapacity { get; }

        public int MaxReserveAmmo { get; }

        public float ReloadTime { get; }

        /// <summary>1발(탄약 1 소비)당 생성되는 탄환 수 — 산탄총은 확산각 전체에 부채꼴로 퍼진다.</summary>
        public int PelletCount { get; }

        /// <summary>이 거리만큼 비행하면 자폭한다 (유탄). 0이면 자폭 없음.</summary>
        public float DetonationDistance { get; }

        /// <summary>폭발 반경 — 반경 내 적군 전원이 피해를 받는다. 0이면 단일 대상 탄환.</summary>
        public float ExplosionRadius { get; }

        /// <summary>첫 명중 후 추가로 관통할 수 있는 적 수 (저격총). 0이면 첫 명중에 소멸.</summary>
        public int PierceCount { get; }

        public float FireCooldownSeconds => 1f / FireRate;
    }
}
