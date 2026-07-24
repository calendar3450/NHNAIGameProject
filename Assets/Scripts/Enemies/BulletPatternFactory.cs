namespace Game.Enemies
{
    /// <summary>
    /// BulletPatternData의 형태 설정을 IBulletPattern 구현체로 변환한다.
    /// EnemyController는 이 팩토리만 호출한다 — 새 패턴은 여기와 구현체 파일만 추가하면 된다.
    /// </summary>
    public static class BulletPatternFactory
    {
        /// <summary>data가 null이면 기존 동작과 같은 조준 단발을 반환한다.</summary>
        public static IBulletPattern Create(BulletPatternData data)
        {
            if (data == null)
            {
                return new AimedPattern();
            }

            switch (data.Shape)
            {
                case BulletPatternShape.Fan:
                    return new FanPattern(data.BulletsPerShot, data.SpreadAngleDegrees);
                case BulletPatternShape.Ring:
                    return new RingPattern(data.BulletsPerShot);
                default:
                    return new AimedPattern();
            }
        }
    }
}
