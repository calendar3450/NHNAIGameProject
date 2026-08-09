using System;
using System.Collections.Generic;
using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class PlayerPrefsRunRecordStoreTests
    {
        private FakeBackend _backend;
        private PlayerPrefsRunRecordStore _store;

        [SetUp]
        public void SetUp()
        {
            _backend = new FakeBackend();
            _store = new PlayerPrefsRunRecordStore(_backend, "test.endless.best");
        }

        [Test]
        public void TryWrite_ThenRead_RoundTripsLargeScoreInSinglePayload()
        {
            var expected = new RunBestRecord(9876543210123L, 321);

            bool saved = _store.TryWrite(expected, out RunBestRecord confirmed);

            Assert.That(saved, Is.True);
            Assert.That(confirmed, Is.EqualTo(expected));
            Assert.That(_store.Read(), Is.EqualTo(expected));
            Assert.That(_backend.SaveCallCount, Is.EqualTo(1));
        }

        [TestCase("")]
        [TestCase("not-json")]
        [TestCase("{\"schemaVersion\":1,\"bestScore\":\"-1\",\"highestFloor\":\"2\"}")]
        [TestCase("{\"schemaVersion\":1,\"bestScore\":\"9223372036854775808\",\"highestFloor\":\"2\"}")]
        [TestCase("{\"schemaVersion\":3,\"bestScore\":\"10\",\"highestFloor\":\"2\"}")]
        public void Read_MissingOrInvalidPayload_FallsBackToZero(string payload)
        {
            if (!string.IsNullOrEmpty(payload))
            {
                _backend.SetString("test.endless.best", payload);
            }

            Assert.That(_store.Read(), Is.EqualTo(RunBestRecord.Empty));
        }

        [Test]
        public void Read_LegacyV1_ResetsScoreAndPreservesHighestFloor()
        {
            _backend.SetString(
                "test.endless.best",
                "{\"schemaVersion\":1,\"bestScore\":\"999999\",\"highestFloor\":\"7\"}");

            Assert.That(_store.Read(), Is.EqualTo(new RunBestRecord(0L, 7)));
        }

        [Test]
        public void TryWrite_ReadBackMismatch_ReturnsPreviousRecordAndRestoresPayload()
        {
            var previous = new RunBestRecord(100L, 3);
            Assert.That(_store.TryWrite(previous, out _), Is.True);
            string previousPayload = _backend.GetString("test.endless.best", string.Empty);
            _backend.OverrideReadBackAfterNextSet = "mismatch";

            bool saved = _store.TryWrite(new RunBestRecord(200L, 4), out RunBestRecord confirmed);

            Assert.That(saved, Is.False);
            Assert.That(confirmed, Is.EqualTo(previous));
            _backend.OverrideReadBackAfterNextSet = null;
            Assert.That(_backend.GetString("test.endless.best", string.Empty), Is.EqualTo(previousPayload));
        }

        [Test]
        public void TryWrite_DoesNotChangeOtherPreferenceKeys()
        {
            _backend.SetString("unrelated", "keep");

            Assert.That(_store.TryWrite(new RunBestRecord(10L, 2), out _), Is.True);

            Assert.That(_backend.GetString("unrelated", string.Empty), Is.EqualTo("keep"));
        }

        [Test]
        public void TryWrite_SaveThrows_ReturnsPreviousConfirmedRecord()
        {
            var previous = new RunBestRecord(100L, 3);
            Assert.That(_store.TryWrite(previous, out _), Is.True);
            _backend.ThrowOnSave = true;

            bool saved = _store.TryWrite(new RunBestRecord(200L, 4), out RunBestRecord confirmed);

            Assert.That(saved, Is.False);
            Assert.That(confirmed, Is.EqualTo(previous));
        }

        private sealed class FakeBackend : IPlayerPrefsBackend
        {
            private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

            public string OverrideReadBackAfterNextSet { get; set; }
            public bool ThrowOnSave { get; set; }
            public int SaveCallCount { get; private set; }
            private bool _hasSetSinceLastRead;

            public bool HasKey(string key)
            {
                return _values.ContainsKey(key);
            }

            public string GetString(string key, string defaultValue)
            {
                if (_hasSetSinceLastRead && OverrideReadBackAfterNextSet != null)
                {
                    _hasSetSinceLastRead = false;
                    return OverrideReadBackAfterNextSet;
                }

                _hasSetSinceLastRead = false;
                return _values.TryGetValue(key, out string value) ? value : defaultValue;
            }

            public void SetString(string key, string value)
            {
                _values[key] = value;
                _hasSetSinceLastRead = true;
            }

            public void DeleteKey(string key)
            {
                _values.Remove(key);
            }

            public void Save()
            {
                if (ThrowOnSave)
                {
                    throw new InvalidOperationException("Injected save failure.");
                }

                SaveCallCount++;
            }
        }
    }
}
