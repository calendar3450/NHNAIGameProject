using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 적 행동 데이터 (TECH_ARCHITECTURE 9.4, CONTENT_DATA 5.3).
    /// 하나의 행동이 카드 모드 의도(M3)와 액션 모드 탄막(M2)을 함께 정의한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Enemy Action Data", fileName = "EnemyAction_")]
    public sealed class EnemyActionData : ScriptableObject
    {
        public string Id;

        public IntentType IntentType = IntentType.Attack;

        [Min(0)] public int DamagePerHit = 3;

        [Min(1)] public int HitCount = 1;

        [Min(0)] public int BlockAmount;

        [Tooltip("명중 시 플레이어에게 둔화 N턴 — 0이면 없음 (둔화 몹 전용)")]
        [Min(0)] public int SlowTurnsOnHit;

        public BulletPatternData BulletPattern;

        [Tooltip("행동 선택 가중치. 선택 로직은 M8에서 구현하며 M2는 ActionList[0] 고정")]
        [Min(0f)] public float SelectionWeight = 1f;
    }
}
