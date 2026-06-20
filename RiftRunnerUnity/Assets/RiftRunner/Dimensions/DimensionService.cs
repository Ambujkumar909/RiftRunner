// ============================================================================
// RiftRunner — Dimensions / DimensionService.cs
// THE RIFT. Owns the active dimension + the charge meter. While the rift control
// is held (and we have charge and aren't locked out) the player phases to Umbra,
// draining energy; releasing — or running dry — snaps back to Lumen, regenerating.
// Plain C#, ticked first each frame by GameBootstrap (it gates collision).
// ============================================================================
using RiftRunner.Core;

namespace RiftRunner.Dimensions
{
    public sealed class DimensionService : IDimensionService
    {
        private readonly RiftConfig _config;

        // Lazily-resolved cross-module dependencies (never resolve in ctor — install order is unspecified).
        private IInputService _input;
        private ICharacterService _chars;

        private float _charge;          // backing field for Charge01 (0..ChargeMax)
        private float _lockoutTimer;    // seconds remaining in post-depletion lockout

        public Dimension Current { get; private set; }
        public float Charge01 => _charge;
        public bool Locked => _lockoutTimer > 0f;

        public DimensionService(RiftConfig config)
        {
            // Installer guarantees a non-null config (it substitutes a default if missing).
            _config = config != null ? config : ScriptableObjectDefault();
            // Start fully charged in the home dimension.
            Current = Dimension.Lumen;
            _charge = _config.ChargeMax;
            _lockoutTimer = 0f;
        }

        // Defensive fallback so the service is always usable even if handed null.
        private static RiftConfig ScriptableObjectDefault()
            => UnityEngine.ScriptableObject.CreateInstance<RiftConfig>();

        public void ResetDimension()
        {
            // Resolve the character service lazily; null-safe (neutral 0 bonus if absent).
            if (_chars == null) _chars = Game.Get<ICharacterService>();

            Current = Dimension.Lumen;
            // Some runners start with extra charge; clamp to a fair cap above the meter max.
            float startCharge = _config.ChargeMax + (_chars?.StartChargeBonus ?? 0f);
            float cap = _config.ChargeMax * 1.25f;
            if (startCharge > cap) startCharge = cap;
            _charge = startCharge;
            _lockoutTimer = 0f;
        }

        public void Tick(float dt)
        {
            // Resolve cross-module deps lazily on first use.
            if (_input == null) _input = Game.Get<IInputService>();
            if (_chars == null) _chars = Game.Get<ICharacterService>();

            // ---- decide target dimension ----------------------------------------
            bool wantPhase = _input != null
                             && _input.RiftHeld
                             && !Locked
                             && _charge > _config.MinChargeToPhase;

            Dimension target = wantPhase ? Dimension.Umbra : Dimension.Lumen;

            if (target != Current)
            {
                Current = target;
                Game.Bus?.Publish(new DimensionChangedEvent(Current));
            }

            // ---- charge dynamics --------------------------------------------------
            if (Current == Dimension.Umbra)
            {
                _charge -= _config.DrainPerSecond * dt;
                if (_charge <= 0f)
                {
                    // Ran dry: clamp, force home, start lockout, announce.
                    _charge = 0f;
                    Current = Dimension.Lumen;
                    // Some runners shorten the post-depletion lockout (never below 0).
                    _lockoutTimer = UnityEngine.Mathf.Max(0f, _config.LockoutSeconds - (_chars?.LockoutDelta ?? 0f));
                    Game.Bus?.Publish(new DimensionChangedEvent(Dimension.Lumen));
                    Game.Bus?.Publish(new RiftDepletedEvent());
                }
            }
            else // Lumen
            {
                // Some runners regenerate rift energy faster (neutral 1.0 multiplier otherwise).
                _charge += _config.RegenPerSecond * (_chars?.RegenMultiplier ?? 1f) * dt;
                if (_charge > _config.ChargeMax) _charge = _config.ChargeMax;
            }

            // ---- lockout countdown ------------------------------------------------
            if (_lockoutTimer > 0f)
            {
                _lockoutTimer -= dt;
                if (_lockoutTimer < 0f) _lockoutTimer = 0f;
            }
        }
    }
}
