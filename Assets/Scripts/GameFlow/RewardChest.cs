using System;
using Game.ActionMode;
using Game.Core.Runtime;
using UnityEngine;

namespace Game.GameFlow
{
    /// <summary>
    /// 방 클리어 보상 상자: 방을 클리어하면 방 중앙에 나타나고, 플레이어가 접촉하면
    /// OnOpened를 1회 발행한다 (RewardFlowController가 구독해 보상 패널을 연다).
    /// 마지막 적 처치가 곧바로 보상 선택으로 이어지며 생기는 오클릭을 막는 장치라,
    /// 등장 직후 상자 위에 서 있던 플레이어가 즉시 열어버리지 않도록
    /// 짧은 무장 지연이 지나야 접촉을 받는다. 플레이어 판별·표시 토글은 FloorPortal과 같은 패턴.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D), typeof(SpriteRenderer))]
    public sealed class RewardChest : MonoBehaviour
    {
        [Tooltip("등장 후 접촉을 받기 시작할 때까지의 지연(초) — 상자 자리 위 즉시 개봉 방지")]
        [SerializeField] private float _armDelaySeconds = 0.5f;

        private CircleCollider2D _trigger;
        private SpriteRenderer _sprite;
        private bool _isVisible;
        private float _armedAt;

        /// <summary>플레이어가 상자를 열었을 때 발생 (등장당 1회 — 열리는 즉시 숨긴다).</summary>
        public event Action OnOpened;

        /// <summary>
        /// 씬에 상자가 배선되지 않았을 때의 런타임 폴백 (AudioBootstrap과 같은 취지 — 씬 배치 불필요).
        /// 씬 셋업 메뉴를 다시 실행하면 에디터 배치 상자가 우선 사용되고 이 경로는 쓰이지 않는다.
        /// </summary>
        public static RewardChest CreateRuntimeFallback()
        {
            var go = new GameObject("RewardChest(Runtime)");

            var renderer = go.AddComponent<SpriteRenderer>();
            Sprite chestSprite = Resources.Load<Sprite>("Sprites/reward_chest");
            if (chestSprite != null)
            {
                renderer.sprite = chestSprite;
            }
            else
            {
                // 스프라이트 에셋이 없는 환경(임포트 전)에서도 동작하는 최후 수단
                renderer.sprite = BuildCircleSprite();
                renderer.color = new Color(0.95f, 0.78f, 0.25f);   // 황금색 — 보상 상자
            }

            renderer.sortingOrder = 1;

            var trigger = go.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 0.8f;

            return go.AddComponent<RewardChest>();
        }

        // 빌트인 스프라이트는 에디터 전용(AssetDatabase)이라 런타임 폴백은 원을 직접 그린다.
        private static Sprite BuildCircleSprite()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            float center = (size - 1) / 2f;
            float radius = size / 2f - 1f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    bool inside = dx * dx + dy * dy <= radius * radius;
                    pixels[y * size + x] = inside
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(0, 0, 0, 0);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit: 36f);   // 지름 64px ≈ 월드 1.8유닛
        }

        private void Awake()
        {
            _trigger = GetComponent<CircleCollider2D>();
            _sprite = GetComponent<SpriteRenderer>();
            _trigger.isTrigger = true;
            SetVisible(false);
        }

        /// <summary>클리어된 방 중앙에 상자를 등장시킨다.</summary>
        public void AppearAt(Vector3 position)
        {
            transform.position = position;
            _armedAt = Time.time + _armDelaySeconds;
            SetVisible(true);
        }

        /// <summary>상자를 숨긴다 (보상 개봉 후 또는 흐름 재설정).</summary>
        public void Hide()
        {
            SetVisible(false);
        }

        // Enter가 아닌 Stay를 쓴다 — 무장 지연 중에 이미 상자 위에 서 있던 플레이어는
        // 다시 밖으로 나갔다 들어오지 않아도 지연이 끝나는 순간 열 수 있어야 한다.
        private void OnTriggerStay2D(Collider2D other)
        {
            if (!_isVisible || Time.time < _armedAt)
            {
                return;
            }

            // Room 입장 감지와 동일한 플레이어 판별 (바인딩 전 오입장 방지 포함)
            if (!other.TryGetComponent<CombatantBinder>(out CombatantBinder binder) ||
                binder.State == null ||
                binder.Team != ProjectileTeam.Player)
            {
                return;
            }

            SetVisible(false);
            OnOpened?.Invoke();
        }

        private void SetVisible(bool visible)
        {
            _isVisible = visible;
            _trigger.enabled = visible;
            _sprite.enabled = visible;
        }
    }
}
