using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(ResourceTypeList), MethodType.Constructor)]
    internal static class RegisterNuclearResources
    {
        private static void Postfix(ResourceTypeList __instance, List<ResourceType> ___mTypeList)
        {
            var add = AccessTools.DeclaredMethod(typeof(ResourceTypeList), "addResource");
            add.Invoke(__instance, new object[] { new Uranium(___mTypeList.Find(t => t is Ore)) });
            add.Invoke(__instance, new object[] { new NuclearFuelRod(___mTypeList.Find(t => t is Spares)) });
        }
    }

    [HarmonyPatch(typeof(ResourceType), "initStrings")]
    internal static class NuclearResourceStrings
    {
        private static bool Prefix(ResourceType __instance)
        {
            return !(__instance is Uranium) && !(__instance is NuclearFuelRod);
        }
    }

    [HarmonyPatch(typeof(TechList), MethodType.Constructor)]
    internal static class RegisterNuclearPatent
    {
        private static void Postfix(TechList __instance, List<Tech> ___mTypeList)
        {
            ReinforcedRegistration.Add<Tech, TechList>(__instance,
                new TechNuclearFission(___mTypeList.Find(t => t is TechConstructorBot)));
        }
    }

    [HarmonyPatch(typeof(ComponentTypeList), MethodType.Constructor)]
    internal static class RegisterNuclearMachines
    {
        private static void Postfix(ComponentTypeList __instance, List<ComponentType> ___mTypeList)
        {
            ReinforcedRegistration.Add<ComponentType, ComponentTypeList>(__instance,
                new FuelRodProcessor(___mTypeList.Find(t => t is MetalProcessor)));
            ReinforcedRegistration.Add<ComponentType, ComponentTypeList>(__instance, new ReactorFuelHatch());
        }
    }

    [HarmonyPatch(typeof(ModuleTypeProcessingPlant), MethodType.Constructor)]
    internal static class ProcessingPlantNuclearMenu
    {
        private static void Postfix(ref ComponentType[] ___mComponentTypes)
        {
            ___mComponentTypes = ReinforcedRegistration.Append(___mComponentTypes,
                ComponentTypeList.find<FuelRodProcessor>());
        }
    }

    [HarmonyPatch(typeof(ModuleTypeList), MethodType.Constructor)]
    internal static class RegisterNuclearBuildings
    {
        private static void Postfix(ModuleTypeList __instance, List<ModuleType> ___mTypeList)
        {
            ReinforcedRegistration.Add<ModuleType, ModuleTypeList>(__instance,
                new ModuleTypeUraniumMine(___mTypeList.Find(t => t is ModuleTypeMine)));
            ReinforcedRegistration.Add<ModuleType, ModuleTypeList>(__instance, new ModuleTypeNuclearPowerPlant());
        }
    }

    [HarmonyPatch(typeof(GuiMenuItem), "areRequirementsMet")]
    internal static class NuclearPatentGate
    {
        internal static bool MissingPatent(GuiMenuItem item)
        {
            var type = item.getModuleType();
            return (type is ModuleTypeUraniumMine || type is ModuleTypeNuclearPowerPlant)
                && !TechManager.getInstance().isAcquired(TechList.find<TechNuclearFission>());
        }

        private static void Postfix(GuiMenuItem __instance, ref bool __result)
        {
            if (__result && MissingPatent(__instance)) __result = false;
        }

        internal static bool ShowPatentRequirement(GuiMenuItem item)
        {
            var prerequisite = item.getRequiredModuleType();
            return prerequisite != null && MissingPatent(item) && Module.isModuleTypeBuilt(prerequisite);
        }
    }

    [HarmonyPatch(typeof(GuiMenuItem), "isEnabled")]
    internal static class NuclearPatentButton
    {
        private static void Postfix(GuiMenuItem __instance, ref bool __result)
        {
            // The native renderer supplies a building requirement for enabled
            // entries with unmet requirements. Keep that message until the
            // building exists, then give the disabled entry its patent message.
            if (__result && NuclearPatentGate.ShowPatentRequirement(__instance)) __result = false;
        }
    }

    [HarmonyPatch(typeof(GuiMenuItem), "getTooltip")]
    internal static class NuclearPatentTooltip
    {
        private static void Postfix(GuiMenuItem __instance, ref string __result)
        {
            if (NuclearPatentGate.ShowPatentRequirement(__instance))
                __result = StringList.get("tooltip_requires", TechList.find<TechNuclearFission>().getName());
        }
    }

    [HarmonyPatch(typeof(ModuleType), "getPowerGeneration")]
    internal static class NuclearRatedPower
    {
        private static void Postfix(ModuleType __instance, ref int __result)
        {
            if (__instance is ModuleTypeNuclearPowerPlant) __result = FeatureSettings.Nuclear ? NuclearReactor.Power : 0;
        }
    }

    [HarmonyPatch(typeof(ModuleType), "calculateCost")]
    internal static class NuclearCostCopy
    {
        private static void Postfix(ModuleType __instance, ref ResourceAmounts __result)
        {
            if (!(__instance is ModuleTypeNuclearPowerPlant) && !(__instance is ModuleTypeUraniumMine)) return;
            // Native recycling scales this returned object in place. Never hand
            // it the type's shared construction-cost table.
            var copy = new ResourceAmounts();
            foreach (var amount in __result) copy.add(amount.getResourceType(), amount.getAmount());
            __result = copy;
        }
    }

    [HarmonyPatch(typeof(ModuleType), "getWaterGeneration")]
    internal static class NuclearRatedWater
    {
        private static void Postfix(ModuleType __instance, ref int __result)
        {
            if (__instance is ModuleTypeNuclearPowerPlant) __result = FeatureSettings.Nuclear ? -NuclearReactor.Water : 0;
        }
    }

    [HarmonyPatch(typeof(ModuleType), "createModel")]
    internal static class NuclearBuildingModels
    {
        private static bool Prefix(ModuleType __instance, int sizeIndex, ref GameObject __result)
        {
            if (__instance is ModuleTypeUraniumMine)
            {
                __result = ModuleTypeList.find<ModuleTypeMine>().createModel(sizeIndex);
                NuclearArt.Mine(__result);
                return false;
            }
            if (__instance is ModuleTypeNuclearPowerPlant)
            {
                __result = ModuleTypeList.find<ModuleTypeWaterTank>().createModel(sizeIndex);
                NuclearArt.Reactor(__result);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ComponentType), "createModel")]
    internal static class NuclearMachineModels
    {
        private static bool Prefix(ComponentType __instance, ref GameObject ___mModel)
        {
            if (__instance is ReactorFuelHatch && ___mModel == null)
                ___mModel = NuclearArt.Hatch();
            return true;
        }
        private static void Postfix(ComponentType __instance, GameObject __result)
        {
            if (__instance is FuelRodProcessor) NuclearArt.Processor(__result);
        }
    }

    [HarmonyPatch(typeof(ResourceType), "createModel")]
    internal static class NuclearResourceModels
    {
        private static void Postfix(ResourceType __instance, GameObject __result)
        {
            if (__instance is Uranium || __instance is NuclearFuelRod)
                NuclearArt.Crate(__result, __instance is Uranium);
        }
    }
}
