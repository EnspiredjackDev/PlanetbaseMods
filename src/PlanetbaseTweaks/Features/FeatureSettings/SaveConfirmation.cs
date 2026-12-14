using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class SaveFeatures
    {
        internal static List<string> DisabledIn(string path)
        {
            var found = new HashSet<string>();
            var settings = new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit };
            using (var file = File.OpenRead(path))
            using (var reader = XmlReader.Create(file, settings))
            {
                int fleetDepth = -1;
                while (reader.Read())
                {
                    if (reader.NodeType != XmlNodeType.Element) continue;
                    if (reader.Depth <= fleetDepth) fleetDepth = -1;
                    string feature = null;
                    switch (reader.Name)
                    {
                        case "module-type":
                        case "component-type":
                            feature = FeatureSettings.SavedFeature(reader["value"]);
                            break;
                        case "resource":
                            feature = FeatureSettings.SavedFeature(reader["type"]);
                            break;
                        case TradingFleetSave.Key:
                            fleetDepth = reader.Depth;
                            break;
                        case "vessel":
                            if (fleetDepth >= 0) feature = FeatureSettings.FleetName;
                            break;
                        case "item":
                            if (fleetDepth >= 0) feature = FeatureSettings.SavedFeature(reader["type"]);
                            break;
                        case OxygenUpgrades.SaveKey:
                            int level;
                            if (int.TryParse(reader["value"], out level) && level > 0)
                                feature = FeatureSettings.OxygenName;
                            break;
                        case OxygenUpgrades.OrderKey:
                            feature = FeatureSettings.OxygenName;
                            break;
                        case ReinforcedRobots.SaveKey:
                            if (string.Equals(reader["value"], "true", StringComparison.OrdinalIgnoreCase))
                                feature = FeatureSettings.RobotsName;
                            break;
                        case Fitness.Key:
                        case ColonyGames.Key:
                            feature = FeatureSettings.SportsName;
                            break;
                        case "interaction":
                            if (reader["tweaks-workout"] != null) feature = FeatureSettings.SportsName;
                            break;
                    }
                    if (feature != null) found.Add(feature);
                }
            }
            var result = new List<string>();
            foreach (string name in FeatureSettings.Names)
                if (found.Contains(name) && !FeatureSettings.Enabled(name)) result.Add(name);
            return result;
        }
    }

    // Continue normally constructs the game state directly, bypassing Load Game.
    [HarmonyPatch(typeof(GameManager), "setGameStateGameContinue")]
    internal static class ContinueSave
    {
        private static bool Prefix(GameManager __instance)
        {
            if (FeatureSettings.AllEnabled) return true;
            var save = SaveData.getMostRecentSave();
            __instance.setGameStateGameLoad(save.getPath(), save.getPlanetIndex(), save.createChallenge());
            return false;
        }
    }

    [HarmonyPatch(typeof(GameManager), "setGameStateGameLoad")]
    internal static class ConfirmSave
    {
        internal static GuiWindow Pending;
        private static bool confirmed;

        private static bool Prefix(GameManager __instance, string name, int planetIndex, Challenge challenge)
        {
            if (confirmed || FeatureSettings.AllEnabled) return true;
            var state = __instance.getGameState();
            if (!(state is GameStateTitle || state is GameStateLoadGame || state is GameStateChallengeSelection))
                return true;
            if (Pending != null) return false;
            List<string> features;
            try { features = SaveFeatures.DisabledIn(name); }
            catch (IOException ex) { return ScanFailed(ex); }
            catch (UnauthorizedAccessException ex) { return ScanFailed(ex); }
            catch (XmlException ex) { return ScanFailed(ex); }
            if (features.Count == 0) return true;
            Pending = new SaveConfirmation(features, delegate {
                Pending = null;
                confirmed = true;
                try { __instance.setGameStateGameLoad(name, planetIndex, challenge); }
                finally { confirmed = false; }
            });
            return false;
        }

        private static bool ScanFailed(Exception error)
        {
            Debug.LogError("Planetbase Tweaks could not check the save: " + error);
            return true; // Let the native loader handle unreadable or invalid saves.
        }
    }

    [HarmonyPatch]
    internal static class DrawSaveConfirmation
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GameStateTitle), "onGui");
            yield return AccessTools.Method(typeof(GameStateLoadGame), "onGui");
            yield return AccessTools.Method(typeof(GameStateChallengeSelection), "onGui");
        }

        private static bool Prefix(GuiRenderer ___mGuiRenderer)
        {
            var window = ConfirmSave.Pending;
            if (window == null) return true;
            if (Event.current.type == EventType.KeyUp && Event.current.keyCode == KeyCode.Escape)
                window.onCancel();
            else
                ___mGuiRenderer.renderWindow(window, null);
            return false;
        }
    }

    internal sealed class SaveConfirmation : GuiWindow
    {
        internal SaveConfirmation(List<string> features, GuiDefinitions.Callback load)
            : base(new GuiLabelItem("Load this save?"))
        {
            setOnCancelCallback(delegate { ConfirmSave.Pending = null; });
            mRootItem.addChild(new GuiLabelItem("Disabled in Planetbase Tweaks:"));
            for (int i = 0; i < features.Count; i += 2)
            {
                var row = new GuiRowItem(2);
                row.addChild(new GuiLabelItem(features[i]));
                if (i + 1 < features.Count) row.addChild(new GuiLabelItem(features[i + 1]));
                mRootItem.addChild(row);
            }
            mRootItem.addChild(new GuiLabelItem("Affected items and buildings won't work. Bonuses are paused."));
            mRootItem.addChild(new GuiButtonItem("Load anyway", load));
            mRootItem.addChild(new GuiButtonItem("Cancel", delegate { onCancel(); }));
        }

        public override float getWidth() { return Mathf.Min(Screen.width * .92f, Screen.height * .86f); }
    }
}
