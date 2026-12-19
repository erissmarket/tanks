#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using TankGame.Core;
using TankGame.Projectiles;
using TankGame.Tank;
using TankGame.Terrain;
using TankGame.Testing;
using TankGame.Presentation;
using Unity.Collections;
using Unity.Netcode;
using Unity.Networking.Transport;
using UnityEngine;

namespace TankGame.Multiplayer
{
    /// <summary>Explicit command-line-only development-player audit driver. Never starts in normal play.</summary>
    public sealed class LanIndependentPeerAudit : MonoBehaviour
    {
#pragma warning disable CS0649 // Populated by JsonUtility from the audit command file.
        [Serializable] private sealed class Request
        {
            public int id;
            public string op;
            public float x, y;
            public float power = 1f, duration;
            public int player = 1, version = GameplayNetworkCommand.ProtocolVersion;
            public ulong session, turn, sequence;
        }
#pragma warning restore CS0649
        [Serializable] private sealed class Record
        {
            public string utc, kind, detail, role;
            public int pid, request, slot, count, player, outcome, craters, localCraters, projectiles, managers, owner, effects;
            public float[] surface;
            public ulong session, turn, frame, shot, completed;
            public bool connected, canAct, aborted, active, simulated;
            public string state;
            public Vector2 zero, one, actualZero, actualOne, projectile;
            public float aimZero, aimOne, healthZero, healthOne, localHealthZero, localHealthOne, actualAimZero, actualAimOne;
            public float budgetZero, budgetOne, powerZero, powerOne, displayAimZero, displayAimOne;
            public Vector2 velocity;
            public bool hostReady, clientReady, rematchPending, rematchStarting, hasSnapshot;
            public string resultLabel, scene, actualState, serviceState;
            public Vector2 selectedDirection, previewOrigin, previewEnd;
            public float selectedPower;
            public int previewDots;
            public int weaponZero, weaponOne, projectileWeapon, localProjectileRenderers;
            public float projectileRotation;
            public string projectileType, projectileSprite;
            public float projectileVisualAngle;
            public int terrainTheme;
            public bool canSelectTerrain, terrainColliderEnabled;
            public Color terrainPixel;
            public float shieldZero,shieldOne,timer;
            public int featureMatch,fragments,fragmentDisplays,scoreZero;
            public int[] ammunition,items;
            public ulong featureSequence,featureSession;
        }
        private string role, directory, output, input;
        private int readLines, request, pid;
        private float nextSample;
        private ulong sequence = 100000;
        private LanGameplaySession session;
        private LanRoomBrowser discoveryAudit;
        private string discoveredAddress;
        private float heldMove, holdUntil, nextMove;
        private float sweepUntil, sweepStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-phase11c");
            int path = Array.IndexOf(args, "-audit-dir");
            if (at < 0 || at + 1 >= args.Length || path < 0 || path + 1 >= args.Length
                || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "LanGameplayTest") return;
            var driver = new GameObject("Independent peer audit (explicit opt-in)").AddComponent<LanIndependentPeerAudit>();
            driver.role = args[at + 1]; driver.directory = args[path + 1];
            DontDestroyOnLoad(driver.gameObject);
        }

        private void Start()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            pid = System.Diagnostics.Process.GetCurrentProcess().Id;
            Directory.CreateDirectory(directory);
            output = Path.Combine(directory, role + ".jsonl");
            input = Path.Combine(directory, role + ".commands.jsonl");
            session = FindAnyObjectByType<LanGameplaySession>();
            bool metricsOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-phase15") >= 0;
            session.Adapter.CommandProcessed += (sender, seq, result) => { if (!metricsOnly) Write("ack", sender + ":" + seq + ":" + result); };
            session.Service.ClientConnected += id => Write("connected", id.ToString());
            session.Service.ClientDisconnected += id => Write("disconnected", id.ToString());
            session.Service.ConnectionFailed += reason => Write("failure", reason);
            session.Service.StateChanged += value => Write("lifecycle", value.ToString());
            session.Stream.PresentationReceived += value => Write("presentation", value.Sequence + ":" + value.Kind + ":replay=" + value.IsReplay);
            session.Stream.SnapshotReceived += value => { if (value.State != lastState) { lastState = value.State; Write("state", value.State.ToString()); } };
            Write("boot", Application.unityVersion);
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                if (Array.IndexOf(args, "-phase12-discovery") >= 0 && role != "observer")
                {
                    discoveryAudit = new LanRoomBrowser(session.Service, session.StartHost, session.Connect,
                        () => !session.Adapter.SessionAborted && session.Stream.Latest != null);
                    discoveryAudit.Error += message => Write("exception", message);
                    discoveryAudit.Discovery.RoomAdded += room => Write("room", room.Key);
                    if (role == "host") discoveryAudit.CreateRoom("Phase12 Audit");
                    else discoveryAudit.FindRooms();
                }
                else if (role == "host") session.StartHost();
                else session.Connect("127.0.0.1");
            }
            catch (Exception error) { Write("exception", error.ToString()); }
        }
        private MatchState lastState;

        private void OnDestroy() => discoveryAudit?.Dispose();

        private void Update()
        {
            if (session == null) session = FindAnyObjectByType<LanGameplaySession>();
            if (session != null && Time.unscaledTime < sweepUntil && session.Adapter.CanSubmit)
            {
                float phase = (Time.unscaledTime - sweepStarted) * 2;
                float angle = (45 + 15 * Mathf.Sin(phase)) * Mathf.Deg2Rad;
                session.Adapter.Aim(new Vector2((session.Adapter.LocalPlayerIndex == 1 ? -1 : 1) * Mathf.Cos(angle), Mathf.Sin(angle)), .6f + .2f * Mathf.Sin(phase));
            }
            if (session != null && Time.unscaledTime < holdUntil && Time.unscaledTime >= nextMove && session.Adapter.CanSubmit)
            { session.Adapter.Move(heldMove); nextMove = Time.unscaledTime + 0.08f; }
            if (discoveryAudit != null)
            {
                discoveryAudit.Pump();
                // Explicit opt-in test selection only. The normal room UI never auto-joins.
                if (role == "client" && discoveredAddress == null && !session.Service.IsRunning)
                    foreach (var room in discoveryAudit.Discovery.Rooms)
                        if (room.Name == "Phase12 Audit" && room.Joinable)
                        {
                            discoveredAddress = room.Address;
                            Write("discovery-join", room.Key);
                            discoveryAudit.Join(room);
                            break;
                        }
            }
            if (Time.unscaledTime >= nextSample) { nextSample = Time.unscaledTime + 0.2f; Write("sample", ""); }
            if (!File.Exists(input)) return;
            string[] lines;
            try { lines = File.ReadAllLines(input); } catch (IOException) { return; }
            while (readLines < lines.Length)
            {
                string line = lines[readLines++];
                if (string.IsNullOrWhiteSpace(line)) continue;
                try { Execute(JsonUtility.FromJson<Request>(line)); }
                catch (Exception error) { Write("exception", error.GetType().Name + ":" + error.Message); }
            }
        }

        private void Execute(Request command)
        {
            request = command.id;
            bool accepted = false;
            switch (command.op)
            {
                case "dragaim":
                case "dragfire":
                    accepted = session.Adapter.CanSubmit;
                    if (accepted)
                    {
                        var shared = Array.Find(session.GetComponents<GameplayTouchControls>(), c => c.enabled);
                        Vector2 anchor = GameplayTouchControls.AimRegion.center;
                        shared.PointerDown(1700, anchor);
                        shared.PointerDrag(1700, anchor + new Vector2(command.x, -command.y));
                        shared.PointerUp(1700);
                        if (command.op == "dragfire")
                        { shared.PointerDown(1701, GameplayTouchControls.FireRect.center); shared.PointerUp(1701); }
                    }
                    break;
                case "sweep": sweepStarted = Time.unscaledTime; sweepUntil = sweepStarted + Mathf.Clamp(command.duration, 0, 30); accepted = true; break;
                case "snaprate": session.Stream.SnapshotRate = command.x; accepted = true; break;
                case "aimconfig": session.AimStream.Rate = command.x; session.AimPresentation.InterpolationDelay = command.y; session.AimPresentation.AnticipationEnabled = command.power > 0; accepted = true; break;
                case "aimcommit": accepted = session.Adapter.CommitAim(new Vector2(command.x, command.y), command.power); break;
                case "rapidfire": session.Adapter.Aim(new Vector2(command.x, command.y), command.power); accepted = session.Adapter.Fire(new Vector2(command.x, command.y), command.power); break;
                case "rawaim":
                    Send(new GameplayNetworkCommand(command.session == 0 ? session.Adapter.SessionToken : command.session,
                        command.turn == 0 ? session.Adapter.TurnToken : command.turn, command.sequence, (byte)command.player,
                        GameplayNetworkAction.AimPower, command.x, command.y, (byte)command.version, command.power), true); accepted = true; break;
                case "impair":
                    RequireHost();
                    var transport = (Unity.Netcode.Transports.UTP.UnityTransport)session.Service.NetworkManager.NetworkConfig.NetworkTransport;
                    transport.GetNetworkDriver().ModifyNetworkSimulatorParameters(new NetworkSimulatorParameter
                    { SendDelayMS = (uint)Mathf.Clamp(command.x, 0, 200), SendJitterMS = command.x > 0 ? 20u : 0u,
                        SendPacketLossPercent = command.x > 0 ? 5 : 0, ReceivePacketLossPercent = command.x > 0 ? 5 : 0, SendDuplicatePercent = command.x > 0 ? 5 : 0 });
                    accepted = true; break;
                case "item": accepted=session.Adapter.UseItem((BattleItem)(int)command.x);break;
                case "surrender": accepted=session.Adapter.Surrender();break;
                case "shieldhit":
                    RequireHost();foreach(var target in FindObjectsByType<TankController>())if(target.PlayerIndex==command.player)target.GetComponent<HealthComponent>().ApplyDamage(command.x,command.y);accepted=true;break;
                case "tick":RequireHost();FindAnyObjectByType<MatchFlowController>().AdvanceSimulation(command.x);accepted=true;break;
                case "clusterburst":
                    RequireHost();foreach(var shell in FindObjectsByType<Projectile>())if(!shell.IsFragment&&shell.GetComponent<ClusterImpactHandler>()!=null)
                    {var body=shell.GetComponent<Rigidbody2D>();shell.transform.position=new Vector3(0,10);body.position=new Vector2(0,10);body.linearVelocity=Vector2.up;Physics2D.SyncTransforms();var flight=shell.GetComponent<ProjectileFlight>();flight.TriggerOnApex=false;flight.AirburstTime=.01f;flight.Step(.02f);}accepted=true;break;
                case "featureforge":
                    var feature=FindAnyObjectByType<LanBattleFeatures>().Latest;
                    var fake=JsonUtility.FromJson<BattleFeatureState>(JsonUtility.ToJson(feature));fake.shield0=999;fake.maxShield0=999;fake.score0=999;
                    using(var writer=new FastBufferWriter(8192,Allocator.Temp))
                    {writer.WriteValueSafe(JsonUtility.ToJson(fake));session.Service.NetworkManager.CustomMessagingManager.SendNamedMessage(LanBattleFeatures.Message,NetworkManager.ServerClientId,writer,NetworkDelivery.ReliableSequenced);}accepted=true;break;
                case "move": accepted = session.Adapter.Move(command.x); break;
                case "rawterrain":
                    using (var writer = new FastBufferWriter(21, Allocator.Temp))
                    {
                        writer.WriteValueSafe((byte)command.version); writer.WriteValueSafe(command.session);
                        writer.WriteValueSafe(command.sequence); writer.WriteValueSafe((int)command.x);
                        if (session.Service.IsHost)
                        {
                            foreach (ulong id in session.Service.NetworkManager.ConnectedClientsIds)
                                if (id != session.Service.NetworkManager.LocalClientId)
                                    session.Service.NetworkManager.CustomMessagingManager.SendNamedMessage("TankGame.TerrainAppearance.v1", id, writer, NetworkDelivery.ReliableSequenced);
                        }
                        else session.Service.NetworkManager.CustomMessagingManager.SendNamedMessage("TankGame.TerrainAppearance.v1", NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
                    }
                    accepted = true; break;
                case "terrain": FindAnyObjectByType<TerrainThemeController>().SelectTheme((int)command.x); accepted = true; break;
                case "weapon": accepted = session.Adapter.SelectWeapon((int)command.x); break;
                case "stop": accepted = session.Adapter.Stop(); break;
                case "aim": accepted = session.Adapter.Aim(command.x); break;
                case "fire": accepted = session.Adapter.Fire(new Vector2(command.x, command.y)); break;
                case "aimpower": accepted = session.Adapter.Aim(new Vector2(command.x, command.y), command.power); break;
                case "powerfire": accepted = session.Adapter.Fire(new Vector2(command.x, command.y), command.power); break;
                case "holdmove":
                    if (!float.IsFinite(command.duration) || command.duration < 0 || command.duration > 10) throw new ArgumentOutOfRangeException(nameof(command.duration));
                    accepted = session.Adapter.Move(command.x); heldMove = command.x; holdUntil = Time.unscaledTime + command.duration; nextMove = 0; break;
                case "raw":
                    var packet = new GameplayNetworkCommand(command.session == 0 ? session.Adapter.SessionToken : command.session,
                        command.turn == 0 ? session.Adapter.TurnToken : command.turn,
                        command.sequence == 0 ? ++sequence : command.sequence, (byte)command.player,
                        (GameplayNetworkAction)(int)command.x, command.y, 0, (byte)command.version);
                    Send(packet); accepted = true; break;
                case "rawfire":
                    Send(new GameplayNetworkCommand(command.session == 0 ? session.Adapter.SessionToken : command.session,
                        command.turn == 0 ? session.Adapter.TurnToken : command.turn,
                        command.sequence == 0 ? ++sequence : command.sequence, (byte)command.player,
                        GameplayNetworkAction.Fire, command.x, command.y, (byte)command.version)); accepted = true; break;
                case "nan":
                    Send(new GameplayNetworkCommand(session.Adapter.SessionToken, session.Adapter.TurnToken,
                        ++sequence, 1, GameplayNetworkAction.Move, float.NaN)); accepted = true; break;
                case "snapshot":
                    var state = session.Stream.Latest;
                    var forged = new GameplayNetworkState(command.session == 0 ? state.Session : command.session,
                        command.sequence == 0 ? state.Frame : command.sequence, MatchState.MatchEnded, 0, 1,
                        new NetworkTankState(state.PlayerZero.Position, state.PlayerZero.Rotation, state.PlayerZero.Aim, 0, 100),
                        state.PlayerOne, state.Shot, false, -1, Vector2.zero, Vector2.zero,
                        state.CompletedShot, state.CompletionPosition, state.CraterCount);
                    using (var writer = new FastBufferWriter(GameplayNetworkState.WireSize, Allocator.Temp))
                    {
                        writer.WriteValueSafe(forged);
                        session.Service.NetworkManager.CustomMessagingManager.SendNamedMessage(GameplayNetworkState.MessageName,
                            session.Service.IsHost ? 1UL : NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
                    }
                    accepted = true; break;
                case "presentationReplay":
                    RequireHost();
                    using (var writer = new FastBufferWriter(GameplayPresentationEvent.WireSize, Allocator.Temp))
                    {
                        writer.WriteValueSafe(new GameplayPresentationEvent(command.session == 0 ? session.Adapter.SessionToken : command.session,
                            command.sequence == 0 ? 1UL : command.sequence, GameplayPresentationKind.TerrainCarved, Vector2.zero, 2));
                        session.Service.NetworkManager.CustomMessagingManager.SendNamedMessage(GameplayPresentationEvent.MessageName,
                            1UL, writer, NetworkDelivery.ReliableSequenced);
                    }
                    accepted = true; break;
                case "damage":
                    RequireHost();
                    foreach (var tank in FindObjectsByType<TankController>())
                        if (tank.PlayerIndex == command.player) tank.GetComponent<HealthComponent>().TakeDamage(command.x);
                    accepted = true; break;
                case "groundimpact":
                case "targetimpact":
                    RequireHost();
                    var live = FindObjectsByType<Projectile>();
                    if (live.Length != 1) throw new InvalidOperationException("Exactly one active audit shot required.");
                    var shotBody = live[0].GetComponent<Rigidbody2D>();
                    Vector2 impactTarget = Vector2.zero;
                    if (command.op == "groundimpact") impactTarget = new Vector2(0, FindAnyObjectByType<DestructibleTerrain>().SurfaceHeightAt(0));
                    else foreach (var tank in FindObjectsByType<TankController>())
                        if (tank.PlayerIndex == command.player) impactTarget = tank.GetComponent<Collider2D>().bounds.center;
                    shotBody.position = impactTarget + Vector2.up * .8f; shotBody.linearVelocity = Vector2.down * 12;
                    Physics2D.SyncTransforms(); accepted = true; break;
                case "draw":
                    RequireHost();
                    foreach (var tank in FindObjectsByType<TankController>()) tank.GetComponent<HealthComponent>().TakeDamage(1000);
                    accepted = true; break;
                case "end": RequireHost(); FindAnyObjectByType<MatchFlowController>().EndMatch(); accepted = true; break;
                case "restart": accepted = session.RestartMatch(); break;
                case "rematch": accepted = session.Rematch.RequestRematch(); break;
                case "rawrematch":
                    using (var writer = new FastBufferWriter(9, Allocator.Temp))
                    {
                        writer.WriteValueSafe((byte)command.version);
                        writer.WriteValueSafe(command.session == 0 ? session.Adapter.SessionToken : command.session);
                        session.Service.NetworkManager.CustomMessagingManager.SendNamedMessage(LanRematchController.RequestMessage,
                            NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
                    }
                    accepted = true; break;
                case "oldcontext":
                    RequireHost();
                    using (var writer = new FastBufferWriter(38, Allocator.Temp))
                    {
                        writer.WriteValueSafe(GameplayNetworkCommand.ProtocolVersion); writer.WriteValueSafe(command.sequence);
                        writer.WriteValueSafe(command.session); writer.WriteValueSafe(command.turn);
                        writer.WriteValueSafe(1); writer.WriteValueSafe((int)MatchState.MatchEnded);
                        writer.WriteValueSafe(1); writer.WriteValueSafe(false);
                        session.Service.NetworkManager.CustomMessagingManager.SendNamedMessage("TankGame.Context.v6", 1UL,
                            writer, NetworkDelivery.ReliableSequenced);
                    }
                    accepted = true; break;
                case "oldready":
                    RequireHost();
                    using (var writer = new FastBufferWriter(18, Allocator.Temp))
                    {
                        writer.WriteValueSafe(GameplayNetworkCommand.ProtocolVersion); writer.WriteValueSafe(command.session);
                        writer.WriteValueSafe(command.sequence); writer.WriteValueSafe((byte)3);
                        session.Service.NetworkManager.CustomMessagingManager.SendNamedMessage(LanRematchController.StatusMessage,
                            1UL, writer, NetworkDelivery.ReliableSequenced);
                    }
                    accepted = true; break;
                case "menu": FindAnyObjectByType<GameSceneNavigation>().ReturnToMenu(); accepted = true; break;
                case "loadlan": GameSceneNavigation.Load(GameSceneNavigation.LanScene); accepted = true; break;
                case "hostnew": accepted = session.StartHost(); break;
                case "clientnew": accepted = session.Connect("127.0.0.1"); break;
                case "repeatstart": session.Service.StartHost(); break;
                case "badip": session.Service.StartClient("999.1.1.1"); break;
                case "badport": session.Service.StartClient("127.0.0.1", 65536); break;
                case "disconnect": session.Disconnect(); accepted = true; break;
                case "reconnect": session.Service.StartClient("127.0.0.1"); accepted = true; break;
                case "quit": if (session != null) session.Disconnect(); Application.Quit(); accepted = true; break;
                default: throw new ArgumentException("Unknown audit command.");
            }
            Write("command", command.op + ":" + accepted);
        }

        private void RequireHost()
        {
            if (!session.Service.IsHost) throw new InvalidOperationException("Host-only audit fault injection.");
        }

        private void Send(GameplayNetworkCommand packet, bool disposable = false)
        {
            var manager = session.Service.NetworkManager;
            if (manager == null || !session.Service.IsConnected || manager.IsHost)
                throw new InvalidOperationException("Raw wire probe requires a connected remote peer.");
            using (var writer = new FastBufferWriter(GameplayNetworkCommand.WireSize, Allocator.Temp))
            {
                var copy = writer; packet.WriteTo(ref copy);
                manager.CustomMessagingManager.SendNamedMessage(disposable ? "TankGame.AimIntent.v6" : GameplayNetworkCommand.MessageName,
                    NetworkManager.ServerClientId, writer, disposable ? NetworkDelivery.Unreliable : NetworkDelivery.ReliableSequenced);
            }
        }

        private void Write(string kind, string detail)
        {
            if (output == null) return;
            if (session == null)
            {
                File.AppendAllText(output, JsonUtility.ToJson(new Record { utc = DateTime.UtcNow.ToString("O"), kind = kind,
                    detail = detail, role = role, pid = pid, request = request, slot = -1,
                    scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
                    managers = FindObjectsByType<NetworkManager>().Length }) + Environment.NewLine);
                return;
            }
            var adapter = session.Adapter;
            var state = session.Stream.Latest;
            var row = new Record { utc = DateTime.UtcNow.ToString("O"), kind = kind, detail = detail, role = role, pid = pid,
                request = request, slot = adapter.LocalPlayerIndex, count = session.Service.ConnectedClientCount,
                session = adapter.SessionToken, turn = adapter.TurnToken, connected = session.Service.IsConnected,
                canAct = adapter.CanSubmit, aborted = adapter.SessionAborted,
                managers = FindObjectsByType<NetworkManager>().Length, projectiles = FindObjectsByType<Projectile>().Length };
            row.hostReady = session.Rematch.HostReady; row.clientReady = session.Rematch.ClientReady;
            row.rematchPending = session.Rematch.RequestPending; row.rematchStarting = session.Rematch.IsStarting;
            row.hasSnapshot = state != null; row.scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            row.serviceState = session.Service.State.ToString();
            var actualGame = FindAnyObjectByType<GameManager>(); row.actualState = actualGame != null ? actualGame.CurrentState.ToString() : "";
            if (state == null && adapter.SessionAborted) row.state = row.actualState;
            var resultPanel = FindAnyObjectByType<MatchResultPanel>(); row.resultLabel = resultPanel != null ? resultPanel.ResultLabel : "";
            var sharedControls = Array.Find(session.GetComponents<GameplayTouchControls>(), c => c.enabled);
            if (sharedControls != null) { row.selectedDirection = sharedControls.Direction; row.selectedPower = sharedControls.Power; }
            var trajectory = Array.Find(session.GetComponents<TrajectoryPreview>(), c => c.enabled);
            if (trajectory != null) { row.previewDots = trajectory.VisibleDotCount; row.previewOrigin = trajectory.FirstPoint; row.previewEnd = trajectory.LastPoint; }
            if (session.AimPresentation != null)
            { row.displayAimZero = session.AimPresentation.DisplayAngle(0); row.displayAimOne = session.AimPresentation.DisplayAngle(1); }
            if (state != null)
            {
                row.frame = state.Frame; row.state = state.State.ToString(); row.player = state.CurrentPlayer;
                row.outcome = state.Outcome; row.zero = state.PlayerZero.Position; row.one = state.PlayerOne.Position;
                row.aimZero = state.PlayerZero.Aim; row.aimOne = state.PlayerOne.Aim;
                row.budgetZero = state.PlayerZero.MovementRemaining; row.budgetOne = state.PlayerOne.MovementRemaining;
                row.powerZero = state.PlayerZero.Power; row.powerOne = state.PlayerOne.Power; row.velocity = state.ProjectileVelocity;
                row.healthZero = state.PlayerZero.Health; row.healthOne = state.PlayerOne.Health;
                row.shot = state.Shot; row.completed = state.CompletedShot; row.active = state.ProjectileActive;
                row.projectile = state.ProjectilePosition; row.craters = state.CraterCount;
                row.owner = state.ProjectileOwner;
                row.weaponZero = state.PlayerZero.WeaponIndex; row.weaponOne = state.PlayerOne.WeaponIndex;
                row.projectileWeapon = state.ProjectileWeapon; row.projectileRotation = state.ProjectileRotation;
            }
            foreach (var tank in FindObjectsByType<TankController>())
            {
                bool zero = tank.name == "Player0";
                if (zero) { row.actualZero = tank.transform.position; row.localHealthZero = tank.GetComponent<HealthComponent>().CurrentHealth; }
                else { row.actualOne = tank.transform.position; row.localHealthOne = tank.GetComponent<HealthComponent>().CurrentHealth; }
                row.simulated |= tank.GetComponent<Rigidbody2D>().simulated;
                foreach (var child in tank.GetComponentsInChildren<Transform>())
                    if (child.name == "BarrelPivot")
                    { if (zero) row.actualAimZero = child.localEulerAngles.z; else row.actualAimOne = child.localEulerAngles.z; }
            }
            var ground = FindAnyObjectByType<DestructibleTerrain>();
            row.localCraters = ground != null ? ground.CraterCount : -1;
            var theme = FindAnyObjectByType<TerrainThemeController>();
            row.terrainTheme = theme != null ? theme.SelectedTheme : -1; row.canSelectTerrain = theme != null && theme.CanSelect;
            if (ground != null)
            {
                row.terrainColliderEnabled = ground.GetComponent<PolygonCollider2D>().enabled;
                var texture = ground.GetComponent<SpriteRenderer>().sprite.texture;
                row.terrainPixel = texture.GetPixel(texture.width / 2, texture.height / 4);
                row.surface = new float[25];
                for (int i = 0; i < row.surface.Length; i++) row.surface[i] = ground.SurfaceHeightAt(-6 + i * 0.5f);
            }
            foreach (var animator in FindObjectsByType<Animator>())
                if (animator.name.StartsWith("BasicExplosion", StringComparison.Ordinal)) row.effects++;
            foreach (var renderer in FindObjectsByType<SpriteRenderer>())
                if (renderer.enabled && renderer.transform.parent != null && renderer.transform.parent.name == "Authoritative projectile display")
                { row.localProjectileRenderers++; row.projectileSprite = renderer.sprite != null ? renderer.sprite.name : "null"; row.projectileVisualAngle = renderer.transform.eulerAngles.z; }
            foreach (var projectile in FindObjectsByType<Projectile>())
            { row.projectileType = projectile.name; var visual = Array.Find(projectile.GetComponentsInChildren<SpriteRenderer>(), value => value.enabled); row.projectileSprite = visual != null && visual.sprite != null ? visual.sprite.name : "null"; if (visual != null) row.projectileVisualAngle = visual.transform.eulerAngles.z; }
            var features=FindAnyObjectByType<LanBattleFeatures>();
            if(features!=null&&features.Latest!=null)
            {var f=features.Latest;row.featureSequence=f.sequence;row.featureSession=f.session;row.shieldZero=f.shield0;row.shieldOne=f.shield1;
             row.timer=f.remaining;row.featureMatch=f.match;row.fragments=f.fragments.Length;row.ammunition=f.ammo;row.items=f.items;row.scoreZero=f.score0;}
            foreach(var sprite in FindObjectsByType<SpriteRenderer>())if(sprite.name=="Authoritative fragment display")row.fragmentDisplays++;
            File.AppendAllText(output, JsonUtility.ToJson(row) + Environment.NewLine);
        }
    }
}
#endif
