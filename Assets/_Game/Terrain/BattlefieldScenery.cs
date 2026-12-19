using UnityEngine;

namespace TankGame.Terrain
{
    internal sealed class BattlefieldScenery : MonoBehaviour
    {
        private const int FlakeCount = 112;
        private const int VerticesPerFlake = 9;
        private readonly Vector3[] vertices = new Vector3[FlakeCount * VerticesPerFlake];
        private readonly Color32[] colors = new Color32[FlakeCount * VerticesPerFlake];
        private TerrainThemeController themes;
        private DestructibleTerrain ground;
        private Camera view;
        private SpriteRenderer panorama;
        private Sprite[] backgrounds;
        private MeshRenderer snowfall;
        private Mesh flakes;
        private float elapsed;

        internal void Initialize(TerrainThemeController controller, DestructibleTerrain terrain, Camera camera)
        {
            themes = controller;
            ground = terrain;
            view = camera;
            backgrounds = new[]
            {
                Resources.Load<Sprite>("BattlefieldArt/Valley"),
                Resources.Load<Sprite>("BattlefieldArt/AlpineBackdrop"),
                Resources.Load<Sprite>("BattlefieldArt/RockCanyon")
            };
            panorama = new GameObject("Battlefield panorama").AddComponent<SpriteRenderer>();
            panorama.transform.SetParent(transform, false);
            panorama.sortingOrder = -9;
            panorama.sharedMaterial = ground.GetComponent<SpriteRenderer>().sharedMaterial;

            var snow = new GameObject("Drifting snowfall");
            snow.transform.SetParent(transform, false);
            flakes = new Mesh { name = "Battlefield snowfall" };
            flakes.MarkDynamic();
            flakes.vertices = vertices;
            flakes.uv = new Vector2[vertices.Length];
            var triangles = new int[FlakeCount * 8 * 3];
            for (int i = 0; i < FlakeCount; i++)
            {
                for (int edge = 0; edge < 8; edge++)
                {
                    int t = (i * 8 + edge) * 3;
                    int v = i * VerticesPerFlake;
                    triangles[t] = v;
                    triangles[t + 1] = v + 1 + edge;
                    triangles[t + 2] = v + 1 + (edge + 1) % 8;
                }
            }
            flakes.triangles = triangles;
            snow.AddComponent<MeshFilter>().sharedMesh = flakes;
            snowfall = snow.AddComponent<MeshRenderer>();
            snowfall.sharedMaterial = panorama.sharedMaterial;
            snowfall.sortingOrder = 3;
            themes.ThemeChanged += Show;
            Show(themes.SelectedTheme);
        }

        private void Show(int theme)
        {
            panorama.sprite = backgrounds[theme];
            snowfall.enabled = theme == 1 && panorama.sprite != null;
            UpdateView();
        }

        private void UpdateView()
        {
            if (view == null || panorama.sprite == null) return;
            float height = view.orthographicSize * 2;
            var size = panorama.sprite.bounds.size;
            float scale = Mathf.Max(height * view.aspect / size.x, height / size.y);
            panorama.transform.position = new Vector3(view.transform.position.x, view.transform.position.y, 5);
            panorama.transform.localScale = Vector3.one * scale;
        }

        private void LateUpdate()
        {
            if (panorama == null) return;
            UpdateView();
            if (!snowfall.enabled || view == null || Time.deltaTime <= 0) return;
            elapsed += Time.deltaTime;
            float halfHeight = view.orthographicSize + .4f;
            float halfWidth = halfHeight * view.aspect;
            float viewScale = view.orthographicSize / 5f;
            Vector3 center = view.transform.position;
            for (int i = 0; i < FlakeCount; i++)
            {
                float depth = i % 4 / 3f;
                float x = center.x - halfWidth + Mathf.Repeat(i * .618034f * halfWidth * 2
                    + viewScale * (elapsed * (.08f + depth * .16f) + Mathf.Sin(elapsed * .43f + i * 2.1f) * .18f), halfWidth * 2);
                float y = center.y + halfHeight - Mathf.Repeat(i * .731f + elapsed * viewScale * (.16f + depth * .3f), halfHeight * 2);
                float fade = Mathf.Clamp01((y - ground.SurfaceHeightAt(x)) * 5)
                    * Mathf.Clamp01((center.y + halfHeight - y) * 2);
                float radius = (.014f + depth * .024f) * viewScale;
                int v = i * VerticesPerFlake;
                vertices[v] = new Vector3(x, y);
                colors[v] = new Color32(235, 250, 255, (byte)((89 + 102 * depth) * fade));
                for (int edge = 0; edge < 8; edge++)
                {
                    float angle = edge * Mathf.PI / 4;
                    vertices[v + 1 + edge] = vertices[v] + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    colors[v + 1 + edge] = new Color32(235, 250, 255, 0);
                }
            }
            flakes.vertices = vertices;
            flakes.colors32 = colors;
            flakes.bounds = new Bounds(new Vector3(center.x, center.y), new Vector3(halfWidth * 2 + 1, halfHeight * 2 + 1, 1));
        }

        private void OnDestroy()
        {
            if (themes != null) themes.ThemeChanged -= Show;
            if (flakes != null) Destroy(flakes);
        }
    }
}
