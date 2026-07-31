using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 저격형 적(발리스타 석상)의 발사 예고 레이저 조준선.
    /// 다음 발사가 텔레그래프 창 안으로 들어오면 적 위치에서 플레이어 방향으로
    /// 붉은 선을 긋고, 남은 시간이 0에 가까워질수록 선명해져 "조준 완료"를 읽게 한다.
    /// 억제·사망·미초기화 상태에서는 선을 숨긴다. 게임플레이에 관여하지 않는
    /// 순수 표현 컴포넌트로, AddComponent만으로 자체 구성된다 (인스펙터 설정 불필요).
    /// </summary>
    public sealed class LaserAimGuide : MonoBehaviour
    {
        /// <summary>자기 콜라이더를 건너뛰고 첫 실체 충돌을 찾기 위한 히트 버퍼 크기.</summary>
        private const int MaxRaycastHits = 8;

        [Tooltip("다음 발사 몇 초 전부터 조준선을 표시할지")]
        [Min(0.05f)]
        [SerializeField] private float _telegraphSeconds = 1.2f;

        [Tooltip("조준선 최대 길이 — 실체 콜라이더에 막히면 그 지점까지만 그린다")]
        [Min(1f)]
        [SerializeField] private float _maxDistance = 30f;

        [Min(0.005f)]
        [SerializeField] private float _lineWidth = 0.05f;

        [Tooltip("바닥 위·HUD 아래에 그리도록 몸체 스프라이트(10)보다 낮은 값")]
        [SerializeField] private int _sortingOrder = 9;

        [Range(0f, 1f)]
        [SerializeField] private float _minAlpha = 0.15f;

        [Range(0f, 1f)]
        [SerializeField] private float _maxAlpha = 0.9f;

        private readonly RaycastHit2D[] _hits = new RaycastHit2D[MaxRaycastHits];

        private EnemyController _enemy;
        private LineRenderer _line;
        private Material _material;
        private ContactFilter2D _contactFilter;

        private void Awake()
        {
            _enemy = GetComponentInParent<EnemyController>();

            // 트리거는 통과, 실체 콜라이더만 레이저를 막는다 (레이어 무관)
            _contactFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = false,
            };

            if (!TryGetComponent(out _line))
            {
                _line = gameObject.AddComponent<LineRenderer>();
            }

            _line.useWorldSpace = true;
            _line.positionCount = 2;
            _line.startWidth = _lineWidth;
            _line.endWidth = _lineWidth;
            _line.sortingOrder = _sortingOrder;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _material = new Material(shader);
                _line.material = _material;
            }

            _line.enabled = false;
        }

        private void OnDestroy()
        {
            if (_material != null)
            {
                Destroy(_material);
            }
        }

        private void LateUpdate()
        {
            if (_enemy == null)
            {
                SetVisible(false);
                return;
            }

            // TimeUntilNextShot은 미초기화·억제·사망 시 무한대 — 창 비교만으로 전부 걸러진다
            float timeUntilShot = _enemy.TimeUntilNextShot;
            Transform player = _enemy.PlayerTransform;
            if (timeUntilShot > _telegraphSeconds || player == null)
            {
                SetVisible(false);
                return;
            }

            Vector2 origin = _enemy.transform.position;
            Vector2 toPlayer = (Vector2)player.position - origin;
            if (toPlayer.sqrMagnitude < 1e-6f)
            {
                SetVisible(false);
                return;
            }

            Vector2 direction = toPlayer.normalized;
            float length = ResolveBeamLength(origin, direction);
            float alpha = EvaluateTelegraphAlpha(timeUntilShot, _telegraphSeconds, _minAlpha, _maxAlpha);
            Color color = new Color(1f, 0f, 0f, alpha);

            _line.startColor = color;
            _line.endColor = color;
            _line.SetPosition(0, origin);
            _line.SetPosition(1, origin + direction * length);
            SetVisible(true);
        }

        /// <summary>
        /// 텔레그래프 알파 램프: 남은 시간이 창 길이일 때 최소, 0에 가까울수록 최대로
        /// 선형 보간한다. 창 밖 값은 양 끝으로 클램프된다.
        /// </summary>
        public static float EvaluateTelegraphAlpha(
            float timeUntilShot,
            float telegraphSeconds,
            float minAlpha,
            float maxAlpha)
        {
            if (telegraphSeconds <= 0f)
            {
                return maxAlpha;
            }

            float progress = Mathf.Clamp01(1f - timeUntilShot / telegraphSeconds);
            return Mathf.Lerp(minAlpha, maxAlpha, progress);
        }

        /// <summary>
        /// 원점에서 플레이어 방향으로 실체(비트리거) 콜라이더에 막히는 지점까지의
        /// 거리를 구한다. 발사자 자신의 콜라이더는 건너뛰고, 아무것도 없으면 최대 길이.
        /// </summary>
        private float ResolveBeamLength(Vector2 origin, Vector2 direction)
        {
            int count = Physics2D.Raycast(origin, direction, _contactFilter, _hits, _maxDistance);
            float closest = _maxDistance;
            for (int i = 0; i < count; i++)
            {
                Collider2D collider = _hits[i].collider;
                if (collider == null
                    || collider.GetComponentInParent<EnemyController>() == _enemy)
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

        private void SetVisible(bool visible)
        {
            if (_line != null && _line.enabled != visible)
            {
                _line.enabled = visible;
            }
        }
    }
}
