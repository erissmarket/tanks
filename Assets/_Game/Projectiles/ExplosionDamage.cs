using System;
using System.Collections.Generic;
using TankGame.Core;
using TankGame.Data;
using TankGame.Terrain;
using UnityEngine;

namespace TankGame.Projectiles
{
    public static class ExplosionDamage
    {
        public const float TerrainDestructionMultiplier = 0.4f;
        internal static float GetCraterRadius(float blastRadius, float terrainMultiplier)
            => (float)Math.Min(float.MaxValue, (double)blastRadius * terrainMultiplier * TerrainDestructionMultiplier);

        public static event Action<ShotContext, HealthComponent, float> DamageApplied;
        public static event Action<Vector2, float, Projectile> Detonated;
        private sealed class Target
        {
            public IDamageable Damageable;
            public Collider2D Closest;
            public Vector2 Point;
            public float Distance = float.MaxValue;
            public float Damage;
        }

        /// <summary>Freezes all damage before carving/callbacks so cover uses the same pre-impact geometry.</summary>
        public static void Apply(Vector2 center, float damage, float radius, DamageSettings settings,
            IDamageable directTarget = null, Vector2 impactVelocity = default, Vector2 normal = default, Collider2D source = null, Projectile projectile = null)
        {
            settings.Validate();
            if (!Finite(center) || !Finite(impactVelocity) || !Finite(normal)
                || !float.IsFinite(damage) || damage < 0 || !float.IsFinite(radius) || radius < 0)
                throw new ArgumentOutOfRangeException(nameof(center));


            float craterRadius = GetCraterRadius(radius, projectile != null ? projectile.TerrainMultiplier : 1);
            var colliders = Physics2D.OverlapCircleAll(center, Mathf.Max(radius, craterRadius));
            var targets = new Dictionary<IDamageable, Target>();
            var terrains = new HashSet<DestructibleTerrain>();
            foreach (var collider in colliders)
            {
                if (collider == source || collider.isTrigger) continue;
                var terrain = collider.GetComponentInParent<DestructibleTerrain>();
                Vector2 point = collider.ClosestPoint(center);
                float distance = Vector2.Distance(center, point);
                if (terrain != null && craterRadius > 0 && distance <= craterRadius) terrains.Add(terrain);
                if (distance > radius) continue;
                var damageable = collider.GetComponentInParent<IDamageable>();
                if (damageable == null) continue;
                if (!targets.TryGetValue(damageable, out var target))
                    targets.Add(damageable, target = new Target { Damageable = damageable });
                if (distance < target.Distance || (distance == target.Distance
                    && (point.x < target.Point.x || (point.x == target.Point.x && point.y < target.Point.y))))
                { target.Closest = collider; target.Point = point; target.Distance = distance; }
            }
            // Contact at a zero-radius blast still permits its one coordinated direct hit.
            if (directTarget != null && !targets.ContainsKey(directTarget))
                targets.Add(directTarget, new Target { Damageable = directTarget, Point = center, Distance = 0 });

            var hits = new RaycastHit2D[16];
            var filter = new ContactFilter2D(); filter.SetLayerMask(settings.CoverLayers); filter.useTriggers = false;
            float speed = impactVelocity.magnitude;
            float incidence = speed > .0001f && normal.sqrMagnitude > .000001f
                ? Mathf.Clamp01(Mathf.Abs(Vector2.Dot(impactVelocity / speed, normal.normalized))) : 1;
            Vector2 origin = center + (normal.sqrMagnitude > .000001f ? normal.normalized * .01f : Vector2.zero);
            foreach (var target in targets.Values)
            {
                bool direct = ReferenceEquals(target.Damageable, directTarget);
                float visibility = 1;
                if (settings.Enabled && !direct && damage > 0 && radius > 0 && target.Distance < radius && target.Closest != null && settings.CoverLayers.value != 0)
                {
                    var collider = target.Closest; Vector2 middle = collider.bounds.center;
                    Vector2 upper = collider.ClosestPoint(middle + Vector2.up * collider.bounds.extents.y * .7f);
                    int clear = (Clear(origin, target.Point, target.Damageable, source, filter, hits) ? 1 : 0)
                        + (Clear(origin, middle, target.Damageable, source, filter, hits) ? 1 : 0)
                        + (Clear(origin, upper, target.Damageable, source, filter, hits) ? 1 : 0);
                    visibility = clear / 3f;
                }
                target.Damage = DamageCalculator.Calculate(damage, radius, target.Distance, direct, speed, incidence, visibility, settings);
            }
            foreach (var terrain in terrains) terrain.Carve(center, craterRadius);
            foreach (var target in targets.Values)
                if (target.Damage > 0 && !(target.Damageable is UnityEngine.Object obj && obj == null))
                {
                    var health = target.Damageable as HealthComponent;
                    float previous = health != null ? health.CurrentHealth : 0;
                    if (health != null) health.ApplyDamage(target.Damage, projectile != null ? projectile.ShieldPenetration : 0);
                    else target.Damageable.TakeDamage(target.Damage);
                    if (health != null) DamageApplied?.Invoke(projectile?.Shot, health, previous - health.CurrentHealth);
                }
            Detonated?.Invoke(center, radius, projectile);
        }

        private static bool Clear(Vector2 origin, Vector2 point, IDamageable target, Collider2D source,
            ContactFilter2D filter, RaycastHit2D[] hits)
        {
            Vector2 delta = point - origin; float distance = delta.magnitude;
            if (distance < .0001f) return true;
            int count = Physics2D.Raycast(origin, delta / distance, filter, hits, distance);
            // Saturation is conservative cover, never an unbounded query or accidental clear ray.
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                var collider = hits[i].collider;
                if (collider == null || collider == source || collider.isTrigger
                    || (source != null && source.attachedRigidbody != null && collider.attachedRigidbody == source.attachedRigidbody)
                    || ReferenceEquals(collider.GetComponentInParent<IDamageable>(), target)) continue;
                return false;
            }
            return true;
        }

        private static bool Finite(Vector2 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.sqrMagnitude);

        /// <summary>Applies full damage once per damageable component found on a collider or its ancestors.</summary>
        public static void Apply(Vector2 center, float damage, float radius)
        {
            if (float.IsNaN(center.x) || float.IsInfinity(center.x)
                || float.IsNaN(center.y) || float.IsInfinity(center.y))
                throw new ArgumentOutOfRangeException(nameof(center));
            if (float.IsNaN(damage) || float.IsInfinity(damage) || damage < 0f)
                throw new ArgumentOutOfRangeException(nameof(damage));
            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius < 0f)
                throw new ArgumentOutOfRangeException(nameof(radius));

            Collider2D[] colliders = Physics2D.OverlapCircleAll(center, radius);
            var targets = new HashSet<IDamageable>();
            var terrains = new HashSet<DestructibleTerrain>();
            foreach (Collider2D collider in colliders)
            {
                var terrain = collider.GetComponentInParent<DestructibleTerrain>();
                if (terrain != null) terrains.Add(terrain);
                IDamageable target = collider.GetComponentInParent<IDamageable>();
                if (target != null)
                    targets.Add(target);
            }

            foreach (DestructibleTerrain terrain in terrains)
                terrain.Carve(center, radius * TerrainDestructionMultiplier);
            if (damage == 0f) return;

            foreach (IDamageable target in targets)
            {
                if (target is UnityEngine.Object unityTarget && unityTarget == null)
                    continue;
                target.TakeDamage(damage);
            }
        }
    }
}
