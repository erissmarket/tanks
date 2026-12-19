using System;
using TankGame.Core;
using TankGame.Data;
using UnityEngine;

namespace TankGame.Tank
{
    [RequireComponent(typeof(HealthComponent), typeof(TankMotor))]
    public sealed class TankLoadout : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float muzzleClearance = .24f;
        public TankDefinition Definition { get; private set; }
        public float MovementMultiplier { get; private set; } = 1;
        public int CatalogIndex { get; private set; } = 1;

        public void Apply(TankDefinition definition, ShieldData shield, bool enemy,
            TankUpgrades upgrades = null, EconomyRules economy = null)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            definition.Validate();
            if (!definition.Supports(shield)) throw new InvalidOperationException("Shield exceeds equipment capacity.");
            Definition = definition;
            CatalogIndex = definition.tankId == "scout" ? 0 : definition.tankId == "bastion" ? 2 : 1;
            var stats = new TankStats(definition, upgrades, economy);
            MovementMultiplier = stats.MovementMultiplier * (shield != null ? shield.movementMultiplier : 1);
            GetComponent<HealthComponent>().ConfigureTank(stats.Health, stats.Armor);
            GetComponent<HealthComponent>().EquipShield(shield);
            GetComponent<TankMotor>().ConfigureSpeed(stats.Speed);
            ApplyVisual(definition, enemy);
            ConfigureHitShapes();
        }

        // Compound hit geometry follows the actual sprite and rotating barrel. The root
        // track capsule still supplies ground contact; clients only call ApplyVisual.
        private void ConfigureHitShapes()
        {
            var points = new System.Collections.Generic.List<Vector2>();
            var tracks = GetComponent<Collider2D>();
            foreach (var renderer in GetComponentsInChildren<SpriteRenderer>())
            {
                if (!renderer.enabled || renderer.sprite == null
                    || (renderer.name != "Body" && renderer.name != "Turret" && renderer.name != "Barrel")) continue;
                int count = renderer.sprite.GetPhysicsShapeCount();
                if (count == 0) throw new InvalidOperationException("Tank sprite has no physics outline: " + renderer.sprite.name);
                var collider = renderer.GetComponent<PolygonCollider2D>();
                if (collider == null) collider = renderer.gameObject.AddComponent<PolygonCollider2D>();
                collider.pathCount = count;
                for (int i = 0; i < count; i++)
                {
                    renderer.sprite.GetPhysicsShape(i, points);
                    for (int j = 0; j < points.Count; j++)
                        points[j] = Vector2.Scale(points[j], new Vector2(renderer.flipX ? -1 : 1, renderer.flipY ? -1 : 1));
                    collider.SetPath(i, points);
                }
                collider.sharedMaterial = tracks != null ? tracks.sharedMaterial : null;
                collider.isTrigger = false;
                collider.enabled = GetComponent<Rigidbody2D>().simulated;
            }
        }

        // Client display changes do not configure health or physics.
        public void ApplyVisual(TankDefinition definition, bool enemy)
        {
            foreach (var renderer in GetComponentsInChildren<SpriteRenderer>())
            {
                if (renderer.name == "Body" || renderer.name.Contains("Body"))
                { if (definition.bodySprite != null) renderer.sprite = definition.bodySprite; renderer.color = enemy ? new Color(.82f,.25f,.22f) : definition.color; }
                if (renderer.name == "Turret" || renderer.name.Contains("Turret"))
                { if (definition.turretSprite != null) renderer.sprite = definition.turretSprite; renderer.color = enemy ? new Color(.82f,.25f,.22f) : definition.color; }
                if (renderer.enabled && renderer.name == "Barrel" && renderer.sprite != null)
                {
                    var muzzle = renderer.transform.Find("Muzzle");
                    if (muzzle != null)
                    {
                        // Authored muzzle sat on the lip. Keep the full projectile radius
                        // outside the new gun collider, identically on host and client.
                        float scale = renderer.transform.TransformVector(Vector3.right).magnitude;
                        var position = muzzle.localPosition;
                        position.x = renderer.sprite.bounds.max.x + muzzleClearance / Mathf.Max(.001f, scale);
                        muzzle.localPosition = position;
                    }
                }
            }
        }
    }
}
