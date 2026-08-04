using Game.Core.Runtime;
using Game.Infrastructure.Pooling;
using Game.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.ActionMode
{
    /// <summary>
    /// 플레이어 액션 조작 (ACT-001~003, 006): 입력 수집 + 순수 정책 호출 + 물리 반영만 담당한다.
    /// 판정 로직은 WeaponRuntime·DashPolicy가 소유하며, 상태·의존성은 ActionBattleController가 주입한다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerActionController : MonoBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;

        [Min(0.1f)]
        [SerializeField] private float _moveSpeed = 5f;   // 임시 확정 — CONTENT_DATA 미정 수치

        [Tooltip("탄환 발사 위치. 비우면 자기 위치 사용")]
        [SerializeField] private Transform _firePoint;

        [Min(0.1f)]
        [SerializeField] private float _projectileLifetimeSeconds = 3f;

        private Rigidbody2D _rigidbody;
        private Camera _camera;
        private InputActionMap _gameplayMap;
        private InputAction _moveAction;
        private InputAction _aimAction;
        private InputAction _fireAction;
        private InputAction _dashAction;
        private InputAction _reloadAction;

        private PlayerState _playerState;
        private WeaponRuntime _weapon;
        private ProjectileVisualStyle _projectileVisualStyle;
        private ProjectilePool _projectilePool;
        private IProjectileHitSink _hitSink;
        private Vector2 _moveInput;
        private Vector2 _aimDirection = Vector2.right;

        public PlayerState PlayerState => _playerState;

        public WeaponRuntime Weapon => _weapon;

        public DashPolicy Dash { get; private set; } = new DashPolicy();

        /// <summary>마우스 조준점의 월드 좌표. 카메라 치우침(ActionCameraController)이 사용한다.</summary>
        public Vector2 AimWorldPoint { get; private set; }

        /// <summary>탄환이 실제 발사된 직후 발생한다 — 표현 레이어(총구 화염 등)가 구독한다.</summary>
        public event System.Action ProjectileFired;

        /// <summary>대상 선택 중 사격·재장전 입력만 차단한다 (좌클릭이 대상 선택과 겹치므로). 이동·대시는 유지.</summary>
        public bool SuppressCombatInput { get; set; }
        public bool SuppressAllInput { get; set; }

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _rigidbody.gravityScale = 0f;
            _camera = Camera.main;   // Update에서 Find 계열 호출 금지 (TECH 22.1) — 여기서 1회 캐싱

            if (_inputActions != null)
            {
                _gameplayMap = _inputActions.FindActionMap("GameplayAction", throwIfNotFound: true);
                _moveAction = _gameplayMap.FindAction("Move", throwIfNotFound: true);
                _aimAction = _gameplayMap.FindAction("Aim", throwIfNotFound: true);
                _fireAction = _gameplayMap.FindAction("Fire", throwIfNotFound: true);
                _dashAction = _gameplayMap.FindAction("Dash", throwIfNotFound: true);
                _reloadAction = _gameplayMap.FindAction("Reload", throwIfNotFound: true);
            }
            else
            {
                Debug.LogError("[PlayerActionController] InputActionAsset 미연결", this);
            }
        }

        /// <summary>ActionBattleController가 전투 시작 시 호출한다.</summary>
        public void Initialize(
            PlayerState playerState,
            WeaponRuntime weapon,
            ProjectilePool projectilePool,
            IProjectileHitSink hitSink)
        {
            _playerState = playerState;
            _weapon = weapon;
            _projectilePool = projectilePool;
            _hitSink = hitSink;
        }

        /// <summary>
        /// 장착 무기를 교체한다 (총기 보상 획득 — CONTENT_DATA 9.2). 새 WeaponRuntime은
        /// 가득 찬 탄창으로 시작하며, 진행 중이던 이전 무기의 재장전·쿨다운은 버려진다.
        /// </summary>
        public void ReplaceWeapon(WeaponRuntime weapon)
        {
            if (weapon == null)
            {
                Debug.LogError("[PlayerActionController] 교체할 WeaponRuntime이 없습니다.", this);
                return;
            }

            _weapon = weapon;
        }

        /// <summary>장착 무기에 맞는 투사체 외형을 지정한다 (null = 기본 탄환). 표현 전용.</summary>
        public void SetProjectileVisualStyle(ProjectileVisualStyle style)
        {
            _projectileVisualStyle = style;
        }

        private void OnEnable()
        {
            _gameplayMap?.Enable();
        }

        private void OnDisable()
        {
            _gameplayMap?.Disable();
        }

        private void Update()
        {
            if (_playerState == null || _playerState.IsDead || _gameplayMap == null)
            {
                _moveInput = Vector2.zero;
                return;
            }

            if (SuppressAllInput)
            {
                _moveInput = Vector2.zero;
                _rigidbody.linearVelocity = Vector2.zero;
                return;
            }

            // 불릿 타임 중에도 스케일된 시간을 쓴다 — 플레이어도 세계와 같은 배율로 느려진다 (전체 균일 슬로우)
            float deltaTime = Time.deltaTime;
            _weapon.Tick(deltaTime);
            Dash.Tick(deltaTime);
            _playerState.IsInvincible = Dash.IsInvincible;   // 무적 소유권: DashPolicy → 상태 반영은 Controller

            _moveInput = _moveAction.ReadValue<Vector2>();
            UpdateAimDirection();

            if (!SuppressCombatInput)
            {
                if (_fireAction.IsPressed())
                {
                    if (_weapon.TryFire())
                    {
                        SpawnProjectile();
                    }
                    else if (_weapon.CurrentMagazineAmmo == 0)
                    {
                        _weapon.TryStartReload();   // 빈 탄창 자동 재장전 (임시 확정)
                    }
                }

                if (_reloadAction.WasPressedThisFrame())
                {
                    _weapon.TryStartReload();
                }
            }

            if (_dashAction.WasPressedThisFrame())
            {
                Vector2 dashDirection = _moveInput.sqrMagnitude > 1e-4f ? _moveInput : _aimDirection;
                Dash.TryStartDash(dashDirection);
            }
        }

        private void FixedUpdate()
        {
            if (_playerState == null || _playerState.IsDead || SuppressAllInput)
            {
                _rigidbody.linearVelocity = Vector2.zero;
                return;
            }

            _rigidbody.linearVelocity = Dash.IsDashing
                ? Dash.DashDirection * Dash.DashSpeed
                : _moveInput * _moveSpeed;
        }

        private void UpdateAimDirection()
        {
            if (_camera == null)
            {
                return;
            }

            Vector2 mouseScreen = _aimAction.ReadValue<Vector2>();
            Vector2 mouseWorld = _camera.ScreenToWorldPoint(mouseScreen);
            AimWorldPoint = mouseWorld;
            _aimDirection = AimMath.GetAimDirection(_rigidbody.position, mouseWorld);
        }

        private void SpawnProjectile()
        {
            if (_projectilePool == null)
            {
                return;
            }

            Vector2 origin = _firePoint != null ? (Vector2)_firePoint.position : _rigidbody.position;
            PlayerProjectileSnapshot snapshot = PlayerProjectileSnapshotPolicy.Create(
                _weapon.Stats.Damage,
                _weapon.Stats.ProjectileSpeed,
                StatusEffects.HasSlow(_playerState));

            // 산탄(PelletCount 2+)은 확산각 전체에 균등 부채꼴로 배치해 근거리 대상이
            // 여러 발을 동시에 맞을 수 있게 한다. 단발 무기는 기존처럼 확산각 안 무작위 1발.
            int pelletCount = Mathf.Max(1, _weapon.Stats.PelletCount);
            bool spawnedAny = false;
            for (int i = 0; i < pelletCount; i++)
            {
                Projectile projectile = _projectilePool.Get();
                if (projectile == null)
                {
                    break;   // 풀 고갈 — 풀이 이미 오류 로그를 남김
                }

                float random01 = pelletCount == 1
                    ? Random.value
                    : i / (float)(pelletCount - 1);
                Vector2 direction =
                    AimMath.ApplySpreadDegrees(_aimDirection, _weapon.Stats.Spread, random01);
                projectile.Launch(
                    new ProjectileLaunchData(
                        origin, direction, snapshot.Speed, snapshot.Damage,
                        ProjectileTeam.Player, "player", _projectileLifetimeSeconds, hitIndex: i,
                        detonationDistance: _weapon.Stats.DetonationDistance,
                        explosionRadius: _weapon.Stats.ExplosionRadius,
                        pierceCount: _weapon.Stats.PierceCount),
                    _projectilePool, _hitSink);
                if (projectile.TryGetComponent(out ProjectileFlipbookVisual flipbook))
                {
                    flipbook.Apply(_projectileVisualStyle, direction);
                }

                spawnedAny = true;
            }

            if (spawnedAny)
            {
                ProjectileFired?.Invoke();
            }
        }
    }
}
