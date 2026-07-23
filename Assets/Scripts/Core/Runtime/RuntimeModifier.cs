using System;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 일시적 능력치 보정 (TECH_ARCHITECTURE 8.3 TemporaryModifiers / 8.4 RuntimeModifiers).
    /// M1에서는 목록 보관용 자리만 제공하며, 실제 적용은 M8(약화·강화)에서 구현한다.
    /// </summary>
    public sealed class RuntimeModifier
    {
        public RuntimeModifier(string id, float value)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("보정 ID는 비어 있을 수 없습니다.", nameof(id));
            }

            Id = id;
            Value = value;
        }

        public string Id { get; }

        public float Value { get; }
    }
}
