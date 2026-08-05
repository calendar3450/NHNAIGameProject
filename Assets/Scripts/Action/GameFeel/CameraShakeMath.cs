using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// trauma 기반 카메라 셰이크 순수 계산 (게임필 연출).
    /// trauma(0~1)는 타격마다 쌓이고 시간이 지나며 선형 감쇠하며, 실제 흔들림 크기는
    /// trauma²을 쓴다 — 작은 타격은 거의 안 흔들리고 큰 타격·연타만 크게 흔들린다.
    /// 오프셋은 Perlin 노이즈로 뽑아 프레임 간 연속적이다 (무작위 점프 없음).
    /// </summary>
    public static class CameraShakeMath
    {
        /// <summary>trauma를 선형 감쇠시킨다. 결과는 항상 0~1로 클램프된다.</summary>
        public static float DecayTrauma(float trauma, float deltaSeconds, float decayPerSecond)
        {
            return Mathf.Clamp01(trauma - decayPerSecond * deltaSeconds);
        }

        /// <summary>trauma를 쌓는다. 결과는 항상 0~1로 클램프된다.</summary>
        public static float AddTrauma(float trauma, float amount)
        {
            return Mathf.Clamp01(trauma + amount);
        }

        /// <summary>흔들림 세기 — trauma 제곱으로 작은 값은 죽이고 큰 값만 살린다.</summary>
        public static float ComputeMagnitude(float trauma)
        {
            return trauma * trauma;
        }

        /// <summary>
        /// 시간·주파수 기반 Perlin 노이즈 오프셋. 크기는 magnitude × maxOffsetUnits를
        /// 넘지 않는다. 축마다 다른 노이즈 라인을 써서 대각선 왕복으로 보이지 않게 한다.
        /// </summary>
        public static Vector2 ComputeNoiseOffset(
            float timeSeconds, float frequency, float magnitude, float maxOffsetUnits)
        {
            if (magnitude <= 0f || maxOffsetUnits <= 0f)
            {
                return Vector2.zero;
            }

            float sample = timeSeconds * frequency;
            float x = Mathf.PerlinNoise(sample, 0.37f) * 2f - 1f;
            float y = Mathf.PerlinNoise(0.71f, sample) * 2f - 1f;
            return new Vector2(x, y) * (magnitude * maxOffsetUnits);
        }

        /// <summary>
        /// 방향성 킥(발사 반동 등)의 지수 감쇠. 절반 수명(halfLifeSeconds)마다 크기가
        /// 반으로 줄어 0으로 수렴한다 — 프레임레이트와 무관하게 같은 곡선을 그린다.
        /// </summary>
        public static Vector2 DecayKick(Vector2 kick, float deltaSeconds, float halfLifeSeconds)
        {
            if (halfLifeSeconds <= 0f)
            {
                return Vector2.zero;
            }

            float factor = Mathf.Pow(0.5f, deltaSeconds / halfLifeSeconds);
            Vector2 decayed = kick * factor;

            // 무시할 수 있는 크기는 0으로 스냅해 미세 잔진동을 끊는다
            return decayed.sqrMagnitude < 1e-8f ? Vector2.zero : decayed;
        }
    }
}
