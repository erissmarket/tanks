using System;
using UnityEngine;

namespace TankGame.Data
{
    /// <summary>Stable wire slots. Slots are never reordered; unavailable entries cannot be selected.</summary>
    public sealed class WeaponCatalog : ScriptableObject
    {
        [SerializeField] private WeaponData[] weapons = new WeaponData[10];
        private static WeaponCatalog cached;
        private static readonly string[] ids = { "basic-shell", "weapon-rocket", "weapon-heavy-mortar", "weapon-railgun", "weapon-floater", "weapon-bouncy", "weapon-cluster", "weapon-digger", "weapon-tremor", "weapon-skimmer" };
        private static readonly string[] names = { "Basic Shell", "Rocket Missile", "Heavy Mortar", "Railgun", "Floating Bomb", "Bouncy Shell", "Cluster Bomb", "Digger Shell", "Tremor Bomb", "Skimmer" };
        public const int Count = 10;
        public static WeaponCatalog Current => cached != null ? cached : cached = Resources.Load<WeaponCatalog>("WeaponCatalog");
        public static bool IsAvailable(int slot) => slot >= 0 && slot < Count && Current != null
            && Current.weapons != null && Current.weapons.Length == Count && Current.weapons[slot] != null
            && Current.weapons[slot].ProjectilePrefab != null && Current.weapons[slot].WeaponId == ids[slot];
        public static WeaponData Get(int slot) => IsAvailable(slot) ? Current.weapons[slot]
            : throw new ArgumentOutOfRangeException(nameof(slot), "This weapon slot is unavailable or incorrectly configured.");
        public static string NameAt(int slot) => slot >= 0 && slot < Count ? names[slot] : "Unknown weapon";
        public static int IndexOf(WeaponData weapon)
        {
            if (weapon == null) return -1;
            for (int i = 0; i < Count; i++) if (IsAvailable(i) && Current.weapons[i] == weapon) return i;
            return -1;
        }
    }
}
