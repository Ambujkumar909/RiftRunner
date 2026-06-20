// ============================================================================
// RiftRunner — Core / Constants.cs
// Compile-time constants shared across modules. Tunable runtime values live in
// the ScriptableObject configs (GameConfig / RiftConfig / DifficultyConfig).
// ============================================================================
namespace RiftRunner.Core
{
    public static class Constants
    {
        public const int LaneCount = 3;

        // World layout (metres). The track runs along +Z; lanes spread along X.
        public const float LaneWidth = 2.6f;
        public const float SpawnDistance = 120f;   // how far ahead obstacles appear
        public const float DespawnBehind = 12f;     // cull distance behind the player

        // Save
        public const string SaveFileName = "riftrunner_save.json";
        public const string PlayerPrefsKey = "RIFTRUNNER_SAVE";

        // Economy
        public const int DefaultCratePrice = 150;
        public const float DuplicateRefundRatio = 0.30f;

        // Layers / tags (string contracts the prefabs must honor)
        public const string TagPlayer = "Player";
        public const string TagObstacle = "Obstacle";
        public const string TagShard = "Shard";
        public const string TagPickup = "Pickup";

        // Audio sfx ids (string contract between gameplay and IAudioService)
        public const string SfxRift = "rift";
        public const string SfxShard = "shard";
        public const string SfxDodge = "dodge";
        public const string SfxJump = "jump";
        public const string SfxSlide = "slide";
        public const string SfxCrash = "crash";
        public const string SfxCrate = "crate";
    }
}
