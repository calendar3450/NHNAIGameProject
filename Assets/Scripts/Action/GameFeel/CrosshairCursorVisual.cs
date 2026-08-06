using System;
using Game.Core.Runtime;
using Game.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.ActionMode
{
    /// <summary>
    /// FPS식 저격 스코프 크로스헤어 (표현 전용, 에셋 불필요): 액션 모드에서 OS 커서를
    /// 숨기고 마우스 위치에 코드 생성 픽셀 스코프 레티클을 그린다. 카드 모드·전투 정산·
    /// 일시정지(timeScale 0) 중에는 OS 커서를 복원해 클릭 UI를 방해하지 않는다.
    /// 재장전 중에는 스코프가 회전하며 반투명해진다 — "지금은 못 쏜다"는 신호.
    /// ActionBattleController가 런타임 부착한다 (PlayerHitReaction 관례).
    /// </summary>
    public sealed class CrosshairCursorVisual : MonoBehaviour
    {
        private const float PixelsPerUnit = 20f;   // PixelArtSpriteImporter와 동일한 표준 밀도
        private const int ReticleSortingOrder = 60;   // 방 데코 먼지(15)보다 항상 위
        private const float ReloadSpinDegreesPerSecond = 220f;
        private const float NormalAlpha = 0.9f;
        private const float ReloadAlpha = 0.45f;

        private static Sprite _reticleSprite;

        private PlayerActionController _player;
        private Func<BattleContext> _contextProvider;
        private Camera _camera;
        private Transform _reticle;
        private SpriteRenderer _renderer;
        private bool _cursorHidden;

        /// <summary>호스트에 크로스헤어를 부착한다 (이미 있으면 재사용 — 멱등).</summary>
        public static CrosshairCursorVisual Attach(
            MonoBehaviour host,
            PlayerActionController player,
            Func<BattleContext> contextProvider)
        {
            if (host == null || player == null)
            {
                return null;
            }

            if (!host.TryGetComponent(out CrosshairCursorVisual visual))
            {
                visual = host.gameObject.AddComponent<CrosshairCursorVisual>();
            }

            visual._player = player;
            visual._contextProvider = contextProvider;
            return visual;
        }

        private void Start()
        {
            _camera = Camera.main;
            EnsureSprite();

            var child = new GameObject("Crosshair");
            child.transform.SetParent(transform, worldPositionStays: false);
            _reticle = child.transform;
            _renderer = child.AddComponent<SpriteRenderer>();
            _renderer.sprite = _reticleSprite;
            _renderer.sortingOrder = ReticleSortingOrder;
            _renderer.enabled = false;
        }

        private void LateUpdate()
        {
            bool active = ShouldShowCrosshair();

            // 매 프레임 강제 적용한다 — Unity는 포커스 전환(창 클릭·Alt-Tab 등) 시
            // 커서 가시성을 임의로 복원하므로, 상태 변화 때만 호출하면 OS 커서가
            // 크로스헤어와 겹쳐 보이는 순간이 생긴다. 에디터 Game 뷰는 visible=false만으로
            // 커서가 안 숨겨지는 경우가 있어 lockState=Confined를 함께 건다 — 덤으로
            // 전투 중 마우스가 창 밖으로 나가는 것도 막는다.
            Cursor.visible = !active;
            Cursor.lockState = active ? CursorLockMode.Confined : CursorLockMode.None;
            _cursorHidden = active;
            if (_renderer == null)
            {
                return;
            }

            _renderer.enabled = active;
            if (!active)
            {
                return;
            }

            // 마우스 스크린 좌표를 직접 월드로 변환한다 — 입력 잠금 여부와 무관하게
            // 크로스헤어는 항상 마우스를 따라가야 커서가 사라진 느낌이 없다.
            Mouse mouse = Mouse.current;
            if (mouse == null || _camera == null)
            {
                return;
            }

            Vector3 world = _camera.ScreenToWorldPoint(mouse.position.ReadValue());
            _reticle.position = new Vector3(world.x, world.y, 0f);

            WeaponRuntime weapon = _player != null ? _player.Weapon : null;
            bool reloading = weapon != null && weapon.IsReloading;
            _reticle.localRotation = reloading
                ? Quaternion.Euler(0f, 0f, Time.time * ReloadSpinDegreesPerSecond)
                : Quaternion.identity;

            Color color = _renderer.color;
            color.a = reloading ? ReloadAlpha : NormalAlpha;
            _renderer.color = color;
        }

        private bool ShouldShowCrosshair()
        {
            // 일시정지 메뉴(ESC)는 timeScale 0으로 세계를 멈춘다 — 메뉴 클릭엔 OS 커서
            if (Mathf.Approximately(Time.timeScale, 0f))
            {
                return false;
            }

            // 전투 밖(탐험 이동)에서도 조준 사격이 가능하므로 컨텍스트가 없으면 표시한다
            BattleContext context = _contextProvider?.Invoke();
            return context == null || context.CurrentBattleMode == BattleMode.ActionMode;
        }

        private void OnDisable()
        {
            if (_cursorHidden)
            {
                _cursorHidden = false;
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }

            if (_renderer != null)
            {
                _renderer.enabled = false;
            }
        }

        // ---- 코드 생성 픽셀 스프라이트 (전 인스턴스 공유) ----

        private static void EnsureSprite()
        {
            if (_reticleSprite != null)
            {
                return;
            }

            // 저격 스코프 레티클 19×19: 외곽 원형 링 + 중앙에 틈을 둔 십자선 + 붉은 조준점
            var lineColor = new Color32(235, 240, 250, 255);
            var dotColor = new Color32(236, 84, 62, 255);
            const int Center = 9;
            const float RingRadius = 8f;

            _reticleSprite = CreateSprite(19, 19, (x, y) =>
            {
                int dx = x - Center;
                int dy = y - Center;
                if (dx == 0 && dy == 0)
                {
                    return dotColor;
                }

                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                bool onRing = Mathf.Abs(distance - RingRadius) <= 0.55f;

                // 십자선은 중앙 3픽셀을 비워 조준점이 또렷하게 보이게 한다
                int axisOffset = Mathf.Abs(dx) + Mathf.Abs(dy);   // 축 위에서는 |dx| 또는 |dy|
                bool onCross = (dx == 0 || dy == 0) && axisOffset >= 4 && axisOffset <= 9;
                return onRing || onCross ? lineColor : default;
            });
        }

        private static Sprite CreateSprite(
            int width, int height, Func<int, int, Color32> pixelAt)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = pixelAt(x, y);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(
                texture,
                new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f),   // 중앙 피벗 — 조준점이 마우스 위치에 정확히 온다
                PixelsPerUnit);
        }
    }
}
