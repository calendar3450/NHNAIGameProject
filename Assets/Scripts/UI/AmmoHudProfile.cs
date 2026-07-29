using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 무기 1종의 탄약 HUD 표시 정의 (CONTENT_DATA 4.2 무기 3종).
    /// Pips가 있으면 핍(탄환 아이콘) 방식, GaugeFill이 있으면 게이지(연료) 방식으로 표시한다.
    /// 씬 빌더가 그룹을 만들어 배선하며, ActionHudPresenter가 장착 무기 ID로 선택한다.
    /// </summary>
    [Serializable]
    public sealed class AmmoHudProfile
    {
        [Tooltip("이 표시를 사용할 무기 ID (예: weapon.rifle)")]
        public string WeaponId;

        [Tooltip("표시 그룹 루트 — 선택된 프로필만 활성화된다")]
        public GameObject Root;

        [Tooltip("재장전 중 흐리게 할 캔버스 그룹")]
        public CanvasGroup Group;

        [Tooltip("핍 방식: 탄환 아이콘 목록 (탄창 용량만큼 사용)")]
        public Image[] Pips;

        public Sprite PipFullSprite;

        public Sprite PipEmptySprite;

        [Tooltip("지정 시 핍 대신 게이지로 표시한다 (연료형 무기) — Filled Horizontal 이미지")]
        public Image GaugeFill;
    }
}
