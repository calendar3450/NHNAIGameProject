using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.Audio
{
    /// <summary>
    /// 효과음 재생기 — 라운드로빈 AudioSource 풀로 동시 재생을 처리한다.
    /// 씬에 하나 배치(Audio 프리팹)하며 게임플레이 코드는 정적 <see cref="Play"/>만 호출한다.
    /// 카드 모드 월드 정지(Time.timeScale=0) 중에도 UI 효과음이 나야 하므로
    /// 쿨다운은 unscaled 시간 기준이다.
    /// </summary>
    public sealed class SfxPlayer : MonoBehaviour
    {
        [SerializeField] private AudioMixerGroup _outputGroup;

        [Tooltip("동시 재생 가능한 원샷 보이스 수")]
        [SerializeField, Min(1)] private int _voiceCount = 8;

        [Tooltip("ID 조회용 라이브러리 — AudioContentBuilder가 채운다. SfxIds 상수로 재생한다")]
        [SerializeField] private SoundDef[] _library;

        private static SfxPlayer s_instance;

        private AudioSource[] _voices;
        private int _nextVoice;
        private readonly Dictionary<SoundDef, float> _lastPlayed =
            new Dictionary<SoundDef, float>();
        private readonly Dictionary<string, SoundDef> _byId =
            new Dictionary<string, SoundDef>();

        private void Awake()
        {
            s_instance = this;
            if (_library != null)
            {
                foreach (SoundDef def in _library)
                {
                    if (def != null && !string.IsNullOrEmpty(def.Id))
                    {
                        _byId[def.Id] = def;
                    }
                }
            }
            _voices = new AudioSource[_voiceCount];
            for (int i = 0; i < _voiceCount; i++)
            {
                AudioSource voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.outputAudioMixerGroup = _outputGroup;
                _voices[i] = voice;
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        /// <summary>ID로 원샷 재생 (SfxIds 상수 사용). 씬에 SfxPlayer가 없으면 조용히 무시한다.</summary>
        public static void Play(string id)
        {
            Play(Resolve(id));
        }

        /// <summary>ID로 루프 사운드 시작. 반환된 AudioSource를 <see cref="StopLoop"/>로 정지한다.</summary>
        public static AudioSource PlayLoop(string id)
        {
            return PlayLoop(Resolve(id));
        }

        private static SoundDef Resolve(string id)
        {
            if (s_instance == null || string.IsNullOrEmpty(id))
            {
                return null;
            }

            if (!s_instance._byId.TryGetValue(id, out SoundDef def))
            {
                Debug.LogWarning("[SfxPlayer] 등록되지 않은 사운드 ID: " + id);
                return null;
            }

            return def;
        }

        /// <summary>원샷 재생. 씬에 SfxPlayer가 없으면 조용히 무시한다 (테스트 씬 안전).</summary>
        public static void Play(SoundDef def)
        {
            if (s_instance == null || def == null || def.Clips == null || def.Clips.Length == 0)
            {
                return;
            }

            s_instance.PlayInternal(def);
        }

        /// <summary>
        /// 루프 사운드 시작 (화염방사기 분사 등). 전용 AudioSource를 반환하며
        /// 반드시 <see cref="StopLoop"/>로 정지한다.
        /// </summary>
        public static AudioSource PlayLoop(SoundDef def)
        {
            if (s_instance == null || def == null || def.Clips == null || def.Clips.Length == 0)
            {
                return null;
            }

            AudioSource source = s_instance.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = s_instance._outputGroup;
            source.clip = def.Clips[Random.Range(0, def.Clips.Length)];
            source.volume = def.Volume;
            source.pitch = Random.Range(def.PitchMin, def.PitchMax);
            source.loop = true;
            source.Play();
            return source;
        }

        public static void StopLoop(AudioSource source)
        {
            if (source == null)
            {
                return;
            }

            source.Stop();
            Destroy(source);
        }

        private void PlayInternal(SoundDef def)
        {
            if (def.Cooldown > 0f
                && _lastPlayed.TryGetValue(def, out float last)
                && Time.unscaledTime - last < def.Cooldown)
            {
                return;
            }

            AudioClip clip = def.Clips[Random.Range(0, def.Clips.Length)];
            if (clip == null)
            {
                return;
            }

            _lastPlayed[def] = Time.unscaledTime;
            AudioSource voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.pitch = Random.Range(def.PitchMin, def.PitchMax);
            voice.PlayOneShot(clip, def.Volume);
        }
    }
}
