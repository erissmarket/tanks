using System;
using TankGame.Core;
using TankGame.Data;
using UnityEngine;

namespace TankGame.Projectiles
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Projectile : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float maximumLifetime = 10f;
        private Rigidbody2D body;
        private ProjectileBoundary boundary;
        private float damage;
        private float explosionRadius;
        private float elapsedLifetime;
        private bool initialized;
        private bool finished;
        private DamageSettings damageSettings;
        private IProjectileImpactHandler impactHandler;
        private bool handlingCollision, deferredImpact;

        private static int nextPresentationId;
        public int PresentationId { get; private set; }
        public bool IsFragment { get; private set; }
        public ShotContext Shot { get; private set; }
        public DamageSettings DamagePolicy => damageSettings;
        public float ShieldPenetration { get; private set; }
        public float TerrainMultiplier { get; private set; } = 1;
        public static event Action<Projectile> Spawned;
        public void ConfigureDefense(float penetration, float terrain)
        {
            if (initialized || !float.IsFinite(penetration) || penetration < 0 || penetration > 1
                || !float.IsFinite(terrain) || terrain < 0) throw new ArgumentOutOfRangeException(nameof(penetration));
            ShieldPenetration = penetration; TerrainMultiplier = terrain;
        }
        public void CancelWithoutExplosion()
        {
            if (finished) return;
            finished = true;
            if (body != null) body.simulated = false;
            CompleteAndDestroy();
        }

        public int OwnerPlayerIndex { get; private set; } = -1;
        public bool IsInitialized => initialized;
        public bool IsFinished => finished;
        public bool HasImpacted { get; private set; }
        public Vector2 ImpactPosition { get; private set; }
        public Vector2 ImpactVelocity { get; private set; }
        public float ExplosionRadius => explosionRadius;
        public float MaximumLifetime => maximumLifetime;

        public event Action<Projectile> Completed;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            ValidateLifetime();
            impactHandler = GetComponent<IProjectileImpactHandler>();
        }

        public void Initialize(int ownerPlayerIndex, float damage, float explosionRadius, Vector2 launchVelocity,
            DamageSettings damageSettings = default, ShotContext shot = null)
        {
            if (initialized || finished)
                throw new InvalidOperationException("A projectile can only be initialized once.");
            if (ownerPlayerIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(ownerPlayerIndex));
            if (!IsNonNegativeFinite(damage))
                throw new ArgumentOutOfRangeException(nameof(damage));
            if (!IsNonNegativeFinite(explosionRadius))
                throw new ArgumentOutOfRangeException(nameof(explosionRadius));
            if (float.IsNaN(launchVelocity.x) || float.IsInfinity(launchVelocity.x)
                || float.IsNaN(launchVelocity.y) || float.IsInfinity(launchVelocity.y))
                throw new ArgumentOutOfRangeException(nameof(launchVelocity));
            if (!float.IsFinite(launchVelocity.sqrMagnitude))
                throw new ArgumentOutOfRangeException(nameof(launchVelocity));
            damageSettings.Validate();

            if (body == null)
                body = GetComponent<Rigidbody2D>();
            boundary = ProjectileBoundary.Find(gameObject.scene);
            Shot = shot ?? new ShotContext(ownerPlayerIndex);
            if (Shot.OwnerPlayerIndex != ownerPlayerIndex) throw new ArgumentException("Shot owner mismatch.");
            IsFragment = Shot.ActiveCount > 0;
            Shot.Add(this);
            PresentationId = ++nextPresentationId;
            OwnerPlayerIndex = ownerPlayerIndex;
            this.damage = damage;
            this.explosionRadius = explosionRadius;
            this.damageSettings = damageSettings;
            elapsedLifetime = 0f;
            initialized = true;
            body.linearVelocity = launchVelocity;
            Spawned?.Invoke(this);
        }

        private void Update()
        {
            if (finished)
                return;

            if (initialized && !deferredImpact && boundary != null && boundary.IsOutside(body.position))
            {
                FinishImpact(boundary.Clamp(body.position), body.linearVelocity, Vector2.zero, null);
                return;
            }

            elapsedLifetime += Time.deltaTime;
            if (elapsedLifetime >= maximumLifetime)
            {
                finished = true;
                if (body != null)
                    body.simulated = false;
                CompleteAndDestroy();
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!initialized || finished || handlingCollision || deferredImpact)
                return;

            handlingCollision = true;
            try
            {
                if (impactHandler != null && !impactHandler.HandleImpact(this, collision)) return;
                if (finished) return;
                Vector2 impactPosition = collision.contactCount > 0
                    ? collision.GetContact(0).point : (Vector2)transform.position;
                Vector2 normal = collision.contactCount > 0 ? collision.GetContact(0).normal : Vector2.zero;
                IDamageable direct = collision.collider != null ? collision.collider.GetComponentInParent<IDamageable>() : null;
                FinishImpact(impactPosition, collision.relativeVelocity, normal, direct);
            }
            finally { handlingCollision = false; }
        }

        // An impact extension may suspend flight, but only Projectile owns terminal damage/completion.
        internal void BeginDeferredImpact()
        {
            if (!initialized || finished || deferredImpact || !handlingCollision)
                throw new InvalidOperationException("Defer only the first active collision.");
            deferredImpact = true;
            body.linearVelocity = Vector2.zero;
            body.simulated = false;
        }

        internal void FinishDeferredImpact(Vector2 incomingVelocity, Vector2 normal)
        {
            if (!deferredImpact || finished || !isActiveAndEnabled) return;
            FinishImpact(transform.position, incomingVelocity, normal, null);
        }

        private void FinishImpact(Vector2 position, Vector2 velocity, Vector2 normal, IDamageable direct)
        {
            if (finished) return;
            // Both ordinary and deferred impacts use this guard and the same damage transaction.
            finished = true;
            body.simulated = false;
            HasImpacted = true; ImpactPosition = position; ImpactVelocity = velocity;
            try { ExplosionDamage.Apply(position, damage, explosionRadius, damageSettings, direct,
                velocity, normal, GetComponent<Collider2D>(), this); }
            finally { CompleteAndDestroy(); }
        }

        private void CompleteAndDestroy()
        {
            try
            {
                if (Completed != null)
                    foreach (Action<Projectile> handler in Completed.GetInvocationList())
                        try { handler(this); } catch (Exception error) { Debug.LogException(error); }
            }
            finally
            {
                try { Shot?.Remove(this); } finally { Destroy(gameObject); }
            }
        }

        private void OnDestroy() { Shot?.Remove(this); }

        private void OnValidate() => ValidateLifetime();

        private void ValidateLifetime()
        {
            if (float.IsNaN(maximumLifetime) || float.IsInfinity(maximumLifetime))
                maximumLifetime = 10f;
            maximumLifetime = Mathf.Max(0.01f, maximumLifetime);
        }

        private static bool IsNonNegativeFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
        }
    }
}
