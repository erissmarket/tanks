using TankGame.Data;
using TankGame.Multiplayer;
using TankGame.Tank;
using TankGame.Terrain;
using TankGame.Testing;
using TankGame.Weapons;
using UnityEngine;

namespace TankGame.Core
{
    /// <summary>Production composition only; regression scenes retain their original setup.</summary>
    public sealed class BattleSession : MonoBehaviour
    {
        public ProgressionController Progression { get; private set; }
        public MatchFlowController Flow { get; private set; }
        public GameplayActionController Actions { get; private set; }
        public GameManager Game { get; private set; }
        public TurnManager Turns { get; private set; }
        public LanGameplaySession Lan { get; private set; }
        private BackendTestBootstrap bootstrap;
        private bool rewardEnabled;
        private TerrainThemeController themes;
        private void Start(){themes=InScene<TerrainThemeController>();if(themes!=null){themes.ShowPanel=false;themes.ThemeChanged+=SaveTheme;}}
        private void SaveTheme(int index){if(Lan==null||Lan.Service.IsHost)Progression.Store.SetTheme(index);}
        private void Awake()
        {
            bootstrap = GetComponent<BackendTestBootstrap>();
            Flow = InScene<MatchFlowController>(); Actions = InScene<GameplayActionController>();
            Game = InScene<GameManager>(); Turns = InScene<TurnManager>();
            Progression = gameObject.AddComponent<ProgressionController>();
            Lan = InScene<LanGameplaySession>();
            Flow.MatchEnded += Ended;
            AudioListener.volume = Progression.Store.SoundEnabled ? 1 : 0;
        }
        public T InScene<T>() where T : Component
        { foreach(var root in gameObject.scene.GetRootGameObjects()){var value=root.GetComponentInChildren<T>(true);if(value!=null)return value;}return null; }
        public void PrepareMatch()
        {
            if (Flow.Rules == null) Flow.ConfigureRules(BattleCatalog.Rules);
            Flow.ConfigureRealTime(GameSessionConfiguration.WantsRealTime);
            var saved = Progression.Store.Snapshot;
            for (int i=0;i<2;i++)
            {
                var tank = bootstrap.PlayerAt(i);
                var loadout = tank.GetComponent<TankLoadout>() ?? tank.gameObject.AddComponent<TankLoadout>();
                // Ranked/unlock authority is not invented for LAN: both peers use the same host-approved fair preset.
                var definition = Lan != null || i == 1 ? BattleCatalog.Tank(1) : BattleCatalog.Tank(saved.selectedTank);
                var shield = Lan != null || i == 1 ? BattleCatalog.Shield(1) : BattleCatalog.Shield(saved.selectedShield);
                if (!definition.Supports(shield)) shield = BattleCatalog.Shield(0);
                loadout.Apply(definition,shield,i==1,Lan == null && i == 0 ? Progression.Store.Upgrades(definition.tankId) : null,BattleCatalog.Economy);
                var weapon = tank.GetComponent<WeaponController>();
                int slot = 1;
                if (i==0 && Lan == null) for(int j=0;j<WeaponCatalog.Count;j++) if(WeaponCatalog.IsAvailable(j) && WeaponCatalog.Get(j).WeaponId==saved.startingWeapon)slot=j;
                weapon.AssignWeapon(WeaponCatalog.Get(slot)); weapon.ResetAmmunition();
            }
            rewardEnabled = Lan == null && GameSessionConfiguration.HasComputer;
            // Local pass-and-play and LAN are practice matches; no farmable shared-device rewards.
            if (rewardEnabled) Progression.BeginBattle();
            var themes = FindAnyObjectByType<TerrainThemeController>();
            if (themes != null && themes.CanSelect) themes.SelectTheme(saved.selectedTheme);
        }
        private void Ended(MatchResult result)
        { if (rewardEnabled) Progression.Settle(result,Flow.EndReason,Flow.GetScore(0),0); }
        private void OnDestroy() { if(Flow!=null)Flow.MatchEnded-=Ended;if(themes!=null)themes.ThemeChanged-=SaveTheme; }
    }
}
