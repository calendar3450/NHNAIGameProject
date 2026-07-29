using System;
using System.Collections.Generic;
using Game.ActionMode;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Pooling;
using UnityEngine;

namespace Game.GameFlow
{
    /// <summary>
    /// 전투 방 (COMBAT_RULES 3.1): 클리어하지 않은 방에 들어가면 문이 닫히고,
    /// 방의 모든 적을 섬멸해야 문이 열린다. 적이 없는 방은 시작부터 클리어 상태다.
    /// 입장 감지는 이 오브젝트의 BoxCollider2D 트리거가 담당한다 (방 내부보다 약간 작게).
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class Room : MonoBehaviour
    {
        [SerializeField] private EnemyController[] _enemies;

        [Tooltip("방이 잠길 때 활성화되는 문 오브젝트(솔리드 콜라이더 포함)")]
        [SerializeField] private GameObject[] _doors;

        [Tooltip("보스 방 여부 — 클리어 시 보스 보상 테이블(CONTENT_DATA 9.2)을 사용한다")]
        [SerializeField] private bool _isBossRoom;

        /// <summary>방 소속 적 컨트롤러 목록 — 대상 선택(BattleModeController)이 후보 수집에 사용한다.</summary>
        public IReadOnlyList<EnemyController> Enemies => _enemies;

        /// <summary>보스 방 여부 — 보상 흐름이 보스 테이블 선택에 사용한다 (CONTENT_DATA 9.2).</summary>
        public bool IsBossRoom => _isBossRoom;

        public bool IsCleared { get; private set; }

        public bool IsActivated { get; private set; }

        /// <summary>미클리어 방에 플레이어가 진입했을 때 1회 발생.</summary>
        public event Action<Room> OnPlayerEntered;

        /// <summary>방이 클리어 처리될 때 발생 — 층 포탈(FloorPortal) 등 진행 요소가 구독한다.</summary>
        public event Action<Room> OnCleared;

        private void Awake()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;

            if (_enemies == null || _enemies.Length == 0)
            {
                IsCleared = true;
            }

            SetDoorsActive(false);   // 시작 상태: 문 열림
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (IsCleared || IsActivated)
            {
                return;
            }

            // State가 null이면 아직 바인딩 전 — 방 안에 서 있는 이동형 적(Rigidbody2D 보유)이
            // 시작 시 자기 방 트리거를 발동시키는 오입장을 막는다. 플레이어는 Start에서 바인딩된다.
            if (!other.TryGetComponent<CombatantBinder>(out CombatantBinder binder) ||
                binder.State == null ||
                binder.Team != ProjectileTeam.Player)
            {
                return;
            }

            OnPlayerEntered?.Invoke(this);
        }

        /// <summary>
        /// 방 전투를 시작한다: 문을 닫고, 소속 적들의 상태를 생성·바인딩해 반환한다.
        /// ActionBattleController가 반환된 상태로 BattleContext를 구성한다.
        /// </summary>
        public IReadOnlyList<EnemyState> Activate(
            Transform playerTransform,
            ProjectilePool enemyProjectilePool,
            IProjectileHitSink hitSink)
        {
            IsActivated = true;
            SetDoorsActive(true);

            var states = new List<EnemyState>(_enemies.Length);
            for (int i = 0; i < _enemies.Length; i++)
            {
                EnemyData data = _enemies[i].Data;
                string enemyId = $"{name}:{data.Id}#{i}";   // 방·인스턴스별 고유 ID
                // Preserve the content definition ID for shared card/action views
                // while applying the current floor's combat scaling.
                var state = new EnemyState(
                    enemyId,
                    data.Id,
                    RunProgress.ScaleEnemyHealth(data.MaxHealth));
                states.Add(state);
                _enemies[i].Initialize(
                    state,
                    playerTransform,
                    enemyProjectilePool,
                    hitSink,
                    RunProgress.EnemyDamageMultiplier);

                if (_enemies[i].TryGetComponent<CombatantBinder>(out CombatantBinder binder))
                {
                    binder.Bind(enemyId, state, ProjectileTeam.Enemy);
                }
            }

            return states;
        }

        /// <summary>방을 클리어 처리하고 문을 연다. 클리어된 방은 다시 잠기지 않는다.</summary>
        public void MarkCleared()
        {
            IsCleared = true;
            SetDoorsActive(false);
            OnCleared?.Invoke(this);
        }

        private void SetDoorsActive(bool active)
        {
            if (_doors == null)
            {
                return;
            }

            for (int i = 0; i < _doors.Length; i++)
            {
                if (_doors[i] != null)
                {
                    _doors[i].SetActive(active);
                }
            }
        }
    }
}
