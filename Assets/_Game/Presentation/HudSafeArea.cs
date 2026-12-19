using UnityEngine;

namespace TankGame.Presentation
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class HudSafeArea : MonoBehaviour
    {
        private Rect previous;
        private Vector2Int resolution;
        private ScreenOrientation orientation;

        public static Rect ScreenRect
        {
            get
            {
                Rect safe = Screen.safeArea;
                if (safe.width <= 0 || safe.height <= 0 || safe.xMin < 0 || safe.yMin < 0
                    || safe.xMax > Screen.width || safe.yMax > Screen.height)
                    return new Rect(0, 0, Screen.width, Screen.height);
                return safe;
            }
        }

        private void OnEnable() => Apply();
        private void Update()
        {
            if (previous != ScreenRect || resolution.x != Screen.width || resolution.y != Screen.height
                || orientation != Screen.orientation) Apply();
        }

        private void Apply()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            previous = ScreenRect;
            resolution = new Vector2Int(Screen.width, Screen.height);
            orientation = Screen.orientation;
            RectTransform rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(previous.xMin / Screen.width, previous.yMin / Screen.height);
            rect.anchorMax = new Vector2(previous.xMax / Screen.width, previous.yMax / Screen.height);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
