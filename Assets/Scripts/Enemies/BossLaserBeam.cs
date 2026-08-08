using Game.ActionMode;
using Game.Battle;
using Game.Core.Runtime;
using Game.GameFlow;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 보스 '기관 군신상'의 스윕 레이저 패턴: 주기마다 플레이어를 향해 얇은 예고선을
    /// 보여준 뒤, 시작각을 고정하고 플레이어 방향으로 회전(스윕)하는 일자 레이저를 발사한다.
    /// 피해는 탄환과 동일한 DamageRequest 경로(ActionBattleController.DamageResolver)로 처리하고,
    /// 대시 무적(i-frame) 중에는 Projectile과 같은 이유로 피해 없이 관통한다 (COMBAT_RULES 12.2).
    /// 스윕·피격 계산은 BossLaserSweepMath에 있다.
    /// </summary>
    [RequireComponent(typeof(EnemyController))]
    public sealed class BossLaserBeam : MonoBehaviour
    {
        private enum BeamPhase
        {
            Idle,
            Telegraph,
            Active
        }

        /// <summary>자기·전투원 콜라이더를 건너뛰고 벽 충돌을 찾기 위한 히트 버퍼 크기.</summary>
        private const int MaxRaycastHits = 16;

        [Tooltip("레이저 사이클 간격 초 (예고 시작 기준)")]
        [Min(1f)]
        [SerializeField] private float _intervalSeconds = 12f;

        [Tooltip("예고선 표시 시간 초 — 이 시점의 플레이어 위치로 시작각이 고정된다")]
        [Min(0.1f)]
        [SerializeField] private float _telegraphSeconds = 1f;

        [Tooltip("스윕(실제 피해) 지속 시간 초")]
        [Min(0.1f)]
        [SerializeField] private float _activeSeconds = 2.5f;

        [Tooltip("스윕 회전 속도 (도/초) — 플레이어 쪽으로 돌며 지나쳐 간다")]
        [Min(1f)]
        [SerializeField] private float _sweepDegreesPerSecond = 55f;

        [Min(1)]
        [SerializeField] private int _damage = 6;

        [Tooltip("피격 검사 주기 초")]
        [Min(0.05f)]
        [SerializeField] private float _hitCheckIntervalSeconds = 0.25f;

        [Tooltip("같은 스윕에서 재피격 최소 간격 초 — 틱마다 다단히트되는 것을 막는다")]
        [Min(0.1f)]
        [SerializeField] private float _rehitIntervalSeconds = 0.5f;

        [Tooltip("빔 최대 길이 — 실체(비트리거) 벽에 막히면 그 지점까지")]
        [Min(1f)]
        [SerializeField] private float _maxLength = 30f;

        [Min(0.01f)]
        [SerializeField] private float _beamWidth = 0.12f;

        [Tooltip("플레이어 몸통 피격 반경 (콜라이더 반경 근사)")]
        [Min(0.05f)]
        [SerializeField] private float _playerHitRadius = 0.3f;

        private readonly RaycastHit2D[] _hits = new RaycastHit2D[MaxRaycastHits];

        private static readonly Color TelegraphColor = new Color(1f, 0.62f, 0.18f, 0.28f);
        private static readonly Color ActiveColor = new Color(1f, 0.27f, 0.15f, 0.95f);

        private EnemyController _enemy;
        private ActionBattleController _battle;
        private CombatantBinder _playerBinder;
        private LineRenderer _line;
        private Material _material;
        private ContactFilter2D _contactFilter;

        private BeamPhase _phase = BeamPhase.Idle;
        private float _phaseElapsed;
        private float _beamAngleDegrees;
        private float _sweepStartAngleDegrees;
        private float _sweepDirectionSign = 1f;
        private float _hitCheckElapsed;
        private float _rehitCooldownRemaining;

        private void Awake()
        {
            _enemy = GetComponent<EnemyController>();

            // 트리거(탄환·방 트리거)는 통과, 실체 콜라이더만 빔 길이를 막는다
            _contactFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = false,
            };

            // 같은 오브젝트의 다른 LineRenderer(조준선 등)와 충돌하지 않게 전용 자식에 만든다
            var lineGo = new GameObject("SweepBeamLine");
            lineGo.transform.SetParent(transform, worldPositionStays: false);
            _line = lineGo.AddComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.positionCount = 2;
            _line.startWidth = _beamWidth;
            _line.endWidth = _beamWidth;
            _line.sortingOrder = 15;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _material = new Material(shader);
                _line.material = _material;
            }

            _line.enabled = false;
        }

        private void OnDisable()
        {
            ResetCycle();
        }

        private void OnDestroy()
        {
            if (_material != null)
            {
                Destroy(_material);
            }
        }

        private void Update()
        {
            if (!IsRunnable(out Transform player))
            {
                ResetCycle();
                return;
            }

            _phaseElapsed += Time.deltaTime;
            switch (_phase)
            {
                case BeamPhase.Idle:
                    UpdateIdle(player);
                    break;
                case BeamPhase.Telegraph:
                    UpdateTelegraph(player);
                    break;
                case BeamPhase.Active:
                    UpdateActive(player);
                    break;
            }
        }

        /// <summary>
        /// 보스가 초기화·생존·비억제 상태이고 액션 모드가 진행 중일 때만 사이클을 돌린다.
        /// 조건이 깨지면 사이클이 처음(대기)으로 리셋된다.
        /// </summary>
        private bool IsRunnable(out Transform player)
        {
            player = _enemy.PlayerTransform;
            if (_enemy.State == null
                || _enemy.State.IsDead
                || _enemy.IsSimulationSuppressed
                || player == null)
            {
                return false;
            }

            ActionBattleController battle = ResolveBattle();
            return battle != null
                && !battle.IsTerminalSimulationLatched
                && battle.Context != null
                && battle.Context.CurrentBattleMode == BattleMode.ActionMode;
        }

        private void UpdateIdle(Transform player)
        {
            if (_phaseElapsed < _intervalSeconds)
            {
                return;
            }

            // 예고 시작: 이 순간의 플레이어 방향으로 시작각을 고정한다
            Vector2 origin = transform.position;
            Vector2 toPlayer = (Vector2)player.position - origin;
            if (toPlayer.sqrMagnitude < 1e-6f)
            {
                return;   // 겹쳐 있으면 다음 프레임에 다시 시도
            }

            _beamAngleDegrees = BossLaserSweepMath.GetAngleDegreesFromDirection(toPlayer);
            SetPhase(BeamPhase.Telegraph);
            _line.enabled = true;
            SetBeamColor(TelegraphColor);
            RenderBeam();
        }

        private void UpdateTelegraph(Transform player)
        {
            RenderBeam();
            if (_phaseElapsed < _telegraphSeconds)
            {
                return;
            }

            // 스윕 시작: 시작각은 예고각 그대로, 회전 방향은 현재 플레이어 쪽 최단 방향
            Vector2 origin = transform.position;
            float targetAngle = BossLaserSweepMath.GetAngleDegreesFromDirection(
                (Vector2)player.position - origin);
            _sweepStartAngleDegrees = _beamAngleDegrees;
            _sweepDirectionSign = BossLaserSweepMath.GetSweepDirectionSign(
                _sweepStartAngleDegrees, targetAngle);
            _hitCheckElapsed = 0f;
            _rehitCooldownRemaining = 0f;
            SetPhase(BeamPhase.Active);
            SetBeamColor(ActiveColor);
        }

        private void UpdateActive(Transform player)
        {
            _beamAngleDegrees = BossLaserSweepMath.GetSweepAngleDegrees(
                _sweepStartAngleDegrees,
                _sweepDirectionSign,
                _sweepDegreesPerSecond,
                _phaseElapsed);
            Vector2 origin = transform.position;
            Vector2 end = RenderBeam();

            _rehitCooldownRemaining -= Time.deltaTime;
            _hitCheckElapsed += Time.deltaTime;
            if (_hitCheckElapsed >= _hitCheckIntervalSeconds)
            {
                _hitCheckElapsed = 0f;
                TryDamagePlayer(player, origin, end);
            }

            if (_phaseElapsed >= _activeSeconds)
            {
                ResetCycle();
            }
        }

        /// <summary>
        /// 빔 선분과 플레이어의 거리로 피격을 판정하고, 재피격 간격을 지키며
        /// 탄환과 동일한 피해 경로(DamageRequest → DamageResolver)로 피해를 준다.
        /// </summary>
        private void TryDamagePlayer(Transform player, Vector2 beamStart, Vector2 beamEnd)
        {
            if (_rehitCooldownRemaining > 0f)
            {
                return;
            }

            CombatantBinder binder = ResolvePlayerBinder(player);
            if (binder == null || binder.State == null || binder.State.IsDead)
            {
                return;
            }

            // 대시 무적(i-frame): Projectile과 동일하게 피해 없이 관통한다
            if (binder.State.IsInvincible)
            {
                return;
            }

            if (!BossLaserSweepMath.IsCircleHitByBeam(
                    player.position,
                    _playerHitRadius,
                    beamStart,
                    beamEnd,
                    _beamWidth * 0.5f))
            {
                return;
            }

            ActionBattleController battle = ResolveBattle();
            if (battle == null || battle.IsTerminalSimulationLatched)
            {
                return;
            }

            var request = new DamageRequest(
                _enemy.State.EnemyId,
                binder.CombatantId,
                RunProgress.ScaleEnemyDirectDamage(_damage));
            battle.DamageResolver.Resolve(request, binder.State, _enemy.State);
            _rehitCooldownRemaining = _rehitIntervalSeconds;
        }

        /// <summary>현재 각도로 빔을 그리고 끝점을 반환한다. 벽(실체 콜라이더)에 막히면 거기까지.</summary>
        private Vector2 RenderBeam()
        {
            Vector2 origin = transform.position;
            Vector2 direction =
                BossLaserSweepMath.GetDirectionFromAngleDegrees(_beamAngleDegrees);
            Vector2 end = origin + direction * ResolveBeamLength(origin, direction);
            _line.SetPosition(0, origin);
            _line.SetPosition(1, end);
            return end;
        }

        /// <summary>
        /// 원점에서 빔 방향으로 벽에 막히는 지점까지의 거리를 구한다.
        /// 전투원(CombatantBinder) 콜라이더는 빔을 막지 않고 관통한다 — 피해는 선분 판정이 담당.
        /// </summary>
        private float ResolveBeamLength(Vector2 origin, Vector2 direction)
        {
            int count = Physics2D.Raycast(origin, direction, _contactFilter, _hits, _maxLength);
            float closest = _maxLength;
            for (int i = 0; i < count; i++)
            {
                Collider2D collider = _hits[i].collider;
                if (collider == null
                    || collider.GetComponentInParent<CombatantBinder>() != null)
                {
                    continue;
                }

                if (_hits[i].distance < closest)
                {
                    closest = _hits[i].distance;
                }
            }

            return closest;
        }

        private ActionBattleController ResolveBattle()
        {
            if (_battle == null)
            {
                _battle = FindAnyObjectByType<ActionBattleController>();
            }

            return _battle;
        }

        private CombatantBinder ResolvePlayerBinder(Transform player)
        {
            if (_playerBinder == null)
            {
                _playerBinder = player.GetComponentInParent<CombatantBinder>();
            }

            return _playerBinder;
        }

        private void SetPhase(BeamPhase phase)
        {
            _phase = phase;
            _phaseElapsed = 0f;
        }

        private void SetBeamColor(Color color)
        {
            _line.startColor = color;
            _line.endColor = color;
        }

        private void ResetCycle()
        {
            SetPhase(BeamPhase.Idle);
            if (_line != null && _line.enabled)
            {
                _line.enabled = false;
            }
        }
    }
}
