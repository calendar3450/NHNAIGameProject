using Game.Core.Events;
using Game.Core.Runtime;
using Game.Infrastructure;
using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 플레이어 피격 게임필 리액션 (표현 전용 — 상태를 읽기만 하고 수정하지 않는다).
    /// 피해: 붉은 플래시 + 강한 카메라 trauma + 짧은 히트스톱 — "맞았다"가 몸으로 읽힌다.
    /// 방어도 흡수: 하늘색 플래시 (EnemyHitReaction과 같은 언어).
    /// ActionBattleController가 전투 초기화 시 런타임 부착한다 (EnemyHealthBarView 관례).
    /// </summary>
    public sealed class PlayerHitReaction : MonoBehaviour
    {
        private const float HitFlashSeconds = 0.12f;
        private const float BlockFlashSeconds = 0.09f;
        private const float HitTrauma = 0.45f;
        private const float HitStopSeconds = 0.09f;

        private static readonly Color HitFlashColor = new Color(1f, 0.35f, 0.35f);
        private static readonly Color BlockFlashColor = new Color(0.55f, 0.85f, 1f);

        private PlayerState _state;
        private SpriteFlashVisual _flash;

        /// <summary>플레이어에게 리액션을 부착(이미 있으면 재사용)하고 상태에 바인딩한다.</summary>
        public static PlayerHitReaction Attach(PlayerActionController player, PlayerState state)
        {
            if (player == null)
            {
                return null;
            }

            if (!player.TryGetComponent(out PlayerHitReaction reaction))
            {
                reaction = player.gameObject.AddComponent<PlayerHitReaction>();
            }

            reaction.Bind(player, state);
            return reaction;
        }

        private void Bind(PlayerActionController player, PlayerState state)
        {
            Unsubscribe();
            _state = state;
            if (_state != null)
            {
                _state.OnHealthChanged += HandleHealthChanged;
                _state.OnBlockChanged += HandleBlockChanged;
            }

            SoldierAimVisual visual =
                player.GetComponentInChildren<SoldierAimVisual>(true);
            if (visual != null)
            {
                _flash = SpriteFlashVisual.Attach(visual.BodyRenderer);
            }
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void HandleHealthChanged(HealthChangedEventArgs args)
        {
            if (args.Delta >= 0)
            {
                return;   // 회복은 피격 리액션 대상이 아니다
            }

            _flash?.Flash(HitFlashColor, HitFlashSeconds);
            CameraShake.AddTrauma(HitTrauma);
            TimeScaleController.ActiveInstance?.RequestHitStop(HitStopSeconds);
        }

        private void HandleBlockChanged(BlockChangedEventArgs args)
        {
            if (args.Reason != BlockChangeReason.DamageAbsorbed)
            {
                return;
            }

            _flash?.Flash(BlockFlashColor, BlockFlashSeconds);
        }

        private void Unsubscribe()
        {
            if (_state != null)
            {
                _state.OnHealthChanged -= HandleHealthChanged;
                _state.OnBlockChanged -= HandleBlockChanged;
                _state = null;
            }
        }
    }
}
