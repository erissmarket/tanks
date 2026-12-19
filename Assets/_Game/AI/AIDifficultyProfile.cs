using System;
using TankGame.Data;
using UnityEngine;

namespace TankGame.AI
{
    public enum AIDifficulty { Easy, Normal, Hard }

    /// <summary>Provisional balancing values, sampled once per shot after the final muzzle correction.</summary>
    public readonly struct AIDifficultyProfile
    {
        public float AngleError { get; }
        public float SpeedVariation { get; }
        public float LiveThinkSeconds { get; }
        private AIDifficultyProfile(float angleError, float speedVariation, float liveThinkSeconds)
        { AngleError = angleError; SpeedVariation = speedVariation; LiveThinkSeconds = liveThinkSeconds; }

        public static AIDifficultyProfile For(AIDifficulty difficulty)
        {
            switch (difficulty)
            {
                case AIDifficulty.Easy: return new AIDifficultyProfile(21f, 0.31f, 6.5f);
                case AIDifficulty.Normal: return new AIDifficultyProfile(7f, 0.10f, 2.2f);
                case AIDifficulty.Hard: return new AIDifficultyProfile(1.5f, 0.02f, .8f);
                default: throw new ArgumentOutOfRangeException(nameof(difficulty));
            }
        }

        public float ApplyAngle(float solution, float signedSample, float minimum, float maximum)
        {
            if (!float.IsFinite(solution) || !float.IsFinite(signedSample) || !float.IsFinite(minimum)
                || !float.IsFinite(maximum) || minimum > maximum) throw new ArgumentOutOfRangeException(nameof(solution));
            return Mathf.Clamp(solution + Mathf.Clamp(signedSample, -1f, 1f) * AngleError, minimum, maximum);
        }

        public float GetPower(WeaponData weapon, float signedSample)
        {
            if (weapon == null) throw new ArgumentNullException(nameof(weapon));
            if (!float.IsFinite(signedSample)) throw new ArgumentOutOfRangeException(nameof(signedSample));
            float multiplier = Mathf.Clamp(1f + Mathf.Clamp(signedSample, -1f, 1f) * SpeedVariation,
                weapon.MinimumLaunchPower, weapon.MaximumLaunchPower);
            return weapon.MaximumLaunchPower == weapon.MinimumLaunchPower ? 1f
                : Mathf.Clamp01((multiplier - weapon.MinimumLaunchPower) / (weapon.MaximumLaunchPower - weapon.MinimumLaunchPower));
        }

        public float ApplyPowerError(WeaponData weapon, float plannedPower, float signedSample)
        {
            if (weapon == null) throw new ArgumentNullException(nameof(weapon));
            if (!float.IsFinite(plannedPower) || plannedPower < 0 || plannedPower > 1 || !float.IsFinite(signedSample))
                throw new ArgumentOutOfRangeException(nameof(plannedPower));
            float plannedSpeed = Mathf.Lerp(weapon.MinimumLaunchPower, weapon.MaximumLaunchPower, plannedPower);
            float speed = Mathf.Clamp(plannedSpeed * (1 + Mathf.Clamp(signedSample, -1, 1) * SpeedVariation),
                weapon.MinimumLaunchPower, weapon.MaximumLaunchPower);
            return weapon.MaximumLaunchPower == weapon.MinimumLaunchPower ? 1
                : Mathf.InverseLerp(weapon.MinimumLaunchPower, weapon.MaximumLaunchPower, speed);
        }
    }
}
