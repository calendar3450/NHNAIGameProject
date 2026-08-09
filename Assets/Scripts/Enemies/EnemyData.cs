using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 적 정적 데이터 (TECH_ARCHITECTURE 9.3, CONTENT_DATA 5절).
    /// RewardTier·ViewPrefab은 사용 시점(M7~M8)에 추가한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Enemy Data", fileName = "Enemy_")]
    public sealed class EnemyData : ScriptableObject
    {
        public string Id;
        public string DisplayName;

        [Min(1)] public int MaxHealth = 30;

        [Tooltip("초당 이동 속도 (Stationary가 아닌 패턴에서 사용)")]
        [Min(0f)] public float MoveSpeed;

        [Tooltip("이동 패턴 — Stationary(포탑) / Chase(보스 추적) / Territory(영역형) / WanderChase(배회 추적 졸)")]
        public MovePatternType MovePattern = MovePatternType.Stationary;

        [Tooltip("영역 반경 (Territory 전용) — 스폰 지점 기준")]
        [Min(0.5f)] public float TerritoryRadius = 5f;

        public EnemyActionData[] ActionList;

        [Tooltip("액션 탄막과 독립된 카드 모드 2~5단계 고정 순환")]
        public EnemyCardPatternData CardPattern;
    }
}
