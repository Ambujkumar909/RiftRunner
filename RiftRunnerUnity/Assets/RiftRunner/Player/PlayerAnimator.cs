// ============================================================================
// RiftRunner — Player / PlayerAnimator.cs
// A pure VIEW component. It drives a Unity Animator entirely from the event bus
// and from read-only service queries. It NEVER mutates gameplay state, never
// publishes events, and is fully null-safe: if no Animator is assigned (or the
// services aren't ready yet) every call is a silent no-op.
//
// The Animator parameter names below ARE the AnimatorController contract; the
// matching controller layout is documented in ANIMATIONS.md. One shared Humanoid
// avatar + this one controller is reused by all 14 runners.
// ============================================================================
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Player
{
    public sealed class PlayerAnimator : MonoBehaviour
    {
        [Header("Wiring")]
        [Tooltip("Animator driven by this view. If null, every call is a silent no-op.")]
        [SerializeField] private Animator animator;

        [Header("Tuning")]
        [Tooltip("Damp time (s) used when writing the Speed float, for smooth blend-tree transitions.")]
        [SerializeField] private float speedDampTime = 0.12f;

        [Tooltip("Damp time (s) used when writing the Charge float.")]
        [SerializeField] private float chargeDampTime = 0.05f;

        [Tooltip("If true, Speed is normalized to maxSpeedForBlend; otherwise the raw m/s is written.")]
        [SerializeField] private bool normalizeSpeed = true;

        [Tooltip("World speed (m/s) that maps to Speed = 1 when normalizeSpeed is on.")]
        [SerializeField] private float maxSpeedForBlend = 30f;

        [Tooltip("Also fire a flip trigger (Celebrate reused as a phase-flip flourish) on dimension change.")]
        [SerializeField] private bool flipOnDimensionChange = false;

        // --- Cached parameter hashes -------------------------------------------
        // Floats
        private static readonly int PSpeed  = Animator.StringToHash("Speed");
        private static readonly int PCharge = Animator.StringToHash("Charge");
        // Bools
        private static readonly int PGrounded = Animator.StringToHash("Grounded");
        private static readonly int PSliding  = Animator.StringToHash("Sliding");
        private static readonly int PPhased   = Animator.StringToHash("Phased");
        private static readonly int PJetpack  = Animator.StringToHash("Jetpack");
        private static readonly int PShield   = Animator.StringToHash("Shield");
        private static readonly int PMagnet   = Animator.StringToHash("Magnet");
        private static readonly int PDead     = Animator.StringToHash("Dead");
        // Triggers
        private static readonly int TJump      = Animator.StringToHash("Jump");
        private static readonly int TLand      = Animator.StringToHash("Land");
        private static readonly int TDodgeLeft  = Animator.StringToHash("DodgeLeft");
        private static readonly int TDodgeRight = Animator.StringToHash("DodgeRight");
        private static readonly int TStumble   = Animator.StringToHash("Stumble");
        private static readonly int TCrash     = Animator.StringToHash("Crash");
        private static readonly int TCelebrate = Animator.StringToHash("Celebrate");
        private static readonly int TRunStart  = Animator.StringToHash("RunStart");

        // --- Lazily resolved (read-only) services ------------------------------
        private IPlayerService _player;
        private IWorldService _world;
        private IDimensionService _dimension;

        // --- Local view state ---------------------------------------------------
        private Lane _lastLane = Lane.Center;
        private bool _lastAirborne;       // to detect landing for the Land trigger
        private bool _airborneInit;

        // ========================================================================
        // Subscription lifecycle. Named handlers so Unsubscribe matches exactly.
        // ========================================================================
        private void OnEnable()
        {
            var bus = Game.Bus;
            if (bus == null) return;

            bus.Subscribe<RunStartedEvent>(OnRunStarted);
            bus.Subscribe<JumpedEvent>(OnJumped);
            bus.Subscribe<SlidEvent>(OnSlid);
            bus.Subscribe<LaneChangedEvent>(OnLaneChanged);
            bus.Subscribe<DimensionChangedEvent>(OnDimensionChanged);
            bus.Subscribe<PowerupGrantedEvent>(OnPowerupGranted);
            bus.Subscribe<PowerupExpiredEvent>(OnPowerupExpired);
            bus.Subscribe<CrashedEvent>(OnCrashed);
            bus.Subscribe<GameOverEvent>(OnGameOver);
        }

        private void OnDisable()
        {
            var bus = Game.Bus;
            if (bus == null) return;

            bus.Unsubscribe<RunStartedEvent>(OnRunStarted);
            bus.Unsubscribe<JumpedEvent>(OnJumped);
            bus.Unsubscribe<SlidEvent>(OnSlid);
            bus.Unsubscribe<LaneChangedEvent>(OnLaneChanged);
            bus.Unsubscribe<DimensionChangedEvent>(OnDimensionChanged);
            bus.Unsubscribe<PowerupGrantedEvent>(OnPowerupGranted);
            bus.Unsubscribe<PowerupExpiredEvent>(OnPowerupExpired);
            bus.Unsubscribe<CrashedEvent>(OnCrashed);
            bus.Unsubscribe<GameOverEvent>(OnGameOver);
        }

        // ========================================================================
        // Event handlers (one-shots & discrete state flips).
        // ========================================================================
        private void OnRunStarted(RunStartedEvent _)
        {
            if (animator == null) return;
            // Fresh run: clear the death pose and play the run-start flourish.
            animator.SetBool(PDead, false);
            animator.SetBool(PSliding, false);
            animator.SetBool(PPhased, false);
            animator.SetBool(PJetpack, false);
            animator.SetBool(PShield, false);
            animator.SetBool(PMagnet, false);
            animator.ResetTrigger(TCrash);
            animator.ResetTrigger(TStumble);
            animator.SetTrigger(TRunStart);

            _lastLane = Lane.Center;
            _lastAirborne = false;
            _airborneInit = false;
        }

        private void OnJumped(JumpedEvent _)
        {
            if (animator == null) return;
            animator.SetTrigger(TJump);
        }

        private void OnSlid(SlidEvent _)
        {
            // The persistent Sliding bool is driven from IPlayerService.IsSliding each
            // Update (preferred). We still nudge it true immediately on the event so the
            // slide pose engages on the exact frame the swipe lands.
            if (animator == null) return;
            animator.SetBool(PSliding, true);
        }

        private void OnLaneChanged(LaneChangedEvent e)
        {
            if (animator == null) return;
            // Compare to the last lane to know which way we strafed.
            if (e.Lane < _lastLane)      animator.SetTrigger(TDodgeLeft);
            else if (e.Lane > _lastLane) animator.SetTrigger(TDodgeRight);
            _lastLane = e.Lane;
        }

        private void OnDimensionChanged(DimensionChangedEvent e)
        {
            if (animator == null) return;
            bool phased = e.To == Dimension.Umbra;
            animator.SetBool(PPhased, phased);
            if (flipOnDimensionChange) animator.SetTrigger(TCelebrate);
        }

        private void OnPowerupGranted(PowerupGrantedEvent e)
        {
            if (animator == null) return;
            SetPowerupBool(e.Type, true);
        }

        private void OnPowerupExpired(PowerupExpiredEvent e)
        {
            if (animator == null) return;
            SetPowerupBool(e.Type, false);
        }

        private void SetPowerupBool(PowerupType type, bool on)
        {
            switch (type)
            {
                case PowerupType.Jetpack: animator.SetBool(PJetpack, on); break;
                case PowerupType.Shield:  animator.SetBool(PShield, on);  break;
                case PowerupType.Magnet:  animator.SetBool(PMagnet, on);  break;
                // ScoreMultiplier, RiftSurge, None: VFX-only, no body pose change.
                default: break;
            }
        }

        private void OnCrashed(CrashedEvent e)
        {
            if (animator == null) return;
            if (e.Absorbed)
            {
                // A shield ate the hit — play it as a near-miss stumble, keep running.
                animator.SetTrigger(TStumble);
            }
            else
            {
                // Fatal hit — crash pose and lock into the death state.
                animator.SetTrigger(TCrash);
                animator.SetBool(PDead, true);
            }
        }

        private void OnGameOver(GameOverEvent _)
        {
            if (animator == null) return;
            animator.SetBool(PDead, true);
        }

        // ========================================================================
        // Per-frame continuous parameters. Lazily resolves services; all null-safe.
        // ========================================================================
        private void Update()
        {
            if (animator == null) return;

            if (_player == null)    _player = Game.Get<IPlayerService>();
            if (_world == null)     _world = Game.Get<IWorldService>();
            if (_dimension == null) _dimension = Game.Get<IDimensionService>();

            // Speed → locomotion blend tree.
            if (_world != null)
            {
                float speed = _world.Speed;
                if (normalizeSpeed && maxSpeedForBlend > 0.0001f)
                    speed = Mathf.Clamp01(speed / maxSpeedForBlend);
                animator.SetFloat(PSpeed, speed, speedDampTime, Time.deltaTime);
            }

            // Charge → rift meter pose blend / VFX hook.
            if (_dimension != null)
                animator.SetFloat(PCharge, _dimension.Charge01, chargeDampTime, Time.deltaTime);

            // Grounded + Sliding driven directly from the player service every frame.
            if (_player != null)
            {
                bool airborne = _player.IsAirborne;
                animator.SetBool(PGrounded, !airborne);
                animator.SetBool(PSliding, _player.IsSliding);

                // Detect the air→ground transition to fire the Land one-shot.
                if (_airborneInit && _lastAirborne && !airborne)
                    animator.SetTrigger(TLand);
                _lastAirborne = airborne;
                _airborneInit = true;
            }
        }
    }
}
