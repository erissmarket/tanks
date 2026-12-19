using System;
using TankGame.Core;
using TankGame.Tank;
using UnityEngine;

namespace TankGame.Presentation
{
    /// <summary>Bounded free-flight prediction using the selected weapon's gravity, damping and delayed thrust. No collision prediction.</summary>
    public static class BallisticTrajectory
    {
        public static int Fill(Vector2[] points, TrajectoryShot shot, float sampleStep, float physicsStep, float distanceLimit, float timeLimit = 10f)
        {
            if (points == null || points.Length < 2 || !float.IsFinite(sampleStep) || sampleStep <= 0
                || !float.IsFinite(physicsStep) || physicsStep < .001f || !float.IsFinite(distanceLimit) || distanceLimit <= 0
                || shot.Lifetime <= 0 || !float.IsFinite(shot.Lifetime) || !float.IsFinite(timeLimit) || timeLimit <= 0) throw new ArgumentOutOfRangeException(nameof(sampleStep));
            Vector2 position = shot.Origin, velocity = shot.Velocity, before = position;
            Vector2 heading = velocity.normalized;
            float time = 0, traveled = 0;
            int count = 1; points[0] = position;
            // Bound work even when configuration comes from an unusually long-lived projectile.
            int iterations = 0;
            for (int i = 1; i < points.Length; i++)
            {
                float sampleTime = i * sampleStep;
                if (sampleTime > Mathf.Min(shot.Lifetime, Mathf.Min(timeLimit, 10f)) + .000001f) break;
                while (time + .000001f < sampleTime)
                {
                    if (++iterations > 10000) return count;
                    before = position;
                    if (shot.ThrustAcceleration > 0 && time + physicsStep + .000001f >= shot.ThrustDelay)
                        velocity = Vector2.ClampMagnitude(velocity + heading * (shot.ThrustAcceleration * physicsStep), shot.MaximumSpeed);
                    if (velocity.sqrMagnitude > .01f) heading = velocity.normalized;
                    velocity = (velocity + shot.Gravity * physicsStep) / (1f + shot.Damping * physicsStep);
                    Vector2 next = position + velocity * physicsStep;
                    traveled += Vector2.Distance(position, next);
                    if (traveled > distanceLimit || !float.IsFinite(next.sqrMagnitude)) return count;
                    position = next; time += physicsStep;
                }
                points[count++] = Vector2.Lerp(before, position, Mathf.Clamp01(1f - (time - sampleTime) / physicsStep));
            }
            return count;
        }
    }
}
