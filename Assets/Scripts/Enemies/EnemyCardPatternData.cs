using System;
using UnityEngine;

namespace Game.Enemies
{
    public enum EnemyCardActionType
    {
        Attack = 0,
        Block = 1,
        Prepare = 2,
        ApplyStatus = 3,
        AttackThenStatus = 4,
        ModeSeal = 5
    }

    [Serializable]
    public sealed class EnemyCardPatternStepData
    {
        public string Id;
        public string DisplayName;
        public EnemyCardActionType ActionType;

        [Min(0)] public int DamagePerHit;
        [Min(0)] public int HitCount;

        [Min(0)] public int BlockAmount;
        [Min(0)] public int BlockLifetimeUnits;
        [Tooltip("0이면 획득 상한 없음")]
        [Min(0)] public int BlockCap;

        public string StatusEffectId;
        [Min(0)] public int StatusAmount;

        [Min(0)] public int ModeSealCardTurns;
    }

    /// <summary>
    /// 액션 탄막 데이터와 독립된 카드 모드 전용 고정 순환이다.
    /// 적은 조건부 분기 없이 Steps를 순서대로 반복한다.
    /// </summary>
    [CreateAssetMenu(
        menuName = "Game/Enemy Card Pattern Data",
        fileName = "EnemyCardPattern_")]
    public sealed class EnemyCardPatternData : ScriptableObject
    {
        public string Id;
        public EnemyCardPatternStepData[] Steps = Array.Empty<EnemyCardPatternStepData>();
        public bool ResetCursorOnSuccessfulManualExit;
    }
}
