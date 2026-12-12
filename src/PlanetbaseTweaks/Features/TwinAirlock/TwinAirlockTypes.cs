using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // Persistent type ID.
    internal sealed class ModuleTypeTwinAirlock : ModuleType, Localizable
    {
        internal ModuleTypeTwinAirlock(ModuleType original)
        {
            mMinSize = mMaxSize = mDefaultSize = 0;
            mFlags = FlagAirlock | FlagDome | FlagDeadEnd | FlagAutoRotate;
            mPowerGeneration = -1000;
            mMaxUsers = 2;
            mIcon = ItemIcons.TwinAirlock(original.getIcon());
            mName = "Twin Airlock";
            mTooltip = "Lets two people enter or leave the colony at the same time.";
        }

        public override ResourceAmounts calculateCost(int sizeIndex)
        {
            var cost = ModuleTypeList.find<ModuleTypeAirlock>().calculateCost(0);
            cost.add(ResourceTypeList.find<Metal>(), 2);
            cost.add(ResourceTypeList.find<Bioplastic>(), 2);
            return cost;
        }

        void Localizable.initStrings() { }
    }

    [HarmonyPatch(typeof(ModuleTypeList), MethodType.Constructor)]
    internal static class RegisterTwinAirlock
    {
        private static void Postfix(ModuleTypeList __instance)
        {
            var types = (List<ModuleType>)AccessTools.Field(typeof(ModuleTypeList), "mTypeList").GetValue(__instance);
            var original = types.Find(t => t is ModuleTypeAirlock);
            AccessTools.DeclaredMethod(typeof(TypeList<ModuleType, ModuleTypeList>), "add")
                .Invoke(__instance, new object[] { new ModuleTypeTwinAirlock(original) });
        }
    }
}
