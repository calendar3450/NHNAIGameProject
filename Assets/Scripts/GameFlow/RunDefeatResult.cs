namespace Game.GameFlow
{
    public sealed class RunDefeatResult
    {
        public RunDefeatResult(
            RunResultSnapshot snapshot,
            RunRecordComparison recordComparison,
            RunBestRecord displayedBestRecord,
            bool recordSaveSucceeded)
        {
            Snapshot = snapshot ?? throw new System.ArgumentNullException(nameof(snapshot));
            RecordComparison = recordComparison;
            DisplayedBestRecord = displayedBestRecord;
            RecordSaveSucceeded = recordSaveSucceeded;
        }

        public RunResultSnapshot Snapshot { get; }
        public RunRecordComparison RecordComparison { get; }
        public RunBestRecord DisplayedBestRecord { get; }
        public bool RecordSaveSucceeded { get; }
    }
}
