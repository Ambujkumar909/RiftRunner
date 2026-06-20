// ============================================================================
// RiftRunner — World / WorldService.cs
// The track engine. Ramps forward speed, streams the world toward the player by
// moving every active entity along -Z, fires logical collisions when an entity
// crosses the player plane, culls past the despawn line, and drives spawn cadence
// off a difficulty-lerped interval. Owns + ticks the PowerupSystem. Implements
// IWorldService; ticked by GameBootstrap in the deterministic per-frame order.
// ============================================================================
using System.Collections.Generic;
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.World
{
    public sealed class WorldService : MonoBehaviour, IWorldService
    {
        [Header("Prefabs (assign in Inspector)")]
        [SerializeField] private Obstacle obstaclePrefab;
        [SerializeField] private Collectible shardPrefab;
        [SerializeField] private PowerupPickup powerupPrefab;
        [Tooltip("Parent transform for all pooled/spawned entities. Defaults to this transform.")]
        [SerializeField] private Transform container;

        public float Speed { get; private set; }
        public float Distance { get; private set; }

        // Configs (resolved from registry — safe to read on first use).
        private GameConfig _game;
        private DifficultyConfig _difficulty;

        // Pools + spawner.
        private ObjectPool<Obstacle> _obstaclePool;
        private ObjectPool<Collectible> _shardPool;
        private ObjectPool<PowerupPickup> _powerupPool;
        private ObstacleSpawner _spawner;

        // Active entities currently on the track.
        private readonly List<WorldEntity> _active = new List<WorldEntity>();
        private readonly List<WorldEntity> _toRemove = new List<WorldEntity>();

        private PowerupSystem _powerups;
        private IPlayerService _player; // resolved lazily

        // Cadence / timing state.
        private float _runTime;
        private float _spawnTimer;
        private float _powerupTimer;
        private bool _initialized;

        private IPlayerService Player => _player ??= Game.Get<IPlayerService>();

        // ---- Unity lifecycle -----------------------------------------------------

        private void Awake()
        {
            if (container == null) container = transform;
            EnsureInitialized();
        }

        private void OnEnable()
        {
            // React to dimension flips so ghost visuals update on every active entity.
            Game.Bus?.Subscribe<DimensionChangedEvent>(OnDimensionChanged);
            PowerupPickup.Collected += OnPowerupCollected;
        }

        private void OnDisable()
        {
            Game.Bus?.Unsubscribe<DimensionChangedEvent>(OnDimensionChanged);
            PowerupPickup.Collected -= OnPowerupCollected;
        }

        private void OnDestroy()
        {
            // PowerupSystem subscribes to CrashedEvent in its ctor; dispose so that
            // subscription can't linger across Editor scene/domain reloads.
            (_powerups as System.IDisposable)?.Dispose();
        }

        // ---- setup ---------------------------------------------------------------

        private void EnsureInitialized()
        {
            if (_initialized) return;

            _game = Game.Services?.Get<GameConfig>();
            _difficulty = Game.Services?.Get<DifficultyConfig>();

            _obstaclePool = new ObjectPool<Obstacle>(obstaclePrefab, container);
            _shardPool = new ObjectPool<Collectible>(shardPrefab, container);
            _powerupPool = new ObjectPool<PowerupPickup>(powerupPrefab, container);

            _spawner = new ObstacleSpawner(_obstaclePool, _shardPool, _powerupPool, _difficulty, _game);
            _powerups = new PowerupSystem();

            _initialized = true;
        }

        // ---- IWorldService -------------------------------------------------------

        public void ResetWorld()
        {
            EnsureInitialized();

            // Return all active entities to their pools.
            for (int i = 0; i < _active.Count; i++)
                ReturnToPool(_active[i]);
            _active.Clear();

            _powerups.Reset();

            Speed = _game != null ? _game.BaseForwardSpeed : 12f;
            Distance = 0f;
            _runTime = 0f;
            _spawnTimer = 0f;
            _powerupTimer = 0f;
        }

        public void Tick(float dt)
        {
            EnsureInitialized();
            if (dt <= 0f) return;

            _runTime += dt;

            // Ramp forward speed and clamp to the configured ceiling.
            float baseSpeed = _game != null ? _game.BaseForwardSpeed : 12f;
            float ramp = _game != null ? _game.SpeedRampPerSecond : 0.35f;
            float maxSpeed = _game != null ? _game.MaxForwardSpeed : 42f;
            Speed = Mathf.Min(baseSpeed + ramp * _runTime, maxSpeed);

            // Advance distance travelled this run.
            float delta = Speed * dt;
            Distance += delta;

            // Tick timed powerups.
            _powerups.Tick(dt);

            // Move every active entity toward the player along -Z; evaluate crossings.
            MoveAndResolve(delta);

            // Drive spawn cadence.
            DriveSpawning(dt);
        }

        // ---- world streaming -----------------------------------------------------

        private void MoveAndResolve(float delta)
        {
            var player = Player;
            _toRemove.Clear();

            for (int i = 0; i < _active.Count; i++)
            {
                var e = _active[i];
                if (e == null) { _toRemove.Add(e); continue; }

                float prevZ = e.transform.position.z;
                Vector3 p = e.transform.position;
                p.z -= delta;
                e.transform.position = p;

                // Fire the logical collision exactly once as z crosses the player plane.
                if (!e.Resolved && prevZ > 0f && p.z <= 0f)
                {
                    e.Resolved = true;
                    e.OnCrossPlayer(player);
                }

                // Cull behind the player, or once a pickup/shard has deactivated itself.
                if (!e.gameObject.activeSelf || p.z < -Constants.DespawnBehind)
                    _toRemove.Add(e);
            }

            // Despawn pass.
            for (int i = 0; i < _toRemove.Count; i++)
            {
                var e = _toRemove[i];
                _active.Remove(e);
                ReturnToPool(e);
            }
        }

        private void DriveSpawning(float dt)
        {
            // Spawn interval shrinks from start->min as difficulty ramps with distance.
            float difficulty = _difficulty != null ? _difficulty.DifficultyAt(Distance) : 0f;
            float start = _difficulty != null ? _difficulty.SpawnIntervalStart : 1.25f;
            float min = _difficulty != null ? _difficulty.SpawnIntervalMin : 0.45f;
            float interval = Mathf.Lerp(start, min, difficulty);

            _spawnTimer += dt;
            _powerupTimer += dt;

            if (_spawnTimer >= interval)
            {
                _spawnTimer -= interval;

                // Powerup cadence: drop one when the configured interval has elapsed.
                float puInterval = _difficulty != null ? _difficulty.PowerupIntervalSeconds : 22f;
                bool spawnPowerup = _powerupTimer >= puInterval;
                if (spawnPowerup) _powerupTimer = 0f;

                _spawner.SpawnWave(Distance, RegisterEntity, spawnPowerup);
            }
        }

        private void RegisterEntity(WorldEntity e)
        {
            if (e == null) return;
            _active.Add(e);
        }

        private void ReturnToPool(WorldEntity e)
        {
            if (e == null) return;
            switch (e)
            {
                case Obstacle o: _obstaclePool.Return(o); break;
                case Collectible c: _shardPool.Return(c); break;
                case PowerupPickup p: _powerupPool.Return(p); break;
                default: e.gameObject.SetActive(false); break;
            }
        }

        // ---- event handlers ------------------------------------------------------

        private void OnDimensionChanged(DimensionChangedEvent e)
        {
            // Refresh ghost visuals on everything currently on the track.
            for (int i = 0; i < _active.Count; i++)
                _active[i]?.OnDimensionChanged(e.To);
        }

        private void OnPowerupCollected(PowerupType type) => _powerups.Grant(type);
    }
}
