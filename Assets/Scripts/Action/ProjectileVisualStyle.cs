using System;
using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 무기별 투사체 외형 정의 (표현 전용 — 판정·수치에 영향 없음).
    /// 프레임이 비어 있으면 투사체는 프리팹 기본 외형을 유지한다.
    /// </summary>
    [Serializable]
    public sealed class ProjectileVisualStyle
    {
        [Tooltip("루프 재생할 프레임 (진행 방향 +X 기준으로 그린 스프라이트)")]
        public Sprite[] Frames;

        [Min(1f)]
        public float FramesPerSecond = 12f;

        [Tooltip("발사 직후 스케일 — GrowSeconds에 걸쳐 EndScale로 커진다")]
        [Min(0.05f)]
        public float StartScale = 0.7f;

        [Min(0.05f)]
        public float EndScale = 1.2f;

        [Min(0.01f)]
        public float GrowSeconds = 0.25f;

        public bool HasFrames => Frames != null && Frames.Length > 0;
    }
}
