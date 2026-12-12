using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // Native builder search checks job priority, builder flags and inbound
    // targeters. Keep its single-worker selection and arrival rules.
    [HarmonyPatch(typeof(Construction), "isAwaitingBuilder")]
    internal static class GeneratorBuilderSearch
    {
        private static void Postfix(Construction __instance, ResourceAmounts ___mPendingConstructionCosts, ref bool __result)
        {
            if (__result || ___mPendingConstructionCosts == null || !___mPendingConstructionCosts.isEmpty()) return;
            var module = __instance as Module;
            if (OxygenUpgrades.Order(module) != null)
                __result = OxygenUpgrades.Accessible(module) && !module.anyInteractions();
        }
    }

    // InteractionBuild.postInit also runs on reload. Never turn a finished
    // generator back into an unbuilt shell or restart its construction tasks.
    [HarmonyPatch(typeof(Construction), "startBuilding")]
    internal static class GeneratorBuildStart
    {
        private static bool Prefix(Construction __instance)
        {
            return !__instance.isBuilt() || !OxygenUpgrades.IsGenerator(__instance as Module);
        }
    }

    [HarmonyPatch(typeof(Module), "getBuildTarget")]
    internal static class GeneratorWorkPoint
    {
        private static bool Prefix(Module __instance, Vector3 currentPosition, ref Vector3 direction, ref Vector3 __result)
        {
            if (!__instance.isBuilt() || !OxygenUpgrades.IsGenerator(__instance)) return true;
            var center = __instance.getPosition();
            direction = center - currentPosition;
            direction.y = 0;
            direction = direction.sqrMagnitude < .001f ? Vector3.forward : direction.normalized;
            __result = center - direction * (__instance.getRadius() * .55f);
            return false;
        }
    }

    [HarmonyPatch(typeof(InteractionBuild), "update")]
    internal static class GeneratorBuildInteraction
    {
        private static bool Prefix(InteractionBuild __instance, ref bool __result, out Module __state)
        {
            __state = null;
            var module = __instance.getSelectable() as Module;
            if (!OxygenUpgrades.IsGenerator(module) || !module.isBuilt()) return true;
            var builder = __instance.getCharacter();
            if (OxygenUpgrades.Ready(module) && OxygenUpgrades.Accessible(module)
                && module.getFirstInteraction() == __instance && builder != null && !builder.isKo()
                && builder.getLocation() == Location.Interior && !builder.isLoaded()
                && ((builder is Colonist && builder.getSpecialization() is Engineer)
                    || (builder is Bot && builder.getSpecialization() is Constructor)))
            {
                __state = module;
                return true;
            }
            __result = true; // Interrupted or cancelled. Let native cleanup release the worker.
            return false;
        }

        private static void Postfix(Module __state, ref bool __result)
        {
            if (__state != null && OxygenUpgrades.Order(__state) == null) __result = true;
        }
    }

    // InteractionBuild calls this only once the worker is in position and
    // facing the equipment. Its timeStep already includes getWorkSpeed().
    [HarmonyPatch(typeof(Construction), "updateBuild")]
    internal static class GeneratorBuildWork
    {
        private static bool Prefix(Construction __instance, float timeStep, ref bool __result)
        {
            var module = __instance as Module;
            if (!__instance.isBuilt() || !OxygenUpgrades.IsGenerator(module)) return true;
            if (module.getFirstInteraction() is InteractionBuild) OxygenUpgrades.Advance(module, timeStep);
            // Suppress the ordinary new-building announcement. The interaction
            // postfix ends the job after the upgrade issues its own message.
            __result = false;
            return false;
        }
    }
}
