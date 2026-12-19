using UnityEngine;

namespace TankGame.Projectiles
{
    [RequireComponent(typeof(Projectile))]
    public sealed class ClusterImpactHandler : MonoBehaviour, IProjectileImpactHandler
    {
        [SerializeField] private Projectile submunitionPrefab;
        [SerializeField, Range(2, 10)] private int clusterCount = 4;
        [SerializeField, Min(0)] private float submunitionDamage = 15;
        [SerializeField, Min(0)] private float submunitionExplosionRadius = 1.2f;
        [SerializeField, Min(.1f)] private float ejectionSpeed = 8;
        private bool split;
        private Projectile projectile;
        private Rigidbody2D body;
        private readonly RaycastHit2D[] landingHits = new RaycastHit2D[8];
        public int ClusterCount => clusterCount;
        public float SubmunitionDamage => submunitionDamage;
        public float SubmunitionExplosionRadius => submunitionExplosionRadius;
        public float EjectionSpeed => ejectionSpeed;
        public Projectile SubmunitionPrefab => submunitionPrefab;
        private void Awake()
        {
            projectile = GetComponent<Projectile>();
            body = GetComponent<Rigidbody2D>();
        }

        private void FixedUpdate()
        {
            if (split || !projectile.IsInitialized || projectile.IsFinished || !body.simulated) return;
            if (NearLanding(gameObject.scene, body.position, body.linearVelocity, landingHits)
                && Split(Vector2.up, body.linearVelocity))
                projectile.CancelWithoutExplosion();
        }

        internal static bool NearLanding(UnityEngine.SceneManagement.Scene scene, Vector2 position,
            Vector2 velocity, RaycastHit2D[] hits)
        {
            if (velocity.y >= -.5f) return false;
            var filter = new ContactFilter2D();
            filter.useTriggers = false;
            int count = Physics2D.Raycast(position, velocity.normalized, filter, hits,
                Mathf.Min(3f, velocity.magnitude * .14f));
            for (int i = 0; i < count; i++)
            {
                var collider = hits[i].collider;
                if (collider.gameObject.scene == scene && collider.GetComponentInParent<TankGame.Terrain.DestructibleTerrain>() != null)
                    return true;
            }
            return false;
        }

        internal static Vector2 FragmentVelocity(int index, int count, float speed, Vector2 incoming)
            => new Vector2(incoming.x * .45f + (2f * index / (count - 1) - 1f) * speed,
                Mathf.Clamp(incoming.y * .35f, -9f, 2f));
        public bool HandleImpact(Projectile shell, Collision2D collision)
        {
            Split(collision.contactCount > 0 ? collision.GetContact(0).normal : Vector2.up, -collision.relativeVelocity);
            shell.CancelWithoutExplosion();
            return false;
        }
        private bool Split(Vector2 normal, Vector2 velocityAtSplit)
        {
            if (split || projectile.IsFinished || !projectile.IsInitialized) return false;
            split = true;
            var prefab = submunitionPrefab != null ? submunitionPrefab : TankGame.Data.WeaponCatalog.Get(0).ProjectilePrefab;
            if (normal.sqrMagnitude < .001f) normal = Vector2.up;
            var colliders = new Collider2D[clusterCount];
            Vector2 origin = (Vector2)transform.position + normal.normalized * .25f;
            try
            {
                for (int i=0; i<clusterCount; i++)
                {
                    Vector2 velocity = FragmentVelocity(i, clusterCount, ejectionSpeed, velocityAtSplit);
                    var child = Instantiate(prefab, origin, Quaternion.identity);
                    var collider = child.GetComponent<Collider2D>();
                    colliders[i] = collider;
                    for (int previous = 0; previous < i; previous++)
                        if (collider != null && colliders[previous] != null)
                            Physics2D.IgnoreCollision(collider, colliders[previous]);
                    try
                    {
                        child.ConfigureDefense(projectile.ShieldPenetration, projectile.TerrainMultiplier);
                        child.Initialize(projectile.OwnerPlayerIndex,submunitionDamage,submunitionExplosionRadius,velocity,
                            projectile.DamagePolicy,projectile.Shot);
                    }
                    catch { child.gameObject.SetActive(false); Destroy(child.gameObject); throw; }
                }
            }
            catch { projectile.Shot.Cancel(); throw; }
            return true;
        }
    }
}
