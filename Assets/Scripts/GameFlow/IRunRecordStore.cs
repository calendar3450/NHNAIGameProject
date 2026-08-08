using System;

namespace Game.GameFlow
{
    public readonly struct RunBestRecord : IEquatable<RunBestRecord>
    {
        public static readonly RunBestRecord Empty = new RunBestRecord(0L, 0);

        public RunBestRecord(long bestScore, int highestReachedFloor)
        {
            if (bestScore < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(bestScore));
            }

            if (highestReachedFloor < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(highestReachedFloor));
            }

            BestScore = bestScore;
            HighestReachedFloor = highestReachedFloor;
        }

        public long BestScore { get; }
        public int HighestReachedFloor { get; }

        public bool Equals(RunBestRecord other)
        {
            return BestScore == other.BestScore
                && HighestReachedFloor == other.HighestReachedFloor;
        }

        public override bool Equals(object obj)
        {
            return obj is RunBestRecord other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (BestScore.GetHashCode() * 397) ^ HighestReachedFloor;
            }
        }

        public static bool operator ==(RunBestRecord left, RunBestRecord right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(RunBestRecord left, RunBestRecord right)
        {
            return !left.Equals(right);
        }
    }

    public interface IRunRecordStore
    {
        RunBestRecord Read();

        bool TryWrite(RunBestRecord record, out RunBestRecord confirmedRecord);
    }

    public readonly struct RunRecordComparison
    {
        public RunRecordComparison(
            RunBestRecord previousRecord,
            RunBestRecord mergedRecord,
            bool isNewBestScore,
            bool isNewHighestFloor)
        {
            PreviousRecord = previousRecord;
            MergedRecord = mergedRecord;
            IsNewBestScore = isNewBestScore;
            IsNewHighestFloor = isNewHighestFloor;
        }

        public RunBestRecord PreviousRecord { get; }
        public RunBestRecord MergedRecord { get; }
        public bool IsNewBestScore { get; }
        public bool IsNewHighestFloor { get; }
        public bool HasNewRecord => IsNewBestScore || IsNewHighestFloor;

        public static RunRecordComparison Create(
            RunBestRecord previousRecord,
            long currentScore,
            int currentReachedFloor)
        {
            if (currentScore < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(currentScore));
            }

            if (currentReachedFloor < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(currentReachedFloor));
            }

            bool isNewBestScore = currentScore > previousRecord.BestScore;
            bool isNewHighestFloor = currentReachedFloor > previousRecord.HighestReachedFloor;
            return new RunRecordComparison(
                previousRecord,
                new RunBestRecord(
                    Math.Max(previousRecord.BestScore, currentScore),
                    Math.Max(previousRecord.HighestReachedFloor, currentReachedFloor)),
                isNewBestScore,
                isNewHighestFloor);
        }
    }
}
