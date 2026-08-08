using Game.GameFlow;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    public sealed class RunResultFloorRowPresenter : MonoBehaviour
    {
        [SerializeField] private TMP_Text _floorText;
        [SerializeField] private TMP_Text _timeText;
        [SerializeField] private TMP_Text _gradeText;
        [SerializeField] private TMP_Text _scoreText;

        public void Bind(FloorRunRecord record)
        {
            if (record == null)
            {
                throw new System.ArgumentNullException(nameof(record));
            }

            if (_floorText != null) _floorText.text = $"{record.Floor}층";
            if (_timeText != null) _timeText.text = FormatTime(record.CompletionSeconds);
            if (_gradeText != null) _gradeText.text = record.Grade == FloorGrade.None ? "등급 없음" : record.Grade.ToString();
            if (_scoreText != null)
            {
                _scoreText.text = $"{record.GradeBaseScore:N0} + {record.TimeBonusScore:N0} = {record.TotalTimeScore:N0}";
            }
        }

        internal static string FormatTime(double seconds)
        {
            long totalSeconds = seconds >= long.MaxValue ? long.MaxValue : (long)System.Math.Floor(seconds);
            long hours = totalSeconds / 3600L;
            long minutes = (totalSeconds % 3600L) / 60L;
            long remainingSeconds = totalSeconds % 60L;
            return hours > 0L
                ? $"{hours}:{minutes:00}:{remainingSeconds:00}"
                : $"{minutes}:{remainingSeconds:00}";
        }
    }
}
