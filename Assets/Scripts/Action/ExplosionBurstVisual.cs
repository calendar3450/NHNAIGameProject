using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 폭발 플립북 1회 재생 (표현 전용 — 판정은 Projectile.Explode가 담당).
    /// 투사체는 폭발 즉시 풀로 돌아가므로 독립 오브젝트로 분리해 끝까지 재생한다.
    /// 폭발 빈도가 낮아(초당 1회 수준) 풀 없이 생성·파괴한다.
    /// 시간은 스케일드 타임 — 불릿 타임 중에는 세계와 함께 느려진다.
    /// </summary>
    public sealed class ExplosionBurstVisual : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private Sprite[] _frames;
        private float _framesPerSecond;
        private float _elapsed;

        public static void Spawn(Vector2 worldPosition, ProjectileVisualStyle style, int sortingOrder)
        {
            if (style == null || !style.HasExplosionFrames)
            {
                return;
            }

            var burstObject = new GameObject("ExplosionBurst");
            burstObject.transform.position = worldPosition;
            burstObject.transform.localScale =
                new Vector3(style.ExplosionScale, style.ExplosionScale, 1f);

            var burst = burstObject.AddComponent<ExplosionBurstVisual>();
            burst._renderer = burstObject.AddComponent<SpriteRenderer>();
            burst._renderer.sortingOrder = sortingOrder;
            burst._frames = style.ExplosionFrames;
            burst._framesPerSecond = style.ExplosionFramesPerSecond;
            burst._renderer.sprite = style.ExplosionFrames[0];

            // 폭발 섬광: 주황 라이트가 플립북 수명 동안 잦아든다 (라이팅 패스)
            LightPulse.Spawn(
                worldPosition,
                new Color(1f, 0.62f, 0.3f),
                peakIntensity: 2.2f,
                outerRadius: 3.5f * style.ExplosionScale,
                lifetimeSeconds: style.ExplosionFrames.Length
                    / Mathf.Max(1f, style.ExplosionFramesPerSecond));
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            int frame = (int)(_elapsed * _framesPerSecond);
            if (frame >= _frames.Length)
            {
                Destroy(gameObject);
                return;
            }

            _renderer.sprite = _frames[frame];
        }
    }
}
