using System;
using System.Collections;
using TankGame.Core;
using TankGame.Data;
using TankGame.Tank;
using UnityEngine;

namespace TankGame.AI
{
    public readonly struct AIShotPlan
    {
        public readonly int WeaponIndex, PredictedImpacts, PredictedBounces, PredictedFragments;
        public readonly float Angle, Power, Score, ExpectedHealthDamage, ExpectedShieldDamage, ExpectedSelfDamage, FlightTime;
        public readonly Vector2 Impact;
        internal AIShotPlan(int slot, float angle, float power, float score, float enemyDamage, float shieldDamage,
            float selfDamage, AIProjectilePredictor.Forecast forecast)
        {
            WeaponIndex = slot; Angle = angle; Power = power; Score = score;
            ExpectedHealthDamage = enemyDamage; ExpectedShieldDamage = shieldDamage; ExpectedSelfDamage = selfDamage;
            Impact = forecast.Impact; FlightTime = forecast.Time;
            PredictedImpacts = forecast.Impacts; PredictedBounces = forecast.Bounces; PredictedFragments = forecast.Fragments;
        }
    }

    /// <summary>Incremental angle/power search over available weapons. Planning never issues commands.</summary>
    public sealed class AIShotPlanner : IDisposable
    {
        private readonly TankAim aim;
        private readonly Transform muzzle;
        private readonly HealthComponent self, enemy;
        private readonly Func<int, int> ammunition;
        private readonly WeaponData fallback;
        private readonly AIProjectilePredictor predictor;
        private readonly AIProjectilePredictor.Profile[] profiles = new AIProjectilePredictor.Profile[WeaponCatalog.Count];
        private readonly WeaponData[] weapons = new WeaponData[WeaponCatalog.Count];
        public AIShotPlan? BestPlan { get; private set; }
        public int EvaluatedCandidates { get; private set; }
        public void Dispose() => predictor.Dispose();

        public AIShotPlanner(TankAim aim, Transform muzzle, HealthComponent self, HealthComponent enemy,
            Func<int, int> ammunition, WeaponData fallback, float shotTimeout = 15)
        {
            this.aim = aim != null ? aim : throw new ArgumentNullException(nameof(aim));
            this.muzzle = muzzle != null ? muzzle : throw new ArgumentNullException(nameof(muzzle));
            this.self = self != null ? self : throw new ArgumentNullException(nameof(self));
            this.enemy = enemy != null ? enemy : throw new ArgumentNullException(nameof(enemy));
            this.ammunition = ammunition ?? throw new ArgumentNullException(nameof(ammunition)); this.fallback = fallback;
            if (!float.IsFinite(shotTimeout) || shotTimeout <= 0) throw new ArgumentOutOfRangeException(nameof(shotTimeout));
            predictor = new AIProjectilePredictor(self, enemy, shotTimeout);
            for (int i = 0; i < WeaponCatalog.Count; i++)
                if (WeaponCatalog.IsAvailable(i)) { weapons[i] = WeaponCatalog.Get(i); profiles[i] = new AIProjectilePredictor.Profile(weapons[i].ProjectilePrefab); }
        }

        public AIShotPlan Evaluate(int weaponIndex, float angle, float power)
        {
            if (weaponIndex < 0 || weaponIndex >= weapons.Length || weapons[weaponIndex] == null) throw new ArgumentOutOfRangeException(nameof(weaponIndex));
            return EvaluateWeapon(weaponIndex, weapons[weaponIndex], profiles[weaponIndex], angle, power);
        }

        private AIShotPlan EvaluateWeapon(int slot, WeaponData weapon, AIProjectilePredictor.Profile profile, float angle, float power)
        {
            if (!float.IsFinite(angle) || !float.IsFinite(power) || power < 0 || power > 1) throw new ArgumentOutOfRangeException(nameof(power));
            angle = Mathf.Clamp(angle, aim.MinimumAimAngle, aim.MaximumAimAngle);
            var direction = aim.PreviewWorldDirection(angle);
            var forecast = predictor.Evaluate(weapon, profile, aim.PreviewMuzzlePosition(muzzle, direction), direction, power);
            float hp = Mathf.Max(0, enemy.CurrentHealth - forecast.EnemyHealth);
            float shield = Mathf.Max(0, enemy.CurrentShield - forecast.EnemyShield);
            float own = Mathf.Max(0, self.CurrentHealth - forecast.SelfHealth);
            float ownShield = Mathf.Max(0, self.CurrentShield - forecast.SelfShield);
            int ammo = slot >= 0 ? ammunition(slot) : -1;
            float cost = ammo < 0 ? 0 : 7 + 5f / Mathf.Max(1, ammo);
            float score = hp + shield * .45f - own * 2 - ownShield * .75f - cost
                + Mathf.Clamp(forecast.TerrainBenefit, -30, 12) - forecast.Time * .1f;
            if (enemy.CurrentHealth > 0 && forecast.EnemyHealth <= 0) score += 80;
            if (self.CurrentHealth > 0 && forecast.SelfHealth <= 0) score -= 200;
            // When no damage is reachable, prefer a safe useful approach over arbitrary 45-degree shots.
            score += .5f / (1 + forecast.ClosestDistance);
            EvaluatedCandidates++;
            return new AIShotPlan(slot, angle, power, score, hp, shield, own, forecast);
        }

        public IEnumerator Search()
        {
            try
            {
                BestPlan = null; EvaluatedCandidates = 0;
                var bestByWeapon = new AIShotPlan?[WeaponCatalog.Count];
                // Basic is the legacy fallback; first assess the seven game weapons on their own merits.
                for (int slot = 1; slot < weapons.Length; slot++)
                {
                    if (weapons[slot] == null || ammunition(slot) == 0) continue;
                    int angleSteps = Mathf.Max(1, Mathf.CeilToInt((aim.MaximumAimAngle - aim.MinimumAimAngle) / 6));
                    for (int a = 0; a <= angleSteps; a++) for (int p = 0; p <= 4; p++)
                    {
                        float angle = Mathf.Lerp(aim.MinimumAimAngle, aim.MaximumAimAngle, a / (float)angleSteps);
                        var candidate = Evaluate(slot, angle, p * .25f);
                        if (!bestByWeapon[slot].HasValue || Better(candidate, bestByWeapon[slot].Value)) bestByWeapon[slot] = candidate;
                        Consider(candidate); yield return null;
                    }
                    var coarse = bestByWeapon[slot].Value;
                    for (int a = -3; a <= 3; a++) for (int p = -1; p <= 1; p++)
                    { Consider(Evaluate(slot, coarse.Angle + a * 2, Mathf.Clamp01(coarse.Power + p * .125f))); yield return null; }
                }
                if (BestPlan.HasValue)
                {
                    var coarse = BestPlan.Value;
                    for (int a = -4; a <= 4; a++) for (int p = -2; p <= 2; p++)
                    { Consider(Evaluate(coarse.WeaponIndex, coarse.Angle + a * .5f, Mathf.Clamp01(coarse.Power + p * .025f))); yield return null; }
                }
                if (!BestPlan.HasValue || BestPlan.Value.ExpectedHealthDamage + BestPlan.Value.ExpectedShieldDamage <= .01f)
                {
                    WeaponData weapon = weapons[0] != null && ammunition(0) != 0 ? weapons[0] : fallback;
                    if (weapon == null || weapon.ProjectilePrefab == null) yield break;
                    int slot = WeaponCatalog.IndexOf(weapon);
                    if (slot >= 0 && ammunition(slot) == 0) yield break;
                    if (slot > 0 && weapons[slot] == weapon) yield break;
                    var profile = slot == 0 ? profiles[0] : new AIProjectilePredictor.Profile(weapon.ProjectilePrefab);
                    for (int a = 0; a <= 30; a++) for (int p = 0; p <= 4; p++)
                    {
                        float angle = Mathf.Lerp(aim.MinimumAimAngle, aim.MaximumAimAngle, a / 30f);
                        Consider(EvaluateWeapon(slot, weapon, profile, angle, p * .25f)); yield return null;
                    }
                }
            }
            finally { predictor.Dispose(); }
        }

        private void Consider(AIShotPlan candidate) { if (!BestPlan.HasValue || Better(candidate, BestPlan.Value)) BestPlan = candidate; }
        private static bool Better(AIShotPlan candidate, AIShotPlan current)
            => candidate.Score > current.Score + .0001f || (Mathf.Abs(candidate.Score - current.Score) <= .0001f && candidate.FlightTime < current.FlightTime);
    }
}
