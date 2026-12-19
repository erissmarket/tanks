using System;
using TankGame.Core;
using UnityEngine;

namespace TankGame.Presentation
{
    /// <summary>Local cosmetic dots are allocated once. This component never fires, simulates or damages anything.</summary>
    public sealed class TrajectoryPreview : MonoBehaviour
    {
        [SerializeField, Range(4, 64)] private int dotCount = 16;
        [SerializeField, Range(.02f, .25f)] private float timeStep = .04f;
        [SerializeField, Min(.25f)] private float maximumDistance = 2.25f;
        [SerializeField, Range(.05f, 1f)] private float predictionTime = .46f;
        private Func<bool> visible;
        private Func<TrajectoryShot> shot;
        private Vector2[] points;
        private SpriteRenderer[] dots;
        private Texture2D texture;
        private Sprite sprite;
        private float viewScale = 1f;
        public int VisibleDotCount { get; private set; }
        public Vector2 FirstPoint => points != null ? points[0] : Vector2.zero;
        public Vector2 LastPoint => points != null && VisibleDotCount > 0 ? points[VisibleDotCount - 1] : Vector2.zero;

        public void Bind(Func<bool> permission, Func<TrajectoryShot> source)
        {
            visible = permission ?? throw new ArgumentNullException(nameof(permission));
            shot = source ?? throw new ArgumentNullException(nameof(source));
            if (dots != null) return;
            var view = Camera.main;
            if (view != null && view.orthographic) viewScale = Mathf.Max(1f, view.orthographicSize / 5f);
            Validate(); points = new Vector2[dotCount]; dots = new SpriteRenderer[dotCount];
            texture = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Temporary trajectory dot" };
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                texture.SetPixel(x, y, new Vector2(x - 7.5f, y - 7.5f).sqrMagnitude <= 49 ? Color.white : Color.clear);
            texture.Apply(false, true);
            sprite = Sprite.Create(texture, new Rect(0, 0, 16, 16), Vector2.one * .5f, 16);
            for (int i = 0; i < dots.Length; i++)
            {
                var dot = new GameObject("Trajectory dot"); dot.transform.SetParent(transform, false);
                dot.transform.localScale = Vector3.one * (.145f * viewScale);
                dots[i] = dot.AddComponent<SpriteRenderer>(); dots[i].sprite = sprite;
                dots[i].sortingOrder = 25; dots[i].color = Color.Lerp(new Color(.75f, .98f, 1f), new Color(1f, .71f, .26f, .46f), i / (float)dots.Length);
                dots[i].enabled = false;
            }
        }

        private void LateUpdate()
        {
            int count = visible != null && visible() ? BallisticTrajectory.Fill(points, shot(), timeStep, Time.fixedDeltaTime, maximumDistance * viewScale, predictionTime) : 0;
            VisibleDotCount = count;
            if (dots == null) return;
            for (int i = 0; i < dots.Length; i++)
            {
                dots[i].enabled = i < count;
                if (i < count) dots[i].transform.position = new Vector3(points[i].x, points[i].y, 0);
            }
        }
        private void OnDisable()
        {
            VisibleDotCount = 0;
            if (dots != null) foreach (var dot in dots) if (dot != null) dot.enabled = false;
        }
        private void OnDestroy()
        {
            if (dots != null) foreach (var dot in dots) if (dot != null) Destroy(dot.gameObject);
            if (sprite != null) Destroy(sprite);
            if (texture != null) Destroy(texture);
        }
        private void OnValidate() => Validate();
        private void Validate()
        {
            dotCount = Mathf.Clamp(dotCount, 4, 64);
            timeStep = float.IsFinite(timeStep) ? Mathf.Clamp(timeStep, .02f, .25f) : .08f;
            maximumDistance = float.IsFinite(maximumDistance) ? Mathf.Clamp(maximumDistance, .25f, 5f) : 2.25f;
            predictionTime = float.IsFinite(predictionTime) ? Mathf.Clamp(predictionTime, .05f, 1f) : .32f;
        }
    }
}
