// ============================================================================
// RiftRunner — Progression / ProgressionService.cs
// Score, combo, multiplier, run shard tally. Ticked by GameBootstrap while
// Playing (after Dimension/World/Player). Resolves IWorldService lazily.
// Owner: Dev 4 (Progression). Namespace: RiftRunner.Progression.
// ============================================================================
using System;
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Progression
{
    public sealed class ProgressionService : IProgressionService
    {
        private readonly ISaveService _save;
        private readonly GameConfig _config;

        // Lazily resolved cross-module dependencies.
        private IWorldService _world;
        private ICharacterService _chars;

        private float _score;          // accumulated as float so distance-time fractions don't get lost
        private int _publishedScore;   // last score published (whole units)
        private int _combo;
        private int _runShards;
        private int _bestCombo;
        private float _externalMultiplier = 1f;
        private float _comboWindowRemaining;

        public ProgressionService(ISaveService save, GameConfig config)
        {
            _save = save;
            _config = config;
            ResetRun();
        }

        public int Score => Mathf.RoundToInt(_score);
        public int Combo => _combo;
        public int RunShards => _runShards;
        public int BestCombo => _bestCombo;

        public float Multiplier
        {
            get
            {
                int cappedCombo = Mathf.Min(_combo, _config != null ? _config.ComboCap : 60);
                float step = _config != null ? _config.ComboStep : 0.08f;
                return (1f + cappedCombo * step) * _externalMultiplier;
            }
        }

        public void RegisterDodge()
        {
            _combo++;
            if (_combo > _bestCombo) _bestCombo = _combo;
            // Some runners widen the combo window; resolve the character service lazily (neutral 0 otherwise).
            if (_chars == null) _chars = Game.Get<ICharacterService>();
            float baseWindow = _config != null ? _config.ComboWindowSeconds : 2.4f;
            _comboWindowRemaining = baseWindow + (_chars?.ComboWindowBonus ?? 0f);
            // Multiplier recomputes from combo on read.
            Game.Bus?.Publish(new ObstacleDodgedEvent(_combo, Multiplier));
        }

        public void RegisterShard(Dimension dim, int baseValue)
        {
            _runShards++;
            // Some runners value a given dimension's shards higher (neutral 1.0 multiplier otherwise).
            if (_chars == null) _chars = Game.Get<ICharacterService>();
            int gained = Mathf.RoundToInt(baseValue * Multiplier * (_chars?.ShardValueMultiplier(dim) ?? 1f));
            _score += gained;
            Game.Bus?.Publish(new ShardCollectedEvent(dim, gained, _runShards));
            PublishScore(force: true);
        }

        public void SetExternalMultiplier(float m)
        {
            _externalMultiplier = m <= 0f ? 1f : m;
        }

        public void ResetRun()
        {
            _score = 0f;
            _publishedScore = 0;
            _combo = 0;
            _runShards = 0;
            _bestCombo = 0;
            _externalMultiplier = 1f;
            _comboWindowRemaining = 0f;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;

            // Resolve the world speed lazily; null-safe if World hasn't installed yet.
            if (_world == null) _world = Game.Get<IWorldService>();
            float speed = _world != null ? _world.Speed : 0f;

            float perMetre = _config != null ? _config.DistanceScorePerMetre : 1f;
            if (speed > 0f)
                _score += perMetre * speed * dt * Multiplier;

            // Decay the combo window; expiring it resets the combo chain.
            if (_comboWindowRemaining > 0f)
            {
                _comboWindowRemaining -= dt;
                if (_comboWindowRemaining <= 0f)
                {
                    _comboWindowRemaining = 0f;
                    _combo = 0;
                }
            }

            // Publish only when the whole-unit score moved meaningfully.
            PublishScore(force: false);
        }

        public RunResult BuildResult()
        {
            int finalScore = Score;
            int best = _save != null && _save.Data != null
                ? Math.Max(_save.Data.BestScore, finalScore)
                : finalScore;
            return new RunResult(finalScore, best, _runShards, _bestCombo, DistanceThisRun());
        }

        private float DistanceThisRun()
        {
            if (_world == null) _world = Game.Get<IWorldService>();
            return _world != null ? _world.Distance : 0f;
        }

        private void PublishScore(bool force)
        {
            int whole = Score;
            if (!force && whole == _publishedScore) return;
            _publishedScore = whole;
            Game.Bus?.Publish(new ScoreChangedEvent(whole, Multiplier, _combo));
        }
    }
}
