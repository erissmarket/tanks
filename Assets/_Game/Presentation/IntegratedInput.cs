using TankGame.Core;
using TankGame.Tank;
using TankGame.Testing;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TankGame.Presentation
{
    public sealed class IntegratedInput : MonoBehaviour
    {
        [SerializeField] private GameplayActionController actions = null;
        [SerializeField] private GameManager gameManager = null;
        [SerializeField] private TurnManager turns = null;
        [SerializeField] private BackendTestPlayerController player = null;
        [SerializeField] private BackendTestBootstrap bootstrap = null;
        [SerializeField] private TankAim aim = null;
        [SerializeField] private Transform barrel = null;
        [SerializeField] private float aimRate = 60f;
        [SerializeField] private Button[] holdButtons = null;
        private readonly bool[] held = new bool[5];
        private bool moving;
        private int pointerFrame = -1;
        private GameplayTouchControls controls, secondControls;
        private TrajectoryPreview secondPreview;
        private bool focused = true, paused;
        private TrajectoryPreview preview;
        private ulong turnGeneration;
        public int LocalPlayerIndex => GameSessionConfiguration.Mode == GameMode.LocalTwoPlayers ? turns.CurrentPlayerIndex : 0;
        private BackendTestPlayerController ActiveController => LocalPlayerIndex == 0 ? player
            : LocalPlayerIndex == 1 ? bootstrap.PlayerAt(1) : null;
        private TankAim ActiveAim => LocalPlayerIndex == 0 ? aim : bootstrap.PlayerAt(1).GetComponent<TankAim>();

        private void OnEnable()
        {
            if (gameManager != null) gameManager.StateChanged += OnStateChanged;
            if (controls == null) controls = gameObject.AddComponent<GameplayTouchControls>();
            controls.enabled = true;
            controls.Bind(() => CanAct, value => actions.Move(LocalPlayerIndex, value), StopIfAuthorized,
                (direction, power) => actions.Aim(LocalPlayerIndex, direction, power), Fire,
                direction => actions.ConstrainAimDirection(LocalPlayerIndex, direction),
                () => ActiveAim.WorldAimDirection, () => actions.GetMovementRemaining(Mathf.Max(0, LocalPlayerIndex)), true,
                ownership: () => turnGeneration, reload: () => actions.ReloadRemaining(Mathf.Max(0, LocalPlayerIndex)),
                splitLayout: true, sharedSlot: SharedBattle ? 0 : -1);
            if (SharedBattle)
            {
                var second = bootstrap.PlayerAt(1);
                var secondAim = second.GetComponent<TankAim>();
                if (secondControls == null) secondControls = gameObject.AddComponent<GameplayTouchControls>();
                secondControls.enabled = true;
                secondControls.Bind(() => CanActAs(1), value => actions.Move(1, value),
                    () => { if (CanActAs(1)) actions.Stop(1); },
                    (direction, power) => actions.Aim(1, direction, power),
                    () => FireFor(1, secondAim, secondControls.Power),
                    direction => actions.ConstrainAimDirection(1, direction),
                    () => secondAim.WorldAimDirection, () => actions.GetMovementRemaining(1), true,
                    ownership: () => turnGeneration, reload: () => actions.ReloadRemaining(1),
                    splitLayout: true, sharedSlot: 1);
                if (secondPreview == null) secondPreview = gameObject.AddComponent<TrajectoryPreview>();
                secondPreview.enabled = true;
                secondPreview.Bind(() => secondControls.CanInteract, () => actions.GetShotPreview(1, secondAim.WorldAimDirection, secondControls.Power));
            }
            if (preview == null) preview = gameObject.AddComponent<TrajectoryPreview>();
            preview.enabled = true;
            preview.Bind(() => CanAct && controls.CanInteract, () => actions.GetShotPreview(LocalPlayerIndex, ActiveAim.WorldAimDirection, controls.Power));
            foreach (var button in holdButtons) button.gameObject.SetActive(false);
        }

        private static bool SharedBattle => GameSessionConfiguration.Mode == GameMode.RealTimeLocal;
        internal bool CanActAs(int slot) => isActiveAndEnabled && focused && !paused && gameManager.CurrentState == MatchState.TurnActive
            && (GameSessionConfiguration.WantsRealTime || turns.CurrentPlayerIndex == slot)
            && bootstrap.PlayerAt(slot).CanAct;
        public bool CanAct => isActiveAndEnabled && focused && !paused && gameManager.CurrentState == MatchState.TurnActive
            && LocalPlayerIndex >= 0 && CanActAs(LocalPlayerIndex);
        public bool CanRestart => bootstrap.CanRestart;

        public void Hold(int command, bool pressed)
        {
            if (command < 0 || command >= held.Length) throw new System.ArgumentOutOfRangeException(nameof(command));
            pointerFrame = Time.frameCount;
            held[command] = pressed && CanAct;
            if (!pressed && command < 2 && moving)
            {
                if (CanAct) actions.Stop(LocalPlayerIndex);
                moving = false;
            }
        }

        public void Fire()
        {
            pointerFrame = Time.frameCount;
            if (!CanAct || actions.ReloadRemaining(LocalPlayerIndex) > 0f) return;
            FireFor(LocalPlayerIndex, ActiveAim, controls != null ? controls.Power : 1f);
        }

        private void FireFor(int slot, TankAim turret, float power)
        {
            if (!CanActAs(slot) || actions.ReloadRemaining(slot) > 0f) return;
            int weapon = actions.GetSelectedWeaponIndex(slot);
            if (weapon < 0 || actions.GetAmmunition(slot, weapon) == 0) return;
            actions.Fire(slot, turret != null ? turret.WorldAimDirection : (Vector2)barrel.TransformVector(Vector3.right), power);
        }

        public void Restart()
        {
            pointerFrame = Time.frameCount;
            if (CanRestart) bootstrap.RestartTestMatch();
        }

        private void Update()
        {
            foreach (Button button in holdButtons) button.interactable = CanAct;
            Keyboard keyboard = Application.isEditor ? Keyboard.current : null;
            bool pointer = System.Array.Exists(held, value => value) || pointerFrame == Time.frameCount;
            if (CanRestart && keyboard != null && !pointer && keyboard.rKey.wasPressedThisFrame) { Restart(); return; }
            if (!CanAct) { Clear(); return; }
            float move = (held[1] ? 1f : 0f) - (held[0] ? 1f : 0f);
            float elevation = (held[2] ? 1f : 0f) - (held[3] ? 1f : 0f);
            if (keyboard != null && !pointer)
            {
                move = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                elevation = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            }
            if (move != 0f) { actions.Move(LocalPlayerIndex, move); moving = true; }
            else if (moving) { actions.Stop(LocalPlayerIndex); moving = false; }
            if (elevation != 0f) actions.Aim(LocalPlayerIndex, ActiveAim.CurrentAimAngle + elevation * aimRate * Time.deltaTime);
            if (keyboard != null && !pointer && keyboard.spaceKey.wasPressedThisFrame) Fire();
        }

        private void Clear()
        {
            if (moving) StopIfAuthorized();
            moving = false;
            System.Array.Clear(held, 0, held.Length);
        }

        private void OnStateChanged(MatchState previous, MatchState current)
        {
            if (current != MatchState.TurnActive) { Clear(); if (controls != null) controls.CancelInput(false); }
            if (current == MatchState.TurnActive || current == MatchState.Starting) turnGeneration++;
            if (current != MatchState.TurnActive) secondControls?.CancelInput(false);
            if (current == MatchState.Starting)
            {
                controls?.ResetForMatch();
                secondControls?.ResetForMatch();
            }
        }
        private void OnDisable()
        {
            if (gameManager != null) gameManager.StateChanged -= OnStateChanged;
            Clear(); if (controls != null) controls.enabled = false;
            if (preview != null) preview.enabled = false;
            if (secondControls != null) secondControls.enabled = false;
            if (secondPreview != null) secondPreview.enabled = false;
        }
        private void StopIfAuthorized()
        {
            if (actions != null && actions.isActiveAndEnabled && gameManager != null && gameManager.CurrentState == MatchState.TurnActive
                && LocalPlayerIndex >= 0 && CanActAs(LocalPlayerIndex))
                actions.Stop(LocalPlayerIndex);
        }
        private void OnApplicationFocus(bool focus) { if (!focus) Clear(); focused = focus; }
        private void OnApplicationPause(bool pause) { if (pause) Clear(); paused = pause; }
        private void OnValidate()
        {
            if (float.IsNaN(aimRate) || float.IsInfinity(aimRate)) aimRate = 60f;
            aimRate = Mathf.Max(1f, aimRate);
        }
    }
}
