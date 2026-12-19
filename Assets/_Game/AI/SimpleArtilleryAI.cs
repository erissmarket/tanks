using System;
using System.Collections;
using Stopwatch = System.Diagnostics.Stopwatch;
using TankGame.Tank;
using TankGame.Core;
using TankGame.Data;
using TankGame.Player;
using UnityEngine;

namespace TankGame.AI
{
    public sealed class SimpleArtilleryAI : MonoBehaviour
    {
        [SerializeField] private GameplayActionController gameplayActions = null;
        [SerializeField] private GameManager gameManager = null;
        [SerializeField] private TurnManager turnManager = null;
        [SerializeField] private PlayerControllerBase playerController = null;
        [SerializeField] private Transform muzzle = null;
        [SerializeField] private Transform aimReferenceFrame = null;
        [SerializeField] private Transform target = null;
        [SerializeField] private WeaponData weaponData = null;
        [SerializeField, Min(0f)] private float thinkDelay = 0.5f;
        // Retain legacy scene data; the session profile now supplies the shot error.
        [SerializeField, HideInInspector] private float angleErrorRange = 2f;
        [SerializeField, HideInInspector] private float minAimAngle = 10f;
        [SerializeField, HideInInspector] private float maxAimAngle = 170f;
        private bool pendingShot;
        private bool firedThisTurn;
        private float fireTime;
        private AIDifficultyProfile difficultyProfile;
        private AIShotPlanner planner;
        private IEnumerator search;
        private TankAim tankAim;
        private HealthComponent ownHealth, targetHealth;
        private readonly Stopwatch planningClock = new Stopwatch();
        [SerializeField, Range(1f, 8f)] private float planningMillisecondsPerFrame = 3f;
        public AIShotPlan? LastPlan { get; private set; }
        public bool IsPlanning => search != null;
        public AIDifficulty Difficulty { get; private set; }

        private void Awake()
        {
            Difficulty = GameSessionConfiguration.Difficulty;
            difficultyProfile = AIDifficultyProfile.For(Difficulty);
        }

        private void Start()
        {
            if (gameplayActions == null || gameManager == null || turnManager == null || playerController == null
                || muzzle == null || aimReferenceFrame == null || target == null || weaponData == null
                || weaponData.ProjectilePrefab == null || weaponData.ProjectilePrefab.GetComponent<Rigidbody2D>() == null)
                throw new InvalidOperationException("Assign all SimpleArtilleryAI references and a physics projectile weapon.");
            tankAim = playerController.GetComponent<TankAim>();
            ownHealth = playerController.GetComponent<HealthComponent>();
            targetHealth = target.GetComponentInParent<HealthComponent>();
            if (targetHealth == null) targetHealth = target.GetComponentInChildren<HealthComponent>();
            if (tankAim == null || ownHealth == null || targetHealth == null)
                throw new InvalidOperationException("AI requires its tank aim/health and the target's health.");
            ValidateConfiguration();
            ScheduleTurn();
        }

        private void OnEnable()
        {
            if (!GameSessionConfiguration.HasComputer) { enabled = false; return; }
            if (gameManager != null)
            {
                gameManager.StateChanged += OnStateChanged;
                ScheduleTurn();
            }
        }

        private void OnDisable()
        {
            pendingShot = false;
            CancelSearch();
            if (gameManager != null) gameManager.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(MatchState previous, MatchState current)
        {
            pendingShot = false;
            CancelSearch();
            if (current == MatchState.Starting) LastPlan = null;
            if (current == MatchState.TurnActive) ScheduleTurn();
        }

        private void ScheduleTurn()
        {
            if (!CanAct()) return;
            firedThisTurn = false;
            LastPlan = null;
            pendingShot = true;
            fireTime = Time.time + (GameSessionConfiguration.Mode == GameMode.RealTimeVsComputer ? difficultyProfile.LiveThinkSeconds : thinkDelay);
        }

        private bool CanAct()
        {
            return GameSessionConfiguration.HasComputer && isActiveAndEnabled && gameManager != null && turnManager != null && playerController != null
                && gameManager.CurrentState == MatchState.TurnActive
                && (GameSessionConfiguration.Mode == GameMode.RealTimeVsComputer || turnManager.CurrentPlayerIndex == playerController.PlayerIndex)
                && playerController.CanAct;
        }

        private void Update()
        {
            if (GameSessionConfiguration.Mode == GameMode.RealTimeVsComputer && !pendingShot && CanAct()
                && gameplayActions.ReloadRemaining(playerController.PlayerIndex) <= 0f)
                ScheduleTurn();
            if (!pendingShot || firedThisTurn) return;
            if (!CanAct()) { pendingShot = false; CancelSearch(); return; }
            if (Time.time < fireTime || tankAim == null) return;
            int index = playerController.PlayerIndex;
            if (search == null)
            {
                float timeout = BattleCatalog.Rules != null ? BattleCatalog.Rules.shotTimeoutSeconds : 15;
                var equipped = playerController.GetComponent<TankGame.Weapons.WeaponController>();
                planner = new AIShotPlanner(tankAim, muzzle, ownHealth, targetHealth,
                    slot => gameplayActions.GetAmmunition(index, slot), equipped != null ? equipped.CurrentWeapon : weaponData, timeout);
                search = planner.Search();
            }
            planningClock.Restart();
            bool complete = false;
            do
            {
                if (!search.MoveNext()) { complete = true; break; }
            } while (planningClock.Elapsed.TotalMilliseconds < planningMillisecondsPerFrame);
            if (!complete) return;
            var decision = planner.BestPlan;
            CancelSearch(); pendingShot = false; firedThisTurn = true;
            if (!decision.HasValue || !CanAct()) return;
            LastPlan = decision;
            var selected = decision.Value;
            if (selected.WeaponIndex >= 0) gameplayActions.SelectWeapon(index, selected.WeaponIndex);
            if (!CanAct()) return;
            var weapon = playerController.GetComponent<TankGame.Weapons.WeaponController>().CurrentWeapon;
            float aimError = UnityEngine.Random.Range(-1f, 1f);
            if (Difficulty == AIDifficulty.Easy)
                aimError = (aimError < 0 ? -1 : 1) * Mathf.Lerp(.32f, 1f, Mathf.Abs(aimError));
            float angle = difficultyProfile.ApplyAngle(selected.Angle, aimError, tankAim.MinimumAimAngle, tankAim.MaximumAimAngle);
            float power = difficultyProfile.ApplyPowerError(weapon, selected.Power, UnityEngine.Random.Range(-1f, 1f));
            gameplayActions.Aim(index, angle);
            if (CanAct()) gameplayActions.Fire(index, tankAim.WorldAimDirection, power);
        }

        private void CancelSearch()
        {
            (search as IDisposable)?.Dispose();
            planner?.Dispose();
            search = null; planner = null;
        }

        private void OnValidate() => ValidateConfiguration();

        private void ValidateConfiguration()
        {
            if (float.IsNaN(thinkDelay) || float.IsInfinity(thinkDelay)) thinkDelay = 0.5f;
            if (float.IsNaN(minAimAngle) || float.IsInfinity(minAimAngle)) minAimAngle = 10f;
            if (float.IsNaN(maxAimAngle) || float.IsInfinity(maxAimAngle)) maxAimAngle = 170f;
            thinkDelay = Mathf.Max(0f, thinkDelay);
            planningMillisecondsPerFrame = float.IsFinite(planningMillisecondsPerFrame) ? Mathf.Clamp(planningMillisecondsPerFrame, 1, 8) : 3;
            angleErrorRange = float.IsFinite(angleErrorRange) ? Mathf.Clamp(angleErrorRange, 0f, 10f) : 2f;
            minAimAngle = Mathf.Clamp(minAimAngle, -180f, 180f);
            maxAimAngle = Mathf.Clamp(maxAimAngle, minAimAngle, 180f);
        }
    }
}
