namespace Game.Enemies
{
    /// <summary>탄막 발사 형태. 기본값 Aimed는 기존 조준 단발과 호환된다.</summary>
    public enum BulletPatternShape
    {
        /// <summary>플레이어 조준 단발.</summary>
        Aimed,

        /// <summary>플레이어 방향 중심 부채꼴 N발.</summary>
        Fan,

        /// <summary>360도 전방위 N발.</summary>
        Ring
    }
}
