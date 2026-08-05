using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 적 사망 순간 연출 (표현 전용, 에셋 불필요): 마지막 스프라이트의 흰 실루엣이
    /// 살짝 커지며 사라지고, 픽셀 파편이 사방으로 튀어 중력에 떨어진다.
    /// 사망 즉시 본체가 비활성화되므로 독립 오브젝트로 스폰해 끝까지 재생한다
    /// (ExplosionBurstVisual 관례). 시간은 스케일드 — 히트스톱 동안 잠깐 얼어붙었다
    /// 터지는 것이 의도된 연출이다.
    /// </summary>
    public sealed class DeathBurstVisual : MonoBehaviour
    {
        private const float SilhouetteSeconds = 0.22f;
        private const float SilhouetteScalePop = 1.18f;
        private const int DebrisCount = 8;
        private const float DebrisLifetimeSeconds = 0.55f;
        private const float DebrisGravity = 14f;
        private const float DebrisSpeedMin = 2.2f;
        private const float DebrisSpeedMax = 4.5f;

        private static Sprite _debrisSprite;   // 1x1px 런타임 생성 — 전 인스턴스 공유

        private SpriteRenderer _silhouette;
        private Vector3 _silhouetteBaseScale;
        private readonly Vector2[] _debrisVelocities = new Vector2[DebrisCount];
        private Transform[] _debrisTransforms;
        private SpriteRenderer[] _debrisRenderers;
        private float _elapsed;

        /// <summary>사망 위치에 버스트를 스폰한다. 실루엣 스프라이트가 없으면 파편만 튄다.</summary>
        public static void Spawn(
            Vector2 worldPosition, Sprite silhouette, bool flipX, Vector3 lossyScale, int sortingOrder)
        {
            var burstObject = new GameObject("DeathBurst");
            burstObject.transform.position = worldPosition;
            var burst = burstObject.AddComponent<DeathBurstVisual>();
            burst.Build(silhouette, flipX, lossyScale, sortingOrder);

            // 사망 펄스: 흰 라이트가 실루엣 팝과 함께 확 켜졌다 꺼진다 (라이팅 패스)
            LightPulse.Spawn(
                worldPosition,
                new Color(1f, 0.95f, 0.85f),
                peakIntensity: 1.3f,
                outerRadius: 2.2f,
                lifetimeSeconds: SilhouetteSeconds);
        }

        private void Build(Sprite silhouette, bool flipX, Vector3 lossyScale, int sortingOrder)
        {
            if (silhouette != null)
            {
                var silhouetteObject = new GameObject("Silhouette");
                silhouetteObject.transform.SetParent(transform, worldPositionStays: false);
                silhouetteObject.transform.localScale = lossyScale;
                _silhouetteBaseScale = lossyScale;
                _silhouette = silhouetteObject.AddComponent<SpriteRenderer>();
                _silhouette.sprite = silhouette;
                _silhouette.flipX = flipX;
                _silhouette.sortingOrder = sortingOrder + 1;
                SpriteFlashVisual.Attach(_silhouette)
                    ?.Flash(Color.white, SilhouetteSeconds + 1f);   // 수명 내내 실루엣 유지 (복구 전 파괴됨)
            }

            _debrisTransforms = new Transform[DebrisCount];
            _debrisRenderers = new SpriteRenderer[DebrisCount];
            for (int i = 0; i < DebrisCount; i++)
            {
                var debrisObject = new GameObject("Debris");
                debrisObject.transform.SetParent(transform, worldPositionStays: false);
                _debrisTransforms[i] = debrisObject.transform;
                _debrisRenderers[i] = debrisObject.AddComponent<SpriteRenderer>();
                _debrisRenderers[i].sprite = GetDebrisSprite();
                _debrisRenderers[i].sortingOrder = sortingOrder + 2;

                // 위쪽으로 살짝 치우친 부채꼴로 흩뿌린다 — 폭발 후 낙하가 자연스럽다
                float angle = Random.Range(20f, 160f) * Mathf.Deg2Rad;
                float speed = Random.Range(DebrisSpeedMin, DebrisSpeedMax);
                _debrisVelocities[i] =
                    new Vector2(Mathf.Cos(angle) * (Random.value < 0.5f ? -1f : 1f), Mathf.Sin(angle))
                        .normalized * speed;
            }
        }

        private void Update()
        {
            float deltaSeconds = Time.deltaTime;
            _elapsed += deltaSeconds;

            if (_silhouette != null)
            {
                float progress = Mathf.Clamp01(_elapsed / SilhouetteSeconds);
                if (progress >= 1f)
                {
                    Destroy(_silhouette.gameObject);
                    _silhouette = null;
                }
                else
                {
                    float scale = Mathf.Lerp(1f, SilhouetteScalePop, progress);
                    _silhouette.transform.localScale = _silhouetteBaseScale * scale;
                }
            }

            float debrisLife = _elapsed / DebrisLifetimeSeconds;
            if (debrisLife >= 1f)
            {
                if (_silhouette == null)
                {
                    Destroy(gameObject);
                }

                return;
            }

            for (int i = 0; i < DebrisCount; i++)
            {
                _debrisVelocities[i] += Vector2.down * (DebrisGravity * deltaSeconds);
                _debrisTransforms[i].localPosition += (Vector3)(_debrisVelocities[i] * deltaSeconds);

                // 마지막 40% 구간에서 알파 페이드
                Color color = _debrisRenderers[i].color;
                color.a = debrisLife > 0.6f ? 1f - (debrisLife - 0.6f) / 0.4f : 1f;
                _debrisRenderers[i].color = color;
            }
        }

        private static Sprite GetDebrisSprite()
        {
            if (_debrisSprite != null)
            {
                return _debrisSprite;
            }

            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point
            };
            texture.SetPixels32(new[] { new Color32(255, 255, 255, 255) });
            texture.Apply();

            // PPU 20 — 프로젝트 표준 픽셀 밀도(PixelArtSpriteImporter)와 맞춰 파편이
            // 월드 스프라이트의 1픽셀과 같은 크기로 보인다
            _debrisSprite = Sprite.Create(
                texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 20f);
            return _debrisSprite;
        }
    }
}
