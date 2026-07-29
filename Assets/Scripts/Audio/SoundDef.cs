using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// 효과음 정의 — 클립 변형·볼륨·피치 랜덤·최소 재생 간격.
    /// Tools/SFX/make_sfx.py가 생성한 wav를 연결하며, 게임플레이 코드는
    /// <see cref="SfxPlayer.Play"/>에 이 에셋만 넘긴다 (클립 직접 참조 금지).
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Sound Def", fileName = "Sfx_")]
    public sealed class SoundDef : ScriptableObject
    {
        [Tooltip("코드에서 SfxIds 상수로 조회하는 식별자")]
        public string Id;

        [Tooltip("재생 시 무작위로 하나 선택 (변형음)")]
        public AudioClip[] Clips;

        [Range(0f, 1f)] public float Volume = 1f;

        [Tooltip("재생마다 피치를 이 범위에서 무작위 선택 — 반복 피로 감소")]
        public float PitchMin = 0.95f;
        public float PitchMax = 1.05f;

        [Tooltip("같은 소리 최소 재생 간격(초, unscaled) — 연사 시 소리 도배 방지")]
        [Min(0f)] public float Cooldown = 0.03f;

        [Tooltip("루프 재생용 (화염방사기 분사 등) — SfxPlayer.PlayLoop로 사용")]
        public bool Loop;
    }
}
