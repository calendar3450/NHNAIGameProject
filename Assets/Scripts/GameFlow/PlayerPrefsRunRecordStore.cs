using System;
using System.Globalization;
using UnityEngine;

namespace Game.GameFlow
{
    public interface IPlayerPrefsBackend
    {
        bool HasKey(string key);
        string GetString(string key, string defaultValue);
        void SetString(string key, string value);
        void DeleteKey(string key);
        void Save();
    }

    public sealed class PlayerPrefsRunRecordStore : IRunRecordStore
    {
        public const string DefaultKey = "Game.EndlessRun.BestRecord";

        private const int LegacySchemaVersion = 1;
        private const int CurrentSchemaVersion = 2;

        private readonly IPlayerPrefsBackend _backend;
        private readonly string _key;

        public PlayerPrefsRunRecordStore()
            : this(new UnityPlayerPrefsBackend(), DefaultKey)
        {
        }

        public PlayerPrefsRunRecordStore(IPlayerPrefsBackend backend, string key)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("A PlayerPrefs key is required.", nameof(key));
            }

            _key = key;
        }

        public RunBestRecord Read()
        {
            try
            {
                if (!_backend.HasKey(_key))
                {
                    return RunBestRecord.Empty;
                }

                return DeserializeOrEmpty(_backend.GetString(_key, string.Empty));
            }
            catch (Exception)
            {
                return RunBestRecord.Empty;
            }
        }

        public bool TryWrite(RunBestRecord record, out RunBestRecord confirmedRecord)
        {
            bool hadPreviousValue;
            string previousPayload;
            try
            {
                hadPreviousValue = _backend.HasKey(_key);
                previousPayload = hadPreviousValue
                    ? _backend.GetString(_key, string.Empty)
                    : string.Empty;
            }
            catch (Exception)
            {
                confirmedRecord = RunBestRecord.Empty;
                return false;
            }

            RunBestRecord previousRecord = DeserializeOrEmpty(previousPayload);
            string payload;
            try
            {
                payload = Serialize(record);
                _backend.SetString(_key, payload);
                _backend.Save();
                string readBack = _backend.GetString(_key, string.Empty);
                if (string.Equals(readBack, payload, StringComparison.Ordinal))
                {
                    confirmedRecord = record;
                    return true;
                }
            }
            catch (Exception)
            {
                // The best-effort rollback below keeps the previous logical record visible.
            }

            TryRestorePreviousPayload(hadPreviousValue, previousPayload);
            confirmedRecord = previousRecord;
            return false;
        }

        private static string Serialize(RunBestRecord record)
        {
            var payload = new Payload
            {
                schemaVersion = CurrentSchemaVersion,
                bestScore = record.BestScore.ToString(CultureInfo.InvariantCulture),
                highestFloor = record.HighestReachedFloor.ToString(CultureInfo.InvariantCulture)
            };
            return JsonUtility.ToJson(payload);
        }

        private static RunBestRecord DeserializeOrEmpty(string serialized)
        {
            if (string.IsNullOrEmpty(serialized))
            {
                return RunBestRecord.Empty;
            }

            try
            {
                Payload payload = JsonUtility.FromJson<Payload>(serialized);
                if (payload == null
                    || (payload.schemaVersion != LegacySchemaVersion
                        && payload.schemaVersion != CurrentSchemaVersion)
                    || !long.TryParse(
                        payload.bestScore,
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out long bestScore)
                    || !int.TryParse(
                        payload.highestFloor,
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out int highestFloor)
                    || bestScore < 0L
                    || highestFloor < 0)
                {
                    return RunBestRecord.Empty;
                }

                return payload.schemaVersion == LegacySchemaVersion
                    ? new RunBestRecord(0L, highestFloor)
                    : new RunBestRecord(bestScore, highestFloor);
            }
            catch (Exception)
            {
                return RunBestRecord.Empty;
            }
        }

        private void TryRestorePreviousPayload(bool hadPreviousValue, string previousPayload)
        {
            try
            {
                if (hadPreviousValue)
                {
                    _backend.SetString(_key, previousPayload);
                }
                else
                {
                    _backend.DeleteKey(_key);
                }

                _backend.Save();
            }
            catch (Exception)
            {
                // The caller still receives the last confirmed logical record and a failure result.
            }
        }

        [Serializable]
        private sealed class Payload
        {
            public int schemaVersion;
            public string bestScore;
            public string highestFloor;
        }

        private sealed class UnityPlayerPrefsBackend : IPlayerPrefsBackend
        {
            public bool HasKey(string key)
            {
                return PlayerPrefs.HasKey(key);
            }

            public string GetString(string key, string defaultValue)
            {
                return PlayerPrefs.GetString(key, defaultValue);
            }

            public void SetString(string key, string value)
            {
                PlayerPrefs.SetString(key, value);
            }

            public void DeleteKey(string key)
            {
                PlayerPrefs.DeleteKey(key);
            }

            public void Save()
            {
                PlayerPrefs.Save();
            }
        }
    }
}
