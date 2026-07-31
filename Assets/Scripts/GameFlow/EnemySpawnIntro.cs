using System;
using System.Collections;
using Game.Enemies;
using UnityEngine;

namespace Game.GameFlow
{
    /// <summary>
    /// 스폰 소환 인트로: 무너진 사원의 잔해가 떠올라 쌓이며 적이 "만들어지는" 연출.
    /// EnemySpawnPoint.Spawn이 소환 직후 부착한다. 인트로 동안 적 렌더러는 투명하게 두고
    /// 시뮬레이션 억제 리스(공격+이동 정지)를 잡은 뒤, 조립 섬광 이후 페이드인으로 등장시킨다.
    /// 표현 전용 — 상태·판정에는 관여하지 않는다 (인트로 중에도 피격은 유효).
    /// 첫 공격은 어차피 행동 간격(BurstFireSchedule.Reset) 대기 후라 인트로가 더 짧으면 공격 리듬은 그대로다.
    /// </summary>
    public sealed class EnemySpawnIntro : MonoBehaviour
    {
        // EnemySpriteVisual 몸통 기본 정렬(10)보다 위 — 조립 잔해가 페이드인하는 적을 덮는다
        private const int EffectSortingOrder = 12;

        [Tooltip("조립 프레임. 비우면 Resources/Sprites/spawn_build_1~5를 로드한다")]
        [SerializeField] private Sprite[] _buildFrames;

        [Tooltip("조립 프레임 하나의 표시 시간(초)")]
        [Min(0.01f)]
        [SerializeField] private float _frameSeconds = 0.12f;

        [Tooltip("섬광 이후 적 페이드인·잔해 페이드아웃 시간(초)")]
        [Min(0.01f)]
        [SerializeField] private float _revealSeconds = 0.25f;

        private SpriteRenderer[] _renderers;
        private Color[] _originalColors;
        private SpriteRenderer _effectRenderer;
        private IDisposable _suppressionLease;

        private void Awake()
        {
            // 씬 배선이 없으면 Resources에서 로드한다 (RewardChest 관례).
            // 하나도 없으면 조립 연출 없이 페이드인만 재생된다.
            if (_buildFrames == null || _buildFrames.Length == 0)
            {
                _buildFrames = new[]
                {
                    Resources.Load<Sprite>("Sprites/spawn_build_1"),
                    Resources.Load<Sprite>("Sprites/spawn_build_2"),
                    Resources.Load<Sprite>("Sprites/spawn_build_3"),
                    Resources.Load<Sprite>("Sprites/spawn_build_4"),
                    Resources.Load<Sprite>("Sprites/spawn_build_5"),
                };
            }

            // 소환 순간부터 적은 투명 — 조립 잔해가 자리를 대신한다.
            _renderers = GetComponentsInChildren<SpriteRenderer>(true);
            _originalColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _originalColors[i] = _renderers[i].color;
                SetEnemyAlpha(i, 0f);
            }

            var effectGo = new GameObject("SpawnAssembly");
            effectGo.transform.SetParent(transform, worldPositionStays: false);
            _effectRenderer = effectGo.AddComponent<SpriteRenderer>();
            _effectRenderer.sortingOrder = EffectSortingOrder;
        }

        // Room.Activate가 소환 직후 같은 프레임에 Initialize를 끝내므로,
        // 다음 프레임인 Start부터는 억제 리스를 안전하게 잡을 수 있다.
        private void Start()
        {
            StartCoroutine(PlayIntro());
        }

        private IEnumerator PlayIntro()
        {
            // CurrentAction은 시뮬레이션 클록 생성 이후에만 설정된다 —
            // 미초기화(에디터 데이터 오류 등)면 정지 없이 연출만 재생한다.
            if (TryGetComponent(out EnemyController enemy) && enemy.CurrentAction != null)
            {
                _suppressionLease = enemy.AcquireSimulationSuppression();
            }

            for (int i = 0; i < _buildFrames.Length; i++)
            {
                if (_buildFrames[i] != null)
                {
                    _effectRenderer.sprite = _buildFrames[i];
                }

                yield return new WaitForSeconds(_frameSeconds);
            }

            // 섬광 이후: 잔해는 사그라들고 적이 그 자리에 떠오른다.
            for (float elapsed = 0f; elapsed < _revealSeconds; elapsed += Time.deltaTime)
            {
                float progress = elapsed / _revealSeconds;
                for (int i = 0; i < _renderers.Length; i++)
                {
                    SetEnemyAlpha(i, progress);
                }

                SetEffectAlpha(1f - progress);
                yield return null;
            }

            Finish();
        }

        // 사망(HandleDied의 SetActive(false)) 포함 어떤 경로로 꺼져도 억제 리스는 반납한다.
        private void OnDisable()
        {
            ReleaseSuppression();
        }

        private void Finish()
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].color = _originalColors[i];
                }
            }

            ReleaseSuppression();
            if (_effectRenderer != null)
            {
                Destroy(_effectRenderer.gameObject);
            }

            Destroy(this);
        }

        private void ReleaseSuppression()
        {
            _suppressionLease?.Dispose();
            _suppressionLease = null;
        }

        private void SetEnemyAlpha(int index, float alpha)
        {
            SpriteRenderer renderer = _renderers[index];
            if (renderer == null)
            {
                return;
            }

            Color color = _originalColors[index];
            color.a *= alpha;
            renderer.color = color;
        }

        private void SetEffectAlpha(float alpha)
        {
            if (_effectRenderer == null)
            {
                return;
            }

            Color color = _effectRenderer.color;
            color.a = alpha;
            _effectRenderer.color = color;
        }
    }
}
