using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 적 이동 방향 결정 인터페이스 (M8 패턴 다양화의 접합부).
    /// 구현체는 순수 C#로 작성한다 — 시간은 Controller가 Tick으로 주입하고,
    /// 속도 적용·물리 이동은 EnemyController 책임이다.
    /// </summary>
    public interface IMovePolicy
    {
        void Tick(float deltaTime);

        /// <summary>현재 위치에서 이동할 정규화 방향. 정지는 Vector2.zero.</summary>
        Vector2 GetMoveDirection(Vector2 selfPosition, Vector2 playerPosition);
    }
}
