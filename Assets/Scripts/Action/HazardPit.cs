using System;
using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 낙하 구멍 (환경 위험 지형): 플레이어의 "발"이 구멍 위에 오면 낙하 연출
    /// (PitFallSequence — 빨려들며 축소, 약 1.2초)을 재생한 뒤 낙하 피해를 주고
    /// 마지막 안전 지점으로 되돌린다. 대시 중에는 위를 지나갈 수 있다 (건너뛰기).
    ///
    /// 판정은 물리 트리거가 아니라 매 프레임 발 위치 폴링이다 — 병사 스프라이트의 발은
    /// 중심보다 0.5유닛 아래라(SoldierVisualSceneSetup), 중심·콜라이더 기준 트리거로는
    /// 위쪽에서 접근할 때 발이 허공에 올라가도 접촉조차 발생하지 않는 사각이 있었다.
    /// 플레이어만 판정하므로 적·탄환은 영향을 받지 않는다 (부유·석상 적의 컨셉 유지).
    /// 시각 표현은 TempleTilemapSceneSetup이 이 콜라이더 범위에 허공 타일을 깐다.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class HazardPit : MonoBehaviour
    {
        /// <summary>병사 비주얼의 발 위치 — 플레이어 중심 기준 아래 오프셋 (SoldierVisualSceneSetup 관례).</summary>
        private const float FeetOffsetUnits = 0.5f;

        /// <summary>복귀 지점을 구멍에서 이만큼 더 밀어낸다 — 가장자리 바로 옆 재등장 방지.</summary>
        private const float RespawnClearanceUnits = 1f;

        [Tooltip("낙하 시 체력 피해 — 방어도 차감 후 적용된다 (최대 체력 100 기준 10%)")]
        [Min(1)]
        [SerializeField] private int _fallDamage = 10;

        private BoxCollider2D _area;
        private PlayerActionController _player;
        private CombatantBinder _playerBinder;
        private PitFallSequence _fallSequence;
        private Vector2 _lastSafePosition;
        private bool _hasSafePosition;
        private IHazardPitTimeSource _timeSource = UnityScaledHazardPitTimeSource.Instance;

        public void ConfigureTimeSource(IHazardPitTimeSource timeSource)
        {
            _timeSource = timeSource ?? UnityScaledHazardPitTimeSource.Instance;
        }

        public void ConfigurePlayer(PlayerActionController player)
        {
            _player = player != null ? player : throw new ArgumentNullException(nameof(player));
            if (!_player.TryGetComponent(out _playerBinder))
            {
                _player = null;
                throw new InvalidOperationException("HazardPit player requires a CombatantBinder.");
            }

            if (!_player.TryGetComponent(out _fallSequence))
            {
                _fallSequence = _player.gameObject.AddComponent<PitFallSequence>();
            }
        }

        private void Awake()
        {
            _area = GetComponent<BoxCollider2D>();
            _area.isTrigger = true;   // 판정은 폴링이지만, 솔리드 충돌로 이동을 막지 않게 유지한다
        }

        private void Start()
        {
            if (_player != null)
            {
                return;
            }

            PlayerActionController scenePlayer = FindAnyObjectByType<PlayerActionController>();
            if (scenePlayer != null && scenePlayer.TryGetComponent(out CombatantBinder binder))
            {
                _player = scenePlayer;
                _playerBinder = binder;
                if (!_player.TryGetComponent(out _fallSequence))
                {
                    _fallSequence = _player.gameObject.AddComponent<PitFallSequence>();
                }
            }
        }

        private void Update()
        {
            if (_player == null || _playerBinder == null || _playerBinder.State == null || _playerBinder.State.IsDead)
            {
                return;
            }

            // 낙하 연출 중에는 판정·안전 지점 갱신 모두 중단 — 연출 경로가 기록되면 안 된다
            if (_fallSequence != null && _fallSequence.IsFalling)
            {
                return;
            }

            Vector2 playerPosition = _player.transform.position;
            Vector2 feet = playerPosition + Vector2.down * FeetOffsetUnits;
            if (!_area.OverlapPoint(feet))
            {
                // 발이 구멍 밖인 마지막 위치를 안전 지점으로 계속 갱신한다 — 복귀 지점
                _lastSafePosition = playerPosition;
                _hasSafePosition = true;
                return;
            }

            // 대시 중에는 구멍을 건너뛸 수 있다 (COMBAT_RULES 7.1 대시 지속 0.25초 × 속도 12 ≈ 3유닛)
            if (_player.Dash.IsDashing)
            {
                return;
            }

            Fall();
        }

        private void Fall()
        {
            // 연출 컴포넌트는 첫 낙하 때 플레이어에 부착해 재사용한다 (씬 배선 불필요)
            _fallSequence.ConfigureTimeSource(_timeSource);

            if (_fallSequence.IsFalling)
            {
                return;
            }

            // 진입 기록이 없는 예외 상황(구멍 안 스폰 등)이면 구멍 아래쪽 가장자리로 밀어낸다
            Vector2 safePosition = _hasSafePosition
                ? PushAwayFromPit(_lastSafePosition)
                : (Vector2)transform.position + Vector2.down * (_area.bounds.extents.y + 1f);

            Vector2 pitCenter = (Vector2)transform.position + _area.offset;
            _fallSequence.Play(pitCenter, safePosition, _fallDamage, _playerBinder.State);
        }

        /// <summary>
        /// 복귀 지점을 구멍 사각형에서 바깥 방향으로 일정 거리 더 밀어낸다.
        /// 기록된 위치는 가장자리 바로 옆이라, 그대로 쓰면 복귀 직후 다시 떨어질 듯한 압박이 있다.
        /// </summary>
        private Vector2 PushAwayFromPit(Vector2 position)
        {
            Bounds bounds = _area.bounds;
            Vector2 away = position - (Vector2)bounds.ClosestPoint(position);
            if (away.sqrMagnitude < 1e-4f)
            {
                // 가장자리 위거나 사각형 안(남쪽 접근 시 중심이 살짝 안쪽) — 중심 반대 방향으로 민다
                away = position - (Vector2)bounds.center;
                if (away.sqrMagnitude < 1e-4f)
                {
                    away = Vector2.down;
                }
            }

            return position + away.normalized * RespawnClearanceUnits;
        }

        /// <summary>씬의 플레이어를 지연 캐싱한다 — 데모 리그 등 플레이어가 없는 씬이면 false.</summary>
    }
}
