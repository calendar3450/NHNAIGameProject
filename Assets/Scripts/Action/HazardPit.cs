using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 낙하 구멍 (환경 위험 지형): 플레이어의 중심이 구멍 위에 오면 낙하 연출
    /// (PitFallSequence — 빨려들며 축소, 약 1.2초)을 재생한 뒤 낙하 피해를 주고
    /// 진입 직전 가장자리 위치로 되돌린다. 대시 중에는 위를 지나갈 수 있다 (건너뛰기).
    /// 플레이어 팀만 판정하므로 적·탄환은 영향을 받지 않는다 (부유·석상 적의 컨셉 유지).
    /// 시각 표현은 TempleTilemapSceneSetup이 이 콜라이더 범위에 허공 타일을 깐다.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class HazardPit : MonoBehaviour
    {
        [Tooltip("낙하 시 체력 피해 — 방어도 차감 후 적용된다 (최대 체력 100 기준 10%)")]
        [Min(1)]
        [SerializeField] private int _fallDamage = 10;

        private BoxCollider2D _area;
        private Vector2 _lastSafePosition;
        private bool _hasSafePosition;

        private void Awake()
        {
            _area = GetComponent<BoxCollider2D>();
            _area.isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (IsPlayer(other))
            {
                // 가장자리에 닿은 순간의 위치 — 중심은 아직 구멍 밖이라 안전 지점으로 쓴다
                _lastSafePosition = other.transform.position;
                _hasSafePosition = true;
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            // 콜라이더가 걸치기만 한 상태는 낙하가 아니다 — 중심이 구멍 위일 때만 판정
            if (!IsPlayer(other) || !_area.OverlapPoint(other.transform.position))
            {
                return;
            }

            // 대시 중에는 구멍을 건너뛸 수 있다 (COMBAT_RULES 7.1 대시 지속 0.25초 × 속도 12 ≈ 3유닛)
            if (other.TryGetComponent(out PlayerActionController player) && player.Dash.IsDashing)
            {
                return;
            }

            Fall(other);
        }

        private void Fall(Collider2D other)
        {
            other.TryGetComponent(out CombatantBinder binder);   // IsPlayer 통과가 보장한다
            if (binder.State.IsDead)
            {
                return;
            }

            // 연출 컴포넌트는 첫 낙하 때 플레이어에 부착해 재사용한다 (씬 배선 불필요)
            if (!other.TryGetComponent(out PitFallSequence sequence))
            {
                sequence = other.gameObject.AddComponent<PitFallSequence>();
            }

            if (sequence.IsFalling)
            {
                return;
            }

            // 진입 기록이 없는 예외 상황(구멍 안 스폰 등)이면 구멍 아래쪽 가장자리로 밀어낸다
            Vector2 safePosition = _hasSafePosition
                ? _lastSafePosition
                : (Vector2)transform.position + Vector2.down * (_area.size.y * 0.5f + 0.5f);

            Vector2 pitCenter = (Vector2)transform.position + _area.offset;
            sequence.Play(pitCenter, safePosition, _fallDamage, binder.State);
        }

        private static bool IsPlayer(Collider2D other)
        {
            return other.TryGetComponent(out CombatantBinder binder)
                && binder.State != null
                && binder.Team == ProjectileTeam.Player;
        }
    }
}
