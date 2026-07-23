using System.Collections.Generic;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Pooling;
using Game.UI;
using Game.Weapons;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// M2 범위의 최소 전투 조립자: 전투 상태 생성, 의존성 주입, 피해 처리, 승패 판정.
    /// <see cref="IProjectileHitSink"/> 구현이 이 씬에서 DamageRequest를 만드는 유일한 지점이다 (TECH 14.2).
    /// 전투 상태 머신·모드 전환은 M4에서 BattleController/BattleModeController로 확장한다.
    /// </summary>
    public sealed class ActionBattleController : MonoBehaviour, IProjectileHitSink
    {
        [SerializeField] private PlayerActionController _player;
        [SerializeField] private EnemyController[] _enemies;
        [SerializeField] private WeaponData _weaponData;
        [SerializeField] private ProjectilePool _playerProjectilePool;
        [SerializeField] private ProjectilePool _enemyProjectilePool;
        [SerializeField] private ActionHudPresenter _hud;

        private readonly DamageResolver _damageResolver = new DamageResolver();
        private bool _resultAnnounced;

        public BattleContext Context { get; private set; }

        private void Start()
        {
            if (_player == null || _enemies == null || _enemies.Length == 0 || _weaponData == null)
            {
                Debug.LogError("[ActionBattleController] 필수 참조 미설정 (Player/Enemies/WeaponData)", this);
                enabled = false;
                return;
            }

            var playerState = new PlayerState();
            var weapon = new WeaponRuntime(_weaponData.ToStats());

            var enemyStates = new List<EnemyState>(_enemies.Length);
            for (int i = 0; i < _enemies.Length; i++)
            {
                EnemyData data = _enemies[i].Data;
                string enemyId = $"{data.Id}#{i}";   // 같은 종 복수 배치 대비 인스턴스별 고유 ID
                var state = new EnemyState(enemyId, data.MaxHealth);
                enemyStates.Add(state);
                _enemies[i].Initialize(state, _player.transform, _enemyProjectilePool, this);

                if (_enemies[i].TryGetComponent<CombatantBinder>(out CombatantBinder enemyBinder))
                {
                    enemyBinder.Bind(enemyId, state, ProjectileTeam.Enemy);
                }
            }

            Context = new BattleContext(playerState, enemyStates);
            Context.CurrentBattleMode = BattleMode.ActionMode;

            _player.Initialize(playerState, weapon, _playerProjectilePool, this);
            if (_player.TryGetComponent<CombatantBinder>(out CombatantBinder playerBinder))
            {
                playerBinder.Bind("player", playerState, ProjectileTeam.Player);
            }

            if (_hud != null)
            {
                _hud.Bind(playerState, weapon);
            }
        }

        private void Update()
        {
            if (Context == null || Context.BattleResult != BattleResult.None)
            {
                return;
            }

            // 액션 경과 시간 기록 — 20초 전환 조건(M4)이 이 값을 사용한다.
            Context.ActionModeElapsedTime += Time.deltaTime;
        }

        public void HandleHit(Projectile projectile, CombatantBinder target)
        {
            if (Context == null || target.State == null)
            {
                return;
            }

            var request = new DamageRequest(projectile.SourceId, target.CombatantId, projectile.Damage);
            _damageResolver.Resolve(request, target.State);

            BattleResult result = Context.EvaluateBattleResult();
            if (result != BattleResult.None && !_resultAnnounced)
            {
                _resultAnnounced = true;
                // 보상/게임오버 흐름은 M6~M7 — M2에서는 로그와 탄환 정리까지 (TECH 29.5)
                Debug.Log($"[ActionBattleController] 전투 종료: {result}");
                _playerProjectilePool.ReleaseAll();
                _enemyProjectilePool.ReleaseAll();
            }
        }
    }
}
