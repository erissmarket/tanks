using UnityEngine;

namespace TankGame.Presentation
{
    internal static class TankArtwork
    {
        public static void Install(Transform tank, bool enemy)
        {
            var visual = tank.Find("TankVisual");
            if (visual == null) return;
            var hull = visual.Find("Body").GetComponent<SpriteRenderer>();
            var tracks = visual.Find("Tracks").GetComponent<SpriteRenderer>();
            var turret = visual.Find("TurretPivot/Turret").GetComponent<SpriteRenderer>();
            var barrel = visual.Find("TurretPivot/BarrelPivot/Barrel").GetComponent<SpriteRenderer>();
            string side = enemy ? "Navy" : "Olive";
            var hullArt = Resources.Load<Sprite>("BattlefieldArt/" + side + "Hull");
            var tracksArt = Resources.Load<Sprite>("BattlefieldArt/" + side + "Tracks");
            var barrelArt = Resources.Load<Sprite>("BattlefieldArt/" + side + "Barrel");
            if (hullArt == null || tracksArt == null || barrelArt == null)
            {
                Debug.LogError("Detailed tank artwork is incomplete for " + side, tank);
                return;
            }

            // The original renderers still supply the authored hit shapes and muzzle reference.
            Overlay(hull, hullArt, "Detailed hull", new Vector2(1.54f, .67f), new Vector2(0, .12f));
            Overlay(tracks, tracksArt, "Detailed tracks", new Vector2(1.7f, .38f), Vector2.zero);
            Overlay(barrel, barrelArt, "Detailed barrel", new Vector2(.9f, .16f), Vector2.zero);
            turret.forceRenderingOff = true;
        }

        private static void Overlay(SpriteRenderer anchor, Sprite art, string name, Vector2 size, Vector2 offset)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(anchor.transform, false);
            renderer.transform.localPosition = offset;
            renderer.transform.localScale = new Vector3(size.x / art.bounds.size.x, size.y / art.bounds.size.y, 1);
            renderer.sprite = art;
            renderer.sharedMaterial = anchor.sharedMaterial;
            renderer.sortingLayerID = anchor.sortingLayerID;
            renderer.sortingOrder = anchor.sortingOrder;
            anchor.forceRenderingOff = true;
        }
    }
}
