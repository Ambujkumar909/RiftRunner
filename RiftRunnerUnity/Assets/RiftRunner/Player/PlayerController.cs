// ============================================================================
// RiftRunner — Player / PlayerController.cs
// The runner. Sits at a FIXED z (the world scrolls toward it); we only animate
// X (lane) and Y (jump / slide / jetpack). Logical movement only — no physics.
// Bootstrap ticks this (as IPlayerService) every frame while Playing.
// ============================================================================
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Player
{
    public sealed class PlayerController : MonoBehaviour, IPlayerService
    {
        [Header("Optional visuals")]
        [Tooltip("Optional child collider lowered/scaled while sliding. Not required.")]
        [SerializeField] private Transform slideColliderRoot;

        // --- Lazily resolved deps ----------------------------------------------
        private IInputService _input;
        private GameConfig _config;

        // --- Movement state -----------------------------------------------------
        private int _lane = 1;            // 0..2, starts Center
        private float _baseY;             // ground Y captured on first use
        private bool _baseYCaptured;

        // Jump arc (gravity integration).
        private bool _jumping;
        private float _verticalVelocity;
        private float _jumpY;             // current height above ground from the jump arc

        // Slide.
        private bool _sliding;
        private float _slideTimer;
        private Vector3 _slideColliderBaseScale = Vector3.one;
        private bool _slideColliderCaptured;

        // --- IPlayerService -----------------------------------------------------
        public Lane CurrentLane => (Lane)_lane;
        public bool IsAirborne { get; private set; }
        public bool IsSliding => _sliding;
        public Vector3 WorldPosition => transform.position;

        public bool ShieldActive { get; set; }
        public bool MagnetActive { get; set; }
        public float JetpackRemaining { get; set; }

        // ------------------------------------------------------------------------
        public void ResetPlayer()
        {
            EnsureConfig();
            CaptureBaseY();

            _lane = 1;
            _jumping = false;
            _verticalVelocity = 0f;
            _jumpY = 0f;
            _sliding = false;
            _slideTimer = 0f;
            IsAirborne = false;
            ShieldActive = false;
            MagnetActive = false;
            JetpackRemaining = 0f;

            RestoreSlideCollider();

            var p = transform.position;
            p.x = LaneTargetX(_lane);
            p.y = _baseY;
            transform.position = p;
        }

        // ------------------------------------------------------------------------
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            EnsureConfig();
            CaptureBaseY();

            // Resolve input lazily on first use (never in Awake/Install — order is unspecified).
            if (_input == null) _input = Game.Get<IInputService>();

            ConsumeInput();
            UpdateLateral(dt);
            UpdateVertical(dt);
            UpdateSlide(dt);
        }

        // ------------------------------------------------------------------------
        private void ConsumeInput()
        {
            if (_input == null) return;

            SwipeDirection dir;
            while ((dir = _input.ConsumeSwipe()) != SwipeDirection.None)
            {
                switch (dir)
                {
                    case SwipeDirection.Left:  ChangeLane(-1); break;
                    case SwipeDirection.Right: ChangeLane(+1); break;
                    case SwipeDirection.Up:    StartJump();    break;
                    case SwipeDirection.Down:  StartSlide();   break;
                }
            }
        }

        private void ChangeLane(int delta)
        {
            int next = Mathf.Clamp(_lane + delta, 0, 2);
            if (next == _lane) return;
            _lane = next;
            Game.Bus?.Publish(new LaneChangedEvent((Lane)_lane));
        }

        private void StartJump()
        {
            // Can't start a fresh jump while already airborne from a jump.
            if (_jumping || JetpackRemaining > 0f) return;

            // A slide is cancelled by jumping.
            if (_sliding) EndSlide();

            _jumping = true;
            // Initial velocity from config: choose the larger of "reach JumpHeight under gravity"
            // and "stay up for JumpDuration", so both tuning knobs are honored sensibly.
            float vFromHeight = Mathf.Sqrt(2f * _config.Gravity * Mathf.Max(0.01f, _config.JumpHeight));
            float vFromDuration = 0.5f * _config.Gravity * Mathf.Max(0.01f, _config.JumpDuration);
            _verticalVelocity = Mathf.Max(vFromHeight, vFromDuration);
            _jumpY = 0f;
            Game.Bus?.Publish(new JumpedEvent());
        }

        private void StartSlide()
        {
            if (JetpackRemaining > 0f) return;     // flying — slide is meaningless
            if (_sliding) { _slideTimer = _config.SlideDuration; return; }

            _sliding = true;
            _slideTimer = _config.SlideDuration;
            ApplySlideCollider();
            Game.Bus?.Publish(new SlidEvent());
        }

        private void EndSlide()
        {
            _sliding = false;
            _slideTimer = 0f;
            RestoreSlideCollider();
        }

        // ------------------------------------------------------------------------
        private void UpdateLateral(float dt)
        {
            var p = transform.position;
            p.x = Mathf.MoveTowards(p.x, LaneTargetX(_lane), _config.LaneChangeSpeed * dt);
            transform.position = p;
        }

        private void UpdateVertical(float dt)
        {
            if (JetpackRemaining > 0f)
            {
                // Auto-fly: drain the jetpack and hold the player elevated.
                JetpackRemaining = Mathf.Max(0f, JetpackRemaining - dt);
                _jumping = false;
                _verticalVelocity = 0f;
                _jumpY = _config.JumpHeight;       // hold at jump apex while flying
                IsAirborne = true;
            }
            else if (_jumping)
            {
                // Single gravity integration pass for the jump arc.
                _verticalVelocity -= _config.Gravity * dt;
                _jumpY += _verticalVelocity * dt;
                if (_jumpY <= 0f)
                {
                    _jumpY = 0f;
                    _verticalVelocity = 0f;
                    _jumping = false;
                }
                IsAirborne = true;
            }
            else
            {
                _jumpY = 0f;
                IsAirborne = false;
            }

            var p = transform.position;
            p.y = _baseY + _jumpY;
            transform.position = p;
        }

        private void UpdateSlide(float dt)
        {
            if (!_sliding) return;
            _slideTimer -= dt;
            if (_slideTimer <= 0f) EndSlide();
        }

        // ------------------------------------------------------------------------
        private float LaneTargetX(int lane) => (lane - 1) * _config.LaneWidth;

        private void CaptureBaseY()
        {
            if (_baseYCaptured) return;
            _baseY = transform.position.y;
            _baseYCaptured = true;
        }

        private void EnsureConfig()
        {
            if (_config != null) return;
            _config = Game.Get<GameConfig>();
            if (_config == null)
            {
                // Fallback so the controller is robust even if no asset is registered.
                _config = ScriptableObject.CreateInstance<GameConfig>();
                Debug.LogWarning("[PlayerController] No GameConfig registered; using runtime defaults.");
            }
        }

        // Optional cosmetic: shrink/lower a child collider while sliding. Never required.
        private void ApplySlideCollider()
        {
            if (slideColliderRoot == null) return;
            if (!_slideColliderCaptured)
            {
                _slideColliderBaseScale = slideColliderRoot.localScale;
                _slideColliderCaptured = true;
            }
            var s = _slideColliderBaseScale;
            slideColliderRoot.localScale = new Vector3(s.x, s.y * 0.5f, s.z);
        }

        private void RestoreSlideCollider()
        {
            if (slideColliderRoot == null || !_slideColliderCaptured) return;
            slideColliderRoot.localScale = _slideColliderBaseScale;
        }
    }
}
