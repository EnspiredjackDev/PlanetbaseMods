using HarmonyLib;
using Planetbase;
using System;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(ModuleTypeList), MethodType.Constructor)]
    internal static class RegisterDatacenter
    {
        private static void Postfix(ModuleTypeList __instance)
        {
            var rack = new ServerRack();
            Add<ComponentType, ComponentTypeList>(ComponentTypeList.getInstance(), rack);
            Add<ModuleType, ModuleTypeList>(__instance, new ModuleTypeDatacenter(rack));
        }

        private static void Add<T, TList>(TList list, T entry) where TList : TypeList<T, TList>, new()
        {
            AccessTools.DeclaredMethod(typeof(TypeList<T, TList>), "add").Invoke(list, new object[] { entry });
        }
    }

    [HarmonyPatch(typeof(ModuleType), "createModel")]
    internal static class DatacenterModelPatch
    {
        private static bool Prefix(ModuleType __instance, int sizeIndex, ref GameObject __result)
        {
            if (!(__instance is ModuleTypeDatacenter))
                return true;

            __result = ModuleTypeList.find<ModuleTypeControlCenter>().createModel(sizeIndex);
            return false;
        }
    }

    [HarmonyPatch(typeof(ComponentType), "createModel")]
    internal static class ServerRackModelPatch
    {
        private static void Prefix(ComponentType __instance, ref GameObject ___mModel)
        {
            if (__instance is ServerRack && ___mModel == null)
                ___mModel = DatacenterArt.CreateRackTemplate();
        }
    }

    [HarmonyPatch(typeof(ConstructionComponent), "onBuilt")]
    internal static class RackProgressPatch
    {
        private static void Postfix(ConstructionComponent __instance, Indicator ___mProductionProgress)
        {
            if (!(__instance.getComponentType() is ServerRack))
                return;

            // Planetbase already saves and restores this indicator on each component.
            if (!___mProductionProgress.isValidValue())
                ___mProductionProgress.setValue(0f);
            ___mProductionProgress.setName("Mining progress");
            ___mProductionProgress.setIcon(ResourceTypeList.find<Coins>().getIcon());
        }
    }
}
