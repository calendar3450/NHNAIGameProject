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
        public void TryCreateBalance_DefaultSettings_CreateApprovedScoreSnapshot()
        {
            bool created = _settings.TryCreateBalance(out EndlessRunBalance balance, out string error);

            Assert.That(created, Is.True, error);
            Assert.That(balance.GetFloorTimeThresholds(1),
                Is.EqualTo(new FloorTimeThresholds(300d, 480d, 720d, 900d)));
            Assert.That(balance.GetFloorTimeThresholds(4),
                Is.EqualTo(new FloorTimeThresholds(594d, 924d, 1320d, 1782d)));
            Assert.That(balance.ClearScore, Is.EqualTo(500L));
            Assert.That(balance.STimeScore, Is.EqualTo(250L));
            Assert.That(balance.ATimeScore, Is.EqualTo(200L));
            Assert.That(balance.BTimeScore, Is.EqualTo(150L));
            Assert.That(balance.CTimeScore, Is.EqualTo(100L));
            Assert.That(balance.OverLimitTimeScore, Is.EqualTo(50L));
            Assert.That(balance.NormalKillScore, Is.EqualTo(2L));
            Assert.That(balance.EliteKillScore, Is.EqualTo(6L));
            Assert.That(balance.BossKillScore, Is.EqualTo(20L));
            Assert.That(balance.FloorScoreMultiplierStepPercent, Is.EqualTo(5L));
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
        public void TryCreateBalance_TimeScoresOutOfOrder_FailsClosed()
        {
            SetPrivateField("_bTimeScore", 201L);

            bool created = _settings.TryCreateBalance(out EndlessRunBalance balance, out string error);

            Assert.That(created, Is.False);
            Assert.That(balance, Is.Null);
            Assert.That(error, Does.Contain("ordered"));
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
