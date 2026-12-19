using System;
using UnityEngine;
using UnityEngine.UI;

namespace TankGame.Terrain
{
    [DefaultExecutionOrder(-100)]
    public sealed class TerrainThemeController : MonoBehaviour
    {
        [SerializeField] private DestructibleTerrain terrain;
        [SerializeField] private SpriteRenderer soilRenderer;
        [SerializeField] private SpriteRenderer surfaceRenderer;
        [SerializeField] private SpriteRenderer skyRenderer;
        [SerializeField] private SpriteRenderer farMountains;
        [SerializeField] private SpriteRenderer nearMountains;
        [SerializeField] private TerrainThemeDefinition[] themes = Array.Empty<TerrainThemeDefinition>();
        [SerializeField] private int selectedTheme;
        [SerializeField] private Button[] buttons = Array.Empty<Button>();
        private UnityEngine.Events.UnityAction[] handlers;
        private bool appearanceApplied;
        public event Action<int> ThemeChanged;
        public int SelectedTheme => selectedTheme;
        public TerrainThemeDefinition[] Themes => (TerrainThemeDefinition[])themes.Clone();

        public bool CanSelect { get; internal set; } = true;

        public void Initialize(DestructibleTerrain ground, SpriteRenderer surface, SpriteRenderer sky,
            SpriteRenderer far, SpriteRenderer near, TerrainThemeDefinition[] available)
        {
            terrain = ground; soilRenderer = ground.GetComponent<SpriteRenderer>(); surfaceRenderer = surface;
            skyRenderer = sky; farMountains = far; nearMountains = near; themes = available;
            ApplyTheme(0);
        }

        private void OnEnable()
        {
            handlers = new UnityEngine.Events.UnityAction[buttons.Length];
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                handlers[i] = () => SelectTheme(index);
                if (buttons[i] != null) buttons[i].onClick.AddListener(handlers[i]);
            }
        }

        private void OnDisable()
        {
            if (handlers == null) return;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] != null && i < handlers.Length) buttons[i].onClick.RemoveListener(handlers[i]);
        }

        public bool ShowPanel { get; set; } = true;
        private void OnGUI()
        {
            if (!ShowPanel) return;
            Rect safe = Screen.safeArea;
            float scale = Mathf.Min(safe.width / 1000f, safe.height / 600f);
            if (scale <= 0 || themes.Length == 0) return;
            var matrix = GUI.matrix; bool enabled = GUI.enabled;
            GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax), Quaternion.identity, Vector3.one * scale);
            GUILayout.BeginArea(new Rect(700, 45, 280, 90), GUI.skin.box);
            GUILayout.Label("Terrain: " + themes[selectedTheme].displayName + (CanSelect ? "" : " (Host)"));
            GUILayout.BeginHorizontal(); GUI.enabled = CanSelect;
            for (int i = 0; i < themes.Length; i++)
                if (GUILayout.Button(themes[i].displayName, GUILayout.Height(38)) && i != selectedTheme) SelectTheme(i);
            GUILayout.EndHorizontal(); GUILayout.EndArea();
            GUI.enabled = enabled; GUI.matrix = matrix;
        }

        public void SelectTheme(int index)
        {
            if (!CanSelect) throw new InvalidOperationException("Only the LAN host can select terrain.");
            ApplyTheme(index);
        }

        internal void ApplyTheme(int index)
        {
            if (index < 0 || index >= themes.Length || themes[index] == null)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (appearanceApplied && selectedTheme == index) return;
            TerrainThemeDefinition theme = themes[index];
            if (theme.soil == null || theme.surface == null)
                throw new InvalidOperationException("Terrain theme requires soil and surface sprites.");
            if (Application.isPlaying && terrain != null)
                terrain.ApplyAppearance(theme.soil, theme.surface);
            else
            {
                soilRenderer.sprite = theme.soil;
                surfaceRenderer.sprite = theme.surface;
            }
            soilRenderer.color = surfaceRenderer.color = Color.white;
            if (skyRenderer != null) skyRenderer.color = theme.skyTint;
            if (farMountains != null) farMountains.color = theme.farMountainTint;
            if (nearMountains != null) nearMountains.color = theme.nearMountainTint;
            bool changed = selectedTheme != index;
            selectedTheme = index;
            appearanceApplied = true;
            if (changed) ThemeChanged?.Invoke(index);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                var colors = buttons[i].colors;
                colors.normalColor = i == index ? theme.accentColor : new Color(0.16f, 0.22f, 0.28f, 0.95f);
                colors.highlightedColor = i == index ? theme.accentColor * 1.12f : new Color(0.28f, 0.35f, 0.42f);
                colors.pressedColor = theme.accentColor * 0.8f;
                colors.selectedColor = colors.normalColor;
                colors.fadeDuration = 0.08f;
                buttons[i].colors = colors;
            }
        }
    }
}
