using UnityEngine;
using UnityEngine.Audio;

namespace Game.Audio
{
    /// <summary>
    /// 믹서 볼륨 제어 + PlayerPrefs 저장. 옵션 UI 슬라이더(0~1)를
    /// <see cref="SetBgmVolume"/>/<see cref="SetSfxVolume"/>에 연결한다.
    /// 믹서 스냅샷 초기화가 Awake의 SetFloat를 덮어쓰는 알려진 동작 때문에 Start에서 적용한다.
    /// </summary>
    public sealed class AudioVolumeController : MonoBehaviour
    {
        public const string BgmParam = "BgmVolume";
        public const string SfxParam = "SfxVolume";

        private const string BgmPrefKey = "Audio.BgmVolume";
        private const string SfxPrefKey = "Audio.SfxVolume";

        [SerializeField] private AudioMixer _mixer;

        private void Start()
        {
            SetBgmVolume(PlayerPrefs.GetFloat(BgmPrefKey, 1f));
            SetSfxVolume(PlayerPrefs.GetFloat(SfxPrefKey, 1f));
        }

        public void SetBgmVolume(float linear01)
        {
            Apply(BgmParam, BgmPrefKey, linear01);
        }

        public void SetSfxVolume(float linear01)
        {
            Apply(SfxParam, SfxPrefKey, linear01);
        }

        private void Apply(string param, string prefKey, float linear01)
        {
            linear01 = Mathf.Clamp01(linear01);
            _mixer.SetFloat(param, LinearToDecibel(linear01));
            PlayerPrefs.SetFloat(prefKey, linear01);
        }

        private static float LinearToDecibel(float linear01)
        {
            return linear01 <= 0.0001f ? -80f : 20f * Mathf.Log10(linear01);
        }
    }
}
