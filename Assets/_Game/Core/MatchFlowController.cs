using System;
using System.Collections.Generic;
using TankGame.Player;
using TankGame.Projectiles;
using UnityEngine;

namespace TankGame.Core
{
    public sealed class MatchFlowController : MonoBehaviour
    {
        private GameManager gameManager;
        private TurnManager turnManager;
        private readonly IPlayerController[] players = new IPlayerController[2];
        private readonly HealthComponent[] health = new HealthComponent[2];
        private readonly Action[] deathHandlers = new Action[2];
        private Projectile activeProjectile;
        private ShotContext activeShot;
        private readonly HashSet<ShotContext> liveShots = new HashSet<ShotContext>();
        private readonly float[] reload = new float[2];
        public bool IsRealTime { get; private set; }
        public float ReloadRemaining(int playerIndex) => reload[playerIndex];

        internal void ConfigureRealTime(bool value)
        {
            if (matchRunning) throw new InvalidOperationException("Configure the battle style before starting.");
            IsRealTime = value;
        }

        private void CompleteLiveShot(ShotContext shot)
        {
            shot.Completed -= CompleteLiveShot;
            liveShots.Remove(shot);
        }

        private void CancelLiveShots()
        {
            foreach (var shot in liveShots)
            {
                shot.Completed -= CompleteLiveShot;
                shot.Cancel();
            }
            liveShots.Clear();
        }
        private MatchRules rules;
        private bool resolving;
        private float shotElapsed, settleElapsed;
        private readonly int[] scores = new int[2];
        private readonly float[] creditedDamage = new float[2], startingHealth = new float[2];
        public MatchEndReason EndReason { get; private set; }
        public float RemainingTurnSeconds { get; private set; }
        public int CompletedTurns { get; private set; }
        public int MatchNumber { get; private set; }
        public bool IsPaused { get; private set; }
        public MatchRules Rules => rules;
        public int GetScore(int index) => index >= 0 && index < 2 ? scores[index] : throw new ArgumentOutOfRangeException(nameof(index));
        public void ConfigureRules(MatchRules value)
        {
            if (matchRunning) throw new InvalidOperationException("Configure rules before the match.");
            rules = value != null ? value : throw new ArgumentNullException(nameof(value));
            rules.Validate();
        }
        public void SetPaused(bool paused) { IsPaused = paused; }
        public void Surrender(int index)
        {
            if (!matchRunning || index < 0 || index > 1) throw new InvalidOperationException("No active player to surrender.");
            FinalResult = new MatchResult(1-index,index); EndReason = MatchEndReason.Surrender; EndMatch();
        }
        private bool matchRunning;
        private bool coordinating;
        private bool endingMatch;
        private bool completionPending;
        private bool deathPending;
        private bool matchEndedNotified;
        private int matchGeneration;

        public MatchResult FinalResult { get; private set; }

        // Null result means the match was ended without a health-based outcome.
        public event Action<MatchResult> MatchEnded;

        /// <summary>Registers both players in either order, before starting a match.</summary>
        public void Initialize(GameManager gameManager, TurnManager turnManager,
            IPlayerController firstPlayer, IPlayerController secondPlayer)
        {
            if (matchRunning || coordinating || endingMatch)
                throw new InvalidOperationException("End the match before replacing its dependencies.");
            if (gameManager == null)
                throw new ArgumentNullException(nameof(gameManager));
            if (turnManager == null)
                throw new ArgumentNullException(nameof(turnManager));
            ValidatePlayer(firstPlayer, nameof(firstPlayer));
            ValidatePlayer(secondPlayer, nameof(secondPlayer));
            if (firstPlayer.PlayerIndex == secondPlayer.PlayerIndex)
                throw new ArgumentException("Register exactly one player with index 0 and one with index 1.");

            coordinating = true;
            try
            {
                UnsubscribeHealth();
                Array.Clear(health, 0, health.Length);
                DisablePlayers();
                this.gameManager = gameManager;
                this.turnManager = turnManager;
                players[firstPlayer.PlayerIndex] = firstPlayer;
                players[secondPlayer.PlayerIndex] = secondPlayer;
                DisablePlayers();
            }
            finally
            {
                coordinating = false;
            }
        }

        public void RegisterHealth(int playerIndex, HealthComponent healthComponent)
        {
            if (gameManager == null || turnManager == null)
                throw new InvalidOperationException("Initialize the coordinator before registering health.");
            if (matchRunning || coordinating || endingMatch)
                throw new InvalidOperationException("Register health before starting a match or after ending it.");
            if (playerIndex < 0 || playerIndex > 1)
                throw new ArgumentOutOfRangeException(nameof(playerIndex), "Player indices must be 0 and 1.");
            if (healthComponent == null)
                throw new ArgumentNullException(nameof(healthComponent));
            if (!ReferenceEquals(health[playerIndex], null) || health[1 - playerIndex] == healthComponent)
                throw new ArgumentException("Each player must register a distinct health component exactly once.");

            health[playerIndex] = healthComponent;
        }

        /// <summary>The match owner must ResetHealth on both players before restarting; this method does not reset health.</summary>
        public void StartMatch()
        {
            ValidateRegistration();
            ValidateHealth();
            if (!isActiveAndEnabled || matchRunning || coordinating || endingMatch
                || (gameManager.CurrentState != MatchState.None && gameManager.CurrentState != MatchState.MatchEnded))
                throw new InvalidOperationException("Start an enabled coordinator from None or MatchEnded.");
            if (health[0].CurrentHealth <= 0f || health[1].CurrentHealth <= 0f)
                throw new InvalidOperationException("Reset both players' health before starting a match.");

            coordinating = true;
            try
            {
                DetachProjectile();
                completionPending = false;
                deathPending = false;
                FinalResult = null;
                EndReason = MatchEndReason.None;
                resolving = false; IsPaused = false; CompletedTurns = 0; MatchNumber++;
                Array.Clear(reload, 0, reload.Length);
                Array.Clear(scores,0,scores.Length);
                Array.Clear(creditedDamage,0,creditedDamage.Length);
                for(int i=0;i<2;i++)startingHealth[i]=health[i].CurrentHealth;
                matchEndedNotified = false;
                matchRunning = true;
                SubscribeHealth();
                DisablePlayers();
                if (!matchRunning)
                    return;
                gameManager.ChangeState(MatchState.Starting);
                if (!matchRunning)
                    return;
                turnManager.StartFirstTurn();
                if (matchRunning && !deathPending)
                {
                    if (IsRealTime)
                    {
                        RemainingTurnSeconds = 120f;
                        players[0].EnableControl();
                        players[1].EnableControl();
                        gameManager.ChangeState(MatchState.TurnActive);
                    }
                    else ActivateCurrentTurn();
                }
            }
            finally
            {
                coordinating = false;
            }
        }

        /// <summary>Register the initialized projectile returned by WeaponController.Fire immediately.</summary>
        public void NotifyProjectileFired(Projectile projectile, float reloadSeconds = 2.8f)
        {
            ValidateRegistration();
            if (IsRealTime)
            {
                var shot = projectile != null ? projectile.Shot : null;
                if (!matchRunning || IsPaused || deathPending || gameManager.CurrentState != MatchState.TurnActive
                    || !float.IsFinite(reloadSeconds) || reloadSeconds < .5f
                    || shot == null || shot.OwnerPlayerIndex < 0 || shot.OwnerPlayerIndex >= reload.Length
                    || shot.IsComplete || shot.IsCancelled || reload[shot.OwnerPlayerIndex] > 0f
                    || !liveShots.Add(shot))
                    throw new InvalidOperationException("Cannot register this shot while reloading or outside live combat.");
                reload[shot.OwnerPlayerIndex] = reloadSeconds;
                shot.Completed += CompleteLiveShot;
                return;
            }
            if (!matchRunning || coordinating || endingMatch
                || gameManager.CurrentState != MatchState.TurnActive || activeShot != null)
                throw new InvalidOperationException("A projectile can only be registered during an active turn.");
            if (projectile == null)
                throw new ArgumentNullException(nameof(projectile));
            if (!projectile.IsInitialized || projectile.IsFinished || !projectile.isActiveAndEnabled
                || projectile.OwnerPlayerIndex != turnManager.CurrentPlayerIndex)
                throw new ArgumentException("Use an active, initialized projectile belonging to the current player.", nameof(projectile));

            int firingPlayerIndex = turnManager.CurrentPlayerIndex;
            coordinating = true;
            try
            {
                activeProjectile = projectile;
                activeShot = projectile.Shot;
                if (activeShot == null || activeShot.IsComplete || activeShot.IsCancelled) throw new ArgumentException("Projectile shot is not active.");
                activeShot.Completed += OnShotCompleted;
                shotElapsed = 0;
                DisablePlayers();
                if (matchRunning)
                    gameManager.ChangeState(MatchState.ProjectileFlying);
                coordinating = false;
                if (completionPending && matchRunning)
                {
                    completionPending = false;
                    OnProjectileCompleted(activeProjectile);
                }
            }
            catch (Exception registrationError)
            {
                coordinating = true;
                completionPending = false;
                DetachProjectile();
                try
                {
                    if (matchRunning)
                    {
                        if (gameManager.CurrentState == MatchState.TurnActive && !projectile.IsFinished
                            && turnManager.CurrentPlayerIndex == firingPlayerIndex)
                        {
                            players[turnManager.CurrentPlayerIndex].EnableControl();
                            if (!players[turnManager.CurrentPlayerIndex].CanAct)
                                throw new InvalidOperationException("Could not restore active player control.");
                        }
                        else
                        {
                            EndMatch();
                        }
                    }
                }
                catch (Exception recoveryError)
                {
                    try { EndMatch(); }
                    catch (Exception endError)
                    {
                        throw new AggregateException(registrationError, recoveryError, endError);
                    }
                    throw new AggregateException(registrationError, recoveryError);
                }
                throw;
            }
            finally
            {
                coordinating = false;
            }
        }

        public void EndMatch()
        {
            if (endingMatch || matchEndedNotified)
                return;
            if (gameManager == null)
                throw new InvalidOperationException("Initialize the coordinator before ending a match.");

            endingMatch = true;
            try
            {
                matchRunning = false;
                completionPending = false;
                var cancelled = activeShot;
                DetachProjectile();
                cancelled?.Cancel();
                CancelLiveShots();
                resolving = false; IsPaused = false;
                if (EndReason == MatchEndReason.None) EndReason = MatchEndReason.Cancelled;
                if (FinalResult != null && rules != null)
                {
                    if (FinalResult.IsDraw) { scores[0] += rules.drawScore; scores[1] += rules.drawScore; }
                    else
                    {
                        int winner=FinalResult.WinnerPlayerIndex.Value;
                        scores[winner] += rules.winScore + Mathf.FloorToInt(rules.survivalScore * Mathf.Clamp01(health[winner].CurrentHealth / health[winner].MaxHealth));
                    }
                }
                if(EndReason==MatchEndReason.Cancelled)Array.Clear(scores,0,scores.Length);
                else if(EndReason==MatchEndReason.Surrender && FinalResult!=null)scores[FinalResult.LoserPlayerIndex.Value]=0;
                UnsubscribeHealth();
                deathPending = false;
                var errors = new List<Exception>();
                foreach (IPlayerController player in players)
                {
                    if (player == null || (player is UnityEngine.Object unityPlayer && unityPlayer == null))
                        continue;
                    try { player.DisableControl(); }
                    catch (Exception error) { errors.Add(error); }
                }
                try { gameManager.ChangeState(MatchState.MatchEnded); }
                catch (Exception error) { errors.Add(error); }
                matchEndedNotified = true;
                Action<MatchResult> handlers = MatchEnded;
                if (handlers != null)
                {
                    foreach (Action<MatchResult> handler in handlers.GetInvocationList())
                    {
                        try { handler(FinalResult); }
                        catch (Exception error) { errors.Add(error); }
                    }
                }
                if (errors.Count > 0)
                    throw new AggregateException("Match ended, but a lifecycle callback failed.", errors);
            }
            finally
            {
                endingMatch = false;
            }
        }

        private void OnProjectileCompleted(Projectile projectile)
        {
            if (!matchRunning || projectile != activeProjectile)
                return;

            if (coordinating)
            {
                completionPending = true;
                return;
            }

            coordinating = true;
            try
            {
                // Clear identity and subscription before invoking external callbacks.
                DetachProjectile();
                gameManager.ChangeState(MatchState.Resolving);
                if (!matchRunning)
                    return;
                if (TryEndFromHealth())
                    return;
                resolving = true; settleElapsed = 0;
                if (rules == null) ResolveNextTurn();
            }
            catch (Exception completionError)
            {
                try { EndMatch(); }
                catch (Exception endError) { throw new AggregateException(completionError, endError); }
                throw;
            }
            finally
            {
                coordinating = false;
            }
        }

        private void OnShotCompleted(ShotContext shot)
        {
            if (!ReferenceEquals(shot,activeShot)) return;
            OnProjectileCompleted(activeProjectile);
        }

        private void ResolveNextTurn()
        {
            resolving = false;
            if (!matchRunning || TryEndFromHealth()) return;
            CompletedTurns++;
            if (rules != null && CompletedTurns >= rules.maximumTurns)
            {
                FinalResult = new MatchResult(null,null); EndReason = MatchEndReason.TurnLimit; EndMatch(); return;
            }
            ValidateRegistration(); DisablePlayers();
            if (!matchRunning) return;
            turnManager.AdvanceTurn();
            if (matchRunning) ActivateCurrentTurn();
        }

        private float? lavaFloorY;

        internal void ConfigureLavaFloor(float surfaceY) => lavaFloorY = surfaceY;

        private bool HasFallen(HealthComponent tank)
        {
            float y = tank.transform.position.y;
            if (y < rules.killY) return true;
            if (!lavaFloorY.HasValue) return false;
            var tracks = tank.GetComponent<CapsuleCollider2D>();
            return (tracks != null && tracks.enabled ? tracks.bounds.min.y : y) <= lavaFloorY.Value;
        }

        public void AdvanceSimulation(float dt)
        {
            if (!float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
            if (!matchRunning || IsPaused || rules == null || coordinating) return;
            // Both falls are evaluated before resolving the result, independent of callback order.
            for (int i=0;i<2;i++) if (health[i] != null && health[i].CurrentHealth > 0 && HasFallen(health[i]))
            { EndReason = MatchEndReason.Fall; health[i].Eliminate(); }
            if (!matchRunning) return;
            if (IsRealTime)
            {
                for (int i = 0; i < reload.Length; i++) reload[i] = Mathf.Max(0, reload[i] - dt);
                RemainingTurnSeconds = Mathf.Max(0, RemainingTurnSeconds - dt);
                if (RemainingTurnSeconds == 0 && !deathPending)
                {
                    FinalResult = new MatchResult(null, null);
                    EndReason = MatchEndReason.TurnLimit;
                    EndMatch();
                }
                return;
            }
            if (activeShot != null)
            {
                shotElapsed += dt;
                if (shotElapsed >= rules.shotTimeoutSeconds) activeShot.Cancel();
            }
            if (gameManager.CurrentState == MatchState.TurnActive)
            {
                RemainingTurnSeconds = Mathf.Max(0,RemainingTurnSeconds-dt);
                if (RemainingTurnSeconds == 0)
                { DisablePlayers(); gameManager.ChangeState(MatchState.Resolving); resolving = true; settleElapsed = 0; }
            }
            if (resolving && matchRunning)
            {
                settleElapsed += dt;
                bool settled = true;
                foreach (var value in health)
                { var body = value.GetComponent<Rigidbody2D>(); if (body != null && body.simulated && body.linearVelocity.sqrMagnitude > .04f) settled = false; }
                if (settleElapsed >= rules.maximumSettleSeconds || (settleElapsed >= rules.minimumSettleSeconds && settled)) ResolveNextTurn();
            }
        }

        private void Update() => AdvanceSimulation(Time.deltaTime);

        private void ActivateCurrentTurn()
        {
            if (deathPending)
                return;
            RemainingTurnSeconds = rules != null ? rules.turnSeconds : 0;
            players[turnManager.CurrentPlayerIndex].EnableControl();
            if (matchRunning && !deathPending)
                gameManager.ChangeState(MatchState.TurnActive);
        }

        private void SubscribeHealth()
        {
            UnsubscribeHealth();
            ExplosionDamage.DamageApplied += OnDamageApplied;
            int generation = ++matchGeneration;
            for (int index = 0; index < health.Length; index++)
            {
                deathHandlers[index] = () => OnPlayerDied(generation);
                health[index].Died += deathHandlers[index];
            }
        }

        private void OnDamageApplied(ShotContext shot, HealthComponent target, float loss)
        {
            if (!matchRunning || shot == null || (IsRealTime ? !liveShots.Contains(shot) : !ReferenceEquals(shot,activeShot)) || shot.IsCancelled || shot.OwnerPlayerIndex < 0 || shot.OwnerPlayerIndex > 1) return;
            int owner = shot.OwnerPlayerIndex;
            if (target == health[1-owner])
            {
                creditedDamage[owner]=Mathf.Min(startingHealth[1-owner],creditedDamage[owner]+loss);
                scores[owner]=Mathf.FloorToInt(creditedDamage[owner]+.0001f);
            }
        }

        private void UnsubscribeHealth()
        {
            ExplosionDamage.DamageApplied -= OnDamageApplied;
            for (int index = 0; index < health.Length; index++)
            {
                if (!ReferenceEquals(health[index], null) && deathHandlers[index] != null)
                    health[index].Died -= deathHandlers[index];
                deathHandlers[index] = null;
            }
        }

        private void OnPlayerDied(int generation)
        {
            if (!matchRunning || generation != matchGeneration || deathPending)
                return;

            deathPending = true;
            DisablePlayers();
            if (gameManager.CurrentState == MatchState.TurnActive || gameManager.CurrentState == MatchState.Starting)
                gameManager.ChangeState(MatchState.Resolving);
        }

        private void LateUpdate()
        {
            if (matchRunning && deathPending && !coordinating && activeShot == null && !IsPaused)
                TryEndFromHealth();
        }

        private bool TryEndFromHealth()
        {
            ValidateHealth();
            bool playerZeroDead = health[0].CurrentHealth <= 0f;
            bool playerOneDead = health[1].CurrentHealth <= 0f;
            if (!playerZeroDead && !playerOneDead)
            {
                deathPending = false;
                return false;
            }

            FinalResult = playerZeroDead && playerOneDead
                ? new MatchResult(null, null)
                : new MatchResult(playerZeroDead ? 1 : 0, playerZeroDead ? 0 : 1);
            if (EndReason == MatchEndReason.None) EndReason = MatchEndReason.Elimination;
            EndMatch();
            return true;
        }

        private void ValidateHealth()
        {
            if (health[0] == null || health[1] == null || health[0] == health[1])
                throw new InvalidOperationException("Register distinct health components for players 0 and 1 before starting.");
        }

        private void DisablePlayers()
        {
            foreach (IPlayerController player in players)
            {
                if (player != null && !(player is UnityEngine.Object unityPlayer && unityPlayer == null))
                    player.DisableControl();
            }
        }

        private void DetachProjectile()
        {
            if (activeShot != null) activeShot.Completed -= OnShotCompleted;
            activeShot = null;
            activeProjectile = null;
        }

        private void ValidateRegistration()
        {
            if (gameManager == null || turnManager == null)
                throw new InvalidOperationException("Initialize the coordinator with both managers and both players first.");
            for (int index = 0; index < players.Length; index++)
            {
                ValidatePlayer(players[index], "players");
                if (players[index].PlayerIndex != index)
                    throw new InvalidOperationException("Registered player indices changed; register players again before starting.");
            }
        }

        private static void ValidatePlayer(IPlayerController player, string parameterName)
        {
            if (player == null || (player is UnityEngine.Object unityPlayer && unityPlayer == null))
                throw new ArgumentNullException(parameterName, "Both players are required.");
            if (player.PlayerIndex < 0 || player.PlayerIndex > 1)
                throw new ArgumentOutOfRangeException(parameterName, "Player indices must be 0 and 1.");
        }

        private void OnDisable()
        {
            if (matchRunning && gameManager != null)
                EndMatch();
            else
            {
                var cancelled = activeShot;
                DetachProjectile();
                cancelled?.Cancel();
                CancelLiveShots();
                resolving = false; IsPaused = false;
                UnsubscribeHealth();
                DisablePlayers();
            }
        }
    }
}
