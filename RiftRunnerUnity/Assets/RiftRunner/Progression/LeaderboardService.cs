// ============================================================================
// RiftRunner — Progression / LeaderboardService.cs
// Local top-10 score table, persisted inside SaveData.Leaderboard.
// Owner: Dev 4 (Progression). Namespace: RiftRunner.Progression.
// ============================================================================
using System.Collections.Generic;
using RiftRunner.Core;

namespace RiftRunner.Progression
{
    public sealed class LeaderboardService : ILeaderboardService
    {
        private const int MaxEntries = 10;

        private readonly ISaveService _save;

        public LeaderboardService(ISaveService save)
        {
            _save = save;
            if (_save.Data.Leaderboard == null)
                _save.Data.Leaderboard = new List<int>();
        }

        public IReadOnlyList<int> TopScores => _save.Data.Leaderboard;

        public void Submit(int score)
        {
            var list = _save.Data.Leaderboard;
            if (list == null) { list = new List<int>(); _save.Data.Leaderboard = list; }

            list.Add(score);
            list.Sort((a, b) => b.CompareTo(a)); // descending
            if (list.Count > MaxEntries)
                list.RemoveRange(MaxEntries, list.Count - MaxEntries);
        }
    }
}
