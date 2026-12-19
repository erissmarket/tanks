using TankGame.Core;
using TankGame.Multiplayer;
using TankGame.Terrain;
using TankGame.Testing;
using UnityEngine;
using UnityEngine.UI;

namespace TankGame.Presentation
{
    public sealed class BattleInterface : MonoBehaviour
    {
        private BattleSession battle;
        private IntegratedInput input;
        private TankGame.AI.SimpleArtilleryAI ai;
        private BackendTestBootstrap bootstrap;
        private RectTransform hud, pausePanel;
        private Text turn, message, pauseText;
        private readonly Text[] shields = new Text[2];
        private readonly Button[] items = new Button[3];
        private readonly Button[] themeButtons = new Button[3];
        private Button pauseButton, soundButton, leaveButton, surrenderButton;
        private bool open, confirmLeave, aiWasEnabled;
        private string error = "";
        public bool IsOpen => open;

        private void Awake()
        {
            battle = GetComponent<BattleSession>();
            bootstrap = GetComponent<BackendTestBootstrap>();
            input = battle.InScene<IntegratedInput>();
            ai = battle.InScene<TankGame.AI.SimpleArtilleryAI>();
            hud = BattleHudLayout.Create(transform, "Battle HUD");
            turn = Label(hud, "Turn and score", new Rect(20, 115, 300, 30));
            message = Label(hud, "Battle status", new Rect(20, 205, 310, 55));
            for (int i = 0; i < shields.Length; i++)
                shields[i] = Label(hud, "Shield " + i, new Rect(i == 0 ? 20 : 760, 80, 220, 30));
            pauseButton = BattleHudLayout.Button(hud, "Pause", "", new Rect(400, 80, 200, 52), TogglePause);
            for (int i = 0; i < items.Length; i++)
            {
                var item = (BattleItem)i;
                items[i] = BattleHudLayout.Button(hud, "Use " + item, "", new Rect(15 + i * 150, 155, 145, 42), () => UseItem(item));
            }

            pausePanel = InterfaceLayout.Panel(hud, "Pause panel", Vector2.zero, new Vector2(540, 370), InterfaceLayout.Ink);
            BattleHudLayout.Place(pausePanel, new Rect(230, 215, 540, 370));
            pauseText = Label(pausePanel, "Pause status", new Rect(20, 20, 500, 45));
            soundButton = BattleHudLayout.Button(pausePanel, "Sound", "", new Rect(20, 75, 500, 48), () => battle.Progression.ToggleSound());
            string[] names = { "GRASS", "SNOW", "ROCK" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                themeButtons[i] = BattleHudLayout.Button(pausePanel, names[i], names[i], new Rect(20 + i * 168, 130, 164, 42),
                    () => battle.InScene<TerrainThemeController>()?.SelectTheme(index));
            }
            leaveButton = BattleHudLayout.Button(pausePanel, "Leave", "", new Rect(20, 180, 500, 48), Leave);
            surrenderButton = BattleHudLayout.Button(pausePanel, "Surrender", "SURRENDER ACTIVE PLAYER", new Rect(20, 235, 500, 48), Surrender);
            BattleHudLayout.Button(pausePanel, "Resume", "RESUME", new Rect(20, 295, 500, 48), TogglePause);
            pausePanel.gameObject.SetActive(false);
        }

        private static Text Label(RectTransform parent, string name, Rect area)
        {
            var label = InterfaceLayout.Label(parent, name, "", Vector2.zero, area.size, 19);
            BattleHudLayout.Place(label.rectTransform, area);
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .9f);
            return label;
        }

        private int LocalSlot => battle.Lan != null ? battle.Lan.Adapter.LocalPlayerIndex : input != null ? input.LocalPlayerIndex : -1;
        private bool CanSubmit => battle.Lan != null ? battle.Lan.Adapter.CanSubmit : input != null && input.CanAct;
        private bool CanSurrender => battle.Lan != null ? CanSubmit
            : LocalSlot >= 0 && battle.Game.CurrentState == MatchState.TurnActive && battle.Turns.CurrentPlayerIndex == LocalSlot;

        public void TogglePause()
        {
            GetComponent<FeedbackAudio>()?.Play("button", 650, .045f, .09f);
            open = !open;
            confirmLeave = false;
            if (battle.Lan != null) return;
            if (open)
            {
                aiWasEnabled = ai != null && ai.enabled;
                if (ai != null) ai.enabled = false;
                if (input != null) input.enabled = false;
            }
            else
            {
                if (input != null) input.enabled = true;
                if (ai != null) ai.enabled = aiWasEnabled;
            }
            battle.Flow.SetPaused(open);
            Time.timeScale = open ? 0 : 1;
        }

        private void UseItem(BattleItem item)
        {
            if (open || !CanSubmit) return;
            try
            {
                if (battle.Lan != null) battle.Lan.Adapter.UseItem(item);
                else battle.Actions.UseItem(LocalSlot, item);
                error = "";
            }
            catch (System.InvalidOperationException ex) { error = ex.Message; }
            catch (System.ArgumentException ex) { error = ex.Message; }
        }

        private void Leave()
        {
            if (!confirmLeave) { confirmLeave = true; return; }
            if (battle.Flow.IsPaused) TogglePause();
            FindAnyObjectByType<GameSceneNavigation>().ReturnToMenu();
        }

        private void Surrender()
        {
            if (!CanSurrender) return;
            try
            {
                if (battle.Lan != null) battle.Lan.Adapter.Surrender();
                else { TogglePause(); battle.Actions.Surrender(LocalSlot); }
            }
            catch (System.InvalidOperationException ex) { error = ex.Message; }
        }

        private void LateUpdate()
        {
            var lan = battle.Lan;
            bool visible = lan == null || lan.Stream.Latest != null;
            hud.gameObject.SetActive(visible);
            if (!visible) return;
            bool remote = lan != null && !lan.Service.IsHost;
            var observed = GetComponent<LanBattleFeatures>()?.Latest;
            float remaining = remote && observed != null ? observed.remaining : battle.Flow.RemainingTurnSeconds;
            int score = remote && observed != null ? observed.score0 : battle.Flow.GetScore(0);
            turn.text = $"{((battle.Flow.IsRealTime || lan?.Adapter.IsLiveBattle == true) ? "Battle" : "Turn")} {remaining:0}s | Score {score}";
            for (int i = 0; i < shields.Length; i++)
            {
                var health = bootstrap.PlayerAt(i).GetComponent<HealthComponent>();
                float shield = remote && observed != null ? (i == 0 ? observed.shield0 : observed.shield1) : health.CurrentShield;
                float max = remote && observed != null ? (i == 0 ? observed.maxShield0 : observed.maxShield1) : health.MaxShield;
                shields[i].text = $"Shield {shield:0}/{max:0}";
            }
            int slot = LocalSlot;
            for (int i = 0; i < items.Length; i++)
            {
                var item = (BattleItem)i;
                int count = slot < 0 ? 0 : remote && observed != null ? observed.items[slot * 3 + i] : battle.Actions.GetItemCount(slot, item);
                items[i].GetComponentInChildren<Text>().text = $"{item} ({count})";
                items[i].interactable = CanSubmit && !open && count > 0;
            }
            message.text = error;
            if (lan == null && battle.Game.CurrentState == MatchState.MatchEnded)
                message.text = $"Score {score} / Reward {battle.Progression.LastReward} coins\n"
                    + (battle.Progression.RewardSaved ? "Saved" : "Practice / no reward");
            pauseButton.GetComponentInChildren<Text>().text = open ? "RESUME" : "PAUSE / EXIT";
            pausePanel.gameObject.SetActive(open);
            if (!open) return;
            pauseText.text = lan != null ? "LAN continues running while this panel is open." : "PAUSED";
            soundButton.GetComponentInChildren<Text>().text = battle.Progression.Store.SoundEnabled ? "SOUND: ON" : "SOUND: OFF";
            leaveButton.GetComponentInChildren<Text>().text = confirmLeave ? "CONFIRM LEAVE MATCH" : "MAIN MENU";
            surrenderButton.interactable = CanSurrender;
            var themes = battle.InScene<TerrainThemeController>();
            foreach (var button in themeButtons) button.interactable = themes != null && themes.CanSelect;
        }

        private void OnDestroy()
        {
            if (battle != null && battle.Flow != null) battle.Flow.SetPaused(false);
            Time.timeScale = 1;
        }
    }
}
