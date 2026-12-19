using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TankGame.AI
{
    /// <summary>Contact recorder used only in a private physics scene, never on a gameplay projectile.</summary>
    public sealed class AIBounceProbe : MonoBehaviour
    {
        internal bool Contact;
        internal Vector2 Incoming;
        private void OnCollisionEnter2D(Collision2D collision) => Record(collision);
        private void OnCollisionStay2D(Collision2D collision) => Record(collision);
        private void Record(Collision2D collision) { Contact = true; Incoming = -collision.relativeVelocity; }
    }

    internal sealed class AIBounceContactWorld : IDisposable
    {
        private readonly Scene scene;
        private readonly PhysicsScene2D physics;
        private readonly Rigidbody2D body;
        private readonly CircleCollider2D shell;
        private readonly BoxCollider2D floor;
        private readonly AIBounceProbe recorder;
        internal AIBounceContactWorld()
        {
            // Unload is asynchronous; a restart or a second synchronous search must not reuse its name.
            scene = SceneManager.CreateScene("AI isolated contact forecast " + Guid.NewGuid().ToString("N"), new CreateSceneParameters(LocalPhysicsMode.Physics2D));
            physics = scene.GetPhysicsScene2D();
            var moving = new GameObject("AI contact probe") { hideFlags = HideFlags.HideAndDontSave };
            SceneManager.MoveGameObjectToScene(moving, scene);
            body = moving.AddComponent<Rigidbody2D>(); body.gravityScale = 0; body.linearDamping = body.angularDamping = 0;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            shell = moving.AddComponent<CircleCollider2D>(); recorder = moving.AddComponent<AIBounceProbe>();
            var ground = new GameObject("AI contact plane") { hideFlags = HideFlags.HideAndDontSave };
            SceneManager.MoveGameObjectToScene(ground, scene);
            floor = ground.AddComponent<BoxCollider2D>(); floor.size = new Vector2(100, 1); floor.offset = new Vector2(0, -.5f);
        }
        internal Vector2 Incoming(AIProjectilePredictor.Profile profile, Collider2D surface, Vector2 velocity,
            Vector2 normal, float step, ref float angularVelocity)
        {
            body.simulated = false;
            body.mass = profile.Mass; body.constraints = profile.Constraints;
            shell.radius = profile.Radius; shell.sharedMaterial = profile.Material; floor.sharedMaterial = surface.sharedMaterial;
            Vector2 tangent = new Vector2(normal.y, -normal.x);
            body.position = new Vector2(0, profile.Radius + .0001f); body.rotation = 0;
            body.linearVelocity = new Vector2(Vector2.Dot(velocity, tangent), Vector2.Dot(velocity, normal));
            body.angularVelocity = angularVelocity; recorder.Contact = false;
            body.simulated = true;
            // Simulate ONLY the isolated two-collider scene. The live world's clock and geometry never advance.
            physics.Simulate(step);
            angularVelocity = body.angularVelocity;
            return recorder.Contact ? tangent * recorder.Incoming.x + normal * recorder.Incoming.y : velocity;
        }
        public void Dispose() { if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene); }
    }
}
