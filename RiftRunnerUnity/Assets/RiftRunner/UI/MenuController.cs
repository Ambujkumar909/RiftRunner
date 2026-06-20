// ============================================================================
// RiftRunner — UI / MenuController.cs
// Main menu panel. PLAY starts a run; buttons open Shop/Settings. Shown in Menu,
// hidden during Playing / GameOver. Carries the ethics line. uGUI only, null-safe.
// ============================================================================
using RiftRunner.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RiftRunner.UI
{
    public sealed class MenuController : MonoBehaviour
    {
        [Header("Visibility")]
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Buttons")]
        [SerializeField] private Button playButton;
        [SerializeField] private Button shopButton;
        [SerializeField] private Button settingsButton;

        [Header("Panels to open")]
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private GameObject settingsPanel;

        [Header("Labels")]
        [SerializeField] private Text ethicsLabel;
        [SerializeField] private Text bestScoreLabel;

        private void OnEnable()
        {
            if (Game.Bus != null)
                Game.Bus.Subscribe<GameStateChangedEvent>(OnGameState);

            if (playButton != null) playButton.onClick.AddListener(OnPlay);
            if (shopButton != null) shopButton.onClick.AddListener(OnOpenShop);
            if (settingsButton != null) settingsButton.onClick.AddListener(OnOpenSettings);
        }

        private void OnDisable()
        {
            if (Game.Bus != null)
                Game.Bus.Unsubscribe<GameStateChangedEvent>(OnGameState);

            if (playButton != null) playButton.onClick.RemoveListener(OnPlay);
            if (shopButton != null) shopButton.onClick.RemoveListener(OnOpenShop);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(OnOpenSettings);
        }

        private void Start()
        {
            if (ethicsLabel != null)
                ethicsLabel.text = "Cosmetic only — earned shards — no real money";
            RefreshBest();
        }

        private void OnGameState(GameStateChangedEvent e)
        {
            bool show = e.Current == GameStateId.Menu;
            SetVisible(show);
            if (show) RefreshBest();
        }

        private void OnPlay()
        {
            if (GameBootstrap.Instance != null)
                GameBootstrap.Instance.StartRun();
        }

        private void OnOpenShop()
        {
            if (shopPanel != null) shopPanel.SetActive(true);
        }

        private void OnOpenSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        private void RefreshBest()
        {
            if (bestScoreLabel == null) return;
            var save = Game.Get<ISaveService>();
            int best = save?.Data != null ? save.Data.BestScore : 0;
            bestScoreLabel.text = "Best: " + best.ToString("N0");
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
