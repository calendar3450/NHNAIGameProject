using System;
using System.Collections.Generic;
using Game.Core.Runtime;

namespace Game.Enemies
{
    /// <summary>
    /// 서포터 몹(결계 승려)의 아군 방어도 부여 순수 로직.
    /// 시전자 자신을 제외한 살아있는 모든 아군에게 방어도를 나눠 준다.
    /// EnemyController가 액션 모드 방어 의도 액션에서 호출한다.
    /// </summary>
    public static class AllyBlockSupport
    {
        /// <summary>
        /// 시전자를 제외한 살아있는 아군 전원에게 blockAmount 방어도를 부여한다.
        /// 부여받은 아군 수를 반환한다 (시전자만 남았으면 0).
        /// </summary>
        public static int GrantBlockToAllies(
            IReadOnlyList<EnemyState> enemyStates,
            string casterEnemyId,
            int blockAmount)
        {
            if (enemyStates == null || blockAmount <= 0)
            {
                return 0;
            }

            int granted = 0;
            for (int i = 0; i < enemyStates.Count; i++)
            {
                EnemyState ally = enemyStates[i];
                if (ally == null
                    || ally.IsDead
                    || string.Equals(ally.EnemyId, casterEnemyId, StringComparison.Ordinal))
                {
                    continue;
                }

                ally.GainBlock(blockAmount);
                granted++;
            }

            return granted;
        }
    }
}
