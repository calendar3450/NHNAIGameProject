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
            new FloorTimeThresholdSettings(180d, 240d, 300d, 420d);
        [SerializeField] private FloorTimeThresholdSettings _floorTwo =
            new FloorTimeThresholdSettings(240d, 330d, 420d, 540d);
        [SerializeField] private FloorTimeThresholdSettings _floorThree =
            new FloorTimeThresholdSettings(300d, 420d, 540d, 720d);
        [SerializeField, Min(1f)] private double _floorTimeExtensionMultiplier = 1.1d;

        [Header("Enemy Scaling")]
        [SerializeField, Min(1f)] private double _difficultyGrowthMultiplier = 1.1d;

        [Header("Floor Time Score")]
        [SerializeField, Min(0)] private long _sGradeBaseScore = 10000L;
        [SerializeField, Min(0)] private long _aGradeBaseScore = 7500L;
        [SerializeField, Min(0)] private long _bGradeBaseScore = 5000L;
        [SerializeField, Min(0)] private long _cGradeBaseScore = 2500L;
        [SerializeField, Min(0)] private long _maximumTimeBonus = 2499L;

        [Header("Kill Score")]
        [SerializeField, Min(0)] private long _normalKillScore = 100L;
        [SerializeField, Min(0)] private long _eliteKillBonus = 400L;
        [SerializeField, Min(0)] private long _bossKillBonus = 1900L;

        [Header("Floor Priority")]
        [SerializeField, Min(1)] private long _floorPriorityUnit = 1000000L;
        [SerializeField, Min(0)] private long _subordinateScoreCap = 999999L;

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
                    _sGradeBaseScore,
                    _aGradeBaseScore,
                    _bGradeBaseScore,
                    _cGradeBaseScore,
                    _maximumTimeBonus,
                    _normalKillScore,
                    _eliteKillBonus,
                    _bossKillBonus,
                    _floorPriorityUnit,
                    _subordinateScoreCap);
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
