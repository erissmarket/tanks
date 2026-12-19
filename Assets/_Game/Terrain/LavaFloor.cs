using UnityEngine;

namespace TankGame.Terrain
{
    internal sealed class LavaFloor : MonoBehaviour
    {
        internal const float SurfaceY = -13.2f;
        private static readonly int FlowTime = Shader.PropertyToID("_FlowTime");
        private static readonly int SurfaceHeight = Shader.PropertyToID("_SurfaceY");
        private Mesh mesh;
        private Material material;
        private float elapsed;

        internal void Initialize()
        {
            var shader = Resources.Load<Shader>("BattlefieldArt/MoltenLava");
            if (shader == null) throw new System.InvalidOperationException("Molten lava shader is missing.");
            material = new Material(shader);
            material.SetFloat(SurfaceHeight, SurfaceY);
            mesh = new Mesh { name = "Lava cross section" };
            const float halfWidth = 72f;
            const float bottom = -27f;
            const float top = SurfaceY + .15f;
            mesh.vertices = new[]
            {
                new Vector3(-halfWidth, bottom), new Vector3(-halfWidth, top),
                new Vector3(halfWidth, bottom), new Vector3(halfWidth, top)
            };
            mesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };

            var visual = new GameObject("Animated magma");
            visual.transform.SetParent(transform, false);
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 2;
        }

        private void LateUpdate()
        {
            elapsed += Time.deltaTime;
            material.SetFloat(FlowTime, elapsed);
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
        }
    }
}
