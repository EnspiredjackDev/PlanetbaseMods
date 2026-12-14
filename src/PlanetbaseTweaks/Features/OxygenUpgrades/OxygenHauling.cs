using HarmonyLib;
using Planetbase;
using System.Xml;

namespace PlanetbaseTweaks
{
    // Native construction search already subtracts both pickups and loaded
    // carriers from predicted demand. Keep the building in the Built state.
    [HarmonyPatch(typeof(Buildable), "isAwaitingMaterials")]
    internal static class GeneratorDemandSearch
    {
        private static void Postfix(Buildable __instance, ref bool __result, ResourceAmounts ___mPendingConstructionCosts)
        {
            if (__result || ___mPendingConstructionCosts == null) return;
            var module = __instance as Module;
            if (OxygenUpgrades.Order(module) != null)
                __result = OxygenUpgrades.Accessible(module) && !___mPendingConstructionCosts.isEmpty();
        }
    }

    [HarmonyPatch(typeof(Buildable), "getBuildLocation")]
    internal static class GeneratorDeliveryLocation
    {
        private static void Postfix(Buildable __instance, ref Location __result)
        {
            if (FeatureSettings.Oxygen && OxygenUpgrades.Order(__instance as Module) != null) __result = Location.Interior;
        }
    }

    // Vanilla drops construction materials outside and steps away from the
    // site. An upgrade instead stows the unloaded crate inside the generator.
    [HarmonyPatch(typeof(AiRuleDropConstructionMaterials), "update")]
    internal static class GeneratorArrival
    {
        private static bool Prefix(Character character, ref bool __result)
        {
            if (!FeatureSettings.Oxygen || !character.isLoaded()) return true;
            var module = character.getTargetBuildable() as Module;
            if (OxygenUpgrades.Order(module) == null) return true;
            __result = OxygenUpgrades.Deliver(module, character);
            return false;
        }
    }

    // Module.create calls onBuilt even when restoring a completed generator.
    // It clears native construction demand, so rebuild it after that call.
    [HarmonyPatch(typeof(Module), "create", new[] { typeof(XmlNode) })]
    internal static class GeneratorOrderLoad
    {
        private static void Postfix(Module __result, XmlNode node)
        {
            if (!OxygenUpgrades.IsGenerator(__result) || !__result.isBuilt()) return;
            var saved = node[OxygenUpgrades.OrderKey];
            if (saved != null && OxygenUpgrades.Level(__result) < OxygenUpgrades.MaxLevel)
                OxygenUpgrades.StartOrder(__result, saved);
        }
    }

    [HarmonyPatch(typeof(Module), "destroy")]
    internal static class GeneratorRemoval
    {
        private static void Prefix(Module __instance) { OxygenUpgrades.Cancel(__instance); }
    }
}
