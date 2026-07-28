using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Core.Runtime;
using UnityEngine;

namespace Game.UI.Cards.Demo
{
    public enum StatusEffectPolarity
    {
        Buff,
        Debuff
    }

    public enum StatusEffectCounterDisplayMode
    {
        Duration,
        Strength,
        StrengthAndDuration
    }

    /// <summary>상태 효과 ID를 카드 데모 표시 자산과 문구로 연결한다.</summary>
    [Serializable]
    public sealed class StatusEffectPresentationData
    {
        public string StatusEffectId;
        public string DisplayName;

        [TextArea]
        public string Description;

        public StatusEffectPolarity Polarity;
        public Sprite HudSprite;
        public string InlineSpriteName;
        public int DisplayPriority;
        public StatusEffectCounterDisplayMode CounterDisplayMode;

        public string InlineSpriteTag =>
            string.IsNullOrWhiteSpace(InlineSpriteName)
                ? string.Empty
                : $"<sprite name=\"{InlineSpriteName}\">";
    }

    public interface IStatusEffectPresentationLookup
    {
        bool TryGetPresentation(
            string statusEffectId,
            out StatusEffectPresentationData presentation);
    }

    /// <summary>
    /// 상태 런타임과 표시 데이터를 결합한 읽기 전용 HUD 입력 모델이다.
    /// </summary>
    public readonly struct StatusEffectDisplayModel
    {
        public StatusEffectDisplayModel(
            StatusEffectRuntime runtime,
            StatusEffectPresentationData presentation,
            bool isFallback)
        {
            Runtime = runtime;
            Presentation = presentation;
            IsFallback = isFallback;
        }

        public StatusEffectRuntime Runtime { get; }

        public StatusEffectPresentationData Presentation { get; }

        public bool IsFallback { get; }
    }

    [CreateAssetMenu(
        menuName = "Game/UI/Card Demo/Status Effect Presentation Catalog",
        fileName = "StatusEffectPresentationCatalog")]
    public sealed class StatusEffectPresentationCatalog :
        ScriptableObject,
        IStatusEffectPresentationLookup
    {
        public StatusEffectPresentationData[] Entries =
            Array.Empty<StatusEffectPresentationData>();

        public bool TryGetPresentation(
            string statusEffectId,
            out StatusEffectPresentationData presentation)
        {
            int count = Entries == null ? 0 : Entries.Length;
            for (int index = 0; index < count; index++)
            {
                StatusEffectPresentationData candidate = Entries[index];
                if (candidate != null
                    && candidate.StatusEffectId == statusEffectId)
                {
                    presentation = candidate;
                    return true;
                }
            }

            presentation = CreateFallback(statusEffectId);
            return false;
        }

        /// <summary>
        /// 알 수 없는 ID도 개발용 대체 표시로 반환한다. 콘텐츠 검증은 별도로 실패한다.
        /// </summary>
        public StatusEffectPresentationData GetOrFallback(string statusEffectId)
        {
            TryGetPresentation(statusEffectId, out StatusEffectPresentationData data);
            return data;
        }

        /// <summary>
        /// 버프 우선, 디버프 후순위, 각 그룹의 우선순위 내림차순으로 정렬한다.
        /// 원본 상태 목록의 순서와 값을 변경하지 않는다.
        /// </summary>
        public IReadOnlyList<StatusEffectDisplayModel> CreateDisplayModels(
            IReadOnlyList<StatusEffectRuntime> statusEffects)
        {
            if (statusEffects == null)
            {
                throw new ArgumentNullException(nameof(statusEffects));
            }

            List<StatusEffectDisplayModel> models =
                new List<StatusEffectDisplayModel>(statusEffects.Count);
            for (int index = 0; index < statusEffects.Count; index++)
            {
                StatusEffectRuntime runtime = statusEffects[index];
                bool found = TryGetPresentation(
                    runtime.StatusEffectId,
                    out StatusEffectPresentationData presentation);
                models.Add(
                    new StatusEffectDisplayModel(
                        runtime,
                        presentation,
                        isFallback: !found));
            }

            models.Sort(CompareDisplayModels);
            return new ReadOnlyCollection<StatusEffectDisplayModel>(models);
        }

        public bool TryValidate(out string error)
        {
            if (Entries == null)
            {
                error = "Entries cannot be null.";
                return false;
            }

            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < Entries.Length; index++)
            {
                StatusEffectPresentationData entry = Entries[index];
                if (entry == null)
                {
                    error = $"Entries[{index}] is missing.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(entry.StatusEffectId)
                    || string.IsNullOrWhiteSpace(entry.DisplayName)
                    || string.IsNullOrWhiteSpace(entry.Description)
                    || string.IsNullOrWhiteSpace(entry.InlineSpriteName)
                    || entry.HudSprite == null)
                {
                    error =
                        $"Entries[{index}] requires ID, Korean name, description, HUD Sprite, and inline Sprite name.";
                    return false;
                }

                if (!ids.Add(entry.StatusEffectId))
                {
                    error = $"Duplicate status effect ID: {entry.StatusEffectId}.";
                    return false;
                }
            }

            if (!ids.Contains(StatusEffects.SlowId)
                || !ids.Contains(StatusEffects.BurnId))
            {
                error =
                    $"Catalog requires {StatusEffects.SlowId} and {StatusEffects.BurnId}.";
                return false;
            }

            TryGetPresentation(
                StatusEffects.SlowId,
                out StatusEffectPresentationData slow);
            if (slow.CounterDisplayMode
                != StatusEffectCounterDisplayMode.Duration)
            {
                error = "Slow must display remaining duration, not strength.";
                return false;
            }

            TryGetPresentation(
                StatusEffects.BurnId,
                out StatusEffectPresentationData burn);
            if (burn.CounterDisplayMode
                != StatusEffectCounterDisplayMode.StrengthAndDuration)
            {
                error = "Burn must display strength and remaining duration.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static int CompareDisplayModels(
            StatusEffectDisplayModel left,
            StatusEffectDisplayModel right)
        {
            int polarity = left.Presentation.Polarity.CompareTo(
                right.Presentation.Polarity);
            if (polarity != 0)
            {
                return polarity;
            }

            int priority = right.Presentation.DisplayPriority.CompareTo(
                left.Presentation.DisplayPriority);
            if (priority != 0)
            {
                return priority;
            }

            return string.CompareOrdinal(
                left.Runtime.StatusEffectId,
                right.Runtime.StatusEffectId);
        }

        private static StatusEffectPresentationData CreateFallback(
            string statusEffectId)
        {
            string safeId = string.IsNullOrWhiteSpace(statusEffectId)
                ? "status.unknown"
                : statusEffectId;
            return new StatusEffectPresentationData
            {
                StatusEffectId = safeId,
                DisplayName = $"알 수 없는 효과 ({safeId})",
                Description = "표시 데이터가 등록되지 않은 상태 효과입니다.",
                Polarity = StatusEffectPolarity.Debuff,
                DisplayPriority = int.MinValue,
                CounterDisplayMode = StatusEffectCounterDisplayMode.Duration
            };
        }
    }
}
