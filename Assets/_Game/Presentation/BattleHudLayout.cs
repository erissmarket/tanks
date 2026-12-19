using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace TankGame.Presentation
{
    internal static class BattleHudLayout
    {
        internal static RectTransform Create(Transform owner, string name)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(owner, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1000, 600);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var safe = InterfaceLayout.Rect(root.transform, "Safe Area", Vector2.one * .5f, Vector2.zero, Vector2.zero);
            safe.gameObject.AddComponent<HudSafeArea>();
            return safe;
        }

        internal static Button Button(RectTransform parent, string name, string title, Rect area, UnityAction click)
        {
            var button = InterfaceLayout.Button(parent, name, title, Vector2.zero, area.size, click);
            Place((RectTransform)button.transform, area);
            button.image.color = new Color(.09f, .13f, .17f, .83f);
            button.GetComponentInChildren<Text>().fontSize = 17;
            return button;
        }

        internal static void Place(RectTransform rect, Rect area)
        {
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.anchoredPosition = new Vector2(area.center.x, -area.center.y);
        }
    }
}
