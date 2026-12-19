using System;
using System.Collections.Generic;
using TankGame.AI;
using TankGame.Core;
using TankGame.Presentation;
using TankGame.Projectiles;
using TankGame.Tank;
using TankGame.Terrain;
using TankGame.Testing;
using TankGame.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TankGame.Multiplayer
{
    /// <summary>Opt-in test-scene composition. The offline scene does not use this component.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class LanGameplaySession : MonoBehaviour
    {
        [SerializeField] private NgoMultiplayerService service;
        [SerializeField] private TankGameNetworkAdapter adapter;
        [SerializeField] private TankGameStateStream stream;
        [SerializeField] private GameManager game;
        [SerializeField] private TurnManager turns;
        [SerializeField] private MatchFlowController flow;
        [SerializeField] private GameplayActionController actions;
        [SerializeField] private BackendTestBootstrap bootstrap;
        [SerializeField] private SimpleArtilleryAI ai;
        [SerializeField] private IntegratedInput offlineInput;
        [SerializeField] private IntegratedHud offlineHud;
        [SerializeField] private BackendTestDiagnostics diagnostics;
        [SerializeField] private TankController playerZero, playerOne;
        [SerializeField] private Transform aimPivotZero, aimPivotOne;
        [SerializeField] private DestructibleTerrain terrain;
        [SerializeField] private Sprite projectileSprite;
        [SerializeField] private Image playerFill, enemyFill;
        [SerializeField] private Text playerLabel, enemyLabel, turnLabel;
        private bool used;
        private bool quitting;
        private GameObject replicaProjectile;
        private Transform replicaVisual;
        private ulong replicaShot;
        private readonly List<GameObject> replicaEffects = new List<GameObject>();
        public NgoMultiplayerService Service => service;
        public TankGameNetworkAdapter Adapter => adapter;
        public TankGameStateStream Stream => stream;
        public LanAimStream AimStream { get; private set; }
        public LanAimPresentation AimPresentation { get; private set; }
        public LanRematchController Rematch { get; private set; }

        private void Awake()
        {
            Rematch = gameObject.AddComponent<LanRematchController>(); Rematch.Initialize(this);
            AimStream = gameObject.AddComponent<LanAimStream>(); AimStream.Initialize(service, adapter, playerZero.GetComponent<TankAim>(), playerOne.GetComponent<TankAim>());
            AimPresentation = gameObject.AddComponent<LanAimPresentation>(); AimPresentation.Initialize(this, AimStream, aimPivotZero, aimPivotOne);
            bootstrap.enabled = false; ai.enabled = false;
            offlineInput.enabled = false; offlineHud.enabled = false;
            diagnostics.enabled = false;
            SetSimulation(false);
            foreach (var button in gameObject.scene.GetRootGameObjects())
                foreach (var control in button.GetComponentsInChildren<Button>(true)) control.gameObject.SetActive(false);
            stream.SnapshotReceived += OnSnapshot;
            stream.PresentationReceived += OnPresentation;
            stream.ObservationReset += ResetObservation;
        }

        private void Update()
        {
            if (service.IsHost && flow.IsRealTime && game.CurrentState == MatchState.TurnActive)
                flow.SetPaused(!adapter.HasPlayingPeers);
        }

        private void SetSimulation(bool enabled)
        {
            game.enabled = enabled; turns.enabled = enabled; flow.enabled = enabled; actions.enabled = enabled;
            terrain.GetComponent<PolygonCollider2D>().enabled = enabled;
            foreach (var tank in new[] { playerZero, playerOne })
            {
                tank.GetComponent<Rigidbody2D>().simulated = enabled;
                tank.GetComponent<TankMotor>().enabled = enabled;
                tank.GetComponent<TankAim>().enabled = enabled;
                tank.GetComponent<TankGame.Weapons.WeaponController>().enabled = enabled;
                tank.GetComponent<HealthComponent>().enabled = enabled;
                tank.GetComponent<BackendTestPlayerController>().enabled = enabled;
                foreach (var collider in tank.GetComponentsInChildren<Collider2D>(true)) collider.enabled = enabled;
            }
        }

        public bool StartHost(int port = 7777)
        {
            if (used) throw new InvalidOperationException("Reload this test scene for a fresh match/session.");
            if (port < 1 || port > 65535) throw new ArgumentOutOfRangeException(nameof(port));
            SetSimulation(true);
            service.ConfigureProtocol(GameplayNetworkCommand.ProtocolVersion);
            var first = playerZero.GetComponent<BackendTestPlayerController>();
            var second = playerOne.GetComponent<BackendTestPlayerController>();
            first.Initialize(0); second.Initialize(1);
            adapter.Initialize(service, game, turns, flow, actions, first, second);
            stream.Initialize(service, adapter, game, turns, flow, playerZero, playerOne, terrain);
            used = true;
            bool started = service.StartHost(port);
            if (started) bootstrap.enabled = true;
            return started;
        }

        public bool Connect(string ip, int port = 7777)
        {
            if (used) throw new InvalidOperationException("Reload this test scene for a fresh match/session.");
            // Validation occurs before initialization, so a typo does not consume the session.
            ip = ip?.Trim();
            if (string.IsNullOrEmpty(ip) || ip.Split('.').Length != 4
                || !System.Net.IPAddress.TryParse(ip, out var address)
                || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork
                || address.ToString() != ip || address.GetAddressBytes()[0] == 0 || address.GetAddressBytes()[0] >= 224)
                throw new ArgumentException("Enter a valid IPv4 unicast address.");
            if (port < 1 || port > 65535) throw new ArgumentOutOfRangeException(nameof(port));
            service.ConfigureProtocol(GameplayNetworkCommand.ProtocolVersion);
            adapter.Initialize(service);
            stream.Initialize(service, adapter);
            used = true;
            return service.StartClient(ip, port);
        }

        public void Disconnect() => service.Disconnect();

        internal Vector2 ConstrainLocalAim(Vector2 direction) => (adapter.LocalPlayerIndex == 1 ? playerOne : playerZero)
            .GetComponent<TankAim>().ConstrainWorldDirection(direction);
        internal TrajectoryShot PreviewLocalShot(Vector2 direction, float power)
        {
            int slot = adapter.LocalPlayerIndex;
            if (slot < 0 || !adapter.CanSubmit) throw new InvalidOperationException("Only the local active player can preview a shot.");
            var tank = slot == 0 ? playerZero : playerOne;
            var selected = service.IsHost ? tank.GetComponent<TankGame.Weapons.WeaponController>().CurrentWeapon
                : WeaponCatalog.Get(slot == 0 ? stream.Latest.PlayerZero.WeaponIndex : stream.Latest.PlayerOne.WeaponIndex);
            return TrajectoryShot.From(selected,
                tank.GetComponent<TankAim>(), bootstrap.MuzzleAt(slot), direction, power);
        }

        /// <summary>Legacy host entry point now offers consent; both players must agree before restart.</summary>
        public bool RestartMatch() => service.IsHost && Rematch.RequestRematch();

        internal bool StartAgreedRematch()
        {
            if (!service.IsHost || !service.IsConnected || adapter.SessionAborted || !adapter.HasPlayingPeers
                || !Rematch.IsStarting || !Rematch.HostReady || !Rematch.ClientReady || game.CurrentState != MatchState.MatchEnded)
                return false;
            ResetLocalInput();
            bootstrap.RestartTestMatch();
            return true;
        }

        private void ResetLocalInput()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var control in root.GetComponentsInChildren<GameplayTouchControls>(true)) control.ResetForMatch();
        }

        private void OnPresentation(GameplayPresentationEvent entry)
        {
            if (service.IsHost) return;
            if (entry.Kind == GameplayPresentationKind.TerrainCarved)
            {
                terrain.Carve(entry.Position, entry.Radius);
                return;
            }
            if (entry.IsReplay) return;
            var presentation = WeaponCatalog.Get(entry.WeaponIndex).ProjectilePrefab.GetComponent<ProjectilePresentation>();
            if (presentation == null || presentation.ExplosionVisual == null) return;
            var effect = Instantiate(presentation.ExplosionVisual, entry.Position, Quaternion.identity);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(effect, gameObject.scene);
            effect.transform.localScale *= Mathf.Clamp(entry.Radius * .65f, .8f, 1.75f);
            var animator = effect.GetComponent<Animator>();
            animator.Play("Base Layer.Explode", 0, 0f); animator.Update(0f);
            replicaEffects.RemoveAll(value => value == null);
            replicaEffects.Add(effect);
            Destroy(effect, 0.6f);
        }

        private void ResetObservation()
        {
            if (quitting || !isActiveAndEnabled || service == null || service.IsHost) return;
            ResetLocalInput();
            if (replicaProjectile != null) Destroy(replicaProjectile);
            foreach (var effect in replicaEffects) if (effect != null) Destroy(effect);
            replicaEffects.Clear();
            if (terrain != null && terrain.GetComponent<SpriteRenderer>() != null
                && terrain.GetComponent<PolygonCollider2D>() != null) terrain.ResetSurface();
            if (turnLabel != null) turnLabel.text = service.IsConnected ? "WAITING FOR HOST" : "DISCONNECTED";
        }

        private void OnSnapshot(GameplayNetworkState state)
        {
            if (!service.IsHost)
            {
                ApplyPose(playerZero.transform, aimPivotZero, state.PlayerZero);
                ApplyPose(playerOne.transform, aimPivotOne, state.PlayerOne);
                if (state.ProjectileActive)
                {
                    if (replicaProjectile == null || replicaShot != state.Shot)
                    {
                        if (replicaProjectile != null) Destroy(replicaProjectile);
                        replicaProjectile = new GameObject("Authoritative projectile display");
                        replicaVisual = null;
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(replicaProjectile, gameObject.scene);
                        replicaShot = state.Shot;
                        var prefab = WeaponCatalog.Get(state.ProjectileWeapon).ProjectilePrefab;
                        var presentation = prefab.GetComponent<ProjectilePresentation>();
                        replicaProjectile.transform.localScale = prefab.transform.localScale;
                        // Copy renderers only. A client replica never instantiates projectile physics or damage scripts.
                        foreach (var source in prefab.GetComponentsInChildren<SpriteRenderer>())
                        {
                            var visual = new GameObject(source.name); visual.transform.SetParent(replicaProjectile.transform, false);
                            visual.transform.localPosition = prefab.transform.InverseTransformPoint(source.transform.position);
                            visual.transform.localRotation = Quaternion.Inverse(prefab.transform.rotation) * source.transform.rotation;
                            visual.transform.localScale = new Vector3(source.transform.lossyScale.x / prefab.transform.lossyScale.x,
                                source.transform.lossyScale.y / prefab.transform.lossyScale.y, 1);
                            var sprite = visual.AddComponent<SpriteRenderer>(); sprite.sprite = source.sprite;
                            sprite.enabled = source.enabled;
                            sprite.color = source.color; sprite.sharedMaterial = source.sharedMaterial;
                            sprite.sortingLayerID = source.sortingLayerID; sprite.sortingOrder = source.sortingOrder;
                            sprite.flipX = source.flipX; sprite.flipY = source.flipY;
                            if (presentation != null && source.transform == presentation.Visual)
                            {
                                replicaVisual = visual.transform;
                                replicaVisual.localScale = Vector3.one * (ProjectilePresentation.DisplayScale(source, false)
                                    / Mathf.Max(.01f, Mathf.Abs(prefab.transform.localScale.x)));
                            }
                        }
                        if (replicaProjectile.GetComponentsInChildren<SpriteRenderer>().Length == 0)
                            replicaProjectile.AddComponent<SpriteRenderer>().sprite = projectileSprite;
                    }
                    replicaProjectile.transform.position = state.ProjectilePosition;
                    replicaProjectile.transform.rotation = Quaternion.Euler(0, 0, state.ProjectileRotation);
                    if (replicaVisual != null && state.ProjectileVelocity.sqrMagnitude > .000001f)
                        replicaVisual.rotation = Quaternion.Euler(0, 0,
                            Mathf.Atan2(state.ProjectileVelocity.y, state.ProjectileVelocity.x) * Mathf.Rad2Deg);
                }
                else if (replicaProjectile != null) Destroy(replicaProjectile);
            }
            playerFill.fillAmount = state.PlayerZero.Health / state.PlayerZero.MaxHealth;
            enemyFill.fillAmount = state.PlayerOne.Health / state.PlayerOne.MaxHealth;
            playerLabel.text = "PLAYER " + Mathf.RoundToInt(playerFill.fillAmount * 100) + "%";
            enemyLabel.text = "ENEMY " + Mathf.RoundToInt(enemyFill.fillAmount * 100) + "%";
            turnLabel.text = state.State == MatchState.MatchEnded
                ? state.Outcome == -2 ? "MATCH ENDED" : state.Outcome == -1 ? "DRAW" : "PLAYER " + state.Outcome + " WINS"
                : state.State == MatchState.TurnActive ? state.CurrentPlayer == -1 ? "LIVE BATTLE" : "PLAYER " + state.CurrentPlayer + " TURN" : state.State.ToString();
        }

        private static void ApplyPose(Transform root, Transform aimPivot, NetworkTankState state)
        {
            root.SetPositionAndRotation(state.Position, Quaternion.Euler(0, 0, state.Rotation));
            aimPivot.localRotation = Quaternion.Euler(0, 0, state.Aim);
        }

        private void OnApplicationQuit() => quitting = true;

        private void OnDestroy()
        {
            stream.SnapshotReceived -= OnSnapshot;
            stream.PresentationReceived -= OnPresentation;
            stream.ObservationReset -= ResetObservation;
            if (replicaProjectile != null) Destroy(replicaProjectile);
        }
    }
}
