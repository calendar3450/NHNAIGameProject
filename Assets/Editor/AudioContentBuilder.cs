using Game.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.EditorTools
{
    /// <summary>
    /// Idempotent audio content builder: wraps the Tools/SFX/make_sfx.py wavs in
    /// SoundDef assets (tuning table below is the source of truth and overwrites
    /// on rebuild) and generates the Audio prefab (SfxPlayer + BgmPlayer +
    /// AudioVolumeController) wired to the MainMixer BGM/SFX groups.
    /// </summary>
    internal static class AudioContentBuilder
    {
        private const string SfxWavFolder = "Assets/Audio/SFX";
        private const string MenuBgmPath = "Assets/Audio/BGM/bgm_main_menu.mp3";
        private const string GameplayBgmPath = "Assets/Audio/BGM/bgm_gameplay.mp3";
        private const string SoundDefFolder = "Assets/ScriptableObjects/Audio";
        private const string MixerPath = "Assets/Audio/MainMixer.mixer";

        // AudioBootstrap이 Resources.Load("Audio")로 자동 생성한다 — 씬 배치 불필요
        private const string PrefabPath = "Assets/Resources/Audio.prefab";
        private const string LegacyPrefabPath = "Assets/Prefabs/Audio.prefab";

        // (이름, 볼륨, 피치 최소, 피치 최대, 쿨다운, 루프) — 사운드 튜닝은 여기서 관리
        private static readonly (string Name, float Volume, float PitchMin, float PitchMax,
            float Cooldown, bool Loop)[] Sounds =
        {
            ("pistol_shot", 0.45f, 0.92f, 1.08f, 0.04f, false),
            ("reload", 0.4f, 0.97f, 1.03f, 0.3f, false),
            ("flamethrower_loop", 0.4f, 0.97f, 1.03f, 0f, true),
            ("enemy_hit", 0.3f, 0.9f, 1.1f, 0.04f, false),
            ("player_hurt", 0.3f, 0.95f, 1.05f, 0.2f, false),
            ("dash", 0.2f, 0.95f, 1.05f, 0.1f, false),
            ("card_use", 0.3f, 0.98f, 1.02f, 0.05f, false),
            ("pickup", 0.9f, 1f, 1f, 0.05f, false),
            ("door_open", 1f, 0.97f, 1.03f, 0.3f, false),
            ("explosion", 0.3f, 0.93f, 1.07f, 0.08f, false),
            ("ui_click", 0.7f, 1f, 1f, 0.02f, false),
        };

        [MenuItem("Game/Setup/10. Create Audio Content", false, 1010)]   // 기본 priority 1000 뒤 = 항상 마지막 정렬
        public static void Build()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                Debug.LogError("[AudioContentBuilder] " + MixerPath + " 를 찾을 수 없습니다.");
                return;
            }

            AudioMixerGroup bgmGroup = FindGroup(mixer, "BGM");
            AudioMixerGroup sfxGroup = FindGroup(mixer, "SFX");
            if (bgmGroup == null || sfxGroup == null)
            {
                Debug.LogError("[AudioContentBuilder] MainMixer에 BGM/SFX 그룹이 없습니다.");
                return;
            }

            EnsureFolder(SoundDefFolder);
            var defs = new System.Collections.Generic.List<SoundDef>();
            foreach (var sound in Sounds)
            {
                string wavPath = SfxWavFolder + "/" + sound.Name + ".wav";
                // SfxAudioImporter보다 먼저 임포트된 wav에도 PCM 설정이 적용되도록 강제 리임포트
                AssetDatabase.ImportAsset(wavPath, ImportAssetOptions.ForceUpdate);
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(wavPath);
                if (clip == null)
                {
                    Debug.LogError("[AudioContentBuilder] " + wavPath +
                        " 가 없습니다 — 먼저 'python Tools/SFX/make_sfx.py'를 실행하세요.");
                    continue;
                }

                SoundDef def = LoadOrCreate<SoundDef>(
                    SoundDefFolder + "/Sfx_" + sound.Name + ".asset", _ => { });
                def.Id = sound.Name;
                def.Clips = new[] { clip };
                def.Volume = sound.Volume;
                def.PitchMin = sound.PitchMin;
                def.PitchMax = sound.PitchMax;
                def.Cooldown = sound.Cooldown;
                def.Loop = sound.Loop;
                EditorUtility.SetDirty(def);
                defs.Add(def);
            }

            BuildAudioPrefab(mixer, bgmGroup, sfxGroup, defs);
            AssetDatabase.SaveAssets();
            Debug.Log("[AudioContentBuilder] 완료 — SoundDef " + defs.Count + "개, " + PrefabPath);
        }

        private static void BuildAudioPrefab(
            AudioMixer mixer, AudioMixerGroup bgmGroup, AudioMixerGroup sfxGroup,
            System.Collections.Generic.List<SoundDef> defs)
        {
            EnsureFolder("Assets/Resources");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LegacyPrefabPath) != null)
            {
                AssetDatabase.DeleteAsset(LegacyPrefabPath);   // Resources로 이전 — 구 위치 정리
            }

            var go = new GameObject("Audio");
            try
            {
                // 씬 생성 빌더들이 카메라에 AudioListener를 붙이지 않으므로 여기가 단일 리스너 지점이다
                // (2D 비공간 사운드라 리스너 위치는 무관). 카메라에 중복 추가하지 말 것.
                go.AddComponent<AudioListener>();
                SfxPlayer sfxPlayer = go.AddComponent<SfxPlayer>();
                SetObjectField(sfxPlayer, "_outputGroup", sfxGroup);
                SetLibrary(sfxPlayer, defs);
                SetObjectField(go.AddComponent<BgmPlayer>(), "_outputGroup", bgmGroup);
                BgmSceneBinder bgmBinder = go.AddComponent<BgmSceneBinder>();
                SetObjectField(bgmBinder, "_menuTrack", LoadBgmClip(MenuBgmPath));
                SetObjectField(bgmBinder, "_gameplayTrack", LoadBgmClip(GameplayBgmPath));
                SetObjectField(go.AddComponent<AudioVolumeController>(), "_mixer", mixer);
                go.AddComponent<GameplaySfxBinder>();
                PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void SetLibrary(
            SfxPlayer sfxPlayer, System.Collections.Generic.List<SoundDef> defs)
        {
            var so = new SerializedObject(sfxPlayer);
            SerializedProperty library = so.FindProperty("_library");
            library.arraySize = defs.Count;
            for (int i = 0; i < defs.Count; i++)
            {
                library.GetArrayElementAtIndex(i).objectReferenceValue = defs[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AudioClip LoadBgmClip(string path)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null)
            {
                Debug.LogWarning("[AudioContentBuilder] BGM이 없습니다: " + path);
            }

            return clip;
        }

        private static AudioMixerGroup FindGroup(AudioMixer mixer, string name)
        {
            AudioMixerGroup[] groups = mixer.FindMatchingGroups(name);
            return groups.Length > 0 ? groups[0] : null;
        }

        private static void SetObjectField(Component component, string fieldName, Object value)
        {
            var so = new SerializedObject(component);
            so.FindProperty(fieldName).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            string leaf = path.Substring(slash + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static T LoadOrCreate<T>(string path, System.Action<T> initialize)
            where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
            {
                return existing;
            }

            var created = ScriptableObject.CreateInstance<T>();
            initialize(created);
            AssetDatabase.CreateAsset(created, path);
            return created;
        }
    }
}
