using Game.Core.Runtime;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class StatusEffectPresentationCatalogTests
    {
        private StatusEffectPresentationCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _catalog = ScriptableObject.CreateInstance<
                StatusEffectPresentationCatalog>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_catalog);
        }

        [Test]
        public void TryGetPresentation_MapsKoreanDataAndInlineSprite()
        {
            _catalog.Entries = new[]
            {
                CreateEntry(
                    StatusEffects.SlowId,
                    "둔화",
                    "가하는 피해와 탄환 속도가 25% 감소합니다.",
                    StatusEffectPolarity.Debuff,
                    priority: 20,
                    "status_slow")
            };

            bool found = _catalog.TryGetPresentation(
                StatusEffects.SlowId,
                out StatusEffectPresentationData data);

            Assert.That(found, Is.True);
            Assert.That(data.DisplayName, Is.EqualTo("둔화"));
            Assert.That(data.Polarity, Is.EqualTo(StatusEffectPolarity.Debuff));
            Assert.That(data.InlineSpriteTag, Is.EqualTo("<sprite name=\"status_slow\">"));
        }

        [Test]
        public void CreateDisplayModels_SortsBuffThenDebuffByDescendingPriority()
        {
            _catalog.Entries = new[]
            {
                CreateEntry(
                    "status.buff.low",
                    "낮은 버프",
                    "버프",
                    StatusEffectPolarity.Buff,
                    priority: 1,
                    "buff_low"),
                CreateEntry(
                    StatusEffects.SlowId,
                    "둔화",
                    "디버프",
                    StatusEffectPolarity.Debuff,
                    priority: 100,
                    "slow"),
                CreateEntry(
                    "status.buff.high",
                    "높은 버프",
                    "버프",
                    StatusEffectPolarity.Buff,
                    priority: 5,
                    "buff_high")
            };
            var runtimes = new[]
            {
                new StatusEffectRuntime(StatusEffects.SlowId, 2, "slow"),
                new StatusEffectRuntime("status.buff.low", 1, "low"),
                new StatusEffectRuntime("status.buff.high", 1, "high")
            };

            var models = _catalog.CreateDisplayModels(runtimes);

            Assert.That(
                models[0].Runtime.StatusEffectId,
                Is.EqualTo("status.buff.high"));
            Assert.That(
                models[1].Runtime.StatusEffectId,
                Is.EqualTo("status.buff.low"));
            Assert.That(
                models[2].Runtime.StatusEffectId,
                Is.EqualTo(StatusEffects.SlowId));
            Assert.That(runtimes[0].StatusEffectId, Is.EqualTo(StatusEffects.SlowId));
        }

        [Test]
        public void UnknownStatus_ReturnsFallbackButCatalogValidationFailsIncompleteEntry()
        {
            _catalog.Entries = System.Array.Empty<StatusEffectPresentationData>();

            Assert.That(
                _catalog.TryGetPresentation(
                    "status.missing",
                    out StatusEffectPresentationData fallback),
                Is.False);
            Assert.That(fallback.DisplayName, Does.Contain("status.missing"));
            Assert.That(fallback.HudSprite, Is.Null);

            _catalog.Entries = new[] { fallback };
            Assert.That(_catalog.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("HUD Sprite"));
        }

        private static StatusEffectPresentationData CreateEntry(
            string id,
            string displayName,
            string description,
            StatusEffectPolarity polarity,
            int priority,
            string inlineSpriteName)
        {
            return new StatusEffectPresentationData
            {
                StatusEffectId = id,
                DisplayName = displayName,
                Description = description,
                Polarity = polarity,
                DisplayPriority = priority,
                InlineSpriteName = inlineSpriteName
            };
        }
    }
}
