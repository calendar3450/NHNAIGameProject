using Game.Battle;
using Game.Core.Runtime;
using Game.Weapons;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Audio
{
    /// <summary>
    /// 게임플레이 이벤트 → 효과음 연결 (표현 전용, Audio 프리팹에 상주).
    /// 씬의 ActionBattleController를 Start에서 1회 탐색해 구독한다 — 없는 씬(데모·테스트)에서는
    /// 무음으로 동작한다. 피격·처치음은 카드·액션이 공유하는 단일 DamageResolver 경로에서
    /// 발행되므로 두 모드를 모두 커버한다 (TECH 14).
    /// </summary>
    public sealed class GameplaySfxBinder : MonoBehaviour
    {
        [Tooltip("화염방사기 분사 판정: 마지막 발사 후 이 시간(초, scaled) 지나면 루프 정지")]
        [SerializeField, Min(0.05f)] private float _flameLoopTimeout = 0.25f;

        private ActionBattleController _battle;
        private AudioSource _flameLoop;
        private float _lastFlameShotTime;
        private bool _wasDashing;
        private bool _wasReloading;

        private void OnEnable()
        {
            // Audio 오브젝트는 DontDestroyOnLoad로 유지되므로 씬 전환마다 새 전투에 재구독한다
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Unbind();
        }

        private void Start()
        {
            Bind();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Unbind();
            Bind();
        }

        private void Bind()
        {
            if (_battle != null)
            {
                return;
            }

            // Update에서 Find 계열 호출 금지 (TECH 22.1) — 씬당 1회 탐색
            _battle = FindAnyObjectByType<ActionBattleController>();
            if (_battle == null)
            {
                return;
            }

            _battle.DamageResolver.AttackResolved += HandleAttackResolved;
            _battle.WeaponInventory.OnEquippedWeaponChanged += HandleWeaponChanged;
            _battle.OnRoomCleared += HandleRoomCleared;
            if (_battle.Player != null)
            {
                _battle.Player.ProjectileFired += HandleProjectileFired;
            }
        }

        private void Unbind()
        {
            if (_flameLoop != null)
            {
                SfxPlayer.StopLoop(_flameLoop);
                _flameLoop = null;
            }

            _wasDashing = false;
            _wasReloading = false;
            if (_battle == null)
            {
                return;
            }

            _battle.DamageResolver.AttackResolved -= HandleAttackResolved;
            _battle.WeaponInventory.OnEquippedWeaponChanged -= HandleWeaponChanged;
            _battle.OnRoomCleared -= HandleRoomCleared;
            if (_battle.Player != null)
            {
                _battle.Player.ProjectileFired -= HandleProjectileFired;
            }

            _battle = null;
        }

        private void Update()
        {
            if (_battle == null || _battle.Player == null)
            {
                return;
            }

            // 대시 시작 감지 — DashPolicy는 이벤트가 없으므로 상승 에지를 폴링한다
            bool isDashing = _battle.Player.Dash.IsDashing;
            if (isDashing && !_wasDashing)
            {
                SfxPlayer.Play(SfxIds.Dash);
            }

            _wasDashing = isDashing;

            // 재장전 시작 감지 — 무기 교체 시 WeaponRuntime 인스턴스가 통째로 바뀌므로
            // 이벤트 재구독 대신 대시와 같은 상승 에지 폴링으로 처리한다
            bool isReloading = _battle.Player.Weapon != null && _battle.Player.Weapon.IsReloading;
            if (isReloading && !_wasReloading)
            {
                SfxPlayer.Play(SfxIds.Reload);
            }

            _wasReloading = isReloading;

            // 화염방사기 루프 정지: 발사 쿨다운 초과(탄약 소진·조준 해제) 또는 월드 정지.
            // 발사 간격은 scaled 시간으로 일정하므로 불릿 타임에서도 타임아웃이 유효하다.
            if (_flameLoop != null
                && (Time.timeScale == 0f || Time.time - _lastFlameShotTime > _flameLoopTimeout))
            {
                SfxPlayer.StopLoop(_flameLoop);
                _flameLoop = null;
            }
        }

        private void HandleProjectileFired()
        {
            bool isFlamethrower = string.Equals(
                _battle.WeaponInventory.EquippedWeaponId,
                StandardWeaponIds.Flamethrower,
                System.StringComparison.Ordinal);
            if (isFlamethrower)
            {
                _lastFlameShotTime = Time.time;
                if (_flameLoop == null)
                {
                    _flameLoop = SfxPlayer.PlayLoop(SfxIds.FlamethrowerLoop);
                }
            }
            else
            {
                SfxPlayer.Play(SfxIds.PistolShot);
            }
        }

        private void HandleAttackResolved(AttackResolvedEventArgs args)
        {
            PlayerState playerState =
                _battle.Player != null ? _battle.Player.PlayerState : null;
            if (playerState != null && args.Target == playerState)
            {
                // 완전 Block도 타격감은 필요하므로 흡수량이 있으면 재생한다
                if (args.Result.HealthDamage > 0 || args.Result.BlockedDamage > 0)
                {
                    SfxPlayer.Play(SfxIds.PlayerHurt);
                }
            }
            else
            {
                SfxPlayer.Play(args.Result.IsKilled ? SfxIds.Explosion : SfxIds.EnemyHit);
            }
        }

        private void HandleWeaponChanged(string weaponId)
        {
            if (_flameLoop != null)
            {
                SfxPlayer.StopLoop(_flameLoop);
                _flameLoop = null;
            }
        }

        private void HandleRoomCleared(BattleContext context)
        {
            SfxPlayer.Play(SfxIds.DoorOpen);
        }
    }
}
