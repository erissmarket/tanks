using System;
using TankGame.Multiplayer;
using TankGame.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TankGame.Terrain
{
    internal static class TerrainThemeInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != GameSceneNavigation.OfflineScene && scene.path != GameSceneNavigation.LanScene) return;
            DestructibleTerrain terrain = null;
            SpriteRenderer surface = null, sky = null, far = null, near = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.GetComponentInChildren<TerrainThemeController>(true) != null) return;
                foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (renderer.name == "Soil Ground") terrain = renderer.GetComponent<DestructibleTerrain>();
                    if (renderer.name == "Grass Surface") surface = renderer;
                    if (renderer.name == "Sky") sky = renderer;
                    if (renderer.name == "Mountains Far") far = renderer;
                    if (renderer.name == "Mountains Near") near = renderer;
                }
            }
            if (terrain == null || surface == null) throw new InvalidOperationException("Production terrain references are missing.");
            if (terrain.transform.parent != null && terrain.transform.parent.name == "MVP Battlefield")
            {
                terrain.transform.parent.localScale = new Vector3(4.2f, 3f, 1f);
                terrain.transform.parent.localPosition = Vector3.zero;
            }
            var themes = new TerrainThemeDefinition[3];
            string[] names = { "Grassland", "Snowfield", "Rocklands" };
            for (int i = 0; i < names.Length; i++)
                themes[i] = Resources.Load<TerrainThemeDefinition>("TerrainThemes/" + names[i])
                    ?? throw new InvalidOperationException("Missing terrain theme " + names[i]);
            var owner = new GameObject("Terrain appearance");
            SceneManager.MoveGameObjectToScene(owner, scene);
            var controller = owner.AddComponent<TerrainThemeController>();
            controller.Initialize(terrain, surface, sky, far, near, themes);
#if UNITY_ANDROID && !UNITY_EDITOR
            Application.targetFrameRate = 60;
#endif
            Camera camera = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                camera = root.GetComponentInChildren<Camera>();
                if (camera != null) break;
            }
            owner.AddComponent<BattlefieldScenery>().Initialize(controller, terrain, camera);
            owner.AddComponent<LavaFloor>().Initialize();
            foreach (var root in scene.GetRootGameObjects())
            {
                var flow = root.GetComponentInChildren<TankGame.Core.MatchFlowController>(true);
                if (flow != null) flow.ConfigureLavaFloor(LavaFloor.SurfaceY);
            }
            if (scene.path == GameSceneNavigation.LanScene)
            {
                controller.CanSelect = false;
                owner.AddComponent<LanTerrainThemeStream>().Initialize(controller);
            }
        }
    }
}
