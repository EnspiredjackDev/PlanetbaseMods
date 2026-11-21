// Rendered comparisons only, compiled into the explicitly installed diagnostic.
using HarmonyLib;
using Planetbase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ArtChecks
{
    internal static bool Visible;
    internal static readonly List<Texture2D> Originals = new List<Texture2D>();
    internal static readonly List<Texture2D> Additions = new List<Texture2D>();
    internal static readonly List<string> Labels = new List<string>();

    public static IEnumerator Run(GameStateGame game)
    {
        var gui = (GameGui)TradingFleetRuntimeChecks.Field(game, "mGameGui");
        gui.setWindow(null);
        TimeManager.getInstance().pause();
        var models = new List<GameObject>();
        var camera = CameraManager.getInstance().getTransform();
        var previous = new SimpleTransform(camera);
        try
        {
            Originals.Clear(); Additions.Clear(); Labels.Clear();
            Pair(ResourceTypeList.find<Spares>().getIcon(),
                ResourceTypeList.find("RocketParts").getIcon(), "Spares / Rocket Parts");
            Pair(ResourceTypeList.find<Bioplastic>().getIcon(),
                ResourceTypeList.find("SolidRocketFuel").getIcon(), "Bioplastic / Solid Fuel");
            Pair(ComponentTypeList.find<SparesWorkshop>().getIcon(),
                ComponentTypeList.find("RocketPartsWorkshop").getIcon(), "Spares / Rocket Parts Workshop");
            Pair(ComponentTypeList.find<BioplasticProcessor>().getIcon(),
                ComponentTypeList.find("SolidFuelPress").getIcon(), "Processor / Solid Fuel Press");
            Pair(ModuleTypeList.find<ModuleTypeStarport>().getIcon(),
                ModuleTypeList.find("ModuleTypeTradingPort").getIcon(), "Starport / Trading Port");
            Pair(TechList.find<TechConstructorBot>().getIcon(),
                TechList.find("TechOrbitalShipbuilding").getIcon(), "Constructor / Shipbuilding patent");
            Pair(TechList.find<TechConstructorBot>().getIcon(),
                TechList.find("TechSolidPropellant").getIcon(), "Constructor / Propellant patent");
            Visible = true;
            yield return new WaitForEndOfFrame();
            var icons = Path.Combine(TradingFleetRuntimeChecks.Scratch,
                "native-fleet-icons-" + TradingFleetRuntimeChecks.RunId + ".png");
            ScreenCapture.CaptureScreenshot(icons);
            for (int i = 0; i < 8; i++) yield return null;
            Visible = false;

            // Put only visual clones above clear floor near the landed colony ship.
            // They do not enter stock, navigation, saves, or the fleet.
            var colony = Ship.getFirstOfType<ColonyShip>();
            Vector3 centre = colony.getPosition() + new Vector3(0, 0, -22f);
            centre.y = TerrainGenerator.getInstance().getFloorHeight() + .1f;
            var types = new[] { ResourceTypeList.find<Spares>(), ResourceTypeList.find("RocketParts"),
                ResourceTypeList.find<Bioplastic>(), ResourceTypeList.find("SolidRocketFuel") };
            for (int i = 0; i < types.Length; i++)
            {
                var model = types[i].createModel();
                models.Add(model);
                model.transform.position = centre + new Vector3((i - 1.5f) * 1.5f, 0, 0);
                model.transform.rotation = Quaternion.Euler(0, 180, 0);
            }
            camera.position = centre + new Vector3(0, 3.5f, 6f);
            camera.LookAt(centre + Vector3.up * .25f);
            CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
            for (int i = 0; i < 30; i++) yield return null;
            yield return new WaitForEndOfFrame();
            var crates = Path.Combine(TradingFleetRuntimeChecks.Scratch,
                "native-fleet-crates-" + TradingFleetRuntimeChecks.RunId + ".png");
            ScreenCapture.CaptureScreenshot(crates);
            for (int i = 0; i < 8; i++) yield return null;
            TradingFleetRuntimeChecks.Info("ART COMPARISONS " + icons + " ; " + crates
                + " (native/custom pairs, actual rendered assets; inspect images for acceptance)");
        }
        finally
        {
            Visible = false;
            foreach (var model in models) Object.Destroy(model);
            CameraManager.getInstance().setCameraTransform(previous);
        }
    }

    private static void Pair(Texture2D original, Texture2D addition, string label)
    {
        Originals.Add(original); Additions.Add(addition); Labels.Add(label);
    }
}

[HarmonyPatch(typeof(GameStateGame), "onGui")]
internal static class FleetArtComparisonPanel
{
    private static void Postfix()
    {
        if (!ArtChecks.Visible) return;
        var colour = GUI.color;
        var matrix = GUI.matrix;
        try
        {
            GUI.matrix = Matrix4x4.identity;
            float width = 740, height = 80 + ArtChecks.Labels.Count * 94;
            float x = (Screen.width - width) / 2, y = (Screen.height - height) / 2;
            GUI.color = new Color(0, 0, 0, .92f);
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
            var style = new GUIStyle(GUI.skin.label);
            style.fontSize = 18;
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 16, y + 10, width - 30, 30),
                "Vanilla / Fleet additions — 64px, 32px, dimmed 32px", style);
            for (int row = 0; row < ArtChecks.Labels.Count; row++)
            {
                float top = y + 55 + row * 94;
                GUI.color = GuiStyles.UiColorMain;
                GUI.Label(new Rect(x + 16, top + 25, 345, 42), ArtChecks.Labels[row], style);
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(x + 365, top, 64, 64), ArtChecks.Originals[row]);
                GUI.DrawTexture(new Rect(x + 439, top, 64, 64), ArtChecks.Additions[row]);
                GUI.DrawTexture(new Rect(x + 520, top + 16, 32, 32), ArtChecks.Originals[row]);
                GUI.DrawTexture(new Rect(x + 562, top + 16, 32, 32), ArtChecks.Additions[row]);
                GUI.color = new Color(.45f, .45f, .45f, 1);
                GUI.DrawTexture(new Rect(x + 620, top + 16, 32, 32), ArtChecks.Originals[row]);
                GUI.DrawTexture(new Rect(x + 662, top + 16, 32, 32), ArtChecks.Additions[row]);
            }
        }
        finally { GUI.color = colour; GUI.matrix = matrix; }
    }
}
