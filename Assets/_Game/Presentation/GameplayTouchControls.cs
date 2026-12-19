using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TankGame.Presentation
{
    /// <summary>Shared drag controls; captured pointer IDs isolate movement, aim and explicit Fire.</summary>
    public sealed class GameplayTouchControls : MonoBehaviour
    {
        private readonly Dictionary<int, int> pointers = new Dictionary<int, int>();
        private Func<bool> canAct;
        private Func<Vector2, Vector2> constrain;
        private Func<Vector2> currentDirection;
        private Func<float> remaining;
        private Action<float> move;
        private Action stop, fire, finishAim;
        private Action<Vector2, float> aim;
        private Func<ulong> ownership;
        private ulong ownershipStamp;
        private bool fullControls, wasActive, driving;
        private bool focused = true, paused;
        private Func<float> reload;
        private bool splitLayout;
        private int sharedSlot = -1;
        private float SharedOffset => sharedSlot == 1 ? 500f : 0f;
        private Rect MoveLeft => sharedSlot >= 0 ? new Rect(20 + SharedOffset, 508, 94, 70) : splitLayout ? new Rect(20, 492, 105, 78) : LeftRect;
        private Rect MoveRight => sharedSlot >= 0 ? new Rect(123 + SharedOffset, 508, 94, 70) : splitLayout ? new Rect(135, 492, 105, 78) : RightRect;
        private Rect FireButton => sharedSlot >= 0 ? new Rect(330 + SharedOffset, 508, 135, 70) : splitLayout ? new Rect(855, 492, 130, 78) : FireRect;
        private bool Allowed => isActiveAndEnabled && focused && !paused && canAct != null && canAct();
        public bool CanInteract => Allowed;
        private float nextRenewal;
        private Vector2 displacement, anchor;
        private float facing;
        [SerializeField, Min(0f)] private float minimumDragDistance = 12f;
        [SerializeField, Min(1f)] private float maximumDragDistance = 70f;
        [SerializeField, Min(0f)] private float deadZone = 6f;
        [SerializeField, Range(40f, 95f)] private float joystickRadius = 80f;
        private Texture2D circle;
        private GUIStyle label;
        public Vector2 VisualKnobOffset => displacement;
        public Rect AimControlBounds => new Rect((sharedSlot >= 0 ? 450 + SharedOffset : 974) - joystickRadius * 2, 486 - joystickRadius * 2, joystickRadius * 2, joystickRadius * 2);
        public Vector2 Direction { get; private set; } = new Vector2(0.7071068f, 0.7071068f);
        public float Power { get; private set; } = 1f;
        public static Rect LeftRect => new Rect(640, 492, 105, 78);
        public static Rect RightRect => new Rect(880, 492, 105, 78);
        public static Rect FireRect => new Rect(755, 492, 115, 78);
        public static Vector2 JoystickCenter => new Vector2(910, 420);
        public const float JoystickRadius = 60;
        public static Rect AimRegion => new Rect(850, 360, 120, 120);

        public void Bind(Func<bool> permission, Action<float> move, Action stop, Action<Vector2, float> aim,
            Action fire, Func<Vector2, Vector2> constrain, Func<Vector2> currentDirection, Func<float> remaining, bool fullControls, Action finishAim = null, Func<ulong> ownership = null, Func<float> reload = null, bool splitLayout = false, int sharedSlot = -1)
        {
            CancelInput(); canAct = permission; this.move = move; this.stop = stop; this.aim = aim; this.fire = fire;
            this.constrain = constrain; this.currentDirection = currentDirection; this.remaining = remaining; this.fullControls = fullControls;
            this.finishAim = finishAim;
            this.reload = reload;
            this.splitLayout = splitLayout;
            this.sharedSlot = sharedSlot;
            this.ownership = ownership; ownershipStamp = ownership != null ? ownership() : 0;
            wasActive = false; ValidateDrag();
            if (circle == null)
            {
                circle = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "Temporary joystick circle" };
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                    circle.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(31.5f - new Vector2(x - 31.5f, y - 31.5f).magnitude)));
                circle.Apply(false, true);
            }
        }

        // Coordinates use the 1000x600 safe-area canvas, Y up for the intended firing vector.
        public void PointerDown(int id, Vector2 point)
        {
            ValidatePoint(point); RefreshOwnership();
            if (!Allowed || pointers.ContainsKey(id)) return;
            if (!wasActive) { Direction = currentDirection(); Power = 1; wasActive = true; }
            int role = fullControls && MoveLeft.Contains(point) ? 1 : fullControls && MoveRight.Contains(point) ? 2
                : fullControls && FireButton.Contains(point) ? 4
                : (point - AimControlBounds.center).sqrMagnitude <= joystickRadius * joystickRadius && !pointers.ContainsValue(3) ? 3 : 0;
            if (role == 0) return;
            pointers.Add(id, role);
            if (role == 4) fire();
            else if (role == 3)
            {
                anchor = point;
                displacement = Vector2.zero;
                facing = Mathf.Sign(currentDirection().x);
            }
            else RenewMovement();
        }

        public void PointerDrag(int id, Vector2 point)
        {
            ValidatePoint(point); RefreshOwnership();
            if (!pointers.TryGetValue(id, out int role)) return;
            if (!Allowed) { CancelInput(); return; }
            if ((role == 1 && !MoveLeft.Contains(point)) || (role == 2 && !MoveRight.Contains(point))) { PointerUp(id); return; }
            if (role != 3) return;
            Vector2 delta = point - anchor;
            displacement = Vector2.ClampMagnitude(delta, joystickRadius * .65f);
            if (!TryMapDrag(new Vector2(delta.x, -delta.y), minimumDragDistance, maximumDragDistance, deadZone, out var direction, out float power)) return;
            direction.x = Mathf.Abs(direction.x) * facing;
            Vector2 target = constrain(direction).normalized;
            power *= .65f + .35f * power;
            if (Mathf.Abs(Vector2.SignedAngle(Direction, target)) < .65f && Mathf.Abs(Power - power) < .01f) return;
            Direction = target;
            Power = power;
            aim(Direction, Power);
        }

        public void PointerUp(int id)
        {
            RefreshOwnership();
            if (!pointers.TryGetValue(id, out int role)) return;
            pointers.Remove(id);
            if (role == 1 || role == 2) RenewMovement();
            if (role == 3) { displacement = Vector2.zero; if (Allowed) finishAim?.Invoke(); }
            // Joystick release deliberately preserves direction/power and never fires.
        }

        public void PointerCancel(int id)
        {
            RefreshOwnership();
            if (!pointers.TryGetValue(id, out int role)) return;
            pointers.Remove(id);
            if (role == 1 || role == 2) RenewMovement();
            if (role == 3) displacement = Vector2.zero;
        }

        public static bool TryMapDrag(Vector2 delta, float minimum, float maximum, float deadZone, out Vector2 direction, out float power)
        {
            ValidatePoint(delta);
            if (!float.IsFinite(minimum) || !float.IsFinite(maximum) || !float.IsFinite(deadZone)
                || minimum < 0 || maximum <= minimum || deadZone < 0 || deadZone > minimum)
                throw new ArgumentOutOfRangeException(nameof(minimum));
            direction = Vector2.zero; power = 0;
            float distance = delta.magnitude;
            if (distance <= deadZone || distance < .001f) return false;
            direction = delta / distance; power = Mathf.Clamp01((distance - minimum) / (maximum - minimum));
            return true;
        }

        private static void ValidatePoint(Vector2 point)
        {
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.sqrMagnitude))
                throw new ArgumentOutOfRangeException(nameof(point));
        }
        private void RefreshOwnership()
        {
            ulong current = ownership != null ? ownership() : ownershipStamp;
            if (current == ownershipStamp) return;
            CancelInput(false); ownershipStamp = current; wasActive = false;
            if (Allowed) { Direction = currentDirection(); Power = 1; }
        }

        public void CancelInput() => CancelInput(true);
        public void ResetForMatch()
        {
            CancelInput(false); wasActive = false; displacement = Vector2.zero; Power = 1f;
        }
        public void CancelInput(bool commitAim)
        {
            bool hadAim = pointers.ContainsValue(3);
            pointers.Clear();
            displacement = Vector2.zero;
            if (hadAim && Allowed && commitAim) finishAim?.Invoke();
            if (driving) stop?.Invoke();
            driving = false; nextRenewal = 0;
        }

        private void RenewMovement()
        {
            float value = (pointers.ContainsValue(2) ? 1 : 0) - (pointers.ContainsValue(1) ? 1 : 0);
            if (Allowed)
            {
                if (value != 0) { move(value); driving = true; }
                else if (driving) { stop(); driving = false; }
            }
            nextRenewal = Time.unscaledTime + 0.08f;
        }

        private Vector2 CanvasPoint(Vector2 screen)
        {
            Rect safe = HudSafeArea.ScreenRect;
            float scale = Mathf.Min(safe.width / 1000, safe.height / 600);
            return scale > 0 ? new Vector2((screen.x - (splitLayout ? safe.center.x : safe.xMax)) / scale + (splitLayout ? 500 : 1000), (safe.y - screen.y) / scale + 600) : Vector2.zero;
        }

        private void Update()
        {
            RefreshOwnership();
            bool active = Allowed;
            if (!active) { CancelInput(); return; }
            if (!wasActive) { Direction = currentDirection(); Power = 1f; displacement = Vector2.zero; wasActive = true; }
            bool touchFrame = false;
            if (Touchscreen.current != null)
                foreach (var touch in Touchscreen.current.touches)
                {
                    int id = touch.touchId.ReadValue(); var phase = touch.phase.ReadValue();
                    Vector2 point = CanvasPoint(touch.position.ReadValue());
                    touchFrame |= touch.press.isPressed || phase == UnityEngine.InputSystem.TouchPhase.Ended || phase == UnityEngine.InputSystem.TouchPhase.Canceled;
                    if (phase == UnityEngine.InputSystem.TouchPhase.Began)
                    {
                        // Consume this frame's aim samples before any separate Fire touch.
                        if (!fullControls || !FireButton.Contains(point)) PointerDown(id, point);
                    }
                    else if (phase == UnityEngine.InputSystem.TouchPhase.Canceled) PointerCancel(id);
                    else if (phase == UnityEngine.InputSystem.TouchPhase.Ended) { PointerDrag(id, point); PointerUp(id); }
                    else if (touch.press.isPressed) PointerDrag(id, point);
                }
            if (fullControls && Touchscreen.current != null)
                foreach (var touch in Touchscreen.current.touches)
                    if (touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Began)
                    {
                        Vector2 point = CanvasPoint(touch.position.ReadValue());
                        if (FireButton.Contains(point)) PointerDown(touch.touchId.ReadValue(), point);
                    }
            if (Mouse.current != null && !touchFrame)
            {
                var mouse = Mouse.current; Vector2 point = CanvasPoint(mouse.position.ReadValue());
                if (mouse.leftButton.wasPressedThisFrame) PointerDown(int.MinValue, point);
                else if (mouse.leftButton.wasReleasedThisFrame) { PointerDrag(int.MinValue, point); PointerUp(int.MinValue); }
                else if (mouse.leftButton.isPressed) PointerDrag(int.MinValue, point);
            }
            if (driving && Time.unscaledTime >= nextRenewal) RenewMovement();
        }

        private void OnGUI()
        {
            if (canAct == null) return;
            Rect safe = HudSafeArea.ScreenRect; float scale = Mathf.Min(safe.width / 1000, safe.height / 600);
            if (scale <= 0) return;
            Matrix4x4 matrix = GUI.matrix; Color color = GUI.color;
            GUI.matrix = Matrix4x4.TRS(new Vector3(splitLayout ? safe.center.x - 500 * scale : safe.xMax - 1000 * scale, Screen.height - safe.y - 600 * scale, 0), Quaternion.identity, new Vector3(scale, scale, 1));
            if (label == null) label = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            GUI.color = new Color(.08f, .12f, .16f, Allowed ? .6f : .25f);
            if (circle != null) GUI.DrawTexture(AimControlBounds, circle);
            if (circle != null)
            {
                var inner = AimControlBounds;
                inner.xMin += 5; inner.yMin += 5; inner.xMax -= 5; inner.yMax -= 5;
                GUI.color = new Color(.06f, .19f, .27f, Allowed ? .88f : .4f);
                GUI.DrawTexture(inner, circle);
            }
            Vector2 center = AimControlBounds.center + displacement;
            float knobRadius = joystickRadius * .38f;
            GUI.color = new Color(1, 1, 1, Allowed ? .8f : .3f);
            if (circle != null) GUI.DrawTexture(new Rect(center.x - knobRadius, center.y - knobRadius, knobRadius * 2, knobRadius * 2), circle);
            GUI.color = Allowed ? Color.white : Color.gray;
            if (fullControls)
            {
                DrawControl(MoveLeft, "◀", new Color(.15f, .30f, .40f));
                DrawControl(MoveRight, "▶", new Color(.15f, .30f, .40f));
                float reloadSeconds = reload?.Invoke() ?? 0f;
                DrawControl(FireButton, reloadSeconds > 0 ? $"{reloadSeconds:0.0}s" : "FIRE",
                    reloadSeconds > 0 ? new Color(.3f, .26f, .22f) : new Color(.65f, .26f, .09f));
                float labelX = sharedSlot >= 0 ? 20 + SharedOffset : splitLayout ? 20 : 640;
                string prefix = sharedSlot >= 0 ? $"P{sharedSlot + 1}  " : "";
                GUI.Label(new Rect(labelX, 465, 205, 32), prefix + "FUEL  " + remaining().ToString("0.0"), label);
                if (Allowed)
                {
                    float angle = Mathf.Atan2(Direction.y, Mathf.Abs(Direction.x)) * Mathf.Rad2Deg;
                    var meter = new Rect(AimControlBounds.x, AimControlBounds.y - 23, AimControlBounds.width, 5);
                    GUI.color = new Color(.07f, .12f, .18f, .85f);
                    GUI.DrawTexture(meter, Texture2D.whiteTexture);
                    meter.width *= Power;
                    GUI.color = new Color(.35f, .87f, 1f);
                    GUI.DrawTexture(meter, Texture2D.whiteTexture);
                    GUI.color = Color.white;
                    GUI.Label(new Rect(AimControlBounds.x, AimControlBounds.y - 53, AimControlBounds.width, 28),
                        $"{Power:P0}  /  {angle:0}°", label);
                }
            }
            GUI.matrix = matrix; GUI.color = color;
        }

        private void DrawControl(Rect area, string caption, Color color)
        {
            GUI.color = new Color(0, 0, 0, .45f);
            GUI.DrawTexture(new Rect(area.x, area.y + 4, area.width, area.height), Texture2D.whiteTexture);
            color.a = Allowed ? .93f : .38f;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = new Color(1, 1, 1, Allowed ? .4f : .16f);
            GUI.DrawTexture(new Rect(area.x + 2, area.y + 2, area.width - 4, 2), Texture2D.whiteTexture);
            GUI.color = Allowed ? Color.white : Color.gray;
            GUI.Label(area, caption, label);
        }

        private void OnDisable() { CancelInput(); wasActive = false; }
        private void OnDestroy() { if (circle != null) Destroy(circle); }
        private void OnValidate() => ValidateDrag();
        private void ValidateDrag()
        {
            minimumDragDistance = float.IsFinite(minimumDragDistance) ? Mathf.Clamp(minimumDragDistance, 0, 100) : 12;
            joystickRadius = float.IsFinite(joystickRadius) ? Mathf.Clamp(joystickRadius, 40, 95) : 80;
            minimumDragDistance = Mathf.Min(minimumDragDistance, joystickRadius - 1);
            maximumDragDistance = float.IsFinite(maximumDragDistance) ? Mathf.Clamp(maximumDragDistance, minimumDragDistance + 1, joystickRadius) : joystickRadius;
            deadZone = float.IsFinite(deadZone) ? Mathf.Clamp(deadZone, 0, minimumDragDistance) : Mathf.Min(6, minimumDragDistance);
        }
        private void OnApplicationFocus(bool focused) { if (!focused) CancelInput(); this.focused = focused; }
        private void OnApplicationPause(bool paused) { if (paused) CancelInput(); this.paused = paused; }
    }
}
