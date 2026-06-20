// ============================================================================
// RiftRunner — Core / GameBootstrap.cs
// THE COMPOSITION ROOT. One instance in the scene. It:
//   1. (Awake, order -1000) builds the EventBus + ServiceRegistry + state machine,
//      registers the config assets, and exposes the static `Game` facade.
//   2. Module installers (order -100) then register their services by interface.
//   3. (Start) resolves the systems it ticks and enters the Menu state.
//   4. (Update) ticks systems in a fixed, deterministic order while Playing.
//
// Bootstrap depends on NOTHING concrete from other modules — only Core interfaces.
// UI calls StartRun(); a non-absorbed CrashedEvent ends the run.
// ============================================================================
using UnityEngine;

namespace RiftRunner.Core
{
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        [Header("Config assets (assign in the Inspector)")]
        [SerializeField] private GameConfig gameConfig;
        [SerializeField] private RiftConfig riftConfig;
        [SerializeField] private DifficultyConfig difficultyConfig;

        private EventBus _bus;
        private ServiceRegistry _registry;
        private GameStateMachine _stateMachine;

        // Resolved systems (interfaces only).
        private IInputService _input;
        private IDimensionService _dimension;
        private IWorldService _world;
        private IPlayerService _player;
        private IProgressionService _progression;
        private ISaveService _save;
        private IAudioService _audio;
        private IDailyChallengeService _daily;
        private ILeaderboardService _leaderboard;
        private ICharacterService _characters;

        private bool _paused;
        public bool IsPaused => _paused;
        public IGameStateMachine State => _stateMachine;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            _bus = new EventBus();
            _registry = new ServiceRegistry();
            Game.Bus = _bus;
            Game.Services = _registry;

            // Make config assets resolvable by installers.
            if (gameConfig != null) _registry.Register(gameConfig);
            if (riftConfig != null) _registry.Register(riftConfig);
            if (difficultyConfig != null) _registry.Register(difficultyConfig);

            _stateMachine = new GameStateMachine(_bus);
            _registry.Register<IGameStateMachine>(_stateMachine);

            _bus.Subscribe<CrashedEvent>(OnCrashed);
        }

        private void Start()
        {
            // Installers have run by now (execution order -100). Resolve systems.
            _input        = _registry.Get<IInputService>();
            _dimension    = _registry.Get<IDimensionService>();
            _world        = _registry.Get<IWorldService>();
            _player       = _registry.Get<IPlayerService>();
            _progression  = _registry.Get<IProgressionService>();
            _save         = _registry.Get<ISaveService>();
            _audio        = _registry.Get<IAudioService>();
            _daily        = _registry.Get<IDailyChallengeService>();
            _leaderboard  = _registry.Get<ILeaderboardService>();
            _characters   = _registry.Get<ICharacterService>();

            WarnIfMissing(_input, nameof(IInputService));
            WarnIfMissing(_dimension, nameof(IDimensionService));
            WarnIfMissing(_world, nameof(IWorldService));
            WarnIfMissing(_player, nameof(IPlayerService));
            WarnIfMissing(_progression, nameof(IProgressionService));

            _save?.Load();
            _stateMachine.Set(GameStateId.Menu);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Input ticks always so menus can read taps; rift hold is sampled here too.
            _input?.Tick(dt);

            if (_stateMachine.Current != GameStateId.Playing || _paused) return;

            // Deterministic per-frame order. Dimension first (it gates collision),
            // then the world advances, then the player resolves, then scoring.
            _dimension?.Tick(dt);
            _world?.Tick(dt);
            _player?.Tick(dt);
            _progression?.Tick(dt);
        }

        // ---- public flow API (called by UI) ------------------------------------

        public void StartRun()
        {
            _player?.ResetPlayer();
            _world?.ResetWorld();
            _dimension?.ResetDimension();
            _progression?.ResetRun();
            _paused = false;

            _stateMachine.Set(GameStateId.Playing);
            _bus.Publish(new RunStartedEvent());

            // "First crash phased" runner passive = a free one-shot shield this run.
            // Reuses the existing shield-absorb path (stumble, not death). RunStartedEvent
            // above re-armed the runner's per-run availability before we consume it here.
            if (_player != null && _characters != null && _characters.ConsumeFirstCrashPhase())
                _player.ShieldActive = true;

            _audio?.StartMusic();
        }

        public void SetPaused(bool paused)
        {
            if (_stateMachine.Current != GameStateId.Playing && !_paused) return;
            _paused = paused;
            _stateMachine.Set(paused ? GameStateId.Paused : GameStateId.Playing);
        }

        public void ReturnToMenu()
        {
            _paused = false;
            _audio?.StopMusic();
            _stateMachine.Set(GameStateId.Menu);
        }

        // ---- run termination ----------------------------------------------------

        private void OnCrashed(CrashedEvent e)
        {
            if (e.Absorbed) return;                 // shield ate it; keep running
            if (_stateMachine.Current != GameStateId.Playing) return;

            var result = _progression != null ? _progression.BuildResult()
                                              : new RunResult(0, 0, 0, 0, 0f);

            // Persist best/bank/stats via the relevant services — ApplyRunResult is
            // the single authority for best/stats/shard-banking, then we flush once.
            _save?.ApplyRunResult(result);
            _leaderboard?.Submit(result.Score);
            _daily?.EvaluateOnRunEnd(result);
            _save?.Save();

            _audio?.PlaySfx(Constants.SfxCrash);
            _audio?.StopMusic();

            _stateMachine.Set(GameStateId.GameOver);
            _bus.Publish(new GameOverEvent(result));
        }

        private void OnDestroy()
        {
            _bus?.Unsubscribe<CrashedEvent>(OnCrashed);
            // Dispose all registered IDisposable services so their bus subscriptions
            // can't leak across Editor play sessions / scene reloads.
            _registry?.Clear();
            if (Instance == this) Instance = null;
        }

        private static void WarnIfMissing(object svc, string name)
        {
            if (svc == null)
                Debug.LogWarning($"[GameBootstrap] {name} not registered — its module installer may be missing from the scene.");
        }
    }
}
