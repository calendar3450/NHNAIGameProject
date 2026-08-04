using Game.ActionMode;
using UnityEngine;

namespace Game.Weapons
{
    /// <summary>
    /// 총기 정적 데이터 (TECH_ARCHITECTURE 9.5, CONTENT_DATA 4절).
    /// 도메인 로직에는 <see cref="ToStats"/> 스냅샷만 전달한다.
    /// StatusEffect 참조는 상태 이상 시스템(M8)에서 추가한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Weapon Data", fileName = "Weapon_")]
    public sealed class WeaponData : ScriptableObject
    {
        public string Id;
        public string DisplayName;

        [Min(1)] public int Damage = 5;

        [Tooltip("초당 발사 수")]
        [Min(0.01f)] public float FireRate = 3f;

        [Min(0.01f)] public float ProjectileSpeed = 10f;

        [Tooltip("확산 각도(도)")]
        [Min(0f)] public float Spread;

        [Tooltip("1발(탄약 1 소비)당 탄환 수 — 2 이상이면 확산각 전체에 부채꼴로 퍼진다 (산탄총)")]
        [Min(1)] public int PelletCount = 1;

        [Tooltip("이 거리만큼 비행하면 자폭 (유탄). 0이면 자폭 없음")]
        [Min(0f)] public float DetonationDistance;

        [Tooltip("폭발 반경 — 착탄·자폭 시 반경 내 적군 전원 피해. 0이면 단일 대상 탄환")]
        [Min(0f)] public float ExplosionRadius;

        [Tooltip("첫 명중 후 추가로 관통할 수 있는 적 수 (저격총). 0이면 첫 명중에 소멸")]
        [Min(0)] public int PierceCount;

        [Min(1)] public int MagazineCapacity = 12;

        [Tooltip("유한 예비 탄약. 테스트 데이터는 크게 설정한다 (DEVELOPMENT_PLAN 15절)")]
        [Min(0)] public int MaxReserveAmmo = 999;

        [Min(0.01f)] public float ReloadTime = 1.2f;

        public GameObject ProjectilePrefab;

        [Tooltip("탄환 외형 연출 (표현 전용) — 프레임이 비어 있으면 프리팹 기본 탄환 외형을 쓴다")]
        public ProjectileVisualStyle ProjectileVisual;

        public string[] ActionTags;

        public WeaponStats ToStats()
        {
            return new WeaponStats(
                Damage, FireRate, ProjectileSpeed, Spread,
                MagazineCapacity, MaxReserveAmmo, ReloadTime, PelletCount,
                DetonationDistance, ExplosionRadius, PierceCount);
        }
    }
}
