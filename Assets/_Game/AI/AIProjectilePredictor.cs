using System;
using TankGame.Core;
using TankGame.Data;
using TankGame.Projectiles;
using TankGame.Terrain;
using UnityEngine;

namespace TankGame.AI
{
    // Read-only game forecasts: no live projectile instances, damage, terrain edits or global physics steps.
    internal sealed class AIProjectilePredictor : IDisposable
    {
        internal sealed class Profile
        {
            public Projectile Prefab;
            public Vector2 Gravity;
            public float Damping, Radius, Lifetime, RotationOffset, TurnSpeed, MinAlignSpeed;
            public bool Align, Thrust, Airburst, Apex;
            public float ThrustDelay, Acceleration, MaxSpeed, AirburstTime;
            public BouncyImpactHandler Bounce;
            public DiggerImpactHandler Digger;
            public ClusterImpactHandler Cluster;
            public Profile Child;
            public ContactFilter2D Filter;
            public float Mass, AngularDamping;
            public RigidbodyConstraints2D Constraints;
            public PhysicsMaterial2D Material;

            public Profile(Projectile prefab, bool allowChildren = true)
            {
                Prefab = prefab;
                var body = prefab.GetComponent<Rigidbody2D>();
                if (body == null) throw new ArgumentException("Projectile requires Rigidbody2D.");
                var flight = prefab.GetComponent<ProjectileFlight>();
                Gravity = Physics2D.gravity * (flight != null && flight.OverrideGravity ? flight.CustomGravityScale : body.gravityScale);
                Damping = flight != null && flight.OverrideDrag ? flight.CustomLinearDamping : body.linearDamping;
                Lifetime = prefab.MaximumLifetime;
                Mass = body.mass; AngularDamping = body.angularDamping; Constraints = body.constraints;
                Align = flight != null && flight.enabled && flight.AlignToVelocity;
                RotationOffset = flight != null ? flight.RotationOffset : 0;
                TurnSpeed = flight != null ? flight.TurnSpeed : 0;
                MinAlignSpeed = flight != null ? flight.MinSpeedThreshold : .1f;
                Thrust = flight != null && flight.enabled && flight.EnableRocketThrust;
                ThrustDelay = flight != null ? flight.ThrustDelay : 0;
                Acceleration = flight != null ? flight.ThrustAcceleration : 0;
                MaxSpeed = flight != null ? flight.MaxSpeed : 1000;
                Airburst = flight != null && flight.enabled && flight.EnableAirburst;
                Apex = flight != null && flight.TriggerOnApex;
                AirburstTime = flight != null ? flight.AirburstTime : 0;
                Bounce = prefab.GetComponent<BouncyImpactHandler>();
                Digger = prefab.GetComponent<DiggerImpactHandler>();
                Cluster = allowChildren ? prefab.GetComponent<ClusterImpactHandler>() : null;
                if (Cluster != null)
                {
                    var child = Cluster.SubmunitionPrefab != null ? Cluster.SubmunitionPrefab : WeaponCatalog.Get(0).ProjectilePrefab;
                    Child = new Profile(child, false);
                }
                Radius = .025f;
                foreach (var collider in prefab.GetComponentsInChildren<Collider2D>())
                {
                    if (!collider.enabled || collider.isTrigger) continue;
                    Material = collider.sharedMaterial;
                    var scale = collider.transform.lossyScale;
                    if (collider is CircleCollider2D circle)
                        Radius = Mathf.Max(Radius, circle.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
                    else if (collider is BoxCollider2D box)
                        Radius = Mathf.Max(Radius, Vector2.Scale(box.size, new Vector2(scale.x, scale.y)).magnitude * .5f);
                }
                int mask = 0;
                for (int layer = 0; layer < 32; layer++)
                    if (!Physics2D.GetIgnoreLayerCollision(prefab.gameObject.layer, layer)) mask |= 1 << layer;
                Filter = new ContactFilter2D(); Filter.SetLayerMask(mask); Filter.useTriggers = false;
            }
        }

        internal struct Forecast
        {
            public float EnemyHealth, EnemyShield, SelfHealth, SelfShield, ClosestDistance, TerrainBenefit, Time;
            public Vector2 Impact;
            public int Impacts, Bounces, Fragments;
        }

        private readonly HealthComponent self, enemy;
        private readonly Collider2D[] ownColliders, targetColliders;
        private readonly RaycastHit2D[] hits = new RaycastHit2D[32], coverHits = new RaycastHit2D[16];
        private readonly Vector2[] drilled = new Vector2[20];
        private int drilledCount;
        private float drillRadius;
        private readonly float horizon;
        private readonly ProjectileBoundary boundary;
        private readonly float step;
        private WeaponData weapon;
        private AIBounceContactWorld contactWorld;
        public void Dispose() { contactWorld?.Dispose(); contactWorld = null; }
        internal AIProjectilePredictor(HealthComponent self, HealthComponent enemy, float horizon)
        {
            this.self = self; this.enemy = enemy; this.horizon = horizon;
            boundary = ProjectileBoundary.Find(self.gameObject.scene);
            ownColliders = self.GetComponentsInChildren<Collider2D>(); targetColliders = enemy.GetComponentsInChildren<Collider2D>();
            step = Mathf.Clamp(Time.fixedDeltaTime, .005f, .04f);
        }

        internal Forecast Evaluate(WeaponData weapon, Profile profile, Vector2 origin, Vector2 direction, float power)
        {
            this.weapon = weapon; drilledCount = 0;
            var forecast = new Forecast { EnemyHealth = enemy.CurrentHealth, EnemyShield = enemy.CurrentShield,
                SelfHealth = self.CurrentHealth, SelfShield = self.CurrentShield, ClosestDistance = Vector2.Distance(origin, enemy.transform.position), Impact = origin };
            Simulate(profile, origin, direction * weapon.GetLaunchSpeed(power), weapon.BaseDamage, weapon.ExplosionRadius, 0, ref forecast);
            return forecast;
        }

        private void Simulate(Profile profile, Vector2 position, Vector2 velocity, float damage, float radius, float started, ref Forecast forecast)
        {
            float elapsed = 0;
            float rotation = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            int bounces = 0;
            float angularVelocity = 0;
            while (elapsed < profile.Lifetime && started + elapsed < horizon)
            {
                elapsed += step;
                if (profile.Cluster != null && ClusterImpactHandler.NearLanding(self.gameObject.scene, position, velocity, hits))
                {
                    Split(profile, position, Vector2.up, velocity, started + elapsed, ref forecast);
                    return;
                }
                if (profile.Thrust && elapsed >= profile.ThrustDelay && profile.Acceleration > 0)
                {
                    float heading = (rotation - profile.RotationOffset) * Mathf.Deg2Rad;
                    velocity = Vector2.ClampMagnitude(velocity + new Vector2(Mathf.Cos(heading), Mathf.Sin(heading)) * (profile.Acceleration * step), profile.MaxSpeed);
                }
                if (profile.Align && velocity.sqrMagnitude >= profile.MinAlignSpeed * profile.MinAlignSpeed)
                {
                    float heading = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg + profile.RotationOffset;
                    rotation = profile.TurnSpeed > 0 ? Mathf.MoveTowardsAngle(rotation, heading, profile.TurnSpeed * step) : heading;
                }
                velocity = (velocity + profile.Gravity * step) / (1 + profile.Damping * step);
                angularVelocity /= 1 + profile.AngularDamping * step;
                Vector2 delta = velocity * step;
                if (!float.IsFinite(delta.sqrMagnitude)) return;
                forecast.ClosestDistance = Mathf.Min(forecast.ClosestDistance, ClosestDistance(position, targetColliders, out _));
                if (Cast(profile, position, delta, out var hit))
                {
                    var direct = hit.collider.GetComponentInParent<HealthComponent>();
                    if (profile.Cluster != null) { Split(profile, hit.centroid, hit.normal, velocity, started + elapsed, ref forecast); return; }
                    if (profile.Bounce != null && bounces < profile.Bounce.MaximumBounces
                        && (!profile.Bounce.ExplodeOnTankHit || hit.collider.GetComponentInParent<IDamageable>() == null))
                    {
                        if (contactWorld == null) contactWorld = new AIBounceContactWorld();
                        var contactVelocity = contactWorld.Incoming(profile, hit.collider, velocity, hit.normal, step, ref angularVelocity);
                        var reflected = Vector2.Reflect(contactVelocity, hit.normal) * profile.Bounce.Restitution;
                        if (reflected.magnitude >= profile.Bounce.MinimumBounceSpeed)
                        {
                            position = hit.centroid + hit.normal * .02f; velocity = reflected;
                            bounces++; forecast.Bounces++; continue;
                        }
                    }
                    Vector2 impact = hit.point;
                    if (profile.Digger != null && hit.collider.GetComponentInParent<DestructibleTerrain>() != null
                        && (!profile.Digger.ExplodeOnDirectTankHit || direct == null))
                    {
                        Vector2 drill = profile.Digger.AlignAlongVelocity && velocity.sqrMagnitude > .01f ? velocity.normalized : -hit.normal;
                        if (Vector2.Dot(drill, -hit.normal) < .1f) drill = -hit.normal;
                        position = hit.centroid; drillRadius = profile.Digger.CutRadius; drilledCount = 0;
                        for (int i = 0; i < profile.Digger.DigSteps; i++)
                        {
                            if (elapsed + (i + 1) * profile.Digger.StepInterval >= profile.Lifetime
                                || started + elapsed + (i + 1) * profile.Digger.StepInterval >= horizon) return;
                            position += drill * profile.Digger.StepDistance; drilled[drilledCount++] = position;
                        }
                        impact = position; direct = null;
                    }
                    Blast(impact, velocity, hit.normal, direct, damage, radius, started + elapsed, ref forecast);
                    if (hit.collider.GetComponentInParent<DestructibleTerrain>() != null)
                    {
                        float support = SupportBenefit(impact, ExplosionDamage.GetCraterRadius(radius, weapon.TerrainMultiplier));
                        for (int i = 0; i < drilledCount; i++)
                        {
                            float cut = SupportBenefit(drilled[i], drillRadius);
                            if (cut < 0) support = Mathf.Min(support, cut);
                            else if (support >= 0) support = Mathf.Max(support, cut);
                        }
                        forecast.TerrainBenefit += support;
                    }
                    return;
                }
                position += delta;
                if (boundary != null)
                {
                    if (!boundary.IsOutside(position)) continue;
                    Blast(boundary.Clamp(position), velocity, Vector2.zero, null, damage, radius, started + elapsed, ref forecast);
                    return;
                }
                // Test arenas without a boundary still have a lower prediction cutoff.
                if (position.y < Mathf.Min(self.transform.position.y, enemy.transform.position.y) - 15) return;
            }
        }

        private void Split(Profile profile, Vector2 position, Vector2 normal, Vector2 incoming, float time, ref Forecast forecast)
        {
            if (time >= horizon) return;
            if (normal.sqrMagnitude < .001f) normal = Vector2.up;
            position += normal.normalized * .25f;
            for (int i = 0; i < profile.Cluster.ClusterCount; i++)
            {
                Vector2 velocity = ClusterImpactHandler.FragmentVelocity(i, profile.Cluster.ClusterCount, profile.Cluster.EjectionSpeed, incoming);
                forecast.Fragments++;
                Simulate(profile.Child, position, velocity,
                    profile.Cluster.SubmunitionDamage, profile.Cluster.SubmunitionExplosionRadius, time, ref forecast);
            }
        }

        private bool Cast(Profile profile, Vector2 position, Vector2 delta, out RaycastHit2D nearest)
        {
            nearest = default; if (delta.sqrMagnitude < .00000001f) return false;
            int count = Physics2D.CircleCast(position, profile.Radius, delta.normalized, profile.Filter, hits, delta.magnitude);
            float distance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.collider.gameObject.scene != self.gameObject.scene || hit.collider.isTrigger) continue;
                if (hit.distance < distance) { nearest = hit; distance = hit.distance; }
            }
            return nearest.collider != null;
        }

        private void Blast(Vector2 position, Vector2 velocity, Vector2 normal, HealthComponent direct, float damage, float radius, float time, ref Forecast forecast)
        {
            ApplyEstimate(enemy, targetColliders, position, velocity, normal, direct, damage, radius, ref forecast.EnemyHealth, ref forecast.EnemyShield);
            ApplyEstimate(self, ownColliders, position, velocity, normal, direct, damage, radius, ref forecast.SelfHealth, ref forecast.SelfShield);
            forecast.Impact = position; forecast.Time = Mathf.Max(forecast.Time, time); forecast.Impacts++;
        }

        private void ApplyEstimate(HealthComponent target, Collider2D[] colliders, Vector2 center, Vector2 velocity, Vector2 normal,
            HealthComponent direct, float damage, float radius, ref float hp, ref float shield)
        {
            if (hp <= 0) return;
            float distance = ClosestDistance(center, colliders, out var closest);
            bool hit = direct == target;
            if (!hit && (distance >= radius || closest == null)) return;
            var settings = weapon.DamageSettings;
            float visibility = 1;
            if (settings.Enabled && !hit && closest != null && settings.CoverLayers.value != 0)
            {
                Vector2 origin = center + normal.normalized * .01f, middle = closest.bounds.center;
                Vector2 upper = closest.ClosestPoint(middle + Vector2.up * closest.bounds.extents.y * .7f);
                visibility = ((Clear(origin, closest.ClosestPoint(center), target, settings) ? 1 : 0)
                    + (Clear(origin, middle, target, settings) ? 1 : 0) + (Clear(origin, upper, target, settings) ? 1 : 0)) / 3f;
            }
            float incidence = velocity.sqrMagnitude > .000001f && normal.sqrMagnitude > .000001f
                ? Mathf.Abs(Vector2.Dot(velocity.normalized, normal.normalized)) : 1;
            float raw = DamageCalculator.Calculate(damage, radius, hit ? 0 : distance, hit, velocity.magnitude, Mathf.Clamp01(incidence), visibility, settings);
            float absorbed = Mathf.Min(shield, raw * (1 - weapon.ShieldPenetration));
            shield -= absorbed; hp = Mathf.Max(0, hp - (raw - absorbed) * (1 - target.ArmorReduction));
        }

        private bool Clear(Vector2 origin, Vector2 point, HealthComponent target, DamageSettings settings)
        {
            Vector2 delta = point - origin; if (delta.sqrMagnitude < .00000001f) return true;
            var filter = new ContactFilter2D(); filter.SetLayerMask(settings.CoverLayers); filter.useTriggers = false;
            int count = Physics2D.Raycast(origin, delta.normalized, filter, coverHits, delta.magnitude);
            if (count == coverHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                var collider = coverHits[i].collider;
                if (collider == null || collider.gameObject.scene != self.gameObject.scene || collider.isTrigger
                    || collider.GetComponentInParent<HealthComponent>() == target) continue;
                bool excavated = false;
                if (collider.GetComponentInParent<DestructibleTerrain>() != null)
                    for (int j = 0; j < drilledCount; j++) if (Vector2.Distance(coverHits[i].point, drilled[j]) <= drillRadius) excavated = true;
                if (!excavated) return false;
            }
            return true;
        }

        private float SupportBenefit(Vector2 impact, float radius)
        {
            // Conservative terrain utility, not a promise that a future fall will kill a tank.
            float enemyDistance = ClosestDistance(impact, targetColliders, out _);
            float ownDistance = ClosestDistance(impact, ownColliders, out _);
            bool belowEnemy = impact.y < enemy.transform.position.y;
            float enemyBenefit = belowEnemy && Mathf.Abs(impact.x - enemy.transform.position.x) < radius
                && enemyDistance < radius + 1 ? Mathf.Min(12, radius * 5) : 0;
            float ownRisk = impact.y < self.transform.position.y && Mathf.Abs(impact.x - self.transform.position.x) < radius
                && ownDistance < radius + 1 ? 12 : 0;
            return enemyBenefit - ownRisk;
        }

        private static float ClosestDistance(Vector2 point, Collider2D[] colliders, out Collider2D nearest)
        {
            float distance = float.MaxValue; nearest = null;
            foreach (var collider in colliders)
            {
                if (collider == null || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy) continue;
                float candidate = Vector2.Distance(point, collider.ClosestPoint(point));
                if (candidate < distance) { distance = candidate; nearest = collider; }
            }
            return distance;
        }
    }
}
