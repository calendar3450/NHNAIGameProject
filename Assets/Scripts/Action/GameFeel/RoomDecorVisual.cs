using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.ActionMode
{
    /// <summary>
    /// 방 환경 데코 (표현 전용, 에셋 불필요): 균열 데칼·항아리·기둥 파편 프랍,
    /// 떠다니는 먼지, 불씨를 뿜는 벽 횃불(따뜻한 Light2D 포함)을 방 경계 안에 배치한다.
    /// 스프라이트는 전부 코드로 생성한 픽셀아트(PPU 20, Point)이며, 배치는 방 위치를
    /// 시드로 한 결정적 난수라 재입장해도 같은 모습이다. Room.Awake가 런타임 부착한다
    /// (EnemyHealthBarView 관례) — 콜라이더가 없어 게임플레이에 관여하지 않는다.
    /// 시간은 스케일드 — 카드 모드 정지 중에는 먼지·불꽃도 세계와 함께 멈춘다.
    /// </summary>
    public sealed class RoomDecorVisual : MonoBehaviour
    {
        private const float PixelsPerUnit = 20f;   // PixelArtSpriteImporter와 동일한 표준 밀도

        // 정렬: 바닥 -9, 벽 -4, 캐릭터 10 (기존 씬 규약)
        private const int CrackSortingOrder = -8;
        private const int PropSortingOrder = -5;
        private const int TorchSortingOrder = -3;
        private const int EmberSortingOrder = -2;
        private const int DustSortingOrder = 15;

        private const int DustCount = 10;
        private const int EmbersPerTorch = 3;

        /// <summary>방 중심에서 이 거리 + 방 반경보다 멀면 애니메이션·라이트를 쉰다.</summary>
        private const float ActiveDistanceUnits = 22f;

        private static Sprite _crackSprite;
        private static Sprite _jarSprite;
        private static Sprite _rubbleSprite;
        private static Sprite _bracketSprite;
        private static Sprite _flameSprite;
        private static Sprite _pixelSprite;

        private readonly List<Transform> _dustMotes = new List<Transform>();
        private readonly List<SpriteRenderer> _dustRenderers = new List<SpriteRenderer>();
        private readonly List<float> _dustPhases = new List<float>();
        private readonly List<Vector2> _dustOrigins = new List<Vector2>();

        private readonly List<Light2D> _torchLights = new List<Light2D>();
        private readonly List<Transform> _torchFlames = new List<Transform>();
        private readonly List<float> _torchPhases = new List<float>();

        private readonly List<Transform> _embers = new List<Transform>();
        private readonly List<SpriteRenderer> _emberRenderers = new List<SpriteRenderer>();
        private readonly List<Vector2> _emberOrigins = new List<Vector2>();
        private readonly List<float> _emberPhases = new List<float>();

        private Vector2 _center;
        private Vector2 _size;
        private Camera _camera;
        private bool _isBuilt;
        private bool _isResting;

        /// <summary>방 오브젝트에 데코를 부착한다 (이미 있으면 재사용 — 멱등).</summary>
        public static RoomDecorVisual Attach(MonoBehaviour roomHost)
        {
            if (roomHost == null || !roomHost.TryGetComponent(out BoxCollider2D _))
            {
                return null;
            }

            if (!roomHost.TryGetComponent(out RoomDecorVisual decor))
            {
                decor = roomHost.gameObject.AddComponent<RoomDecorVisual>();
            }

            return decor;
        }

        private void Start()
        {
            // Awake가 아닌 Start에서 빌드한다 — 절차 생성 방은 생성 직후
            // ConfigureProceduralBounds로 콜라이더 크기를 늦게 확정하기 때문.
            _camera = Camera.main;
            Build();
        }

        private void Build()
        {
            if (_isBuilt || !TryGetComponent(out BoxCollider2D box))
            {
                return;
            }

            // 절차 생성 방이 아직 크기 확정 전이면(기본 1×1 콜라이더) 빌드를 미룬다 —
            // Update가 확정될 때까지 재시도한다. 1×1 기준으로 빌드하면 배치가 전부
            // 뭉개지고, 먼지 순환 길이(_size.y - 1)가 0이 되어 NaN 좌표가 나온다.
            if (box.size.x <= 1f || box.size.y <= 1f)
            {
                return;
            }

            _isBuilt = true;
            _center = (Vector2)transform.position + box.offset;
            _size = box.size;

            // 방 위치 기반 결정적 시드 — 같은 방은 언제 봐도 같은 데코
            int seed = Mathf.RoundToInt(transform.position.x * 73856.093f)
                ^ Mathf.RoundToInt(transform.position.y * 19349.663f);
            var rng = new System.Random(seed);

            EnsureSprites();
            BuildCracks(rng);
            BuildProps(rng);
            BuildTorches(rng);
            BuildDust(rng);
        }

        private void Update()
        {
            if (!_isBuilt)
            {
                Build();
                if (!_isBuilt)
                {
                    return;
                }
            }

            // 카메라에서 먼 방은 애니메이션과 라이트를 쉰다 (라이트 수 절약)
            bool near = _camera == null
                || ((Vector2)_camera.transform.position - _center).sqrMagnitude
                    < Square(_size.magnitude * 0.5f + ActiveDistanceUnits);
            if (near == _isResting)
            {
                _isResting = !near;
                for (int i = 0; i < _torchLights.Count; i++)
                {
                    _torchLights[i].enabled = near;
                }
            }

            if (!near)
            {
                return;
            }

            float time = Time.time;
            AnimateDust(time);
            AnimateTorches(time);
            AnimateEmbers(time);
        }

        private void BuildCracks(System.Random rng)
        {
            int count = 2 + rng.Next(2);
            for (int i = 0; i < count; i++)
            {
                SpriteRenderer crack = CreateRenderer(
                    "Crack", _crackSprite, CrackSortingOrder,
                    RandomPointInside(rng, inset: 1.2f));
                crack.flipX = rng.Next(2) == 0;
                crack.flipY = rng.Next(2) == 0;
                crack.color = new Color(1f, 1f, 1f, 0.75f);
            }
        }

        private void BuildProps(System.Random rng)
        {
            // 프랍은 가장자리 쪽에 몰아 배치 — 전투 동선 한가운데를 어지럽히지 않는다
            int jarCount = 1 + rng.Next(2);
            for (int i = 0; i < jarCount; i++)
            {
                CreateRenderer("Jar", _jarSprite, PropSortingOrder, RandomEdgePoint(rng));
            }

            int rubbleCount = 2 + rng.Next(2);
            for (int i = 0; i < rubbleCount; i++)
            {
                SpriteRenderer rubble = CreateRenderer(
                    "Rubble", _rubbleSprite, PropSortingOrder, RandomEdgePoint(rng));
                rubble.flipX = rng.Next(2) == 0;
            }
        }

        private void BuildTorches(System.Random rng)
        {
            // 북쪽 벽 좌우에 하나씩 — 어두워진 방에 따뜻한 빛 웅덩이를 만든다
            float y = _center.y + _size.y * 0.5f - 0.55f;
            float xInset = Mathf.Min(1.4f, _size.x * 0.25f);
            Vector2[] anchors =
            {
                new Vector2(_center.x - _size.x * 0.5f + xInset, y),
                new Vector2(_center.x + _size.x * 0.5f - xInset, y)
            };

            for (int i = 0; i < anchors.Length; i++)
            {
                CreateRenderer("TorchBracket", _bracketSprite, TorchSortingOrder, anchors[i]);

                Vector2 flamePosition = anchors[i] + new Vector2(0f, 0.22f);
                SpriteRenderer flame = CreateRenderer(
                    "TorchFlame", _flameSprite, TorchSortingOrder + 1, flamePosition);
                _torchFlames.Add(flame.transform);
                _torchPhases.Add((float)rng.NextDouble() * 100f);

                Light2D light = DynamicLight2D.CreatePoint(
                    flame.transform, "TorchLight",
                    new Color(1f, 0.72f, 0.38f), outerRadius: 3.4f);
                light.intensity = 0.9f;
                _torchLights.Add(light);

                for (int e = 0; e < EmbersPerTorch; e++)
                {
                    SpriteRenderer ember = CreateRenderer(
                        "Ember", _pixelSprite, EmberSortingOrder, flamePosition);
                    ember.color = new Color(1f, 0.62f, 0.25f, 0f);
                    _embers.Add(ember.transform);
                    _emberRenderers.Add(ember);
                    _emberOrigins.Add(flamePosition);
                    _emberPhases.Add((float)rng.NextDouble() * 10f);
                }
            }
        }

        private void BuildDust(System.Random rng)
        {
            for (int i = 0; i < DustCount; i++)
            {
                SpriteRenderer mote = CreateRenderer(
                    "Dust", _pixelSprite, DustSortingOrder,
                    RandomPointInside(rng, inset: 0.5f));
                mote.color = new Color(0.85f, 0.87f, 0.95f, 0f);
                _dustMotes.Add(mote.transform);
                _dustRenderers.Add(mote);
                _dustOrigins.Add(mote.transform.position);
                _dustPhases.Add((float)rng.NextDouble() * 100f);
            }
        }

        private void AnimateDust(float time)
        {
            for (int i = 0; i < _dustMotes.Count; i++)
            {
                float phase = _dustPhases[i];

                // 느리게 위로 떠오르며 좌우로 흔들리고, 방 높이 안에서 순환한다
                float rise = Mathf.Repeat(time * 0.12f + phase, Mathf.Max(1f, _size.y - 1f));
                float sway = Mathf.Sin(time * 0.35f + phase) * 0.45f;
                Vector2 origin = _dustOrigins[i];
                float bottom = _center.y - _size.y * 0.5f + 0.5f;
                _dustMotes[i].position = new Vector3(
                    origin.x + sway, bottom + rise, 0f);

                // 서서히 밝아졌다 어두워지는 반짝임 — 존재감은 낮게
                float alpha = 0.08f + 0.10f * (0.5f + 0.5f * Mathf.Sin(time * 0.8f + phase * 3f));
                Color color = _dustRenderers[i].color;
                color.a = alpha;
                _dustRenderers[i].color = color;
            }
        }

        private void AnimateTorches(float time)
        {
            for (int i = 0; i < _torchFlames.Count; i++)
            {
                float noise = Mathf.PerlinNoise(time * 6f, _torchPhases[i]);
                _torchFlames[i].localScale = new Vector3(
                    1f, 0.9f + noise * 0.25f, 1f);
                _torchLights[i].intensity = 0.75f + noise * 0.4f;
            }
        }

        private void AnimateEmbers(float time)
        {
            const float Lifetime = 1.6f;
            for (int i = 0; i < _embers.Count; i++)
            {
                float life01 = Mathf.Repeat(time * (1f / Lifetime) + _emberPhases[i], 1f);

                // 불꽃에서 솟아올라 흔들리며 사그라든다
                Vector2 origin = _emberOrigins[i];
                float height = life01 * 1.1f;
                float sway = Mathf.Sin((time + _emberPhases[i]) * 3.5f) * 0.12f * life01;
                _embers[i].position = new Vector3(origin.x + sway, origin.y + height, 0f);

                Color color = _emberRenderers[i].color;
                color.a = (1f - life01) * 0.8f;
                _emberRenderers[i].color = color;
            }
        }

        private Vector2 RandomPointInside(System.Random rng, float inset)
        {
            float halfWidth = Mathf.Max(0.1f, _size.x * 0.5f - inset);
            float halfHeight = Mathf.Max(0.1f, _size.y * 0.5f - inset);
            return _center + new Vector2(
                ((float)rng.NextDouble() * 2f - 1f) * halfWidth,
                ((float)rng.NextDouble() * 2f - 1f) * halfHeight);
        }

        /// <summary>가장자리 근처(벽에서 0.7~1.6유닛 안쪽) 지점 — 프랍 배치용.</summary>
        private Vector2 RandomEdgePoint(System.Random rng)
        {
            float inset = 0.7f + (float)rng.NextDouble() * 0.9f;
            int side = rng.Next(4);
            float alongX = ((float)rng.NextDouble() * 2f - 1f) * (_size.x * 0.5f - 1f);
            float alongY = ((float)rng.NextDouble() * 2f - 1f) * (_size.y * 0.5f - 1f);
            switch (side)
            {
                case 0: return _center + new Vector2(alongX, _size.y * 0.5f - inset);
                case 1: return _center + new Vector2(alongX, -_size.y * 0.5f + inset);
                case 2: return _center + new Vector2(_size.x * 0.5f - inset, alongY);
                default: return _center + new Vector2(-_size.x * 0.5f + inset, alongY);
            }
        }

        private SpriteRenderer CreateRenderer(
            string childName, Sprite sprite, int sortingOrder, Vector2 worldPosition)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, worldPositionStays: false);
            child.transform.position = worldPosition;
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        private static float Square(float value)
        {
            return value * value;
        }

        // ---- 코드 생성 픽셀 스프라이트 (전 인스턴스 공유) ----

        private static void EnsureSprites()
        {
            if (_pixelSprite != null)
            {
                return;
            }

            _pixelSprite = CreateSprite(1, 1, (x, y) => new Color32(255, 255, 255, 255));

            // 균열: 왼쪽에서 오른쪽으로 흐르는 지그재그 골 + 아래로 갈라지는 가지
            var crackColor = new Color32(24, 27, 42, 150);
            _crackSprite = CreateSprite(12, 12, (x, y) =>
            {
                int spine = 6 + ((x * 5) % 3) - 1;                  // 메인 골 y좌표
                bool onSpine = y == spine || (x % 4 == 0 && y == spine - 1);
                bool onBranch = x >= 5 && x <= 8 && y == spine - (x - 4);   // 오른쪽 아래 가지
                return onSpine || onBranch ? crackColor : default;
            });

            // 항아리: 테라코타 몸통 + 왼쪽 하이라이트 + 어두운 입구/받침
            var jarDark = new Color32(72, 48, 38, 255);
            var jarBody = new Color32(128, 84, 58, 255);
            var jarLight = new Color32(158, 110, 76, 255);
            _jarSprite = CreateSprite(6, 8, (x, y) =>
            {
                if (y == 7) return x is 2 or 3 ? jarDark : default;          // 입구
                if (y == 6) return x is >= 2 and <= 3 ? jarBody : default;   // 목
                if (y == 0) return x is >= 2 and <= 3 ? jarDark : default;   // 받침
                if (x is >= 1 and <= 4) return x == 1 ? jarLight : x == 4 ? jarDark : jarBody;
                return default;
            });

            // 기둥 파편: 크기가 다른 돌덩이 두세 개, 윗면만 밝게
            var stoneDark = new Color32(58, 62, 78, 255);
            var stoneMid = new Color32(84, 88, 104, 255);
            var stoneTop = new Color32(116, 120, 136, 255);
            _rubbleSprite = CreateSprite(10, 6, (x, y) =>
            {
                if (x <= 3 && y <= 2) return y == 2 ? stoneTop : stoneMid;   // 큰 덩이
                if (x is >= 5 and <= 8 && y <= 3) return y == 3 ? stoneTop : stoneMid;
                if (x == 9 && y <= 1) return stoneDark;                      // 자갈
                return default;
            });

            // 횃불 걸이: 어두운 금속 기둥
            var metal = new Color32(50, 46, 44, 255);
            var metalLight = new Color32(78, 70, 62, 255);
            _bracketSprite = CreateSprite(3, 6, (x, y) =>
            {
                if (x == 1) return y >= 4 ? metalLight : metal;
                return y == 5 ? metal : default;
            });

            // 불꽃: 아래는 진한 주황, 위로 갈수록 노랑 — 라이트·블룸이 발광을 얹는다
            var flameBase = new Color32(214, 96, 38, 255);
            var flameMid = new Color32(240, 158, 54, 255);
            var flameTip = new Color32(252, 214, 120, 255);
            _flameSprite = CreateSprite(5, 6, (x, y) =>
            {
                int distanceFromCenter = Mathf.Abs(x - 2);
                if (y <= 1) return distanceFromCenter <= 1 ? flameBase : default;
                if (y <= 3) return distanceFromCenter <= 1 ? flameMid : default;
                if (y == 4) return distanceFromCenter == 0 ? flameTip : default;
                return distanceFromCenter == 0 && y == 5 ? flameTip : default;
            });
        }

        private static Sprite CreateSprite(
            int width, int height, System.Func<int, int, Color32> pixelAt)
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
                new Vector2(0.5f, 0f),   // 바닥 기준 피벗 — 프랍이 지면에 서 있는 느낌
                PixelsPerUnit);
        }
    }
}
