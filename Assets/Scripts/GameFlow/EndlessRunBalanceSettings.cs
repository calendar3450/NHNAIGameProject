using System;
using UnityEngine;

namespace Game.GameFlow
{
    [Serializable]
    public sealed class FloorTimeThresholdSettings
    {
        [SerializeField, Min(0.001f)] private double _sSeconds;
        [SerializeField, Min(0.001f)] private double _aSeconds;
        [SerializeField, Min(0.001f)] private double _bSeconds;
        [SerializeField, Min(0.001f)] private double _cSeconds;

        public FloorTimeThresholdSettings(double sSeconds, double aSeconds, double bSeconds, double cSeconds)
        {
            _sSeconds = sSeconds;
            _aSeconds = aSeconds;
            _bSeconds = bSeconds;
            _cSeconds = cSeconds;
        }

        public FloorTimeThresholds CreateSnapshot()
        {
            return new FloorTimeThresholds(_sSeconds, _aSeconds, _bSeconds, _cSeconds);
        }
    }

    [CreateAssetMenu(
        menuName = "Game/Game Flow/Endless Run Balance Settings",
        fileName = "EndlessRunBalanceSettings")]
    public sealed class EndlessRunBalanceSettings : ScriptableObject
    {
        [Header("Floor Time Thresholds")]
        [SerializeField] private FloorTimeThresholdSettings _floorOne =
            new FloorTimeThresholdSettings(300d, 480d, 720d, 900d);
        [SerializeField] private FloorTimeThresholdSettings _floorTwo =
            new FloorTimeThresholdSettings(420d, 660d, 960d, 1200d);
        [SerializeField] private FloorTimeThresholdSettings _floorThree =
            new FloorTimeThresholdSettings(540d, 840d, 1200d, 1620d);
        [SerializeField, Min(1f)] private double _floorTimeExtensionMultiplier = 1.1d;

        [Header("Enemy Scaling")]
        [SerializeField, Min(1f)] private double _difficultyGrowthMultiplier = 1.1d;

        [Header("Floor Score")]
        [SerializeField, Min(0)] private long _clearScore = 500L;
        [SerializeField, Min(0)] private long _sTimeScore = 250L;
        [SerializeField, Min(0)] private long _aTimeScore = 200L;
        [SerializeField, Min(0)] private long _bTimeScore = 150L;
        [SerializeField, Min(0)] private long _cTimeScore = 100L;
        [SerializeField, Min(0)] private long _overLimitTimeScore = 50L;
        [SerializeField, Min(0)] private long _normalKillScore = 2L;
        [SerializeField, Min(0)] private long _eliteKillScore = 6L;
        [SerializeField, Min(0)] private long _bossKillScore = 20L;
        [SerializeField, Min(0)] private long _floorScoreMultiplierStepPercent = 5L;

        public bool TryCreateBalance(out EndlessRunBalance balance, out string error)
        {
            balance = null;
            error = string.Empty;

            if (_floorOne == null || _floorTwo == null || _floorThree == null)
            {
                error = "All three authored floor threshold rows are required.";
                return false;
            }

            try
            {
                balance = new EndlessRunBalance(
                    new[]
                    {
                        _floorOne.CreateSnapshot(),
                        _floorTwo.CreateSnapshot(),
                        _floorThree.CreateSnapshot()
                    },
                    _difficultyGrowthMultiplier,
                    _floorTimeExtensionMultiplier,
                    _clearScore,
                    _sTimeScore,
                    _aTimeScore,
                    _bTimeScore,
                    _cTimeScore,
                    _overLimitTimeScore,
                    _normalKillScore,
                    _eliteKillScore,
                    _bossKillScore,
                    _floorScoreMultiplierStepPercent);
                return true;
            }
            catch (ArgumentException exception)
            {
                error = exception.Message;
                return false;
            }
        }
    }
}
