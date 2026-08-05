using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 스프라이트를 잠깐 단색 실루엣으로 바꾸는 피격 플래시 (표현 전용).
    /// 렌더러의 머티리얼을 공유 플래시 머티리얼로 스왑했다가 시간이 지나면 되돌린다 —
    /// 색은 MaterialPropertyBlock으로 렌더러마다 따로 지정하므로 머티리얼 인스턴스가 늘지 않는다.
    /// unscaled 시간으로 복구한다 — 히트스톱(극단 슬로우) 중에도 플래시는 제때 꺼진다.
    /// 셰이더(Resources/Shaders/SpriteFlash)가 없으면 조용히 아무것도 하지 않는다.
    /// </summary>
    public sealed class SpriteFlashVisual : MonoBehaviour
    {
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        private static Material _flashMaterial;
        private static bool _flashMaterialResolved;

        private MaterialPropertyBlock _propertyBlock;
        private SpriteRenderer _renderer;
        private Material _originalMaterial;
        private float _remainingSeconds;

        /// <summary>렌더러와 같은 오브젝트에 플래시 컴포넌트를 부착한다 (이미 있으면 재사용).</summary>
        public static SpriteFlashVisual Attach(SpriteRenderer renderer)
        {
            if (renderer == null)
            {
                return null;
            }

            if (!renderer.TryGetComponent(out SpriteFlashVisual visual))
            {
                visual = renderer.gameObject.AddComponent<SpriteFlashVisual>();
            }

            visual._renderer = renderer;
            return visual;
        }

        /// <summary>지정 색으로 duration 동안 실루엣 플래시를 켠다. 진행 중이면 다시 시작한다.</summary>
        public void Flash(Color color, float durationSeconds)
        {
            Material flashMaterial = GetFlashMaterial();
            if (flashMaterial == null || _renderer == null || durationSeconds <= 0f)
            {
                return;
            }

            if (_remainingSeconds <= 0f)
            {
                _originalMaterial = _renderer.sharedMaterial;   // 스왑 전 원본만 기억한다
            }

            _propertyBlock ??= new MaterialPropertyBlock();
            _renderer.sharedMaterial = flashMaterial;
            _renderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(FlashColorId, color);
            _renderer.SetPropertyBlock(_propertyBlock);
            _remainingSeconds = durationSeconds;
        }

        private void Update()
        {
            if (_remainingSeconds <= 0f)
            {
                return;
            }

            _remainingSeconds -= Time.unscaledDeltaTime;
            if (_remainingSeconds <= 0f)
            {
                Restore();
            }
        }

        private void OnDisable()
        {
            // 플래시 도중 비활성화(사망 등)돼도 원본 머티리얼로 반드시 복구한다
            if (_remainingSeconds > 0f)
            {
                _remainingSeconds = 0f;
                Restore();
            }
        }

        private void Restore()
        {
            if (_renderer != null && _originalMaterial != null)
            {
                _renderer.sharedMaterial = _originalMaterial;
            }
        }

        private static Material GetFlashMaterial()
        {
            if (_flashMaterialResolved)
            {
                return _flashMaterial;
            }

            _flashMaterialResolved = true;
            Shader shader = Resources.Load<Shader>("Shaders/SpriteFlash");
            if (shader == null)
            {
                Debug.LogWarning("[SpriteFlashVisual] Resources/Shaders/SpriteFlash 셰이더가 없어 플래시를 건너뜁니다");
                return null;
            }

            _flashMaterial = new Material(shader);
            return _flashMaterial;
        }
    }
}
