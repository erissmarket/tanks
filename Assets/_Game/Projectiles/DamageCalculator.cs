using System;
using TankGame.Data;
using UnityEngine;

namespace TankGame.Projectiles
{
    /// <summary>Pure bounded policy. A direct hit replaces splash for that target, never adds a second hit.</summary>
    public static class DamageCalculator
    {
        public static float Calculate(float baseDamage, float radius, float distance, bool direct,
            float impactSpeed, float incidence, float visibility, DamageSettings settings)
        {
            if (!NonNegative(baseDamage) || !NonNegative(radius) || !NonNegative(distance)
                || !NonNegative(impactSpeed) || !Unit(incidence) || !Unit(visibility))
                throw new ArgumentOutOfRangeException(nameof(baseDamage));
            settings.Validate();
            if (!settings.Enabled) return distance <= radius ? baseDamage : 0;
            double factor;
            if (direct)
                factor = settings.DirectMultiplier
                    * (double)Mathf.Lerp(settings.MinimumImpactFactor, settings.MaximumImpactFactor, Mathf.Clamp01(impactSpeed / settings.ReferenceSpeed))
                    * Mathf.Lerp(settings.GrazingMultiplier, 1, incidence);
            else
            {
                if (radius == 0 || distance >= radius) return 0;
                float proximity = 1 - distance / radius;
                float falloff = settings.SmoothFalloff ? proximity * proximity * (3 - 2 * proximity) : proximity;
                factor = falloff * (double)Mathf.Lerp(settings.CoveredMultiplier, 1, visibility);
            }
            // Double intermediates keep even unusually large finite damage inputs bounded.
            return (float)Math.Min(float.MaxValue, baseDamage * Math.Min(settings.MaximumDamageMultiplier, factor));
        }

        private static bool NonNegative(float value) => float.IsFinite(value) && value >= 0;
        private static bool Unit(float value) => NonNegative(value) && value <= 1;
    }
}
