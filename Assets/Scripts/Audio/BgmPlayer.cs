using UnityEngine;
using UnityEngine.Audio;

namespace Game.Audio
{
    /// <summary>
    /// BGM 재생기 — AudioSource 두 개를 교차 페이드해 트랙을 전환한다 (층 전환·보스전).
    /// 카드 모드 월드 정지(Time.timeScale=0) 중에도 페이드가 진행되도록
    /// unscaledDeltaTime 기반으로 동작한다.
    /// </summary>
    public sealed class BgmPlayer : MonoBehaviour
    {
        [SerializeField] private AudioMixerGroup _outputGroup;

        [Tooltip("트랙 전환 기본 페이드 시간(초)")]
        [SerializeField, Min(0.01f)] private float _defaultFadeSeconds = 1.5f;

        [Tooltip("BGM 최대 볼륨 — SFX 대비 밸런스를 위해 낮춰 잡는다")]
        [SerializeField, Range(0f, 1f)] private float _maxVolume = 0.5f;

        private static BgmPlayer s_instance;

        private AudioSource[] _sources;
        private int _active = -1;        // -1: 정지 상태
        private float _fadeSpeed;        // 1/초, 0이면 페이드 없음

        private void Awake()
        {
            s_instance = this;
            _sources = new AudioSource[2];
            for (int i = 0; i < 2; i++)
            {
                AudioSource source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.volume = 0f;
                source.outputAudioMixerGroup = _outputGroup;
                _sources[i] = source;
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void Update()
        {
            if (_fadeSpeed <= 0f)
            {
                return;
            }

            float delta = _fadeSpeed * Time.unscaledDeltaTime;
            for (int i = 0; i < 2; i++)
            {
                AudioSource source = _sources[i];
                float target = i == _active && source.clip != null ? _maxVolume : 0f;
                source.volume = Mathf.MoveTowards(source.volume, target, delta);
                if (i != _active && source.volume <= 0f && source.isPlaying)
                {
                    source.Stop();
                    source.clip = null;
                }
            }
        }

        /// <summary>트랙 전환 (교차 페이드). 같은 클립이 이미 재생 중이면 무시한다.</summary>
        public static void Play(AudioClip clip, float fadeSeconds = -1f)
        {
            if (s_instance == null || clip == null)
            {
                return;
            }

            s_instance.PlayInternal(clip, fadeSeconds);
        }

        /// <summary>페이드 아웃 후 정지.</summary>
        public static void Stop(float fadeSeconds = -1f)
        {
            if (s_instance == null)
            {
                return;
            }

            s_instance.SetFade(fadeSeconds);
            s_instance._active = -1;
        }

        private void PlayInternal(AudioClip clip, float fadeSeconds)
        {
            AudioSource current = _active >= 0 ? _sources[_active] : null;
            if (current != null && current.clip == clip && current.isPlaying)
            {
                return;
            }

            SetFade(fadeSeconds);
            _active = _active < 0 ? 0 : 1 - _active;
            AudioSource next = _sources[_active];
            next.clip = clip;
            if (!next.isPlaying)
            {
                next.Play();
            }
        }

        private void SetFade(float fadeSeconds)
        {
            float duration = fadeSeconds >= 0f ? fadeSeconds : _defaultFadeSeconds;
            _fadeSpeed = 1f / Mathf.Max(duration, 0.01f);
        }
    }
}
