using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using System.Reflection;
using Module = Planetbase.Module;

namespace PlanetbaseTweaks
{
    // Suppress native work and utility demand without overwriting the player's
    // saved enabled flag, recipe, delivered materials or construction progress.
    [HarmonyPatch]
    internal static class InactiveBuildings
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Buildable), "isEnabled");
            yield return AccessTools.Method(typeof(Buildable), "isAwaitingBuilder");
            yield return AccessTools.Method(typeof(Buildable), "isAwaitingMaterials");
            yield return AccessTools.Method(typeof(Construction), "isOperational");
            yield return AccessTools.Method(typeof(Module), "isEditable");
            yield return AccessTools.Method(typeof(Module), "getPowerGeneration");
            yield return AccessTools.Method(typeof(Module), "getWaterGeneration");
            yield return AccessTools.Method(typeof(ConstructionComponent), "isOperational");
            yield return AccessTools.Method(typeof(ConstructionComponent), "canBeUsed");
            yield return AccessTools.Method(typeof(ConstructionComponent), "canProduce");
            yield return AccessTools.Method(typeof(ConstructionComponent), "updateProduction");
            yield return AccessTools.Method(typeof(ConstructionComponent), "getNeededResources");
            yield return AccessTools.Method(typeof(ConstructionComponent), "getPredictedNeededResources");
        }

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Buildable __instance)
        {
            return !Inactive(__instance);
        }

        internal static bool Inactive(Selectable item)
        {
            if (FeatureSettings.AllEnabled) return false;
            var module = item as Module;
            if (module != null) return FeatureSettings.Disabled(module.getModuleType());
            var component = item as ConstructionComponent;
            return component != null && FeatureSettings.Disabled(component.getComponentType());
        }
    }

    [HarmonyPatch(typeof(Selection), "isActionMenuEnabled")]
    internal static class InactiveActions
    {
        private static bool Prefix() { return !InactiveBuildings.Inactive(Selection.getSelected()); }
    }

    [HarmonyPatch(typeof(InteractionBuild), "update")]
    internal static class InactiveConstruction
    {
        private static bool Prefix(InteractionBuild __instance, ref bool __result)
        {
            if (!InactiveBuildings.Inactive(__instance.getSelectable())) return true;
            __result = true; // End a restored job without advancing the unfinished building.
            return false;
        }
    }
}
