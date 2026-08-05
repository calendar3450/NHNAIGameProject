using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Enemies
{
    /// <summary>
    /// 적 스프라이트 표현 공통 베이스: idle 시트를 코드로 순환하고,
    /// EnemyController.ProjectileFired 시 발사 시트를 1회 재생한다 (SoldierAimVisual 관례).
    /// 부모에 Rigidbody2D가 있으면(이동형) 수평 이동 방향으로 flipX 미러링한다 —
    /// 고정 포탑형은 Rigidbody2D가 없어 자연히 건너뛴다.
    /// 게임플레이에 관여하지 않는다. EnemyController가 없는 독립 데모 리그에서는
    /// 좌클릭으로 발사 연출을 확인한다.
    /// </summary>
    public abstract class EnemySpriteVisual : MonoBehaviour
    {
        private const float IdleFramesPerSecond = 6f;

        /// <summary>이 속도(유닛/초) 미만의 수평 이동은 방향 전환으로 보지 않는다 — 떨림 방지.</summary>
        private const float FlipVelocityThreshold = 0.05f;

        [SerializeField] private SpriteRenderer _bodyRenderer;
        [SerializeField] private Sprite[] _idleFrames;
        [SerializeField] private Sprite[] _fireFrames;
        [SerializeField] private int _bodySortingOrder = 10;

        [Min(0.01f)]
        [SerializeField] private float _fireFrameSeconds = 0.07f;

        private EnemyController _enemy;
        private Rigidbody2D _body;
        private float _fireElapsed = float.MaxValue;   // MaxValue = 비활성

        /// <summary>몸체 렌더러 — 피격 리액션(플래시·사망 실루엣) 같은 표현 레이어가 읽는다.</summary>
        public SpriteRenderer BodyRenderer => _bodyRenderer;

        private void Awake()
        {
            _enemy = GetComponentInParent<EnemyController>();
            _body = GetComponentInParent<Rigidbody2D>();
            _bodyRenderer.sortingOrder = _bodySortingOrder;
        }

        private void OnEnable()
        {
            if (_enemy != null)
            {
                _enemy.ProjectileFired += OnProjectileFired;
            }
        }

        private void OnDisable()
        {
            if (_enemy != null)
            {
                _enemy.ProjectileFired -= OnProjectileFired;
            }
        }

        private void Update()
        {
            HandleDemoInput();
            UpdateFacing();
            if (TryPlayFire())
            {
                return;
            }

            PlayIdle();
        }

        private void OnProjectileFired()
        {
            _fireElapsed = 0f;
        }

        private void HandleDemoInput()
        {
            if (_enemy != null)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                _fireElapsed = 0f;
            }
        }

        /// <summary>수평 이동 방향으로 몸을 미러링한다. 멈추면 마지막 방향을 유지한다.</summary>
        private void UpdateFacing()
        {
            if (_body == null)
            {
                return;
            }

            float vx = _body.linearVelocity.x;
            if (Mathf.Abs(vx) < FlipVelocityThreshold)
            {
                return;
            }

            _bodyRenderer.flipX = vx < 0f;
        }

        /// <summary>발사 연출 재생 중이면 true — idle 루프를 잠시 멈춘다.</summary>
        private bool TryPlayFire()
        {
            if (_fireFrames == null || _fireFrames.Length == 0
                || _fireElapsed >= _fireFrames.Length * _fireFrameSeconds)
            {
                return false;
            }

            int frame = Mathf.FloorToInt(_fireElapsed / _fireFrameSeconds);
            _bodyRenderer.sprite = _fireFrames[frame];
            _fireElapsed += Time.deltaTime;
            return true;
        }

        private void PlayIdle()
        {
            if (_idleFrames == null || _idleFrames.Length == 0)
            {
                return;
            }

            int frame = Mathf.FloorToInt(Time.time * IdleFramesPerSecond) % _idleFrames.Length;
            _bodyRenderer.sprite = _idleFrames[frame];
        }
    }
}
