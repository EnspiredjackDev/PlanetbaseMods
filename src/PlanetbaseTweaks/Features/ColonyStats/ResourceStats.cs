using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(GuiStatsWindow), "updateUi")]
    internal static class ResourceStats
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var getTypes = AccessTools.Method(typeof(ResourceTypeList), "get", Type.EmptyTypes);
            int replaced = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(getTypes))
                {
                    // Filter before vanilla lays out rows, without changing the resource registry.
                    instruction.operand = AccessTools.Method(typeof(ResourceStats), "VisibleTypes");
                    replaced++;
                }
                yield return instruction;
            }
            if (replaced != 1)
                throw new InvalidOperationException("Colony stats: expected one resource list lookup.");
        }

        private static List<ResourceType> VisibleTypes()
        {
            var totals = Resource.getTotalAmounts();
            var tech = TechManager.getInstance();
            var visible = new List<ResourceType>();
            foreach (var type in ResourceTypeList.get())
            {
                if (totals.getAmount(type) == 0)
                {
                    if (FeatureSettings.Disabled(type)) continue;
                    if ((type is Uranium || type is NuclearFuelRod)
                        && !tech.isAcquired(TechList.find<TechNuclearFission>())) continue;
                    if (type is ReinforcedSemiconductors
                        && !tech.isAcquired(TechList.find<TechReinforcedRobotics>())) continue;
                    if (type is RocketParts
                        && !tech.isAcquired(TechList.find<TechOrbitalShipbuilding>())) continue;
                    if (type is SolidRocketFuel
                        && !tech.isAcquired(TechList.find<TechSolidPropellant>())) continue;
                }
                visible.Add(type);
            }
            return visible;
        }
    }
}
