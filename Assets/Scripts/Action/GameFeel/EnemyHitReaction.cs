using Game.Core.Events;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure;
using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 적 피격·사망 게임필 리액션 (표현 전용 — 상태를 읽기만 하고 수정하지 않는다).
    /// 피해: 흰 플래시 + 플레이어 반대쪽 넉백 펀치(비주얼만) + 작은 카메라 trauma.
    /// 방어도 흡수: 하늘색 플래시 — 막혔음이 즉시 읽힌다.
    /// 사망: 사망 버스트 스폰 + 히트스톱 + 큰 trauma.
    /// EnemyController.Initialize가 런타임에 부착·바인딩한다 (EnemyHealthBarView 관례).
    /// </summary>
    public sealed class EnemyHitReaction : MonoBehaviour
    {
        private const float HitFlashSeconds = 0.07f;
        private const float BlockFlashSeconds = 0.09f;
        private const float HitPunchDistanceUnits = 0.09f;
        private const float PunchHalfLifeSeconds = 0.05f;
        private const float HitTrauma = 0.16f;
        private const float DeathTrauma = 0.4f;
        private const float DeathHitStopSeconds = 0.07f;

        private static readonly Color BlockFlashColor = new Color(0.55f, 0.85f, 1f);

        private EnemyController _enemy;
        private EnemyState _state;
        private EnemySpriteVisual _visual;
        private SpriteFlashVisual _flash;
        private Transform _punchTarget;
        private Vector3 _punchBasePosition;
        private Vector2 _punchOffset;

        /// <summary>
        /// 적에게 리액션을 부착(이미 있으면 재사용)하고 상태에 바인딩한다.
        /// Room이 방마다 새 EnemyState로 재초기화해도 중복 생성되지 않는다.
        /// </summary>
        public static EnemyHitReaction Attach(EnemyController enemy)
        {
            if (!enemy.TryGetComponent(out EnemyHitReaction reaction))
            {
                reaction = enemy.gameObject.AddComponent<EnemyHitReaction>();
            }

            reaction.Bind(enemy);
            return reaction;
        }

        private void Bind(EnemyController enemy)
        {
            Unsubscribe();
            _enemy = enemy;
            _state = enemy.State;
            if (_state != null)
            {
                _state.OnHealthChanged += HandleHealthChanged;
                _state.OnBlockChanged += HandleBlockChanged;
                _state.OnDied += HandleDied;
            }

            _visual = enemy.GetComponentInChildren<EnemySpriteVisual>(true);
            if (_visual != null)
            {
                _flash = SpriteFlashVisual.Attach(_visual.BodyRenderer);

                // 펀치는 비주얼 자식 트랜스폼만 민다 — 루트를 밀면 콜라이더·판정이 함께 움직인다
                if (_visual.transform != enemy.transform)
                {
                    _punchTarget = _visual.transform;
                    _punchBasePosition = _punchTarget.localPosition;
                }
            }
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Update()
        {
            if (_punchTarget == null)
            {
                return;
            }

            _punchOffset = CameraShakeMath.DecayKick(
                _punchOffset, Time.unscaledDeltaTime, PunchHalfLifeSeconds);
            _punchTarget.localPosition = _punchBasePosition + (Vector3)_punchOffset;
        }

        private void HandleHealthChanged(HealthChangedEventArgs args)
        {
            if (args.Delta >= 0)
            {
                return;   // 회복은 피격 리액션 대상이 아니다
            }

            _flash?.Flash(Color.white, HitFlashSeconds);
            CameraShake.AddTrauma(HitTrauma);
            ApplyPunchAwayFromPlayer();
        }

        private void HandleBlockChanged(BlockChangedEventArgs args)
        {
            if (args.Reason != BlockChangeReason.DamageAbsorbed)
            {
                return;
            }

            _flash?.Flash(BlockFlashColor, BlockFlashSeconds);
            ApplyPunchAwayFromPlayer();
        }

        private void HandleDied()
        {
            CameraShake.AddTrauma(DeathTrauma);
            TimeScaleController.ActiveInstance?.RequestHitStop(DeathHitStopSeconds);

            SpriteRenderer body = _visual != null ? _visual.BodyRenderer : null;
            DeathBurstVisual.Spawn(
                transform.position,
                body != null ? body.sprite : null,
                body != null && body.flipX,
                body != null ? body.transform.lossyScale : Vector3.one,
                body != null ? body.sortingOrder : 10);
        }

        private void ApplyPunchAwayFromPlayer()
        {
            if (_punchTarget == null)
            {
                return;
            }

            Transform player = _enemy != null ? _enemy.PlayerTransform : null;
            Vector2 away = player != null
                ? ((Vector2)transform.position - (Vector2)player.position).normalized
                : Vector2.zero;
            if (away.sqrMagnitude < 1e-6f)
            {
                away = Vector2.right;
            }

            _punchOffset = away * HitPunchDistanceUnits;
        }

        private void Unsubscribe()
        {
            if (_state != null)
            {
                _state.OnHealthChanged -= HandleHealthChanged;
                _state.OnBlockChanged -= HandleBlockChanged;
                _state.OnDied -= HandleDied;
                _state = null;
            }
        }
    }
}
