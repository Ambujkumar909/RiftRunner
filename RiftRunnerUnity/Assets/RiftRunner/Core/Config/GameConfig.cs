// ============================================================================
// RiftRunner — Core / Config / GameConfig.cs
// Tunable movement/world values. Create one asset: Assets > Create > RiftRunner.
// ============================================================================
using UnityEngine;

namespace RiftRunner.Core
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "RiftRunner/Game Config", order = 0)]
    public class GameConfig : ScriptableObject
    {
        [Header("Lanes")]
        public float LaneWidth = Constants.LaneWidth;
        [Tooltip("Lateral lerp speed when switching lanes.")]
        public float LaneChangeSpeed = 14f;

        [Header("Forward motion")]
        public float BaseForwardSpeed = 12f;
        public float SpeedRampPerSecond = 0.35f;
        public float MaxForwardSpeed = 42f;

        [Header("Jump / slide")]
        public float JumpHeight = 2.2f;
        public float JumpDuration = 0.7f;
        public float SlideDuration = 0.6f;
        public float Gravity = 34f;

        [Header("Scoring")]
        public float DistanceScorePerMetre = 1.0f;
        public int ShardBaseValue = 10;
        [Tooltip("multiplier = 1 + min(combo, cap) * step")]
        public float ComboStep = 0.08f;
        public int ComboCap = 60;
        public float ComboWindowSeconds = 2.4f;
    }
}
