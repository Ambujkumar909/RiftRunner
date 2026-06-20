// ============================================================================
// RiftRunner — UI / GameOverController.cs
// Shown on GameOverEvent: score / best / shards + daily progress. RETRY restarts,
// MENU returns to menu, SHOP opens the store. uGUI only, null-safe.
// ============================================================================
using RiftRunner.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RiftRunner.UI
{
    public sealed class GameOverController : MonoBehaviour
    {
        [Header("Visibility")]
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Labels")]
        [SerializeField] private Text scoreLabel;
        [SerializeField] private Text bestLabel;
        [SerializeField] private Text shardsLabel;
        [SerializeField] private Text dailyLabel;

        [Header("Buttons")]
        [SerializeField] private Button retryButton;
        [SerializeField] private Button menuButton;
        [SerializeField] private Button shopButton;

        [Header("Panels")]
        [SerializeField] private GameObject shopPanel;

        private void OnEnable()
        {
            if (Game.Bus != null)
            {
                Game.Bus.Subscribe<GameOverEvent>(OnGameOver);
                Game.Bus.Subscribe<GameStateChangedEvent>(OnGameState);
            }

            if (retryButton != null) retryButton.onClick.AddListener(OnRetry);
            if (menuButton != null) menuButton.onClick.AddListener(OnMenu);
            if (shopButton != null) shopButton.onClick.AddListener(OnShop);
        }

        private void OnDisable()
        {
            if (Game.Bus != null)
            {
                Game.Bus.Unsubscribe<GameOverEvent>(OnGameOver);
                Game.Bus.Unsubscribe<GameStateChangedEvent>(OnGameState);
            }

            if (retryButton != null) retryButton.onClick.RemoveListener(OnRetry);
            if (menuButton != null) menuButton.onClick.RemoveListener(OnMenu);
            if (shopButton != null) shopButton.onClick.RemoveListener(OnShop);
        }

        private void Start() => SetVisible(false);

        private void OnGameOver(GameOverEvent e)
        {
            var r = e.Result;
            if (scoreLabel != null) scoreLabel.text = "Score: " + r.Score.ToString("N0");
            if (bestLabel != null) bestLabel.text = "Best: " + r.Best.ToString("N0");
            if (shardsLabel != null) shardsLabel.text = "Shards: " + r.Shards.ToString("N0");

            if (dailyLabel != null)
            {
                var daily = Game.Get<IDailyChallengeService>();
                dailyLabel.text = daily != null ? daily.ProgressText : "";
            }

            SetVisible(true);
        }

        private void OnGameState(GameStateChangedEvent e)
        {
            // Hide whenever we leave the GameOver state (e.g. retry / menu).
            if (e.Current != GameStateId.GameOver) SetVisible(false);
        }

        private void OnRetry()
        {
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.StartRun();
        }

        private void OnMenu()
        {
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.ReturnToMenu();
        }

        private void OnShop()
        {
            if (shopPanel != null) shopPanel.SetActive(true);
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
