// ============================================================================
// RiftRunner — Core / Config / DifficultyConfig.cs
// Drives the pace ramp: how fast spawns come and how mean the patterns get.
// ============================================================================
using UnityEngine;

namespace RiftRunner.Core
{
    [CreateAssetMenu(fileName = "DifficultyConfig", menuName = "RiftRunner/Difficulty Config", order = 2)]
    public class DifficultyConfig : ScriptableObject
    {
        [Tooltip("Distance (m) at which difficulty reaches its maximum.")]
        public float DistanceToMaxDifficulty = 4000f;

        [Header("Spawn cadence (seconds between waves)")]
        public float SpawnIntervalStart = 1.25f;
        public float SpawnIntervalMin = 0.45f;

        [Header("Pattern difficulty (0..1 lerped by distance)")]
        [Range(0f, 1f)] public float TrainChanceStart = 0.20f;
        [Range(0f, 1f)] public float TrainChanceMax = 0.60f;
        [Tooltip("Chance a wave blocks two lanes at once, forcing a rift or a fast lane read.")]
        [Range(0f, 1f)] public float DoubleBlockChanceStart = 0.15f;
        [Range(0f, 1f)] public float DoubleBlockChanceMax = 0.55f;

        [Header("Collectibles / powerups")]
        [Range(0f, 1f)] public float ShardLaneFillChance = 0.55f;
        public float PowerupIntervalSeconds = 22f;

        /// <summary>0..1 difficulty given distance travelled.</summary>
        public float DifficultyAt(float distance)
            => Mathf.Clamp01(distance / Mathf.Max(1f, DistanceToMaxDifficulty));
    }
}
