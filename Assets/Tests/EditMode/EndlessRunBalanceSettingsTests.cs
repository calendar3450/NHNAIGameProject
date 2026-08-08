using System.Reflection;
using Game.GameFlow;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class EndlessRunBalanceSettingsTests
    {
        private EndlessRunBalanceSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<EndlessRunBalanceSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_settings);
        }

        [Test]
        public void TryCreateBalance_DefaultSettings_CreateImmutableSnapshot()
        {
            bool created = _settings.TryCreateBalance(out EndlessRunBalance balance, out string error);

            Assert.That(created, Is.True, error);
            Assert.That(balance.GetFloorTimeThresholds(1),
                Is.EqualTo(new FloorTimeThresholds(180d, 240d, 300d, 420d)));
            Assert.That(balance.GetFloorTimeThresholds(4),
                Is.EqualTo(new FloorTimeThresholds(330d, 462d, 594d, 792d)));
            Assert.That(balance.MaximumTimeBonus, Is.EqualTo(2499L));
        }

        [Test]
        public void TryCreateBalance_ExtensionMultiplierBelowOne_FailsClosed()
        {
            SetPrivateField("_floorTimeExtensionMultiplier", 0.9d);

            bool created = _settings.TryCreateBalance(out EndlessRunBalance balance, out string error);

            Assert.That(created, Is.False);
            Assert.That(balance, Is.Null);
            Assert.That(error, Does.Contain("at least one"));
        }

        [Test]
        public void TryCreateBalance_TimeBonusReachesNextGradeBand_IsAllowed()
        {
            SetPrivateField("_maximumTimeBonus", 2500L);

            bool created = _settings.TryCreateBalance(out EndlessRunBalance balance, out string error);

            Assert.That(created, Is.True, error);
            Assert.That(balance, Is.Not.Null);
            Assert.That(balance.MaximumTimeBonus, Is.EqualTo(2500L));
        }

        [Test]
        public void TryCreateBalance_TimeBonusExceedsNextGradeBand_FailsClosed()
        {
            SetPrivateField("_maximumTimeBonus", 2501L);

            bool created = _settings.TryCreateBalance(out EndlessRunBalance balance, out string error);

            Assert.That(created, Is.False);
            Assert.That(balance, Is.Null);
            Assert.That(error, Does.Contain("time bonus"));
        }

        private void SetPrivateField(string fieldName, object value)
        {
            FieldInfo field = typeof(EndlessRunBalanceSettings).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(_settings, value);
        }
    }
}
