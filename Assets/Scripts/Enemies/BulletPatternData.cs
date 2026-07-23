using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 탄막 패턴 데이터 (CONTENT_DATA 7절 — MVP 최소 필드만, 상세는 구현하며 확정).
    /// M2는 조준 단발/연발만 지원한다. 부채꼴·원형 등 형태 확장은 M8에서 필드를 추가한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Bullet Pattern Data", fileName = "Pattern_")]
    public sealed class BulletPatternData : ScriptableObject
    {
        public string Id;

        [Tooltip("행동(연발 시작) 간격 초")]
        [Min(0.1f)] public float ActionIntervalSeconds = 2f;

        [Tooltip("연발 내 발사 간격 초")]
        [Min(0f)] public float IntraShotIntervalSeconds = 0.15f;

        [Min(0.1f)] public float ProjectileSpeed = 6f;
    }
}
