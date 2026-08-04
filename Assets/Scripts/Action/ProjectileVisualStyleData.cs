using UnityEngine;

namespace Game.ActionMode
{
    /// <summary>
    /// 여러 발사자가 공유하는 투사체 외형 스타일 에셋 (표현 전용 — 판정·수치에 영향 없음).
    /// WeaponData처럼 스타일을 인라인으로 갖는 대신 에셋 하나를 참조해 재사용한다.
    /// 적 공통 탄환처럼 같은 외형을 여러 곳에서 써야 할 때 사용한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Projectile Visual Style", fileName = "Style_")]
    public sealed class ProjectileVisualStyleData : ScriptableObject
    {
        public ProjectileVisualStyle Style;
    }
}
