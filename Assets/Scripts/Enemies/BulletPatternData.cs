using Game.ActionMode;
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

        [Tooltip("발사 형태 — Aimed(조준 단발) / Fan(부채꼴) / Ring(전방위) / Spiral(나선) / Cross(회전 십자)")]
        public BulletPatternShape Shape = BulletPatternShape.Aimed;

        [Tooltip("한 번 발사에 동시에 나가는 탄 수 (Fan/Ring/Spiral/Cross 전용)")]
        [Min(1)] public int BulletsPerShot = 1;

        [Tooltip("부채꼴 전체 확산각 (Fan 전용)")]
        [Range(0f, 360f)] public float SpreadAngleDegrees = 40f;

        [Tooltip("발사마다 팔 전체가 회전하는 각도 (Spiral/Cross 전용, 음수면 반시계)")]
        [Range(-90f, 90f)] public float RotationDegreesPerShot = 15f;

        [Tooltip("액션 모드 연발 수 오버라이드 — 0이면 행동의 HitCount를 그대로 쓴다. " +
                 "회전 패턴(Spiral/Cross)처럼 긴 연발이 필요하지만 카드 모드 타수(HitCount)는 " +
                 "낮게 유지하고 싶을 때 사용한다")]
        [Min(0)] public int ShotsPerBurstOverride;

        [Tooltip("행동(연발 시작) 간격 초")]
        [Min(0.1f)] public float ActionIntervalSeconds = 2f;

        [Tooltip("연발 내 발사 간격 초")]
        [Min(0f)] public float IntraShotIntervalSeconds = 0.15f;

        [Min(0.1f)] public float ProjectileSpeed = 6f;

        [Tooltip("발사 직후 시작 속도 배율 — 1이면 가속 없음. 탱커형 몹의 '느리게 시작해 점점 빨라지는' 탄에 사용한다")]
        [Range(0.05f, 1f)] public float StartSpeedMultiplier = 1f;

        [Tooltip("시작 속도에서 최고 속도(ProjectileSpeed)까지 도달하는 시간 초 — 0이면 가속 없음")]
        [Min(0f)] public float AccelerationSecondsToFull;

        [Tooltip("유도 회전 속도 (도/초) — 0이면 유도 없음. 보스 유도탄에 사용한다")]
        [Min(0f)] public float HomingTurnRateDegreesPerSecond;

        [Tooltip("유도 지속 시간 초 — 0이면 수명 내내 유도. 지속 시간이 끝나면 직선 비행한다")]
        [Min(0f)] public float HomingDurationSeconds;

        [Tooltip("탄환 수명 오버라이드 초 — 0이면 EnemyController 기본 수명을 쓴다. 유도탄을 일정 시간 뒤 삭제할 때 사용한다")]
        [Min(0f)] public float ProjectileLifetimeSecondsOverride;

        [Tooltip("탄환 외형 오버라이드 — 비어 있으면 탄환 프리팹의 공통 기본 스타일을 쓴다")]
        public ProjectileVisualStyleData VisualOverride;
    }
}
