using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// EnemyData의 이동 패턴 설정을 IMovePolicy 구현체로 변환한다.
    /// EnemyController는 이 팩토리만 호출한다 — 새 패턴은 여기와 구현체 파일만 추가하면 된다.
    /// </summary>
    public static class MovePolicyFactory
    {
        /// <summary>Stationary(포탑형)는 null을 반환한다 — 이동 로직 자체가 없다.</summary>
        public static IMovePolicy Create(EnemyData data, Vector2 homePosition)
        {
            switch (data.MovePattern)
            {
                case MovePatternType.Chase:
                    return new ChaseMovePolicy();
                case MovePatternType.Territory:
                    // 영역 졸도 영역 안에서는 배회 추적으로 움직인다
                    return new TerritoryMovePolicy(homePosition, data.TerritoryRadius, chase: CreateWander());
                case MovePatternType.WanderChase:
                    return CreateWander();
                default:
                    return null;
            }
        }

        /// <summary>같은 프레임에 여러 마리가 생성돼도 씨드가 겹치지 않게 UnityEngine.Random으로 씨드를 뽑는다.</summary>
        private static WanderChasePolicy CreateWander()
        {
            return new WanderChasePolicy(
                new System.Random(Random.Range(int.MinValue, int.MaxValue)));
        }
    }
}
