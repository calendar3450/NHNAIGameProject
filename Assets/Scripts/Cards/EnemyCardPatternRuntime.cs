using System;
using Game.Core.Runtime;
using Game.Enemies;

namespace Game.Cards
{
    /// <summary>
    /// 적 인스턴스가 소유한 카드 커서를 읽고 성공한 commit 뒤에만 전진시킨다.
    /// 조회, 표시 완료, 수동 복귀와 실패 경로는 이 타입을 호출하지 않는다.
    /// </summary>
    public sealed class EnemyCardPatternRuntime
    {
        private readonly EnemyCardPatternData _pattern;
        private readonly EnemyState _owner;

        public EnemyCardPatternRuntime(
            EnemyCardPatternData pattern,
            EnemyState owner)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
            EnemyCardPatternValidator.EnsureValid(pattern);
            _pattern = pattern;

            if (_owner.CardPatternCursor < 0
                || _owner.CardPatternCursor >= _pattern.Steps.Length)
            {
                throw new InvalidOperationException(
                    "The enemy card-pattern cursor is outside the pattern range.");
            }

            SynchronizeCurrentActionId();
        }

        public EnemyCardPatternData Pattern => _pattern;
        public EnemyState Owner => _owner;
        public EnemyCardPatternStepData CurrentStep =>
            _pattern.Steps[_owner.CardPatternCursor];

        public void CommitAndAdvance()
        {
            _owner.CardPatternCursor =
                (_owner.CardPatternCursor + 1) % _pattern.Steps.Length;
            SynchronizeCurrentActionId();
        }

        /// <summary>
        /// Applies the pattern-owned voluntary-exit policy without changing
        /// patterns that preserve their cursor across mode switches.
        /// </summary>
        public bool ResetForSuccessfulManualExit()
        {
            if (!_pattern.ResetCursorOnSuccessfulManualExit)
            {
                return false;
            }

            _owner.CardPatternCursor = 0;
            SynchronizeCurrentActionId();
            return true;
        }

        private void SynchronizeCurrentActionId()
        {
            _owner.CurrentCardActionId = CurrentStep.Id;
        }
    }
}
