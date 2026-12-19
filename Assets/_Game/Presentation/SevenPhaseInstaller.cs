using TankGame.Core;
using TankGame.Multiplayer;
using TankGame.Testing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TankGame.Presentation
{
    internal static class SevenPhaseInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path == GameSceneNavigation.MenuScene)
            {
                foreach(var root in scene.GetRootGameObjects())
                {
                    var menu=root.GetComponentInChildren<MainMenuController>(true);
                    if(menu!=null && menu.GetComponent<CampaignMenu>()==null)menu.gameObject.AddComponent<CampaignMenu>();
                }
                return;
            }
            if(scene.path!=GameSceneNavigation.OfflineScene && scene.path!=GameSceneNavigation.LanScene)return;
            foreach(var root in scene.GetRootGameObjects())
            {
                var bootstrap=root.GetComponentInChildren<BackendTestBootstrap>(true);
                if(bootstrap==null || bootstrap.GetComponent<BattleSession>()!=null)continue;
                bootstrap.gameObject.AddComponent<BattleSession>();
                bootstrap.gameObject.AddComponent<BattleInterface>();
                bootstrap.gameObject.AddComponent<CombatFeedback>();
                for (int i = 0; i < 2; i++)
                {
                    var player = bootstrap.PlayerAt(i);
                    if (player != null) TankArtwork.Install(player.transform, i == 1);
                }
                if(scene.path==GameSceneNavigation.LanScene)bootstrap.gameObject.AddComponent<LanBattleFeatures>();
            }
        }
    }
}
