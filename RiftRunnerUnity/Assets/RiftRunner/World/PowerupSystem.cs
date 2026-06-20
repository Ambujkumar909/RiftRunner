// ============================================================================
// RiftRunner — World / PowerupSystem.cs
// Grants and expires the timed powerups, mutating the transient player run flags
// and the progression external multiplier. Owned + ticked by WorldService.
// Publishes PowerupGrantedEvent / PowerupExpiredEvent on the bus.
// ============================================================================
using System;
using System.Collections.Generic;
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.World
{
    public sealed class PowerupSystem : IDisposable
    {
        // Default durations (seconds) per powerup type.
        private const float ShieldDuration = 12f;
        private const float MagnetDuration = 8f;
        private const float MultiplierDuration = 10f;
        private const float JetpackDuration = 4f;
        private const float RiftSurgeDuration = 6f;

        private const float MultiplierValue = 2f;
        private const float JetpackUnits = 4f; // JetpackRemaining is a unit/time budget

        // Active timers keyed by type (a type re-grant refreshes its timer).
        private readonly Dictionary<PowerupType, float> _remaining = new Dictionary<PowerupType, float>();
        private readonly List<PowerupType> _expired = new List<PowerupType>();
        // Reusable scratch buffer for Tick so we never allocate per frame.
        private readonly List<PowerupType> _keyBuffer = new List<PowerupType>();

        // The external multiplier value in effect before ScoreMultiplier was granted,
        // so expiry restores the prior value instead of blindly clobbering it with 1f.
        private float _multiplierPrior = 1f;
        private bool _multiplierActive;

        private IPlayerService _player; // resolved lazily on first use

        private IPlayerService Player => _player ??= Game.Get<IPlayerService>();

        public PowerupSystem()
        {
            Game.Bus?.Subscribe<CrashedEvent>(OnCrashed);
        }

        /// <summary>Unsubscribe so the system does not leak across runs.</summary>
        public void Dispose()
        {
            Game.Bus?.Unsubscribe<CrashedEvent>(OnCrashed);
        }

        private void OnCrashed(CrashedEvent e)
        {
            // A shield absorbed the crash: the shield is spent, so its timer is stale.
            // Drop the Shield entry and announce expiry to keep timers/flags in sync.
            if (!e.Absorbed) return;
            if (_remaining.Remove(PowerupType.Shield))
                Game.Bus?.Publish(new PowerupExpiredEvent(PowerupType.Shield));
        }

        /// <summary>Clear all active powerups (e.g. on a fresh run). Restores flags.</summary>
        public void Reset()
        {
            foreach (var type in _remaining.Keys)
                RestoreOnExpire(type);
            _remaining.Clear();
            _expired.Clear();
        }

        public static float DurationOf(PowerupType type)
        {
            switch (type)
            {
                case PowerupType.Shield: return ShieldDuration;
                case PowerupType.Magnet: return MagnetDuration;
                case PowerupType.ScoreMultiplier: return MultiplierDuration;
                case PowerupType.Jetpack: return JetpackDuration;
                case PowerupType.RiftSurge: return RiftSurgeDuration;
                default: return 0f;
            }
        }

        /// <summary>Grant (or refresh) a powerup and apply its effect immediately.</summary>
        public void Grant(PowerupType type)
        {
            if (type == PowerupType.None) return;

            float duration = DurationOf(type);
            _remaining[type] = duration;
            ApplyEffect(type);

            Game.Bus?.Publish(new PowerupGrantedEvent(type, duration));
        }

        private void ApplyEffect(PowerupType type)
        {
            var player = Player;
            switch (type)
            {
                case PowerupType.Shield:
                    if (player != null) player.ShieldActive = true;
                    break;
                case PowerupType.Magnet:
                    if (player != null) player.MagnetActive = true;
                    break;
                case PowerupType.ScoreMultiplier:
                    var prog = Game.Get<IProgressionService>();
                    if (prog != null)
                    {
                        // Capture the multiplier in effect before we override it, but only
                        // on the first grant — a re-grant while still active keeps the
                        // originally-saved prior value so expiry restores it correctly.
                        if (!_multiplierActive)
                            _multiplierPrior = prog.Multiplier;
                        _multiplierActive = true;
                        prog.SetExternalMultiplier(MultiplierValue);
                    }
                    break;
                case PowerupType.Jetpack:
                    if (player != null) player.JetpackRemaining = JetpackUnits;
                    break;
                case PowerupType.RiftSurge:
                    // Optional buff — no mechanical effect here (kept as a timed flag).
                    break;
            }
        }

        private void RestoreOnExpire(PowerupType type)
        {
            var player = Player;
            switch (type)
            {
                case PowerupType.Shield:
                    // Only clear if it was never spent on an absorb (still active after timeout).
                    if (player != null) player.ShieldActive = false;
                    break;
                case PowerupType.Magnet:
                    if (player != null) player.MagnetActive = false;
                    break;
                case PowerupType.ScoreMultiplier:
                    // Restore the multiplier that was in effect before this powerup,
                    // not a hard-coded 1f, so we don't wrongly zero out a stacked one.
                    Game.Get<IProgressionService>()?.SetExternalMultiplier(_multiplierPrior);
                    _multiplierActive = false;
                    _multiplierPrior = 1f;
                    break;
                case PowerupType.Jetpack:
                    if (player != null) player.JetpackRemaining = 0f;
                    break;
                case PowerupType.RiftSurge:
                    break;
            }
        }

        /// <summary>Advance timers; expire any that hit zero and restore their effect.</summary>
        public void Tick(float dt)
        {
            if (_remaining.Count == 0) return;

            _expired.Clear();

            // Snapshot keys into the reusable buffer so we can mutate the dictionary
            // while iterating (no per-frame allocation).
            _keyBuffer.Clear();
            foreach (var key in _remaining.Keys)
                _keyBuffer.Add(key);

            // Decrement in place; mark any that hit zero as expired.
            for (int i = 0; i < _keyBuffer.Count; i++)
            {
                var key = _keyBuffer[i];
                float t = _remaining[key] - dt;
                if (t <= 0f) _expired.Add(key);
                else _remaining[key] = t;
            }

            // Expire and restore.
            for (int i = 0; i < _expired.Count; i++)
            {
                var type = _expired[i];
                _remaining.Remove(type);
                RestoreOnExpire(type);
                Game.Bus?.Publish(new PowerupExpiredEvent(type));
            }
        }
    }
}
