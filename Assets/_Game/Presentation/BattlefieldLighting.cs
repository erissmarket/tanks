using TankGame.Core;
using TankGame.Terrain;
using TankGame.Testing;
using UnityEngine;

namespace TankGame.Presentation
{
    internal sealed class BattlefieldLighting : MonoBehaviour
    {
        private const int FlashLimit = 12;
        private const float FlashLifetime = .65f;
        private readonly SpriteRenderer[] shadows = new SpriteRenderer[2];
        private readonly CapsuleCollider2D[] tracks = new CapsuleCollider2D[2];
        private readonly SpriteRenderer[] flashes = new SpriteRenderer[FlashLimit];
        private readonly float[] ages = new float[FlashLimit];
        private readonly float[] sizes = new float[FlashLimit];
        private DestructibleTerrain ground;
        private Sprite soft;
        private Texture2D texture;
        private Material material;
        private Material sparkMaterial;
        private ParticleSystem sparks;
        private int nextFlash;

        internal void Initialize(BattleSession battle, BackendTestBootstrap bootstrap)
        {
            ground = battle.InScene<DestructibleTerrain>();
            material = ground.GetComponent<SpriteRenderer>().sharedMaterial;
            const int size = 64;
            texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2((x - 31.5f) / 31.5f, (y - 31.5f) / 31.5f).magnitude;
                    pixels[y * size + x] = new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 2));
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            soft = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, size);
            for (int i = 0; i < 2; i++)
            {
                tracks[i] = bootstrap.PlayerAt(i).GetComponent<CapsuleCollider2D>();
                shadows[i] = CreateSprite("Tank contact shadow", 2);
            }

            var emitter = new GameObject("Impact sparks");
            emitter.transform.SetParent(transform, false);
            emitter.SetActive(false);
            sparks = emitter.AddComponent<ParticleSystem>();
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = .45f;
            main.maxParticles = FlashLimit * 12;
            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.enabled = false;
            var fading = sparks.colorOverLifetime;
            fading.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            fading.color = new ParticleSystem.MinMaxGradient(gradient);
            sparkMaterial = new Material(material) { mainTexture = texture };
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sparkMaterial;
            renderer.sortingOrder = 111;
            emitter.SetActive(true);
            sparks.Play();
        }

        private SpriteRenderer CreateSprite(string name, int order)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            renderer.sprite = soft;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            return renderer;
        }

        internal void PresentImpact(Vector2 point, float radius, FeedbackStyle style)
        {
            int slot = nextFlash;
            nextFlash = (nextFlash + 1) % FlashLimit;
            var flash = flashes[slot];
            if (flash == null) flashes[slot] = flash = CreateSprite("Explosion fireball light", 110);
            ages[slot] = 0;
            sizes[slot] = Mathf.Clamp(radius * 4, 2.4f, 6);
            flash.transform.position = point;
            flash.enabled = true;
            AnimateFlash(slot);
            for (int i = 0; i < style.Rays; i++)
            {
                float angle = (i + .35f) * Mathf.PI * 2 / style.Rays;
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = point,
                    velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.Clamp(radius * 2, 1, 5),
                    startSize = .13f,
                    startLifetime = .28f + i % 3 * .04f,
                    startColor = Color.Lerp(style.Color, Color.yellow, .35f)
                }, 1);
            }
        }

        private void AnimateFlash(int index)
        {
            float progress = ages[index] / FlashLifetime;
            var renderer = flashes[index];
            renderer.enabled = progress < 1;
            renderer.color = Color.Lerp(new Color(1, 1, .85f), new Color(1, .18f, .025f, 0), progress);
            renderer.transform.localScale = Vector3.one * sizes[index] * (.45f + progress);
        }

        private void LateUpdate()
        {
            if (ground == null) return;
            for (int i = 0; i < shadows.Length; i++)
            {
                var track = tracks[i];
                if (track == null) continue;
                Vector3 foot = track.transform.TransformPoint(track.offset - Vector2.up * track.size.y * .5f);
                float height = ground.SurfaceHeightAt(foot.x);
                float lift = Mathf.Max(0, foot.y - height);
                float slope = (ground.SurfaceHeightAt(foot.x + .4f) - ground.SurfaceHeightAt(foot.x - .4f)) / .8f;
                var shadow = shadows[i];
                shadow.color = new Color(.035f, .025f, .02f, .8f / (1 + lift * 3));
                shadow.transform.SetPositionAndRotation(new Vector3(foot.x - .1f, height + .035f),
                    Quaternion.Euler(0, 0, Mathf.Atan(slope) * Mathf.Rad2Deg));
                float size = Mathf.Abs(track.transform.lossyScale.x) / .9f;
                shadow.transform.localScale = new Vector3(1.65f * size, .27f * size, 1);
            }
            for (int i = 0; i < flashes.Length; i++)
            {
                if (flashes[i] == null || !flashes[i].enabled) continue;
                ages[i] += Time.deltaTime;
                AnimateFlash(i);
            }
        }

        private void OnDestroy()
        {
            if (sparkMaterial != null) Destroy(sparkMaterial);
            if (soft != null) Destroy(soft);
            if (texture != null) Destroy(texture);
        }
    }
}
