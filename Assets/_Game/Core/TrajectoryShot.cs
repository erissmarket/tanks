using System;
using TankGame.Data;
using TankGame.Tank;
using TankGame.Projectiles;
using UnityEngine;

namespace TankGame.Core
{
    /// <summary>Read-only launch settings for local free-flight presentation; carries no gameplay authority.</summary>
    public readonly struct TrajectoryShot
    {
        public readonly Vector2 Origin, Velocity, Gravity;
        public readonly float Damping, Lifetime;
        public readonly float ThrustDelay, ThrustAcceleration, MaximumSpeed;
        public TrajectoryShot(Vector2 origin, Vector2 velocity, Vector2 gravity, float damping, float lifetime,
            float thrustDelay = 0, float thrustAcceleration = 0, float maximumSpeed = 1000)
        {
            if (!Finite(origin) || !Finite(velocity) || !Finite(gravity) || !float.IsFinite(damping) || damping < 0
                || !float.IsFinite(lifetime) || lifetime <= 0 || !float.IsFinite(thrustDelay) || thrustDelay < 0
                || !float.IsFinite(thrustAcceleration) || thrustAcceleration < 0 || !float.IsFinite(maximumSpeed) || maximumSpeed <= 0)
                throw new ArgumentOutOfRangeException(nameof(origin));
            Origin = origin; Velocity = velocity; Gravity = gravity; Damping = damping; Lifetime = lifetime;
            ThrustDelay = thrustDelay; ThrustAcceleration = thrustAcceleration; MaximumSpeed = maximumSpeed;
        }
        private static bool Finite(Vector2 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.sqrMagnitude);

        internal static TrajectoryShot From(WeaponData weapon, TankAim aim, Transform muzzle, Vector2 direction, float power)
        {
            if (weapon == null || weapon.ProjectilePrefab == null || aim == null) throw new ArgumentException("Valid shot configuration required.");
            var body = weapon.ProjectilePrefab.GetComponent<Rigidbody2D>();
            if (body == null) throw new ArgumentException("Physics projectile configuration required.");
            Vector2 selected = aim.ConstrainWorldDirection(direction);
            var flight = weapon.ProjectilePrefab.GetComponent<ProjectileFlight>();
            float gravity = flight != null && flight.OverrideGravity ? flight.CustomGravityScale : body.gravityScale;
            float damping = flight != null && flight.OverrideDrag ? flight.CustomLinearDamping : body.linearDamping;
            bool rocket = flight != null && flight.EnableRocketThrust;
            return new TrajectoryShot(aim.PreviewMuzzlePosition(muzzle, selected), selected * weapon.GetLaunchSpeed(power),
                Physics2D.gravity * gravity, damping, weapon.ProjectilePrefab.MaximumLifetime,
                rocket ? flight.ThrustDelay : 0, rocket ? flight.ThrustAcceleration : 0, rocket ? flight.MaxSpeed : 1000);
        }
    }
}
