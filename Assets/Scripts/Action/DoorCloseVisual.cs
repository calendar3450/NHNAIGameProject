using UnityEngine;

namespace Game.ActionMode
{
    public interface IDoorCloseTimeSource
    {
        float DeltaTime { get; }
    }

    public sealed class UnityDoorCloseTimeSource : IDoorCloseTimeSource
    {
        public static UnityDoorCloseTimeSource Instance { get; } = new UnityDoorCloseTimeSource();

        private UnityDoorCloseTimeSource()
        {
        }

        public float DeltaTime => Time.deltaTime;
    }

    /// <summary>
    /// 방 잠금 문이 활성화될 때(닫힐 때) 석판이 위에서 미끄러져 내려오는 연출.
    /// 표현 전용 — 콜라이더는 부모(문)에 있어 활성화 즉시 막히고, 이 스크립트는
    /// 자식 비주얼의 위치만 움직인다. 시작 위치의 석판은 벽 타일맵 뒤에 가려져 있다.
    /// </summary>
    public sealed class DoorCloseVisual : MonoBehaviour
    {
        [SerializeField] private Transform _visual;
        [SerializeField] private Vector2 _slideDirection = Vector2.up;

        [Tooltip("석판이 내려오기 시작하는 월드 높이 (유닛). 벽 뒤에 숨을 만큼 위여야 한다")]
        [Min(0f)]
        [SerializeField] private float _slideDistance = 6f;

        [Min(0.01f)]
        [SerializeField] private float _duration = 0.25f;

        private float _elapsed;
        private IDoorCloseTimeSource _timeSource = UnityDoorCloseTimeSource.Instance;

        public void ConfigureTimeSource(IDoorCloseTimeSource timeSource)
        {
            _timeSource = timeSource ?? UnityDoorCloseTimeSource.Instance;
        }

        public void Configure(Transform visual)
        {
            Configure(visual, Vector2.up);
        }

        public void Configure(Transform visual, Vector2 slideDirection)
        {
            _visual = visual;
            _slideDirection = slideDirection.sqrMagnitude > 0f
                ? slideDirection.normalized
                : Vector2.up;
        }

        private void OnEnable()
        {
            _elapsed = 0f;
            Apply();
        }

        private void Update()
        {
            if (_visual == null || _elapsed >= _duration)
            {
                return;
            }

            _elapsed += _timeSource.DeltaTime;
            Apply();
        }

        private void Apply()
        {
            if (_visual == null)
            {
                return;
            }

            float t = Mathf.Clamp01(_elapsed / _duration);
            float eased = t * t;   // 가속하며 떨어져 '쿵' 닫히는 느낌
            // Door parents are scaled to match collision geometry. Convert the authored
            // world-space travel distance into parent-local space so that scale cannot
            // multiply the slide from 6 units to dozens of units.
            bool horizontal = Mathf.Abs(_slideDirection.x) > Mathf.Abs(_slideDirection.y);
            float parentScale = _visual.parent != null
                ? Mathf.Abs(horizontal
                    ? _visual.parent.lossyScale.x
                    : _visual.parent.lossyScale.y)
                : 1f;
            float localSlideDistance = Mathf.Approximately(parentScale, 0f)
                ? _slideDistance
                : _slideDistance / parentScale;
            _visual.localPosition =
                (Vector3)(_slideDirection * ((1f - eased) * localSlideDistance));
        }
    }
}
