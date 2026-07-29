using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// 게임 시작 시 Audio 프리팹(Resources/Audio)을 자동 생성한다 — 씬 배치 불필요.
    /// 씬에 이미 SfxPlayer가 있으면(수동 배치) 중복 생성하지 않는다.
    /// DontDestroyOnLoad로 씬 전환에도 유지되며, 씬별 재구독은 GameplaySfxBinder가 담당한다.
    /// </summary>
    internal static class AudioBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            if (Object.FindAnyObjectByType<SfxPlayer>() != null)
            {
                return;
            }

            GameObject prefab = Resources.Load<GameObject>("Audio");
            if (prefab == null)
            {
                Debug.LogWarning(
                    "[AudioBootstrap] Resources/Audio 프리팹이 없습니다 — 'Game/Setup/10. Create Audio Content'를 실행하세요.");
                return;
            }

            GameObject instance = Object.Instantiate(prefab);
            instance.name = "Audio";
            Object.DontDestroyOnLoad(instance);
        }
    }
}
