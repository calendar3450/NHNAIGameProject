using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 적 정적 데이터 (TECH_ARCHITECTURE 9.3, CONTENT_DATA 5절).
    /// RewardTier·ViewPrefab·MoveSpeed는 사용 시점(M7~M8)에 추가한다 — M2 적은 고정 포탑형.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Enemy Data", fileName = "Enemy_")]
    public sealed class EnemyData : ScriptableObject
    {
        public string Id;
        public string DisplayName;

        [Min(1)] public int MaxHealth = 30;

        public EnemyActionData[] ActionList;
    }
}
