using System;

namespace Game.GameFlow
{
    public sealed class ActiveRunClock
    {
        private long _runGeneration;
        private int _currentFloor;
        private double _currentFloorElapsedSeconds;
        private double _totalActiveSeconds;
        private bool _hasActiveFloor;
        private bool _isTransitionSuspended;

        public long RunGeneration => _runGeneration;
        public int CurrentFloor => _currentFloor;
        public double CurrentFloorElapsedSeconds => _currentFloorElapsedSeconds;
        public double TotalActiveSeconds => _totalActiveSeconds;
        public bool HasActiveFloor => _hasActiveFloor;
        public bool IsTicking => _hasActiveFloor && !_isTransitionSuspended;
        public bool IsTransitionSuspended => _isTransitionSuspended;

        public bool TryBeginFirstPlayableFloor(long runGeneration, int floor)
        {
            ValidateToken(runGeneration, floor);

            if (_hasActiveFloor)
            {
                return false;
            }

            _runGeneration = runGeneration;
            _currentFloor = floor;
            _currentFloorElapsedSeconds = 0d;
            _totalActiveSeconds = 0d;
            _hasActiveFloor = true;
            _isTransitionSuspended = false;
            return true;
        }

        public bool TrySuspendForTransition(long runGeneration, int expectedFloor)
        {
            if (!Matches(runGeneration, expectedFloor) || _isTransitionSuspended)
            {
                return false;
            }

            _isTransitionSuspended = true;
            return true;
        }

        public bool TryEnterNextPlayableFloor(
            long runGeneration,
            int nextFloor,
            out double completedFloorSeconds)
        {
            completedFloorSeconds = 0d;
            if (!_hasActiveFloor
                || !_isTransitionSuspended
                || runGeneration != _runGeneration
                || nextFloor <= 1
                || nextFloor != _currentFloor + 1)
            {
                return false;
            }

            completedFloorSeconds = _currentFloorElapsedSeconds;
            _currentFloor = nextFloor;
            _currentFloorElapsedSeconds = 0d;
            _isTransitionSuspended = false;
            return true;
        }

        public void Tick(double unscaledDeltaSeconds, bool isPaused)
        {
            if (double.IsNaN(unscaledDeltaSeconds)
                || double.IsInfinity(unscaledDeltaSeconds)
                || unscaledDeltaSeconds < 0d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(unscaledDeltaSeconds),
                    "Clock delta must be finite and non-negative.");
            }

            if (!IsTicking || isPaused || unscaledDeltaSeconds == 0d)
            {
                return;
            }

            _currentFloorElapsedSeconds = SaturatingAdd(_currentFloorElapsedSeconds, unscaledDeltaSeconds);
            _totalActiveSeconds = SaturatingAdd(_totalActiveSeconds, unscaledDeltaSeconds);
        }

        public bool Matches(long runGeneration, int expectedFloor)
        {
            return _hasActiveFloor
                && runGeneration == _runGeneration
                && expectedFloor == _currentFloor;
        }

        public void Reset()
        {
            _runGeneration = 0L;
            _currentFloor = 0;
            _currentFloorElapsedSeconds = 0d;
            _totalActiveSeconds = 0d;
            _hasActiveFloor = false;
            _isTransitionSuspended = false;
        }

        private static void ValidateToken(long runGeneration, int floor)
        {
            if (runGeneration <= 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(runGeneration));
            }

            if (floor <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(floor));
            }
        }

        private static double SaturatingAdd(double left, double right)
        {
            if (left >= double.MaxValue - right)
            {
                return double.MaxValue;
            }

            return left + right;
        }
    }
}
