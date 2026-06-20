// ============================================================================
// RiftRunner — Progression / DailyChallengeService.cs
// One rotating daily challenge, persisted in SaveData.Daily. Rotates per calendar
// day through a fixed sequence. Tracks live progress off the event bus; finalizes
// distance/score/combo goals at run end and grants the reward once.
// Owner: Dev 4 (Progression). Namespace: RiftRunner.Progression.
// ============================================================================
using System;
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Progression
{
    public sealed class DailyChallengeService : IDailyChallengeService, IDisposable
    {
        // Fixed rotation: Kind, Target, RewardShards.
        private static readonly (ChallengeKind kind, int target, int reward)[] Rotation =
        {
            (ChallengeKind.PhaseCount,  50,    200),
            (ChallengeKind.VoidShards,  80,    220),
            (ChallengeKind.ReachScore,  12000, 250),
            (ChallengeKind.ReachCombo,  8,     150),
            (ChallengeKind.Distance,    2500,  230),
            (ChallengeKind.LightShards, 60,    200),
        };

        private readonly ISaveService _save;

        // Live trackers for run-time goals.
        private int _phaseToUmbra;
        private int _voidShards;
        private int _lightShards;
        private int _runBestCombo;
        private int _runScore;

        public DailyChallengeService(ISaveService save)
        {
            _save = save;
            if (_save.Data.Daily == null) _save.Data.Daily = new DailyChallenge();

            RotateIfNeeded();

            Game.Bus?.Subscribe<DimensionChangedEvent>(OnDimensionChanged);
            Game.Bus?.Subscribe<ShardCollectedEvent>(OnShardCollected);
            Game.Bus?.Subscribe<ObstacleDodgedEvent>(OnDodged);
            Game.Bus?.Subscribe<ScoreChangedEvent>(OnScoreChanged);
            Game.Bus?.Subscribe<RunStartedEvent>(OnRunStarted);
            Game.Bus?.Subscribe<GameStateChangedEvent>(OnGameStateChanged);
        }

        /// <summary>Unsubscribe every handler so the service does not leak across runs.</summary>
        public void Dispose()
        {
            Game.Bus?.Unsubscribe<DimensionChangedEvent>(OnDimensionChanged);
            Game.Bus?.Unsubscribe<ShardCollectedEvent>(OnShardCollected);
            Game.Bus?.Unsubscribe<ObstacleDodgedEvent>(OnDodged);
            Game.Bus?.Unsubscribe<ScoreChangedEvent>(OnScoreChanged);
            Game.Bus?.Unsubscribe<RunStartedEvent>(OnRunStarted);
            Game.Bus?.Unsubscribe<GameStateChangedEvent>(OnGameStateChanged);
        }

        public DailyChallenge Today => _save.Data.Daily;

        public string ProgressText
        {
            get
            {
                var d = Today;
                if (d == null) return "Daily: —";
                return $"Daily: {Label(d.Kind)} {d.Target}× — {d.Progress}/{d.Target} ◆ +{d.RewardShards}";
            }
        }

        public void EvaluateOnRunEnd(in RunResult result)
        {
            var d = Today;
            if (d == null) return;

            // Finalize the goals that are best measured from the run summary.
            switch (d.Kind)
            {
                case ChallengeKind.Distance:
                    d.Progress = Mathf.Max(d.Progress, Mathf.RoundToInt(result.Distance));
                    break;
                case ChallengeKind.ReachScore:
                    d.Progress = Mathf.Max(d.Progress, result.Score);
                    break;
                case ChallengeKind.ReachCombo:
                    d.Progress = Mathf.Max(d.Progress, result.BestCombo);
                    break;
                // PhaseCount / VoidShards / LightShards accrue live during the run.
            }

            if (!d.Claimed && d.IsComplete)
            {
                d.Claimed = true;
                var currency = Game.Get<ICurrencyService>();
                if (currency != null) currency.Add(d.RewardShards); // Add() persists via Save()
                else _save.Save();                                   // bank unavailable — at least flush
            }

            _save.Save();
        }

        // ---- rotation -----------------------------------------------------------

        private void RotateIfNeeded()
        {
            string today;
            try
            {
                today = DateTime.Now.ToString("ddd MMM dd yyyy");
            }
            catch (Exception e)
            {
                // Clock unavailable — keep the current challenge as-is.
                Debug.LogWarning("[DailyChallengeService] DateTime failed, keeping current challenge: " + e.Message);
                return;
            }

            var d = Today;
            if (d.DayStamp == today) return; // already on today's challenge

            // Pick the NEXT entry in the fixed rotation after the current one.
            int nextIndex = 0;
            int currentIndex = IndexOf(d.Kind);
            if (currentIndex >= 0 && !string.IsNullOrEmpty(d.DayStamp))
                nextIndex = (currentIndex + 1) % Rotation.Length;

            var entry = Rotation[nextIndex];
            d.Kind = entry.kind;
            d.Target = entry.target;
            d.RewardShards = entry.reward;
            d.Progress = 0;
            d.Claimed = false;
            d.DayStamp = today;

            ResetLiveTrackers();
        }

        private static int IndexOf(ChallengeKind kind)
        {
            for (int i = 0; i < Rotation.Length; i++)
                if (Rotation[i].kind == kind) return i;
            return -1;
        }

        // ---- live tracking ------------------------------------------------------

        private void OnRunStarted(RunStartedEvent e)
        {
            // Phase/shard goals are per-day cumulative; only the run-local mirrors reset.
            _runBestCombo = 0;
            _runScore = 0;
        }

        private void OnGameStateChanged(GameStateChangedEvent e)
        {
            // Leaving Playing (to Menu/Paused/GameOver) may be a non-crash exit that
            // never routes through EvaluateOnRunEnd — flush accrued daily progress so
            // it is durable rather than lost.
            if (e.Current != GameStateId.Playing)
                _save?.Save();
        }

        private void OnDimensionChanged(DimensionChangedEvent e)
        {
            if (e.To == Dimension.Umbra)
            {
                _phaseToUmbra++;
                if (Today.Kind == ChallengeKind.PhaseCount) Accrue(1);
            }
        }

        private void OnShardCollected(ShardCollectedEvent e)
        {
            if (e.Dim == Dimension.Umbra)
            {
                _voidShards++;
                if (Today.Kind == ChallengeKind.VoidShards) Accrue(1);
            }
            else // Lumen
            {
                _lightShards++;
                if (Today.Kind == ChallengeKind.LightShards) Accrue(1);
            }
        }

        private void OnDodged(ObstacleDodgedEvent e)
        {
            if (e.Combo > _runBestCombo) _runBestCombo = e.Combo;
            if (Today.Kind == ChallengeKind.ReachCombo)
                Today.Progress = Mathf.Max(Today.Progress, _runBestCombo);
        }

        private void OnScoreChanged(ScoreChangedEvent e)
        {
            _runScore = e.Score;
            if (Today.Kind == ChallengeKind.ReachScore)
                Today.Progress = Mathf.Max(Today.Progress, _runScore);
        }

        private void Accrue(int amount)
        {
            Today.Progress += amount;
        }

        private void ResetLiveTrackers()
        {
            _phaseToUmbra = 0;
            _voidShards = 0;
            _lightShards = 0;
            _runBestCombo = 0;
            _runScore = 0;
        }

        private static string Label(ChallengeKind kind)
        {
            switch (kind)
            {
                case ChallengeKind.PhaseCount:  return "Phase";
                case ChallengeKind.VoidShards:  return "Void shards";
                case ChallengeKind.LightShards: return "Light shards";
                case ChallengeKind.ReachScore:  return "Score";
                case ChallengeKind.ReachCombo:  return "Combo";
                case ChallengeKind.Distance:    return "Distance";
                default:                        return kind.ToString();
            }
        }
    }
}
