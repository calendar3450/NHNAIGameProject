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

            ConfigureColumn(_floorText, 0f, 0.19f, 20f);
            ConfigureColumn(_timeText, 0.19f, 0.40f, 20f);
            ConfigureColumn(_gradeText, 0.40f, 0.73f, 20f);
            ConfigureColumn(_scoreText, 0.73f, 1f, 18f);

            string gradeLabel = !record.IsCompleted
                ? "미완료"
                : record.Grade == FloorGrade.OverLimit
                    ? "시간 초과"
                    : $"{record.Grade}등급";

            if (_floorText != null)
            {
                _floorText.text = $"{record.Floor}층 (클리어 {record.ClearScore:N0}점)";
            }

            if (_timeText != null)
            {
                _timeText.text =
                    $"{FormatTime(record.CompletionSeconds)}({gradeLabel} {record.TimeScore:N0}점)";
            }

            RunKillStatistics kills = record.KillStatistics;
            if (_gradeText != null)
            {
                _gradeText.text =
                    $"처치 {record.KillScore.TotalScore:N0}점"
                    + $"(일반 {kills.NormalKills} / 엘리트 {kills.EliteKills} / 보스 {kills.BossKills})";
            }

            if (_scoreText != null)
            {
                _scoreText.text =
                    $"층 점수 배율 (x{record.Multiplier:0.00})  총점: {record.FinalScore:N0}";
            }
        }

        private static void ConfigureColumn(
            TMP_Text text,
            float anchorMinX,
            float anchorMaxX,
            float maximumFontSize)
        {
            if (text == null)
            {
                return;
            }

            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(anchorMinX, 0f);
            rect.anchorMax = new Vector2(anchorMaxX, 1f);
            rect.offsetMin = new Vector2(8f, 0f);
            rect.offsetMax = new Vector2(-8f, 0f);

            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 12f;
            text.fontSizeMax = maximumFontSize;
            text.overflowMode = TextOverflowModes.Ellipsis;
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
