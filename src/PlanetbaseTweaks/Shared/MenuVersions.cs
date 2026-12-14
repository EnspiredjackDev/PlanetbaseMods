using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseMods
{
    internal static class MenuVersions
    {
        private const string PatchId = "local.planetbase.menuversions";
        private static List<GUIContent> labels;

        internal static void Install()
        {
            // Both DLLs include this file. Only the first one needs to patch the menu.
            if (!Harmony.HasAnyPatches(PatchId))
                new Harmony(PatchId).Patch(AccessTools.Method(typeof(TitleScene), "onGui"),
                    postfix: new HarmonyMethod(typeof(MenuVersions), "Draw"));
        }

        private static void Draw()
        {
            if (Event.current.type != EventType.Repaint || Input.GetKey(KeyCode.Space) ||
                !(GameManager.getInstance().getGameState() is GameStateTitle))
                return;

            // Wait until the menu so both plugins have finished loading.
            if (labels == null)
            {
                labels = new List<GUIContent>();
                foreach (string id in new[] { "local.planetbase.tweaks", "local.planetbase.vr" })
                {
                    PluginInfo plugin;
                    if (Chainloader.PluginInfos.TryGetValue(id, out plugin))
                        labels.Add(new GUIContent(plugin.Metadata.Name + " " + plugin.Metadata.Version));
                }
            }

            if (labels.Count == 0)
                return;

            var styles = GuiStyles.getInstance();
            var style = styles.getLabelStyle(FontSize.Normal);
            float bottom = Screen.height - 3 - style.CalcSize(labels[0]).y;
            if (labels.Count > 1)
                style = styles.getLabelStyle((FontSize)17);

            foreach (var label in labels)
            {
                Vector2 size = style.CalcSize(label);
                bottom -= size.y;
                GUI.Label(new Rect(Screen.width - 3 - size.x, bottom, size.x, size.y), label, style);
            }
        }
    }
}
