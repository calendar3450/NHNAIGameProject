using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.ActionMode
{
    /// <summary>
    /// 런타임 포인트 Light2D 생성 헬퍼 (표현 전용). 총구 섬광·폭발·사망 펄스처럼
    /// 씬 배선 없이 코드에서 잠깐 켜는 라이트를 한 곳에서 만든다 —
    /// 파라미터 기본값(부드러운 감쇠)을 통일해 장면마다 광질이 달라지지 않게 한다.
    /// </summary>
    public static class DynamicLight2D
    {
        /// <summary>
        /// 부모 아래에 포인트 Light2D를 만든다. intensity 0으로 시작하므로
        /// 호출자가 원하는 순간에 값을 올려 켠다.
        /// </summary>
        public static Light2D CreatePoint(
            Transform parent, string name, Color color, float outerRadius)
        {
            var lightObject = new GameObject(name);
            lightObject.transform.SetParent(parent, worldPositionStays: false);

            var light = lightObject.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = color;
            light.intensity = 0f;
            light.pointLightInnerRadius = outerRadius * 0.15f;
            light.pointLightOuterRadius = outerRadius;
            light.falloffIntensity = 0.6f;   // 가장자리로 갈수록 부드럽게 사라진다
            return light;
        }
    }

    /// <summary>
    /// 수명 동안 강도가 선형으로 0까지 줄어드는 일회성 라이트 펄스
    /// (폭발 섬광·사망 펄스). 수명이 끝나면 자신을 파괴한다.
    /// 시간은 스케일드 — 히트스톱 중 잠깐 얼어붙는 것이 연출과 맞는다.
    /// </summary>
    public sealed class LightPulse : MonoBehaviour
    {
        private Light2D _light;
        private float _peakIntensity;
        private float _lifetimeSeconds;
        private float _elapsed;

        /// <summary>월드 위치에 펄스 라이트를 스폰한다.</summary>
        public static void Spawn(
            Vector2 worldPosition,
            Color color,
            float peakIntensity,
            float outerRadius,
            float lifetimeSeconds)
        {
            if (lifetimeSeconds <= 0f)
            {
                return;
            }

            var pulseObject = new GameObject("LightPulse");
            pulseObject.transform.position = worldPosition;
            var pulse = pulseObject.AddComponent<LightPulse>();
            pulse._light = DynamicLight2D.CreatePoint(
                pulseObject.transform, "Light", color, outerRadius);
            pulse._peakIntensity = peakIntensity;
            pulse._lifetimeSeconds = lifetimeSeconds;
            pulse._light.intensity = peakIntensity;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float progress = _elapsed / _lifetimeSeconds;
            if (progress >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            _light.intensity = _peakIntensity * (1f - progress);
        }
    }
}
