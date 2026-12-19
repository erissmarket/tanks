using System;
using UnityEngine;

namespace TankGame.Data
{
    /// <summary>Copied into each shot. Disabled preserves existing prototype/legacy damage.</summary>
    [Serializable]
    public struct DamageSettings
    {
        public bool Enabled;
        public bool SmoothFalloff;
        [Range(0f, 2f)] public float DirectMultiplier;
        [Range(0f, 2f)] public float MinimumImpactFactor;
        [Range(0f, 2f)] public float MaximumImpactFactor;
        [Min(.01f)] public float ReferenceSpeed;
        [Range(0f, 1f)] public float GrazingMultiplier;
        [Range(0f, 1f)] public float CoveredMultiplier;
        [Range(0f, 2f)] public float MaximumDamageMultiplier;
        public LayerMask CoverLayers;

        public static DamageSettings Standard => new DamageSettings
        {
            Enabled = true, SmoothFalloff = true, DirectMultiplier = 1.2f,
            MinimumImpactFactor = .8f, MaximumImpactFactor = 1.15f, ReferenceSpeed = 12f,
            GrazingMultiplier = .85f, CoveredMultiplier = .2f, MaximumDamageMultiplier = 1.5f,
            CoverLayers = Physics2D.DefaultRaycastLayers
        };

        public void Validate()
        {
            if (!Enabled) return;
            if (!Range(DirectMultiplier, 0, 2) || !Range(MinimumImpactFactor, 0, 2)
                || !Range(MaximumImpactFactor, MinimumImpactFactor, 2)
                || !float.IsFinite(ReferenceSpeed) || ReferenceSpeed < .01f
                || !Range(GrazingMultiplier, 0, 1) || !Range(CoveredMultiplier, 0, 1)
                || !Range(MaximumDamageMultiplier, 0, 2))
                throw new ArgumentOutOfRangeException(nameof(DamageSettings), "Damage settings must be finite and within their configured bounds.");
        }

        private static bool Range(float value, float min, float max)
            => float.IsFinite(value) && value >= min && value <= max;
    }
}
