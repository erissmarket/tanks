using TankGame.Core;
using TankGame.Data;
using TankGame.Multiplayer;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TankGame.Presentation
{
    /// <summary>Functional selection only. Every choice goes through the offline or host-authorized action boundary.</summary>
    public sealed class WeaponSelectionPanel : MonoBehaviour
    {
        private IntegratedInput input;
        private GameplayActionController actions;
        private LanGameplaySession lan;
        private bool expanded;
        private string error = "";
        private RectTransform hud;
        private Button toggle, secondWeapon;
        private Text summary, description;
        private readonly Button[] choices = new Button[WeaponCatalog.Count];
        private BattleInterface battleInterface;

        private void Start()
        {
            input = FindAnyObjectByType<IntegratedInput>();
            actions = FindAnyObjectByType<GameplayActionController>();
            lan = FindAnyObjectByType<LanGameplaySession>();
            battleInterface = FindAnyObjectByType<BattleInterface>();
            hud = BattleHudLayout.Create(transform, "Weapon HUD");
            summary = InterfaceLayout.Label(hud, "Selected weapon", "", Vector2.zero, new Vector2(300, 40), 17);
            BattleHudLayout.Place(summary.rectTransform, new Rect(485, 145, 300, 40));
            description = InterfaceLayout.Label(hud, "Weapon description", "", Vector2.zero, new Vector2(300, 60), 15);
            BattleHudLayout.Place(description.rectTransform, new Rect(485, 447, 300, 60));
            toggle = BattleHudLayout.Button(hud, "Choose weapon", "CHOOSE WEAPON", new Rect(485, 187, 300, 39), () => expanded = !expanded);
            if (lan == null && GameSessionConfiguration.Mode == GameMode.RealTimeLocal)
                secondWeapon = BattleHudLayout.Button(hud, "Player 2 weapon", "", new Rect(802, 237, 189, 42), CycleSecondWeapon);
            for (int i = 0; i < choices.Length; i++)
            {
                int slot = i;
                choices[i] = BattleHudLayout.Button(hud, "Weapon " + i, "", new Rect(485 + i % 2 * 152, 230 + i / 2 * 43, 148, 39), () => Select(slot));
                if (WeaponCatalog.IsAvailable(slot) && WeaponCatalog.Get(slot).Icon != null)
                {
                    InterfaceLayout.Picture(choices[i].transform, "Icon", WeaponCatalog.Get(slot).Icon, new Vector2(-56, 0), new Vector2(28, 28));
                    var label = choices[i].GetComponentInChildren<Text>().rectTransform;
                    label.sizeDelta = new Vector2(112, 35);
                    label.anchoredPosition = new Vector2(16, 0);
                }
            }
        }
        private void CycleSecondWeapon()
        {
            if (input == null || !input.CanActAs(1)) return;
            int current = actions.GetSelectedWeaponIndex(1);
            for (int offset = 1; offset < WeaponCatalog.Count; offset++)
            {
                int slot = (current + offset) % WeaponCatalog.Count;
                if (!WeaponCatalog.IsAvailable(slot) || actions.GetAmmunition(1, slot) == 0) continue;
                actions.SelectWeapon(1, slot);
                break;
            }
        }

        private bool CanSelect => (battleInterface == null || !battleInterface.IsOpen)
            && (lan != null ? lan.Adapter.CanSubmit : input != null && input.CanAct);
        private int Selected => lan != null ? lan.Stream.Latest == null ? -1 : lan.Adapter.LocalPlayerIndex == 0
            ? lan.Stream.Latest.PlayerZero.WeaponIndex : lan.Stream.Latest.PlayerOne.WeaponIndex
            : input != null && input.LocalPlayerIndex >= 0 ? actions.GetSelectedWeaponIndex(input.LocalPlayerIndex) : -1;
        public void Select(int slot)
        {
            if (!CanSelect) return;
            try
            {
                if (lan != null) lan.Adapter.SelectWeapon(slot);
                else actions.SelectWeapon(input.LocalPlayerIndex, slot);
                error = ""; expanded = false;
            }
            catch (System.ArgumentException ex) { error = ex.Message; }
            catch (System.InvalidOperationException ex) { error = ex.Message; }
        }
        private void Update()
        {
            if (!CanSelect) { expanded = false; return; }
            var keyboard = Application.isEditor ? Keyboard.current : null;
            if (keyboard == null) return;
            if (keyboard.digit0Key.wasPressedThisFrame) Select(0);
            for (int i = 1; i < WeaponCatalog.Count; i++)
                if (keyboard[(Key)((int)Key.Digit1 + i - 1)].wasPressedThisFrame && WeaponCatalog.IsAvailable(i)) Select(i);
        }
        private int Ammo(int slot)
        {
            if (lan == null) return input != null && input.LocalPlayerIndex >= 0 ? actions.GetAmmunition(input.LocalPlayerIndex,slot) : 0;
            int player=lan.Adapter.LocalPlayerIndex;
            var features=FindAnyObjectByType<LanBattleFeatures>();
            return player>=0 && features!=null && features.Latest!=null ? features.Latest.ammo[player*WeaponCatalog.Count+slot] : 0;
        }
        private void LateUpdate()
        {
            bool visible = (battleInterface == null || !battleInterface.IsOpen)
                && (lan != null ? lan.Stream.Latest != null : input != null);
            hud.gameObject.SetActive(visible);
            if (!visible) return;

            if (secondWeapon != null)
            {
                int slot = actions.GetSelectedWeaponIndex(1);
                secondWeapon.interactable = input.CanActAs(1);
                secondWeapon.GetComponentInChildren<Text>().text = "P2  " + WeaponCatalog.NameAt(slot);
            }
            int selected = Selected;
            summary.text = error.Length > 0 ? error : "Weapon: " + WeaponCatalog.NameAt(selected)
                + (selected >= 0 ? " [" + FormatAmmo(Ammo(selected)) + "]" : "");
            toggle.interactable = CanSelect;
            description.text = expanded && WeaponCatalog.IsAvailable(selected) ? WeaponCatalog.Get(selected).Description : "";
            toggle.GetComponentInChildren<Text>().text = expanded ? "CLOSE WEAPONS" : "CHOOSE WEAPON";
            for (int slot = 0; slot < choices.Length; slot++)
            {
                var button = choices[slot];
                button.gameObject.SetActive(expanded);
                if (!expanded) continue;
                bool available = WeaponCatalog.IsAvailable(slot);
                int ammo = available ? Ammo(slot) : 0;
                button.interactable = CanSelect && available && ammo != 0;
                button.GetComponentInChildren<Text>().text = WeaponCatalog.NameAt(slot)
                    + (available ? " [" + FormatAmmo(ammo) + "]" : " (unavailable)");
                button.image.color = slot == selected ? InterfaceLayout.Accent : new Color(.09f, .13f, .17f, .83f);
            }
        }

        private static string FormatAmmo(int ammo) => ammo < 0 ? "∞" : ammo.ToString();
    }
}
