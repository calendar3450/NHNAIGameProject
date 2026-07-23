using Game.Core.Runtime;
using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// Scene 오브젝트와 순수 전투 상태(CombatantState)의 연결점.
    /// 탄환 충돌은 이 컴포넌트를 찾아 피해 요청 대상을 식별한다 — View는 체력을 직접 수정하지 않는다 (TECH 14.2).
    /// </summary>
    public sealed class CombatantBinder : MonoBehaviour
    {
        public string CombatantId { get; private set; }

        public CombatantState State { get; private set; }

        public ProjectileTeam Team { get; private set; }

        public void Bind(string combatantId, CombatantState state, ProjectileTeam team)
        {
            CombatantId = combatantId;
            State = state;
            Team = team;
        }
    }
}
