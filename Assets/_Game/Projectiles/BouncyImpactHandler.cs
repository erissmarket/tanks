using System;
using TankGame.Core;
using UnityEngine;

namespace TankGame.Projectiles
{
    [RequireComponent(typeof(Projectile)), DisallowMultipleComponent]
    public sealed class BouncyImpactHandler : MonoBehaviour, IProjectileImpactHandler
    {
        [SerializeField, Range(0, 4)] private int maxBounces = 3;
        [SerializeField, Range(.1f, 1f)] private float bounciness = .75f;
        [SerializeField, Min(.1f)] private float minBounceSpeed = 1f;
        [SerializeField] private bool explodeOnTankHit = true;
        public int CurrentBounces { get; private set; }
        public int MaximumBounces => maxBounces;
        public float Restitution => bounciness;
        public float MinimumBounceSpeed => minBounceSpeed;
        public bool ExplodeOnTankHit => explodeOnTankHit;
        private double lastBounceTime = double.NegativeInfinity;
        public event Action<int, Vector2> Bounced;

        public bool HandleImpact(Projectile projectile, Collision2D collision)
        {
            if (lastBounceTime == Time.fixedTimeAsDouble) return false;
            if (collision.contactCount == 0 || CurrentBounces >= maxBounces
                || (explodeOnTankHit && collision.collider.GetComponentInParent<IDamageable>() != null)) return true;
            Vector2 normal = collision.GetContact(0).normal;
            // Unity's solver has already modified body velocity; the contact contains the incoming relative velocity.
            Vector2 velocity = Vector2.Reflect(-collision.relativeVelocity, normal) * bounciness;
            if (velocity.sqrMagnitude < minBounceSpeed * minBounceSpeed) return true;
            var body = projectile.GetComponent<Rigidbody2D>();
            body.position += normal * .02f;
            body.linearVelocity = velocity;
            CurrentBounces++;
            lastBounceTime = Time.fixedTimeAsDouble;
            Bounced?.Invoke(CurrentBounces, velocity);
            return false;
        }
        private void OnValidate()
        {
            maxBounces = Mathf.Clamp(maxBounces, 0, 4);
            bounciness = float.IsFinite(bounciness) ? Mathf.Clamp(bounciness, .1f, 1f) : .75f;
            minBounceSpeed = float.IsFinite(minBounceSpeed) ? Mathf.Max(.1f, minBounceSpeed) : 1f;
        }
    }
}
