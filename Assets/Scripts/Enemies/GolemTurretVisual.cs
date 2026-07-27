using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Enemies
{
    /// <summary>
    /// 고정 포탑형 골렘 표현 전용 컴포넌트: idle 시트를 코드로 순환하고,
    /// EnemyController.ProjectileFired 시 발사 시트를 1회 재생한다 (SoldierAimVisual 관례).
    /// 게임플레이에 관여하지 않는다. EnemyController가 없는 독립 데모 리그에서는
    /// 좌클릭으로 발사 연출을 확인한다.
    /// </summary>
    public sealed class GolemTurretVisual : MonoBehaviour
    {
        private const float IdleFramesPerSecond = 6f;

        [SerializeField] private SpriteRenderer _bodyRenderer;
        [SerializeField] private Sprite[] _idleFrames;
        [SerializeField] private Sprite[] _fireFrames;
        [SerializeField] private int _bodySortingOrder = 10;

        [Min(0.01f)]
        [SerializeField] private float _fireFrameSeconds = 0.07f;

        private EnemyController _enemy;
        private float _fireElapsed = float.MaxValue;   // MaxValue = 비활성

        private void Awake()
        {
            _enemy = GetComponentInParent<EnemyController>();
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
