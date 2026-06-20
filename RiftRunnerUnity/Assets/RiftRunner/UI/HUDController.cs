// ============================================================================
// RiftRunner — UI / HUDController.cs
// Live in-run HUD: score, shards, combo/multiplier, rift charge bar, active
// powerup icons. Visible only during Playing. uGUI only. Null-safe throughout.
// ============================================================================
using System.Collections.Generic;
using RiftRunner.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RiftRunner.UI
{
    public sealed class HUDController : MonoBehaviour
    {
        [Header("Visibility")]
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Score / shards")]
        [SerializeField] private Text scoreLabel;
        [SerializeField] private Text shardLabel;
        [SerializeField] private Text comboLabel;
        [SerializeField] private Text multiplierLabel;

        [Header("Rift charge")]
        [SerializeField] private Slider riftSlider;     // optional
        [SerializeField] private Image riftFill;        // optional (Image type = Filled)

        [Header("Dimension flash")]
        [SerializeField] private Image dimensionFlash;  // full-screen overlay, alpha animated
        [SerializeField] private float flashDecay = 3f;

        [Header("Powerup icons (optional, by index)")]
        [SerializeField] private GameObject shieldIcon;
        [SerializeField] private GameObject magnetIcon;
        [SerializeField] private GameObject multiplierIcon;
        [SerializeField] private GameObject jetpackIcon;
        [SerializeField] private GameObject riftSurgeIcon;

        private IDimensionService _dimension;
        private ICurrencyService _currency;

        private float _flash;
        private int _runShards;
        private readonly HashSet<PowerupType> _active = new HashSet<PowerupType>();

        private IDimensionService Dimension => _dimension ??= Game.Get<IDimensionService>();

        private void OnEnable()
        {
            if (Game.Bus == null) return;
            Game.Bus.Subscribe<GameStateChangedEvent>(OnGameState);
            Game.Bus.Subscribe<ScoreChangedEvent>(OnScoreChanged);
            Game.Bus.Subscribe<ShardCollectedEvent>(OnShardCollected);
            Game.Bus.Subscribe<ObstacleDodgedEvent>(OnObstacleDodged);
            Game.Bus.Subscribe<PowerupGrantedEvent>(OnPowerupGranted);
            Game.Bus.Subscribe<PowerupExpiredEvent>(OnPowerupExpired);
            Game.Bus.Subscribe<DimensionChangedEvent>(OnDimensionChanged);
            Game.Bus.Subscribe<RunStartedEvent>(OnRunStarted);
        }

        private void OnDisable()
        {
            if (Game.Bus == null) return;
            Game.Bus.Unsubscribe<GameStateChangedEvent>(OnGameState);
            Game.Bus.Unsubscribe<ScoreChangedEvent>(OnScoreChanged);
            Game.Bus.Unsubscribe<ShardCollectedEvent>(OnShardCollected);
            Game.Bus.Unsubscribe<ObstacleDodgedEvent>(OnObstacleDodged);
            Game.Bus.Unsubscribe<PowerupGrantedEvent>(OnPowerupGranted);
            Game.Bus.Unsubscribe<PowerupExpiredEvent>(OnPowerupExpired);
            Game.Bus.Unsubscribe<DimensionChangedEvent>(OnDimensionChanged);
            Game.Bus.Unsubscribe<RunStartedEvent>(OnRunStarted);
        }

        private void Start()
        {
            SetVisible(false);
            RefreshPowerupIcons();
        }

        private void Update()
        {
            // Rift charge bar — read live each frame.
            var dim = Dimension;
            float charge = dim != null ? Mathf.Clamp01(dim.Charge01) : 0f;
            if (riftSlider != null) riftSlider.value = charge;
            if (riftFill != null) riftFill.fillAmount = charge;

            // Decay the dimension-change flash.
            if (_flash > 0f && dimensionFlash != null)
            {
                _flash = Mathf.Max(0f, _flash - Time.deltaTime * flashDecay);
                var c = dimensionFlash.color;
                c.a = _flash;
                dimensionFlash.color = c;
            }
        }

        // ---- event handlers -----------------------------------------------------

        private void OnGameState(GameStateChangedEvent e)
        {
            SetVisible(e.Current == GameStateId.Playing);
        }

        private void OnRunStarted(RunStartedEvent e)
        {
            _runShards = 0;
            _active.Clear();
            RefreshPowerupIcons();
            if (shardLabel != null) shardLabel.text = "0";
            if (scoreLabel != null) scoreLabel.text = "0";
            if (comboLabel != null) comboLabel.text = "";
            if (multiplierLabel != null) multiplierLabel.text = "x1";
        }

        private void OnScoreChanged(ScoreChangedEvent e)
        {
            if (scoreLabel != null) scoreLabel.text = e.Score.ToString("N0");
            if (multiplierLabel != null) multiplierLabel.text = "x" + e.Multiplier.ToString("0.#");
            if (comboLabel != null) comboLabel.text = e.Combo > 1 ? e.Combo + "x combo" : "";
        }

        private void OnShardCollected(ShardCollectedEvent e)
        {
            _runShards = e.RunTotal;
            if (shardLabel != null) shardLabel.text = _runShards.ToString("N0");
        }

        private void OnObstacleDodged(ObstacleDodgedEvent e)
        {
            if (comboLabel != null) comboLabel.text = e.Combo > 1 ? e.Combo + "x combo" : "";
        }

        private void OnPowerupGranted(PowerupGrantedEvent e)
        {
            _active.Add(e.Type);
            RefreshPowerupIcons();
        }

        private void OnPowerupExpired(PowerupExpiredEvent e)
        {
            _active.Remove(e.Type);
            RefreshPowerupIcons();
        }

        private void OnDimensionChanged(DimensionChangedEvent e)
        {
            _flash = 1f;
            if (dimensionFlash != null)
            {
                var c = dimensionFlash.color;
                c.a = 1f;
                dimensionFlash.color = c;
            }
        }

        // ---- helpers ------------------------------------------------------------

        private void RefreshPowerupIcons()
        {
            Toggle(shieldIcon, PowerupType.Shield);
            Toggle(magnetIcon, PowerupType.Magnet);
            Toggle(multiplierIcon, PowerupType.ScoreMultiplier);
            Toggle(jetpackIcon, PowerupType.Jetpack);
            Toggle(riftSurgeIcon, PowerupType.RiftSurge);
        }

        private void Toggle(GameObject icon, PowerupType type)
        {
            if (icon != null) icon.SetActive(_active.Contains(type));
        }

        private void SetVisible(bool visible)
        {
            if (canvasGroup == null) return;
            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }
    }
}
