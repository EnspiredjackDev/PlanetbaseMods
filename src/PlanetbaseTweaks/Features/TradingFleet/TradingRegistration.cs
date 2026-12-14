using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class TradingRegistration
    {
        internal static void Add<T, TList>(TList list, T entry) where TList : TypeList<T, TList>, new()
        {
            AccessTools.DeclaredMethod(typeof(TypeList<T, TList>), "add")
                .Invoke(list, new object[] { entry });
        }

        internal static ResourceAmounts Cost(int metal, int bioplastic, int semiconductors)
        {
            var cost = new ResourceAmounts();
            cost.add(ResourceTypeList.find<Metal>(), metal);
            cost.add(ResourceTypeList.find<Bioplastic>(), bioplastic);
            cost.add(ResourceTypeList.find<Semiconductors>(), semiconductors);
            return cost;
        }

        // Native canProduce/getNeededResources treat a recipe as a set. Only
        // this workshop needs quantities: preserve the native container, timing,
        // consumption loop, progress, delivery reservations and serialization.
        internal static List<ResourceType> NeededParts(ConstructionComponent component,
            Character exclude, bool predicted)
        {
            if (!FeatureSettings.Fleet) return null;
            var container = component.getResourceContainer();
            if (container == null || !container.isSpaceAvailable()
                || (predicted && component.getPotentialUserCount(exclude) >= container.getSpaceLeft()))
                return null;

            var result = new List<ResourceType>();
            var recipe = component.getComponentType().getResourceConsumption();
            foreach (var type in recipe)
            {
                if (result.Contains(type))
                    continue;
                int required = 0;
                foreach (var ingredient in recipe)
                    if (ingredient == type) required++;
                if (container.getCountOf(type) < required
                    && (!predicted || !component.anyTargetersDeliveringResource(type, exclude)))
                    result.Add(type);
            }
            // Keep vanilla's conservative one pending delivery per resource type.
            // After the first metal arrives, the second is requested normally.
            return result.Count == 0 ? null : result;
        }
    }

    [HarmonyPatch(typeof(ResourceTypeList), MethodType.Constructor)]
    internal static class RegisterTradingResources
    {
        private static void Postfix(ResourceTypeList __instance, List<ResourceType> ___mTypeList)
        {
            var add = AccessTools.DeclaredMethod(typeof(ResourceTypeList), "addResource");
            // Never call this list's singleton from its constructor postfix.
            // addResource assigns indices used by resource counts and saves.
            add.Invoke(__instance, new object[] {
                new RocketParts(___mTypeList.Find(entry => entry is Spares)) });
            add.Invoke(__instance, new object[] {
                new SolidRocketFuel(___mTypeList.Find(entry => entry is Bioplastic)) });
        }
    }

    [HarmonyPatch(typeof(ResourceType), "initStrings")]
    internal static class TradingResourceStrings
    {
        private static bool Prefix(ResourceType __instance)
        {
            // The base constructor calls the nonvirtual native string loader.
            return !(__instance is RocketParts) && !(__instance is SolidRocketFuel);
        }
    }

    [HarmonyPatch(typeof(TechList), MethodType.Constructor)]
    internal static class RegisterTradingPatents
    {
        private static void Postfix(TechList __instance, List<Tech> ___mTypeList)
        {
            var original = ___mTypeList.Find(entry => entry is TechConstructorBot);
            TradingRegistration.Add<Tech, TechList>(__instance, new TechOrbitalShipbuilding(original));
            TradingRegistration.Add<Tech, TechList>(__instance, new TechSolidPropellant(original));
        }
    }

    [HarmonyPatch(typeof(ComponentTypeList), MethodType.Constructor)]
    internal static class RegisterTradingMachines
    {
        private static void Postfix(ComponentTypeList __instance, List<ComponentType> ___mTypeList)
        {
            TradingRegistration.Add<ComponentType, ComponentTypeList>(__instance,
                new RocketPartsWorkshop(___mTypeList.Find(entry => entry is SparesWorkshop)));
            TradingRegistration.Add<ComponentType, ComponentTypeList>(__instance,
                new SolidFuelPress(___mTypeList.Find(entry => entry is BioplasticProcessor)));
        }
    }

    [HarmonyPatch(typeof(ModuleTypeFactory), MethodType.Constructor)]
    internal static class FactoryTradingMenu
    {
        private static void Postfix(ref ComponentType[] ___mComponentTypes)
        {
            var entries = new List<ComponentType>(___mComponentTypes);
            entries.Add(ComponentTypeList.find<RocketPartsWorkshop>());
            entries.Add(ComponentTypeList.find<SolidFuelPress>());
            ___mComponentTypes = entries.ToArray();
        }
    }

    [HarmonyPatch(typeof(ModuleTypeList), MethodType.Constructor)]
    internal static class RegisterTradingPort
    {
        private static void Postfix(ModuleTypeList __instance, List<ModuleType> ___mTypeList)
        {
            TradingRegistration.Add<ModuleType, ModuleTypeList>(__instance,
                new ModuleTypeTradingPort(___mTypeList.Find(entry => entry is ModuleTypeStarport)));
        }
    }

    [HarmonyPatch(typeof(ModuleType), "getPowerGeneration")]
    internal static class TradingPortPower
    {
        private static void Postfix(ModuleType __instance, ref int __result)
        {
            if (__instance is ModuleTypeTradingPort)
                __result = FeatureSettings.Fleet ? -ModuleTypeTradingPort.PowerDraw : 0;
        }
    }

    [HarmonyPatch(typeof(ModuleType), "createModel")]
    internal static class TradingPortModel
    {
        private static bool Prefix(ModuleType __instance, int sizeIndex, ref GameObject __result)
        {
            if (!(__instance is ModuleTypeTradingPort))
                return true;
            __result = ModuleTypeList.find<ModuleTypeStarport>().createModel(sizeIndex);
            TradingArt.Port(__result);
            return false;
        }
    }

    [HarmonyPatch(typeof(ComponentType), "createModel")]
    internal static class TradingMachineModels
    {
        private static void Postfix(ComponentType __instance, GameObject __result)
        {
            if (__instance is RocketPartsWorkshop || __instance is SolidFuelPress)
                TradingArt.Machine(__result, __instance is SolidFuelPress);
        }
    }

    [HarmonyPatch(typeof(ResourceType), "createModel")]
    internal static class TradingResourceModels
    {
        private static void Postfix(ResourceType __instance, GameObject __result)
        {
            if (__instance is RocketParts || __instance is SolidRocketFuel)
                TradingArt.Crate(__result, __instance is SolidRocketFuel, __instance.getStatsColor());
        }
    }

    [HarmonyPatch(typeof(ConstructionComponent), "canProduce")]
    internal static class RocketPartsQuantityCheck
    {
        private static void Postfix(ConstructionComponent __instance, ref bool __result)
        {
            if (__result && __instance.getComponentType() is RocketPartsWorkshop)
            {
                var container = __instance.getResourceContainer();
                __result = container != null && container.getCountOf(ResourceTypeList.find<Metal>()) >= 2;
            }
        }
    }

    [HarmonyPatch(typeof(ConstructionComponent), "getNeededResources")]
    internal static class RocketPartsDelivery
    {
        private static bool Prefix(ConstructionComponent __instance, ref List<ResourceType> __result)
        {
            if (!(__instance.getComponentType() is RocketPartsWorkshop))
                return true;
            __result = TradingRegistration.NeededParts(__instance, null, false);
            return false;
        }
    }

    [HarmonyPatch(typeof(ConstructionComponent), "getPredictedNeededResources")]
    internal static class RocketPartsPredictedDelivery
    {
        private static bool Prefix(ConstructionComponent __instance, Character character,
            ref List<ResourceType> __result)
        {
            if (!(__instance.getComponentType() is RocketPartsWorkshop))
                return true;
            __result = TradingRegistration.NeededParts(__instance, character, true);
            return false;
        }
    }
}
