using System.Collections;
using TankGame.Core;
using TankGame.Terrain;
using UnityEngine;

namespace TankGame.Projectiles
{
    [RequireComponent(typeof(Projectile)), DisallowMultipleComponent]
    public sealed class DiggerImpactHandler : MonoBehaviour, IProjectileImpactHandler
    {
        [SerializeField, Range(1, 20)] private int digSteps = 6;
        [SerializeField, Min(.05f)] private float digStepDistance = .35f;
        [SerializeField, Min(.1f)] private float digCarveRadius = .5f;
        [SerializeField, Min(0)] private float digStepInterval = .05f;
        [SerializeField] private bool alignAlongVelocity = true;
        [SerializeField] private bool explodeOnDirectTankHit = true;
        public bool IsDigging { get; private set; }
        public int CompletedSteps { get; private set; }
        public int DigSteps => digSteps;
        public float StepDistance => digStepDistance;
        public float CarveRadius => digCarveRadius;
        internal float CutRadius => digCarveRadius * .65f;
        public float StepInterval => digStepInterval;
        public bool AlignAlongVelocity => alignAlongVelocity;
        public bool ExplodeOnDirectTankHit => explodeOnDirectTankHit;
        public bool HandleImpact(Projectile projectile, Collision2D collision)
        {
            if (IsDigging) return false;
            if (explodeOnDirectTankHit && collision.collider.GetComponentInParent<IDamageable>() != null) return true;
            var terrain = collision.collider.GetComponentInParent<DestructibleTerrain>();
            if (terrain == null || collision.contactCount == 0) return true;
            var normal = collision.GetContact(0).normal;
            Vector2 direction = alignAlongVelocity && collision.relativeVelocity.sqrMagnitude > .01f
                ? -collision.relativeVelocity.normalized : -normal;
            // Enter the struck surface; a grazing/upward vector must not drill back into empty air.
            if (Vector2.Dot(direction, -normal) < .1f) direction = -normal;
            IsDigging = true;
            projectile.BeginDeferredImpact();
            StartCoroutine(Drill(projectile, terrain, direction, -collision.relativeVelocity, normal));
            return false;
        }
        private IEnumerator Drill(Projectile projectile, DestructibleTerrain terrain, Vector2 direction, Vector2 velocity, Vector2 normal)
        {
            var wait = new WaitForSeconds(digStepInterval);
            for (int i = 0; i < digSteps; i++)
            {
                if (projectile == null || projectile.IsFinished || !projectile.isActiveAndEnabled || terrain == null) yield break;
                projectile.transform.position += (Vector3)(direction * digStepDistance);
                terrain.Carve(projectile.transform.position, CutRadius);
                CompletedSteps++;
                if (digStepInterval > 0) yield return wait;
            }
            if (projectile != null && !projectile.IsFinished && projectile.isActiveAndEnabled)
                projectile.FinishDeferredImpact(velocity, normal);
        }
        private void OnDisable() => StopAllCoroutines();
        private void OnValidate()
        {
            digSteps = Mathf.Clamp(digSteps, 1, 20);
            digCarveRadius = float.IsFinite(digCarveRadius) ? Mathf.Max(.1f, digCarveRadius) : .5f;
            digStepDistance = float.IsFinite(digStepDistance) ? Mathf.Clamp(digStepDistance, .05f, digCarveRadius) : .35f;
            digStepInterval = float.IsFinite(digStepInterval) ? Mathf.Max(0, digStepInterval) : .05f;
        }
    }
}
