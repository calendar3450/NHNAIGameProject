using Game.Battle;
using Game.Core.Events;
using Game.Core.Runtime;
using TMPro;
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
    /// 방어도(Block)가 있으면 바 왼쪽에 방패 배지 + 숫자를 함께 표시한다 —
    /// 카드 HUD(BlockHudPresenter)와 같은 "0이면 숨김" 규칙.
    /// </summary>
    public sealed class EnemyHealthBarView : MonoBehaviour
    {
        private const float BarWidth = 0.9f;
        private const float BarHeight = 0.1f;
        private const float BackgroundBorder = 0.04f;
        private const float LocalOffsetY = 0.85f;

        private const int BackgroundSortingOrder = 30;   // 몸체(EnemySpriteVisual)의 10보다 위
        private const int FillSortingOrder = 31;
        private const int BlockBadgeSortingOrder = 32;
        private const int BlockTextSortingOrder = 33;

        // 방패 배지는 바 왼쪽 바깥에 붙는다 (카드 HUD의 BlockHudPresenter와 같은 자리 관례)
        private const float BlockBadgeSize = 0.34f;
        private const float BlockBadgeOffsetX =
            -(BarWidth * 0.5f + BackgroundBorder + 0.20f);
        private const float BlockTextFontSize = 2.2f;

        // ActionHudAssetBuilder의 체력 팔레트와 동일한 계열
        private static readonly Color FillColor = Hex("D94A4A");
        private static readonly Color BackgroundColor = Hex("241417");
        private static readonly Color BlockFillColor = Hex("4A7FD9");
        private static readonly Color BlockOutlineColor = Hex("151A24");

        private static Sprite _centerSprite;   // 피벗 중앙 — 배경용
        private static Sprite _leftSprite;     // 피벗 왼쪽 — 채움이 왼쪽 기준으로 줄어들도록
        private static Sprite _shieldSprite;   // 방어도 배지용 방패 실루엣

        private SpriteRenderer _background;
        private SpriteRenderer _fill;
        private SpriteRenderer _blockBadge;
        private TextMeshPro _blockText;
        private MeshRenderer _blockTextRenderer;
        private IHealthState _state;
        private CombatantState _combatant;
        private ActionBattleController _battle;
        private bool _battleResolved;

        /// <summary>현재 채움 비율 (0~1) — 테스트 검증용.</summary>
        public float CurrentFillFraction { get; private set; } = 1f;

        /// <summary>현재 표시 중인 방어도 — 테스트 검증용. 0이면 배지를 숨긴다.</summary>
        public int CurrentBlockAmount { get; private set; }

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
            _combatant = state as CombatantState;
            if (_state != null)
            {
                _state.OnHealthChanged += HandleHealthChanged;
            }

            if (_combatant != null)
            {
                _combatant.OnBlockChanged += HandleBlockChanged;
            }

            RefreshFill();
            RefreshBlock();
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

            _blockBadge = CreateRenderer(
                "BlockBadge", _shieldSprite, Color.white, BlockBadgeSortingOrder);
            _blockBadge.transform.localPosition =
                new Vector3(BlockBadgeOffsetX, 0f, 0f);
            _blockBadge.transform.localScale =
                new Vector3(BlockBadgeSize, BlockBadgeSize, 1f);

            CreateBlockText();

            // 방어도가 생기기 전 첫 프레임에 배지가 깜빡 보이지 않도록 꺼두고,
            // 이후 표시 여부는 Update가 소유한다.
            _blockBadge.enabled = false;
            _blockTextRenderer.enabled = false;

            RefreshFill();
            RefreshBlock();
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

            bool blockVisible = visible && CurrentBlockAmount > 0;
            if (_blockBadge.enabled != blockVisible)
            {
                _blockBadge.enabled = blockVisible;
                _blockTextRenderer.enabled = blockVisible;
            }
        }

        private void HandleHealthChanged(HealthChangedEventArgs args)
        {
            RefreshFill();
        }

        private void HandleBlockChanged(BlockChangedEventArgs args)
        {
            RefreshBlock();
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

        private void RefreshBlock()
        {
            CurrentBlockAmount = _combatant?.Block ?? 0;
            if (_blockText != null)
            {
                _blockText.text = CurrentBlockAmount.ToString();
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

            if (_combatant != null)
            {
                _combatant.OnBlockChanged -= HandleBlockChanged;
            }
        }

        /// <summary>
        /// 방어도 숫자용 월드 스페이스 TMP 텍스트를 배지 위에 생성한다.
        /// 폰트는 TMP 기본 폰트를 그대로 쓴다 — 숫자만 표시하므로 한글 폰트가 필요 없다.
        /// </summary>
        private void CreateBlockText()
        {
            var textObject = new GameObject("BlockText");
            textObject.transform.SetParent(transform, false);
            textObject.transform.localPosition =
                new Vector3(BlockBadgeOffsetX, 0f, 0f);

            _blockText = textObject.AddComponent<TextMeshPro>();
            _blockText.rectTransform.sizeDelta = Vector2.one;
            _blockText.fontSize = BlockTextFontSize;
            _blockText.fontStyle = FontStyles.Bold;
            _blockText.alignment = TextAlignmentOptions.Center;
            _blockText.color = Color.white;
            _blockText.textWrappingMode = TextWrappingModes.NoWrap;

            _blockTextRenderer = textObject.GetComponent<MeshRenderer>();
            _blockTextRenderer.sortingOrder = BlockTextSortingOrder;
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
            _shieldSprite = CreateShieldSprite();
        }

        /// <summary>
        /// 방패 실루엣(위는 평평하고 아래로 뾰족한 형태)을 픽셀로 그려
        /// 1×1 유닛 스프라이트를 만든다. 외곽 2px는 어두운 테두리색으로 칠해
        /// 어떤 배경 위에서도 배지가 구분되게 한다.
        /// </summary>
        private static Sprite CreateShieldSprite()
        {
            const int size = 32;
            const int outlineThickness = 2;

            var inside = new bool[size, size];
            for (int y = 0; y < size; y++)
            {
                // v: 0(아래 꼭짓점) ~ 1(위쪽 변)
                float v = (y + 0.5f) / size;
                float halfWidth = v >= 0.42f
                    ? 0.9f
                    : 0.9f * Mathf.Pow(v / 0.42f, 0.6f);
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    inside[x, y] = Mathf.Abs(u) <= halfWidth;
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (!inside[x, y])
                    {
                        continue;   // pixels 기본값이 투명이므로 그대로 둔다
                    }

                    bool isOutline = false;
                    for (int dy = -outlineThickness;
                         dy <= outlineThickness && !isOutline;
                         dy++)
                    {
                        for (int dx = -outlineThickness;
                             dx <= outlineThickness && !isOutline;
                             dx++)
                        {
                            int nx = x + dx;
                            int ny = y + dy;
                            isOutline = nx < 0 || nx >= size
                                || ny < 0 || ny >= size
                                || !inside[nx, ny];
                        }
                    }

                    pixels[y * size + x] =
                        isOutline ? BlockOutlineColor : BlockFillColor;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                size);
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString($"#{hex}", out Color color)
                ? color
                : Color.magenta;
        }
    }
}
