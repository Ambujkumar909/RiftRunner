// ============================================================================
// RiftRunner — Player / InputService.cs
// Engine-agnostic input facade (plain C#). Bootstrap ticks this every frame
// (even in menus). Reads keyboard, touch and mouse and normalizes everything
// into buffered SwipeDirections, a held "rift" flag, and a one-shot confirm.
// ============================================================================
using System.Collections.Generic;
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Player
{
    public sealed class InputService : IInputService
    {
        // --- Tuning -------------------------------------------------------------
        private const float SwipeThreshold = 50f;     // px a touch/drag must travel to count as a swipe
        private const float TapMaxDistance = 24f;      // px below which a touch/drag is treated as a tap
        private const float HoldDelay = 0.18f;         // seconds a stationary touch must persist to count as a rift-hold

        // --- Buffered output ----------------------------------------------------
        private readonly Queue<SwipeDirection> _swipes = new Queue<SwipeDirection>();
        private bool _pendingConfirm;
        private bool _riftHeld;

        // --- Touch tracking -----------------------------------------------------
        private bool _touchActive;
        private int _touchFingerId = -1;
        private Vector2 _touchStart;
        private float _touchStartTime;
        private bool _touchSwipeFired;   // a swipe was already emitted for this gesture
        private bool _touchHoldFired;     // the hold flag has been latched for this gesture

        // --- Mouse tracking (editor testing) ------------------------------------
        private bool _mouseDown;
        private Vector2 _mouseStart;
        private float _mouseStartTime;
        private bool _mouseSwipeFired;
        private bool _mouseHoldFired;

        public bool RiftHeld => _riftHeld;

        public SwipeDirection ConsumeSwipe()
            => _swipes.Count > 0 ? _swipes.Dequeue() : SwipeDirection.None;

        public bool ConsumeConfirm()
        {
            if (!_pendingConfirm) return false;
            _pendingConfirm = false;
            return true;
        }

        public void Tick(float dt)
        {
            // RiftHeld is recomputed each frame from live held state (keyboard + touch + mouse).
            _riftHeld = false;

            ReadKeyboard();
            ReadTouch();
            ReadMouse();
        }

        // ------------------------------------------------------------------------
        private void ReadKeyboard()
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Enqueue(SwipeDirection.Left);
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Enqueue(SwipeDirection.Right);
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Enqueue(SwipeDirection.Up);
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Enqueue(SwipeDirection.Down);

            if (Input.GetKey(KeyCode.Space)) _riftHeld = true;

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                _pendingConfirm = true;
        }

        // ------------------------------------------------------------------------
        private void ReadTouch()
        {
            if (Input.touchCount == 0)
            {
                _touchActive = false;
                _touchFingerId = -1;
                return;
            }

            // Robust to multitouch: lock onto and follow the first touch only.
            Touch touch = default;
            bool found = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.touches[i];
                if (!_touchActive)
                {
                    // Not yet tracking — adopt the first Began touch.
                    if (t.phase == TouchPhase.Began) { touch = t; found = true; break; }
                }
                else if (t.fingerId == _touchFingerId)
                {
                    touch = t; found = true; break;
                }
            }
            if (!found) return;

            switch (touch.phase)
            {
                case TouchPhase.Began:
                    BeginGesture(touch.position, touch.fingerId);
                    break;

                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    UpdateTouchGesture(touch.position);
                    break;

                case TouchPhase.Ended:
                    EndGesture(touch.position);
                    _touchActive = false;
                    _touchFingerId = -1;
                    break;

                case TouchPhase.Canceled:
                    _touchActive = false;
                    _touchFingerId = -1;
                    break;
            }
        }

        private void BeginGesture(Vector2 pos, int fingerId)
        {
            _touchActive = true;
            _touchFingerId = fingerId;
            _touchStart = pos;
            _touchStartTime = Time.unscaledTime;
            _touchSwipeFired = false;
            _touchHoldFired = false;
        }

        private void UpdateTouchGesture(Vector2 pos)
        {
            if (!_touchActive) return;
            Vector2 delta = pos - _touchStart;

            // Once it travels past the threshold, fire a directional swipe (once).
            if (!_touchSwipeFired && delta.magnitude >= SwipeThreshold)
            {
                Enqueue(Classify(delta));
                _touchSwipeFired = true;
                return;
            }

            // A stationary finger held beyond the delay (and not a swipe) holds the rift.
            if (!_touchSwipeFired && delta.magnitude < TapMaxDistance &&
                (Time.unscaledTime - _touchStartTime) >= HoldDelay)
            {
                _touchHoldFired = true;
            }

            if (_touchHoldFired) _riftHeld = true;
        }

        private void EndGesture(Vector2 pos)
        {
            if (!_touchActive) return;
            Vector2 delta = pos - _touchStart;

            if (!_touchSwipeFired && delta.magnitude >= SwipeThreshold)
            {
                Enqueue(Classify(delta));
            }
            else if (!_touchSwipeFired && !_touchHoldFired && delta.magnitude < TapMaxDistance)
            {
                // Near-stationary short tap → confirm.
                _pendingConfirm = true;
            }
        }

        // ------------------------------------------------------------------------
        private void ReadMouse()
        {
            if (Input.GetMouseButtonDown(0))
            {
                _mouseDown = true;
                _mouseStart = Input.mousePosition;
                _mouseStartTime = Time.unscaledTime;
                _mouseSwipeFired = false;
                _mouseHoldFired = false;
            }
            else if (_mouseDown && Input.GetMouseButton(0))
            {
                Vector2 delta = (Vector2)Input.mousePosition - _mouseStart;

                if (!_mouseSwipeFired && delta.magnitude >= SwipeThreshold)
                {
                    Enqueue(Classify(delta));
                    _mouseSwipeFired = true;
                }
                else if (!_mouseSwipeFired && delta.magnitude < TapMaxDistance &&
                         (Time.unscaledTime - _mouseStartTime) >= HoldDelay)
                {
                    _mouseHoldFired = true;
                }

                if (_mouseHoldFired) _riftHeld = true;
            }
            else if (_mouseDown && Input.GetMouseButtonUp(0))
            {
                _mouseDown = false;
                Vector2 delta = (Vector2)Input.mousePosition - _mouseStart;

                if (!_mouseSwipeFired && delta.magnitude >= SwipeThreshold)
                    Enqueue(Classify(delta));
                else if (!_mouseSwipeFired && !_mouseHoldFired && delta.magnitude < TapMaxDistance)
                    _pendingConfirm = true;
            }
        }

        // ------------------------------------------------------------------------
        // Classify a 2D delta into a swipe by its dominant axis.
        private static SwipeDirection Classify(Vector2 delta)
        {
            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                return delta.x >= 0f ? SwipeDirection.Right : SwipeDirection.Left;
            return delta.y >= 0f ? SwipeDirection.Up : SwipeDirection.Down;
        }

        // Keep the buffer small so stale inputs never pile up.
        private void Enqueue(SwipeDirection dir)
        {
            if (dir == SwipeDirection.None) return;
            if (_swipes.Count >= 4) _swipes.Dequeue();
            _swipes.Enqueue(dir);
        }
    }
}
