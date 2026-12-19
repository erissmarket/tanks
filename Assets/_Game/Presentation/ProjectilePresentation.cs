using TankGame.Projectiles;
using UnityEngine;

namespace TankGame.Presentation
{
    [RequireComponent(typeof(Projectile), typeof(Rigidbody2D))]
    public sealed class ProjectilePresentation : MonoBehaviour
    {
        [SerializeField] private Transform visual = null;
        [SerializeField] private GameObject explosionVisual = null;
        private Rigidbody2D body;
        private Projectile projectile;
        private bool impactShown, sized;

        internal static float DisplayScale(SpriteRenderer source, bool fragment)
        {
            if (source == null || source.sprite == null) return 1f;
            var size = source.sprite.bounds.size;
            return (fragment ? .58f : 1.05f) / Mathf.Max(.01f, Mathf.Max(size.x, size.y));
        }
        public GameObject ExplosionVisual => explosionVisual;
        public Transform Visual => visual;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            projectile = GetComponent<Projectile>();
            projectile.Completed += OnCompleted;
        }

        private void LateUpdate()
        {
            if (!sized && projectile.IsInitialized && visual != null)
            {
                float parentScale = visual.parent != null ? Mathf.Abs(visual.parent.lossyScale.x) : 1;
                visual.localScale = Vector3.one * (DisplayScale(visual.GetComponent<SpriteRenderer>(), projectile.IsFragment)
                    / Mathf.Max(.01f, parentScale));
                sized = true;
            }
            Vector2 velocity = body.linearVelocity;
            if (visual != null && velocity.sqrMagnitude > 0.000001f)
                visual.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
        }

        private void OnCompleted(Projectile completed)
        {
            if (impactShown || !completed.HasImpacted || explosionVisual == null) return;
            impactShown = true;
            ShowExplosion(completed.ImpactPosition, completed.ExplosionRadius);
        }

        internal void ShowExplosion(Vector2 position, float radius)
        {
            if (explosionVisual == null) return;
            GameObject effect = Instantiate(explosionVisual, position, Quaternion.identity);
            effect.transform.localScale *= Mathf.Clamp(radius * .65f, .8f, 1.75f);
            var animator = effect.GetComponent<Animator>();
            if (animator != null)
            {
                animator.Play("Base Layer.Explode", 0, 0f);
                animator.Update(0f);
            }
            Destroy(effect, .65f);
        }

        private void OnDestroy() { if (projectile != null) projectile.Completed -= OnCompleted; }
    }
}
