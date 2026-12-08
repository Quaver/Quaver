using System;
using System.Collections.Generic;
using Quaver.Shared.Database.Scores;
using Quaver.Shared.Graphics.Notifications;

namespace Quaver.Shared.Screens.V2.Selection.UI.Panel.Leaderboard
{
    /// <summary>
    ///     Keeps the selected scores of the currently displayed leaderboard
    /// </summary>
    internal sealed class LeaderboardTheaterSelection
    {
        internal const int MaximumScores = 16;

        private List<Score> Scores { get; } = new();

        internal bool Enabled { get; private set; }
        internal IReadOnlyList<Score> SelectedScores => Scores;
        internal event Action? Changed;

        internal void SetEnabled(bool enabled)
        {
            if (Enabled == enabled)
                return;

            Enabled = enabled;
            if (!enabled)
                Scores.Clear();

            Changed?.Invoke();
        }

        internal void Clear()
        {
            if (Scores.Count == 0)
                return;

            Scores.Clear();
            Changed?.Invoke();
        }

        internal bool IsSelected(Score score) => Scores.Exists(selected => SameScore(selected, score));

        internal void Toggle(Score score)
        {
            if (!Enabled || score == null)
                return;

            var index = Scores.FindIndex(selected => SameScore(selected, score));
            if (index >= 0)
                Scores.RemoveAt(index);
            else if (Scores.Count < MaximumScores)
                Scores.Add(score);
            else
            {
                NotificationManager.Show(NotificationLevel.Warning, $"You can select up to {MaximumScores} replays.");
                return;
            }

            Changed?.Invoke();
        }

        private static bool SameScore(Score first, Score second) =>
            first.IsOnline == second.IsOnline && first.Id == second.Id &&
            string.Equals(first.MapMd5, second.MapMd5, StringComparison.OrdinalIgnoreCase);
    }
}
