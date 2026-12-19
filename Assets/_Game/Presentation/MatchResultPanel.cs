using TankGame.Core;
using TankGame.Multiplayer;
using TankGame.Testing;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TankGame.Presentation
{
    /// <summary>Scene-local result controls; LAN outcomes are observations from the host.</summary>
    public sealed class MatchResultPanel : MonoBehaviour
    {
        private GameSceneNavigation navigation;
        private GameManager game;
        private MatchFlowController flow;
        private BackendTestBootstrap bootstrap;
        private IntegratedInput input;
        private LanGameplaySession lan;
        private bool restarting;
        private RectTransform resultPanel;
        private Button replayButton, menuButton;
        private Text title, status;

        internal void Initialize(GameSceneNavigation owner)
        {
            navigation = owner;
            var scene = gameObject.scene;
            game = FindInScene<GameManager>(scene); flow = FindInScene<MatchFlowController>(scene);
            bootstrap = FindInScene<BackendTestBootstrap>(scene); input = FindInScene<IntegratedInput>(scene);
            lan = FindInScene<LanGameplaySession>(scene);

            var safe = BattleHudLayout.Create(transform, "Match result HUD");
            safe.GetComponentInParent<Canvas>().sortingOrder = 60;
            resultPanel = InterfaceLayout.Page(safe, "Match result", new Vector2(440, 300));
            title = InterfaceLayout.Label(resultPanel, "Outcome", "", new Vector2(0, 105), new Vector2(400, 50));
            status = InterfaceLayout.Label(resultPanel, "Status", "", new Vector2(0, -10), new Vector2(400, 48), 17);
            replayButton = InterfaceLayout.Button(resultPanel, "Replay", lan == null ? "PLAY AGAIN" : "REQUEST REMATCH",
                new Vector2(0, 48), new Vector2(340, 50), Replay);
            menuButton = InterfaceLayout.Button(resultPanel, "Menu", "MAIN MENU",
                new Vector2(0, -83), new Vector2(340, 50), MainMenu);
            replayButton.GetComponentInChildren<Text>().fontSize = 23;
            menuButton.GetComponentInChildren<Text>().fontSize = 23;
            resultPanel.parent.gameObject.SetActive(false);
        }

        internal static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (var item in FindObjectsByType<T>()) if (item.gameObject.scene == scene) return item;
            return null;
        }

        public bool Visible => lan != null ? lan.Adapter.SessionAborted
            || (lan.Stream.Latest != null && lan.Stream.Latest.State == MatchState.MatchEnded)
            : game != null && game.CurrentState == MatchState.MatchEnded;
        public string ResultLabel
        {
            get
            {
                if (!Visible) return "";
                if (lan != null)
                {
                    if (lan.Adapter.SessionAborted) return "Disconnected";
                    int outcome = lan.Stream.Latest.Outcome;
                    return outcome == -2 ? "Match ended" : outcome == -1 ? "Draw"
                        : lan.Adapter.LocalPlayerIndex < 0 ? "Player " + outcome + " wins"
                        : outcome == lan.Adapter.LocalPlayerIndex ? "Victory" : "Defeat";
                }
                var result = flow.FinalResult;
                return result == null ? "Match ended" : result.IsDraw ? "Draw"
                    : (GameSessionConfiguration.Mode == GameMode.LocalTwoPlayers || GameSessionConfiguration.Mode == GameMode.RealTimeLocal) ? "Player " + result.WinnerPlayerIndex + " wins"
                    : result.WinnerPlayerIndex == 0 ? "Victory" : "Defeat";
            }
        }

        public bool PlayAgain()
        {
            if (lan != null || restarting || navigation == null || navigation.IsReturning
                || bootstrap == null || !bootstrap.CanRestart) return false;
            restarting = true;
            try
            {
                var battleInterface = FindInScene<BattleInterface>(gameObject.scene);
                if (battleInterface != null && battleInterface.IsOpen) battleInterface.TogglePause();
                if (input != null) input.Restart(); else bootstrap.RestartTestMatch();
                return true;
            }
            finally { restarting = false; }
        }

        public bool RequestRematch() => navigation != null && !navigation.IsReturning && lan != null && lan.Rematch.RequestRematch();
        public void MainMenu() { if (navigation != null) navigation.ReturnToMenu(); }

        private void Replay()
        {
            if (lan == null) PlayAgain();
            else RequestRematch();
        }

        private void LateUpdate()
        {
            bool visible = Visible;
            resultPanel.parent.gameObject.SetActive(visible);
            if (!visible) return;

            title.text = ResultLabel;
            bool returning = navigation.IsReturning;
            menuButton.interactable = !returning;
            replayButton.interactable = !returning && (lan == null
                ? bootstrap != null && bootstrap.CanRestart
                : lan.Rematch.CanRequest && !lan.Rematch.LocalReady && !lan.Rematch.RequestPending);
            status.text = returning ? "Leaving…" : !string.IsNullOrEmpty(navigation.Error) ? navigation.Error
                : lan == null ? "" : lan.Adapter.SessionAborted ? lan.Adapter.SessionEndReason
                : $"Host: {(lan.Rematch.HostReady ? "ready" : "waiting")} / Client: {(lan.Rematch.ClientReady ? "ready" : "waiting")}";
        }
    }
}
