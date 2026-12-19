using TankGame.AI;
using TankGame.Core;
using TankGame.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TankGame.Presentation
{
    // Teammate's card layout, backed by the existing mode/progression services.
    public sealed class CampaignMenu : MonoBehaviour
    {
        public enum Page { Home, Preparation, Garage, Settings, Help, Mode, Operations, Online, Arsenal }
        public Page CurrentPage { get; private set; }
        public ProgressionController Progression { get; private set; }
        private MainMenuController menu;
        private RectTransform safeArea, page;
        private Text status;
        private string error = "";
        private FeedbackAudio audioFx;
        private void Awake()
        {
            menu=GetComponent<MainMenuController>();
            Progression=GetComponent<ProgressionController>()??gameObject.AddComponent<ProgressionController>();
            audioFx=GetComponent<FeedbackAudio>()??gameObject.AddComponent<FeedbackAudio>();
            if(FindAnyObjectByType<AudioListener>()==null)gameObject.AddComponent<AudioListener>();
            AudioListener.volume=Progression.Store.SoundEnabled?1:0;
            var root=new GameObject("Campaign UI",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            root.transform.SetParent(transform,false);
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=100;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            safeArea=InterfaceLayout.Rect(root.transform,"Safe Area",Vector2.one*.5f,Vector2.zero,Vector2.zero);
            InterfaceLayout.Stretch(safeArea);safeArea.gameObject.AddComponent<HudSafeArea>();
            if(FindAnyObjectByType<EventSystem>()==null)
            {
                var events=new GameObject("Campaign Events",typeof(EventSystem),typeof(InputSystemUIInputModule));events.transform.SetParent(transform,false);
                events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            Build();
        }
        public void Navigate(Page destination){Click();CurrentPage=destination;error="";Build();}
        // The legacy OnGUI entry point delegates here. Rendering belongs to the Canvas.
        public void Draw(MainMenuController owner) { }
        private void Update(){if(status!=null)status.text=!string.IsNullOrEmpty(menu.Error)?menu.Error:!string.IsNullOrEmpty(error)?error:Progression.Store.Status;}
        private RectTransform NewPage(string title,float width=1680,float height=980)
        {
            var p=InterfaceLayout.Page(safeArea,CurrentPage.ToString(),new Vector2(width,height));page=(RectTransform)p.parent;
            Label(p,"Title",title,0,height/2-70,width-100,80,43);
            status=Label(p,"Status","",0,-height/2+28,width-80,44,23);status.color=new Color(1,.8f,.5f);return p;
        }
        private void Build()
        {
            if(page!=null){page.gameObject.SetActive(false);Destroy(page.gameObject);}
            switch(CurrentPage){case Page.Home:Home();break;case Page.Mode:Modes();break;case Page.Preparation:Preparation();break;case Page.Garage:Garage();break;case Page.Settings:Settings();break;case Page.Help:Help();break;case Page.Operations:Operations();break;case Page.Online:Online();break;case Page.Arsenal:Arsenal();break;}
        }
        private static Text Label(Transform p,string name,string text,float x,float y,float w,float h,int font=32)
            =>InterfaceLayout.Label(p,name,text,new Vector2(x,y),new Vector2(w,h),font);
        private Button Button(Transform p,string name,string text,float x,float y,float w,float h,UnityEngine.Events.UnityAction action,bool selected=false,bool available=true)
        {
            var b=InterfaceLayout.Button(p,name,text,new Vector2(x,y),new Vector2(w,h),()=>{Click();action();});
            b.image.color=selected?InterfaceLayout.Accent:InterfaceLayout.Card;b.interactable=available&&!menu.IsStarting;return b;
        }
        private string Loadout(){var s=Progression.Store.Snapshot;return(BattleCatalog.Tank(s.selectedTank).displayName+"\nSHIELD "+BattleCatalog.Shield(s.selectedShield).displayName).ToUpperInvariant();}
        private void Home()
        {
            var p = NewPage("TANK COMMAND", 1680, 960);
            var progress = Progression.Store.Snapshot;
            Label(p, "Service record", $"WINS {progress.wins}     COINS {progress.coins}", -545, 323, 490, 55, 27);

            var operations = InterfaceLayout.Panel(p, "Operations", new Vector2(-530, 50), new Vector2(480, 440), InterfaceLayout.Card);
            Label(operations, "Title", "OPERATIONS", 0, 155, 440, 50, 35);
            Label(operations, "Region", OperationName(progress.wins), 0, 54, 440, 75, 37);
            Label(operations, "Progress", $"{Mathf.Min(4, progress.wins)} / 4 career wins", 0, -28, 445, 65, 26);
            Button(operations, "Missions", "MISSIONS & REWARDS", 0, -123, 396, 85, () => Navigate(Page.Operations));

            var hangar = InterfaceLayout.Panel(p, "Hangar", new Vector2(226, 62), new Vector2(910, 466), new Color(.08f, .17f, .24f));
            var backdrop = Resources.Load<Sprite>("BattlefieldArt/Valley");
            if (backdrop != null)
            {
                var bay = InterfaceLayout.Picture(hangar, "Hangar window", backdrop, new Vector2(0, 26), new Vector2(860, 380));
                bay.color = new Color(.52f, .67f, .84f);
            }
            var tank = BattleCatalog.Tank(progress.selectedTank);
            var hull = Resources.Load<Sprite>("BattlefieldArt/OliveHull");
            if (hull != null)
            {
                var tracks = Resources.Load<Sprite>("BattlefieldArt/OliveTracks");
                var barrel = Resources.Load<Sprite>("BattlefieldArt/OliveBarrel");
                InterfaceLayout.Picture(hangar, "Tracks", tracks, new Vector2(-45, -42), new Vector2(425, 104));
                InterfaceLayout.Picture(hangar, "Barrel", barrel, new Vector2(176, 50), new Vector2(250, 58));
                var preview = InterfaceLayout.Picture(hangar, "Hull", hull, new Vector2(-45, 48), new Vector2(400, 205));
                preview.color = Color.Lerp(Color.white, tank.color, .25f);
            }
            else InterfaceLayout.Picture(hangar, "Selected tank", tank.thumbnail, new Vector2(0, 32), new Vector2(505, 275));
            Label(hangar, "Loadout", Loadout(), 0, -166, 820, 94, 29);
            Button(p, "Play", "DEPLOY", 226, -245, 825, 106, () => Navigate(Page.Mode), true);
            Button(p, "Garage", "GARAGE", -624, -385, 280, 82, () => Navigate(Page.Garage));
            Button(p, "Arsenal", "ARSENAL", -312, -385, 280, 82, () => Navigate(Page.Arsenal));
            Button(p, "Online", "ONLINE", 0, -385, 280, 82, () => Navigate(Page.Online));
            Button(p, "Help", "FIELD GUIDE", 312, -385, 280, 82, () => Navigate(Page.Help));
            Button(p, "Settings", "SETTINGS", 624, -385, 280, 82, () => Navigate(Page.Settings));
        }

        private void Modes()
        {
            var p = NewPage("SELECT BATTLE", 1680, 940);
            var modes = new[] { GameMode.RealTimeVsComputer, GameMode.VsComputer, GameMode.LocalTwoPlayers, GameMode.LanMultiplayer, GameMode.RealTimeLocal, GameMode.RealTimeLan };
            var names = new[] { "LIVE DUEL", "TACTICAL DUEL", "LOCAL TURNS", "LAN TURNS", "LIVE LOCAL", "LIVE LAN" };
            var descriptions = new[] { "Move and fire while the enemy fights. Shots recharge independently.",
                "Take turns and plan each shot against the computer.", "Pass the device to the next player on each turn.",
                "Host a turn-based match on your local network.", "Two sets of controls on one screen. Both players fire together.", "Fire together on two devices over Wi-Fi." };
            for (int i = 0; i < modes.Length; i++)
            {
                var mode = modes[i];
                float x = (i % 3 - 1) * 490;
                var card = Button(p, names[i], "", x, i < 3 ? 230 : 23, 445, 185,
                    () => { menu.SelectMode(mode); Build(); }, menu.SelectedMode == mode);
                Label(card.transform, "Name", names[i], 0, 43, 415, 58, 31);
                Label(card.transform, "Rules", descriptions[i], 0, -33, 415, 72, 24);
            }
            if (menu.DifficultyVisible)
                for (int i = 0; i < 3; i++)
                {
                    var difficulty = (AIDifficulty)i;
                    Button(p, difficulty.ToString(), difficulty.ToString().ToUpperInvariant(),
                        (i - 1) * 325, -170, 300, 82, () => { menu.SelectDifficulty(difficulty); Build(); },
                        menu.SelectedDifficulty == difficulty);
                }
            Button(p, "Back", "BACK", -345, -354, 505, 91, () => Navigate(Page.Home));
            Button(p, "Continue", "CONTINUE", 345, -354, 505, 91, () => Navigate(Page.Preparation), true);
        }

        private static string OperationName(int wins) => wins >= 4 ? "CANYON SIEGE" : wins >= 1 ? "ALPINE FRONT" : "VALLEY PATROL";

        private void Operations()
        {
            var p = NewPage("OPERATIONS");
            var progress = Progression.Store.Snapshot;
            int[] gates = { 0, 1, 4 };
            for (int i = 0; i < gates.Length; i++)
            {
                int stage = i;
                int wins = gates[i];
                bool unlocked = progress.wins >= wins;
                float x = (i - 1) * 510;
                var card = InterfaceLayout.Panel(p, "Operation " + i, new Vector2(x, 57), new Vector2(470, 438), InterfaceLayout.Card);
                Label(card, "Name", OperationName(wins), 0, 139, 415, 62, 33);
                Label(card, "Requirement", unlocked ? "READY TO DEPLOY" : $"UNLOCKS AT {wins} WINS", 0, 46, 415, 64, 26);
                Button(card, "Deploy", "BATTLE SETUP", 0, -46, 392, 82, () =>
                {
                    menu.SelectMode(GameMode.RealTimeVsComputer);
                    menu.SelectDifficulty((AIDifficulty)stage);
                    if (Progression.Store.SetTheme(stage)) Navigate(Page.Preparation);
                    else error = Progression.Store.Status;
                }, unlocked, unlocked);
                if (stage > 0)
                {
                    int milestone = stage - 1;
                    bool claimed = (progress.claimedOperationRewards & (1 << milestone)) != 0;
                    Button(card, "Reward", claimed ? "REWARD CLAIMED" : $"CLAIM {(stage == 1 ? 40 : 100)} COINS",
                        0, -148, 392, 72, () => Change(Progression.Store.ClaimOperationReward(milestone)),
                        available: unlocked && !claimed);
                }
            }
            Label(p, "Rewards", "Win duels to open new fronts. Earn coins for tanks, shields and upgrades.",
                0, -235, 1430, 74, 30);
            Button(p, "Back", "HANGAR", 0, -389, 500, 90, () => Navigate(Page.Home));
        }

        private void Online()
        {
            var p = NewPage("MULTIPLAYER", 1280, 830);
            Label(p, "Online status", "ONLINE MATCHMAKING\nSERVER NOT CONFIGURED", 0, 150, 1000, 155, 39);
            Button(p, "LAN", "LOCAL NETWORK", 0, -49, 680, 102, () =>
            {
                menu.SelectMode(GameMode.LanMultiplayer);
                Navigate(Page.Preparation);
            }, true);
            Button(p, "Back", "HANGAR", 0, -260, 500, 90, () => Navigate(Page.Home));
        }

        private void Arsenal()
        {
            var p = NewPage("ARSENAL");
            var progress = Progression.Store.Snapshot;
            for (int i = 0; i < WeaponCatalog.Count; i++)
            {
                if (!WeaponCatalog.IsAvailable(i)) continue;
                var weapon = WeaponCatalog.Get(i);
                var card = Button(p, weapon.WeaponName, "", (i % 5 - 2f) * 301, i < 5 ? 185 : -110,
                    288, 265, () => Change(Progression.Store.SetStartingWeapon(weapon.WeaponId)),
                    progress.startingWeapon == weapon.WeaponId);
                InterfaceLayout.Picture(card.transform, "Icon", weapon.Icon, new Vector2(0, 74), new Vector2(74, 64));
                Label(card.transform, "Name", weapon.WeaponName, 0, 2, 270, 61, 25);
                Label(card.transform, "Role", weapon.Description, 0, -75, 266, 83, 19);
            }
            Button(p, "Back", "HANGAR", 0, -392, 500, 90, () => Navigate(Page.Home));
        }
        private void Preparation()
        {
            var p=NewPage("BATTLE SETUP");var s=Progression.Store.Snapshot;bool lan=GameSessionConfiguration.IsLan;
            var card=InterfaceLayout.Panel(p,"Equipment",new Vector2(-555,240),new Vector2(430,260),InterfaceLayout.Card);
            InterfaceLayout.Picture(card,"Tank",BattleCatalog.Tank(lan?"vanguard":s.selectedTank).thumbnail,new Vector2(0,36),new Vector2(300,130));
            Label(card,"Loadout",lan?"VANGUARD\nSHIELD LIGHT (LAN PRESET)":Loadout(),0,-73,406,91,29);
            Button(p,"Equipment","TANK / EQUIPMENT",-555,65,430,86,()=>Navigate(Page.Garage));
            var environment=InterfaceLayout.Panel(p,"Environment",new Vector2(240,275),new Vector2(1000,200),InterfaceLayout.Card);
            Label(environment,"Title","ENVIRONMENT",0,65,900,50);var themes=new[]{"GRASS","SNOW","ROCK"};
            for(int i=0;i<3;i++){int index=i;Button(environment,themes[i],themes[i],(i-1)*320,0,290,88,()=>Change(Progression.Store.SetTheme(index)),s.selectedTheme==i);}
            Label(environment,"Hint",lan?"Host selects the shared battlefield":"Saved for your next battle",0,-73,950,40,25);
            Label(p,"Weapons","STARTING WEAPON",240,100,1000,50);
            for(int i=0;i<WeaponCatalog.Count;i++)
            {
                if(!WeaponCatalog.IsAvailable(i))continue;var w=WeaponCatalog.Get(i);
                var b=Button(p,"Weapon "+i,"",(i%5-2)*301,i<5?-66:-250,286,166,()=>Change(Progression.Store.SetStartingWeapon(w.WeaponId)),s.startingWeapon==w.WeaponId,!lan);
                if(w.Icon!=null)InterfaceLayout.Picture(b.transform,"Icon",w.Icon,new Vector2(-100,45),new Vector2(74,64));
                Label(b.transform,"Name",w.WeaponName.ToUpperInvariant(),24,48,224,52,20);
                var cluster=w.ProjectilePrefab.GetComponent<TankGame.Projectiles.ClusterImpactHandler>();
                string damage=cluster!=null?$"{cluster.ClusterCount} x {cluster.SubmunitionDamage:0}":w.BaseDamage.ToString("0");
                Label(b.transform,"Stats",$"DMG {damage} R {w.ExplosionRadius:0.0} AMMO "+(w.Ammunition<0?"INF":w.Ammunition.ToString()),0,-7,264,42,19);
                Label(b.transform,"Description",w.Description,0,-53,264,56,16);
            }
            Button(p,"Back","BACK",-555,-425,430,94,()=>Navigate(Page.Mode));Button(p,"Start Battle","START BATTLE",555,-425,430,94,menu.StartGame,true);
            Label(p,"Rules",lan?"Equal presets in LAN.\nChoose a room on the next screen.":GameSessionConfiguration.WantsRealTime ? "Fire after each reload.\nFuel recovers while stationary." : "One shot per turn.\nSpecial ammo refills each match.",0,-425,620,90,27);
        }
        private void Garage()
        {
            var p=NewPage("GARAGE");var store=Progression.Store;var s=store.Snapshot;
            Label(p,"Wallet",$"COINS {s.coins} / WINS {s.wins} - Select a tank and compatible equipment",0,365,1550,68,26);
            for(int i=0;i<3;i++)
            {
                var t=BattleCatalog.Tank(i);var stats=new TankGame.Tank.TankStats(t,store.Upgrades(t.tankId),store.Rules);
                var card=InterfaceLayout.Panel(p,t.tankId,new Vector2((i-1)*520,100),new Vector2(480,400),s.selectedTank==t.tankId?InterfaceLayout.Accent:InterfaceLayout.Card);
                Label(card,"Name",t.displayName.ToUpperInvariant(),0,155,450,60,34);InterfaceLayout.Picture(card,"Tank",t.thumbnail,new Vector2(0,72),new Vector2(350,125));
                Label(card,"Stats",$"HP {stats.Health:0} / ARMOR {stats.Armor:P0}\nSPEED {stats.Speed:0.0} / FUEL x{stats.MovementMultiplier:0.00}\nSHIELD CAPACITY {t.shieldCapacity:0}",0,-68,450,150,26);
                Button(card,"Equip",store.OwnsTank(t)?s.selectedTank==t.tankId?"EQUIPPED":"EQUIP":$"UNLOCK {t.unlockCost} / {t.requiredWins} WINS",0,-168,440,50,()=>{var sh=BattleCatalog.Shield(s.selectedShield);if(!t.Supports(sh))sh=BattleCatalog.Shield(0);Change(store.OwnsTank(t)?store.Select(t,sh):store.Unlock(t));},false,store.OwnsTank(t)||store.CanUnlock(t));
            }
            Label(p,"Shields","SHIELD / EQUIPMENT",0,-135,1400,48,28);var selected=BattleCatalog.Tank(s.selectedTank);
            for(int i=0;i<3;i++){var sh=BattleCatalog.Shield(i);Button(p,sh.shieldId,sh.displayName.ToUpperInvariant()+$" ({sh.capacity:0})\n"+(store.OwnsShield(sh)?"EQUIP":$"{sh.unlockCost} COINS / {sh.requiredWins} WINS"),(i-1)*445,-193,420,78,()=>Change(store.OwnsShield(sh)?store.Select(selected,sh):store.Unlock(sh)),s.selectedShield==sh.shieldId,selected.Supports(sh)&&(store.OwnsShield(sh)||store.CanUnlock(sh)));}
            Label(p,"Upgrades","UPGRADE SELECTED TANK",0,-260,1400,45,27);
            for(int i=0;i<3;i++){var kind=(UpgradeKind)i;int level=store.Upgrades(selected.tankId).Level(kind);Button(p,kind.ToString(),$"{kind} {level}/{store.Rules.maximumUpgradeLevel}\n{store.UpgradeCost(selected.tankId,kind)} COINS",(i-1)*445,-320,420,72,()=>Change(store.Upgrade(selected,kind)),false,store.CanUpgrade(selected,kind));}
            Button(p,"Back","HOME",-320,-417,540,86,()=>Navigate(Page.Home));Button(p,"Prepare","BATTLE SETUP",320,-417,540,86,()=>Navigate(Page.Preparation),true);
        }
        private void Settings(){var p=NewPage("SETTINGS",1200,800);Button(p,"Sound","SOUND: "+(Progression.Store.SoundEnabled?"ON":"OFF"),0,140,720,110,()=>Change(Progression.ToggleSound()));Label(p,"Info","Settings and equipment save locally.\nFailed saves leave your balance unchanged.",0,-45,1040,200);Button(p,"Back","BACK",0,-280,520,106,()=>Navigate(Page.Home));}
        private void Help(){var p=NewPage("HOW TO PLAY",1540,930);Label(p,"Rules","Drag in the aim area to set angle and power. Hold arrows to move; fuel resets each turn. Select a weapon and FIRE.\n\nShield absorbs before armor and health. Repair, shield recharge and extra fuel can each be used once per match.\n\nLive modes let both tanks move and fire together. Wait for reload and stop moving to recover fuel. In Tactical Duel, a turn ends after all fragments finish. Both tanks defeated in one shot means draw.\n\nVS Computer earns progress. Local 2 Players and LAN are practice modes. Offline pause stops the match; LAN keeps running.",0,20,1400,620,32);Button(p,"Back","BACK",0,-355,520,106,()=>Navigate(Page.Home));}
        private void Click()=>audioFx.Play("button",650,.045f,.09f);
        private void Change(bool success){error=success?"":"Change unavailable or save failed; no coins spent.";Build();}
    }
}
