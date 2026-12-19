using System;
using TankGame.Data;
using TankGame.Projectiles;
using UnityEngine;

namespace TankGame.Weapons
{
    public sealed class WeaponController : MonoBehaviour
    {
        [SerializeField] private WeaponData currentWeapon = null;

        private readonly int[] ammunition = new int[WeaponCatalog.Count];
        private bool limited;
        public void ResetAmmunition()
        { limited = true; for (int i=0;i<ammunition.Length;i++) ammunition[i] = WeaponCatalog.IsAvailable(i) ? WeaponCatalog.Get(i).Ammunition : 0; }
        public int RemainingAmmunition(int slot) => slot >= 0 && slot < ammunition.Length ? (limited ? ammunition[slot] : -1) : throw new ArgumentOutOfRangeException(nameof(slot));
        public bool HasAmmunition => !limited || RemainingAmmunition(WeaponCatalog.IndexOf(currentWeapon)) != 0;
        internal void ConsumeAmmunition()
        { if (!limited) return; int slot = WeaponCatalog.IndexOf(currentWeapon); if (slot < 0 || ammunition[slot] == 0) throw new InvalidOperationException("Weapon has no ammunition."); if (ammunition[slot] > 0) ammunition[slot]--; }

        public WeaponData CurrentWeapon => currentWeapon;

        // Assigning null clears the weapon slot.
        public void AssignWeapon(WeaponData weapon)
        {
            currentWeapon = weapon;
        }

        /// <summary>Launches from a world position along a normalized world direction.</summary>
        public Projectile Fire(int ownerPlayerIndex, Vector2 position, Vector2 direction)
            => Fire(ownerPlayerIndex, position, direction, currentWeapon != null ? currentWeapon.BaseSpeedPower : 1f);

        public Projectile Fire(int ownerPlayerIndex, Vector2 position, Vector2 direction, float normalizedPower)
        {
            if (ownerPlayerIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(ownerPlayerIndex));
            if (!IsFinite(position))
                throw new ArgumentOutOfRangeException(nameof(position));
            if (!IsFinite(direction) || direction.sqrMagnitude < 0.000001f || float.IsInfinity(direction.sqrMagnitude))
                throw new ArgumentOutOfRangeException(nameof(direction), "A finite, non-zero direction is required.");
            if (currentWeapon == null || currentWeapon.ProjectilePrefab == null)
                throw new InvalidOperationException("Assign a weapon with a projectile prefab before firing.");

            if (!HasAmmunition) throw new InvalidOperationException("Weapon has no ammunition.");

            Vector2 launchDirection = direction.normalized;
            float damage = currentWeapon.BaseDamage;
            float radius = currentWeapon.ExplosionRadius;
            var damageSettings = currentWeapon.DamageSettings;
            damageSettings.Validate();
            Vector2 velocity = launchDirection * currentWeapon.GetLaunchSpeed(normalizedPower);
            Quaternion rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(launchDirection.y, launchDirection.x) * Mathf.Rad2Deg);
            Projectile projectile = Instantiate(currentWeapon.ProjectilePrefab, position, rotation);
            try
            {
                projectile.ConfigureDefense(currentWeapon.ShieldPenetration, currentWeapon.TerrainMultiplier);
                projectile.Initialize(ownerPlayerIndex, damage, radius, velocity, damageSettings,
                    new ShotContext(ownerPlayerIndex) { VisualId = currentWeapon.WeaponId });
            }
            catch
            {
                Rigidbody2D body = projectile.GetComponent<Rigidbody2D>();
                if (body != null) body.simulated = false;
                Destroy(projectile.gameObject);
                throw;
            }
            return projectile;
        }

        private static bool IsFinite(Vector2 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x)
                && !float.IsNaN(value.y) && !float.IsInfinity(value.y);
        }
    }
}
