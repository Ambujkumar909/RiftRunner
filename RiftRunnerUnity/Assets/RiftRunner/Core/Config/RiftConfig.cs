// ============================================================================
// RiftRunner — Core / Config / RiftConfig.cs
// The Rift mechanic tuning — the most important feel knobs in the game.
// ============================================================================
using UnityEngine;

namespace RiftRunner.Core
{
    [CreateAssetMenu(fileName = "RiftConfig", menuName = "RiftRunner/Rift Config", order = 1)]
    public class RiftConfig : ScriptableObject
    {
        [Tooltip("Max rift energy (normalized).")]
        public float ChargeMax = 1f;
        [Tooltip("Energy drained per second while phased to Umbra.")]
        public float DrainPerSecond = 0.55f;
        [Tooltip("Energy regenerated per second while in Lumen.")]
        public float RegenPerSecond = 0.38f;
        [Tooltip("Lockout after fully draining (forced back to Lumen).")]
        public float LockoutSeconds = 0.7f;
        [Tooltip("Minimum energy required to begin phasing.")]
        public float MinChargeToPhase = 0.05f;
    }
}
