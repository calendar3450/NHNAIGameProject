using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 탄막 패턴 데이터 (CONTENT_DATA 7절 — MVP 최소 필드만, 상세는 구현하며 확정).
    /// 형태(Shape)에 따라 BulletPatternFactory가 IBulletPattern 구현체를 만든다.
    /// BulletsPerShot·SpreadAngleDegrees는 Fan/Ring에서만 사용한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Bullet Pattern Data", fileName = "Pattern_")]
    public sealed class BulletPatternData : ScriptableObject
    {
        public string Id;

        [Tooltip("발사 형태 — Aimed(조준 단발) / Fan(부채꼴) / Ring(전방위)")]
        public BulletPatternShape Shape = BulletPatternShape.Aimed;

        [Tooltip("한 번 발사에 동시에 나가는 탄 수 (Fan/Ring 전용)")]
        [Min(1)] public int BulletsPerShot = 1;

        [Tooltip("부채꼴 전체 확산각 (Fan 전용)")]
        [Range(0f, 360f)] public float SpreadAngleDegrees = 40f;

        [Tooltip("행동(연발 시작) 간격 초")]
        [Min(0.1f)] public float ActionIntervalSeconds = 2f;

        [Tooltip("연발 내 발사 간격 초")]
        [Min(0f)] public float IntraShotIntervalSeconds = 0.15f;

        [Min(0.1f)] public float ProjectileSpeed = 6f;
    }
}
