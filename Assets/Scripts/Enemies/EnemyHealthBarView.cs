using Game.Battle;
using Game.Core.Events;
using Game.Core.Runtime;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 적 머리 위에 떠 있는 월드 스페이스 체력바 (표현 전용 — TECH 14.2,
    /// IHealthState를 읽기만 하고 체력을 수정하지 않는다).
    /// EnemyController.Initialize가 런타임에 자식으로 생성·바인딩하므로
    /// 프리팹마다 수동 배치할 필요가 없다.
    /// SpriteRenderer 2장(배경 + 채움)으로 그리며, 카드 모드에는 카드 HUD가
    /// 적 체력을 보여주므로 액션 모드에서만 표시한다 (BossLaserBeam 관례).
    /// </summary>
    public sealed class EnemyHealthBarView : MonoBehaviour
    {
        private const float BarWidth = 0.9f;
        private const float BarHeight = 0.1f;
        private const float BackgroundBorder = 0.04f;
        private const float LocalOffsetY = 0.85f;

        private const int BackgroundSortingOrder = 30;   // 몸체(EnemySpriteVisual)의 10보다 위
        private const int FillSortingOrder = 31;

        // ActionHudAssetBuilder의 체력 팔레트와 동일한 계열
        private static readonly Color FillColor = Hex("D94A4A");
        private static readonly Color BackgroundColor = Hex("241417");

        private static Sprite _centerSprite;   // 피벗 중앙 — 배경용
        private static Sprite _leftSprite;     // 피벗 왼쪽 — 채움이 왼쪽 기준으로 줄어들도록

        private SpriteRenderer _background;
        private SpriteRenderer _fill;
        private IHealthState _state;
        private ActionBattleController _battle;
        private bool _battleResolved;

        /// <summary>현재 채움 비율 (0~1) — 테스트 검증용.</summary>
        public float CurrentFillFraction { get; private set; } = 1f;

        /// <summary>
        /// 적 자식으로 체력바를 생성(이미 있으면 재사용)하고 상태에 바인딩한다.
        /// Room이 방마다 새 EnemyState를 만들어 재초기화해도 중복 생성되지 않는다.
        /// </summary>
        public static EnemyHealthBarView Attach(EnemyController enemy)
        {
            EnemyHealthBarView view =
                enemy.GetComponentInChildren<EnemyHealthBarView>(true);
            if (view == null)
            {
                var barObject = new GameObject("HealthBar");
                barObject.transform.SetParent(enemy.transform, false);
                barObject.transform.localPosition =
                    new Vector3(0f, LocalOffsetY, 0f);
                view = barObject.AddComponent<EnemyHealthBarView>();
            }

            view.Bind(enemy.State);
            return view;
        }

        /// <summary>구독 대상 상태를 교체하고 표시를 즉시 갱신한다.</summary>
        public void Bind(IHealthState state)
        {
            Unsubscribe();
            _state = state;
            if (_state != null)
            {
                _state.OnHealthChanged += HandleHealthChanged;
            }

            RefreshFill();
        }

        private void Awake()
        {
            EnsureSprites();

            _background = CreateRenderer(
                "Background", _centerSprite, BackgroundColor, BackgroundSortingOrder);
            _background.transform.localScale = new Vector3(
                BarWidth + BackgroundBorder * 2f,
                BarHeight + BackgroundBorder * 2f,
                1f);

            _fill = CreateRenderer(
                "Fill", _leftSprite, FillColor, FillSortingOrder);
            _fill.transform.localPosition =
                new Vector3(-BarWidth * 0.5f, 0f, 0f);

            RefreshFill();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Update()
        {
            bool visible = _state != null
                && !_state.IsDead
                && IsActionModeOrStandalone();
            if (_background.enabled != visible)
            {
                _background.enabled = visible;
                _fill.enabled = visible;
            }
        }

        private void HandleHealthChanged(HealthChangedEventArgs args)
        {
            RefreshFill();
        }

        private void RefreshFill()
        {
            CurrentFillFraction = _state != null && _state.MaxHealth > 0
                ? Mathf.Clamp01((float)_state.CurrentHealth / _state.MaxHealth)
                : 1f;
            if (_fill != null)
            {
                _fill.transform.localScale = new Vector3(
                    BarWidth * CurrentFillFraction, BarHeight, 1f);
            }
        }

        /// <summary>
        /// 액션 모드가 진행 중일 때만 true. 전투 컨트롤러가 없는 독립 데모 리그에서는
        /// 항상 표시한다 — 모드 개념 자체가 없기 때문이다.
        /// </summary>
        private bool IsActionModeOrStandalone()
        {
            if (!_battleResolved)
            {
                _battle = FindAnyObjectByType<ActionBattleController>();
                _battleResolved = true;
            }

            return _battle == null
                || (_battle.Context != null
                    && _battle.Context.CurrentBattleMode == BattleMode.ActionMode);
        }

        private void Unsubscribe()
        {
            if (_state != null)
            {
                _state.OnHealthChanged -= HandleHealthChanged;
            }
        }

        private SpriteRenderer CreateRenderer(
            string childName, Sprite sprite, Color color, int sortingOrder)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        /// <summary>
        /// 흰색 기본 텍스처로 1×1 유닛 스프라이트 2장을 만든다.
        /// 채움 스프라이트는 피벗이 왼쪽이라 X 스케일만 줄이면 왼쪽 기준으로 짧아진다.
        /// </summary>
        private static void EnsureSprites()
        {
            if (_centerSprite != null)
            {
                return;
            }

            Texture2D texture = Texture2D.whiteTexture;
            var rect = new Rect(0f, 0f, texture.width, texture.height);
            _centerSprite = Sprite.Create(
                texture, rect, new Vector2(0.5f, 0.5f), texture.width);
            _leftSprite = Sprite.Create(
                texture, rect, new Vector2(0f, 0.5f), texture.width);
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString($"#{hex}", out Color color)
                ? color
                : Color.magenta;
        }
    }
}
