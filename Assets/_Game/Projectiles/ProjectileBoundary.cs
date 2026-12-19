using UnityEngine;
using UnityEngine.SceneManagement;

namespace TankGame.Projectiles
{
    internal sealed class ProjectileBoundary : MonoBehaviour
    {
        // Fixed world limits give the host and AI the same arena on every screen.
        // Keep extra headroom for normal artillery arcs.
        private static readonly Rect Arena = Rect.MinMaxRect(-42f, -21f, 42f, 32f);

        internal static ProjectileBoundary Find(Scene scene)
        {
            foreach (var boundary in FindObjectsByType<ProjectileBoundary>())
                if (boundary.gameObject.scene == scene) return boundary;
            return null;
        }

        internal bool IsOutside(Vector2 point) => !Arena.Contains(point);

        internal Vector2 Clamp(Vector2 point) => new Vector2(
            Mathf.Clamp(point.x, Arena.xMin, Arena.xMax),
            Mathf.Clamp(point.y, Arena.yMin, Arena.yMax));
    }
}
