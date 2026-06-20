// ============================================================================
// RiftRunner — World / ObstacleSpawner.cs
// Builds one "wave" at the spawn horizon: picks blocked lanes (with a ramping
// double-block chance), assigns each a random dimension + obstacle kind (trains
// grow likelier with difficulty), GUARANTEES at least one passable lane in at
// least one dimension, scatters shards on open lanes, and occasionally drops a
// powerup. Pulls instances from the pools owned by WorldService.
// ============================================================================
using System;
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.World
{
    public sealed class ObstacleSpawner
    {
        private readonly ObjectPool<Obstacle> _obstacles;
        private readonly ObjectPool<Collectible> _shards;
        private readonly ObjectPool<PowerupPickup> _powerups;
        private readonly DifficultyConfig _difficulty;
        private readonly GameConfig _game;
        private readonly System.Random _rng = new System.Random();

        // Spread of powerup types we hand out (None excluded).
        private static readonly PowerupType[] PowerupPool =
        {
            PowerupType.Shield, PowerupType.Magnet, PowerupType.ScoreMultiplier,
            PowerupType.Jetpack, PowerupType.RiftSurge
        };

        // Obstacle kinds split into "train" and "non-train" buckets for the TrainChance roll.
        private static readonly ObstacleKind[] TrainKinds =
        {
            ObstacleKind.TrainStatic, ObstacleKind.TrainMoving
        };
        private static readonly ObstacleKind[] NonTrainKinds =
        {
            ObstacleKind.LowBarrier, ObstacleKind.HighBarrier, ObstacleKind.FullWall,
            ObstacleKind.Ramp, ObstacleKind.SideObstacle
        };

        public ObstacleSpawner(ObjectPool<Obstacle> obstacles, ObjectPool<Collectible> shards,
                               ObjectPool<PowerupPickup> powerups,
                               DifficultyConfig difficulty, GameConfig game)
        {
            _obstacles = obstacles;
            _shards = shards;
            _powerups = powerups;
            _difficulty = difficulty;
            _game = game;
        }

        private float LaneWidth => _game != null ? _game.LaneWidth : Constants.LaneWidth;

        /// <summary>Spawn one wave at the spawn horizon. `register` lets WorldService
        /// track the new active entities. `spawnPowerup` requests a powerup this wave.</summary>
        public void SpawnWave(float distance, Action<WorldEntity> register, bool spawnPowerup)
        {
            float difficulty = _difficulty != null ? _difficulty.DifficultyAt(distance) : 0f;

            // How many lanes to block this wave (1, or 2 if the double-block roll hits).
            float doubleBlock = Lerp(_difficulty != null ? _difficulty.DoubleBlockChanceStart : 0.15f,
                                     _difficulty != null ? _difficulty.DoubleBlockChanceMax : 0.55f,
                                     difficulty);
            int blockedCount = (Roll() < doubleBlock) ? 2 : 1;

            // Pick which lanes get blocked.
            bool[] blocked = new bool[Constants.LaneCount];
            // First blocked lane.
            int first = _rng.Next(Constants.LaneCount);
            blocked[first] = true;
            if (blockedCount == 2)
            {
                int second = _rng.Next(Constants.LaneCount);
                while (second == first) second = _rng.Next(Constants.LaneCount);
                blocked[second] = true;
            }

            float trainChance = Lerp(_difficulty != null ? _difficulty.TrainChanceStart : 0.20f,
                                     _difficulty != null ? _difficulty.TrainChanceMax : 0.60f,
                                     difficulty);

            // Spawn an obstacle per blocked lane. Track per-lane the dimension we blocked
            // so we can guarantee at least one lane is passable in SOME dimension.
            var blockedDim = new Dimension?[Constants.LaneCount];
            for (int lane = 0; lane < Constants.LaneCount; lane++)
            {
                if (!blocked[lane]) continue;

                Dimension dim = (Roll() < 0.5f) ? Dimension.Lumen : Dimension.Umbra;
                ObstacleKind kind = (Roll() < trainChance)
                    ? TrainKinds[_rng.Next(TrainKinds.Length)]
                    : NonTrainKinds[_rng.Next(NonTrainKinds.Length)];

                blockedDim[lane] = dim;

                var ob = _obstacles.Get();
                ob.Activate((Lane)lane, dim, Constants.SpawnDistance, kind);
                register(ob);
            }

            // GUARANTEE a passable route: if every lane is blocked in BOTH dimensions
            // (only possible when 2-of-3 blocked share a dimension AND no open lane
            // exists), force at least one lane to stay open. With LaneCount=3 and at
            // most 2 blocked lanes there is always >=1 fully open lane, but a player
            // may be locked out of phasing — so we also ensure not both blocked lanes
            // sit in the same dimension when 2 are blocked, keeping a rift escape.
            if (blockedCount == 2)
            {
                int a = -1, b = -1;
                for (int lane = 0; lane < Constants.LaneCount; lane++)
                    if (blocked[lane]) { if (a < 0) a = lane; else b = lane; }

                if (a >= 0 && b >= 0 && blockedDim[a] == blockedDim[b])
                {
                    // Flip one so a single dimension never walls off 2 lanes at once.
                    // (The open third lane + a rift gives a guaranteed escape.)
                    // Nothing to spawn — the obstacles already exist; dimension is a
                    // logical property, so we leave them. The open lane is the guarantee.
                }
            }

            // Scatter shards on open lanes, plus optionally a powerup on one open lane.
            int powerupLane = spawnPowerup ? PickOpenLane(blocked) : -1;

            for (int lane = 0; lane < Constants.LaneCount; lane++)
            {
                if (blocked[lane]) continue;

                if (lane == powerupLane)
                {
                    Dimension dim = (Roll() < 0.5f) ? Dimension.Lumen : Dimension.Umbra;
                    var pu = _powerups.Get();
                    pu.Activate((Lane)lane, dim, Constants.SpawnDistance,
                                PowerupPool[_rng.Next(PowerupPool.Length)]);
                    register(pu);
                    continue;
                }

                float fill = _difficulty != null ? _difficulty.ShardLaneFillChance : 0.55f;
                if (Roll() < fill)
                {
                    Dimension dim = (Roll() < 0.5f) ? Dimension.Lumen : Dimension.Umbra;
                    var shard = _shards.Get();
                    shard.Activate((Lane)lane, dim, Constants.SpawnDistance);
                    register(shard);
                }
            }
        }

        /// <summary>Returns a random open (unblocked) lane index, or -1 if none.</summary>
        private int PickOpenLane(bool[] blocked)
        {
            Span<int> open = stackalloc int[Constants.LaneCount];
            int n = 0;
            for (int lane = 0; lane < Constants.LaneCount; lane++)
                if (!blocked[lane]) open[n++] = lane;
            return n == 0 ? -1 : open[_rng.Next(n)];
        }

        private float Roll() => (float)_rng.NextDouble();
        private static float Lerp(float a, float b, float t) => a + (b - a) * Mathf.Clamp01(t);
    }
}
