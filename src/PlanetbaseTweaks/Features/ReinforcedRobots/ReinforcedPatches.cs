using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Xml;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(ResourceTypeList), MethodType.Constructor)]
    internal static class RegisterReinforcedResource
    {
        private static void Postfix(ResourceTypeList __instance, List<ResourceType> ___mTypeList)
        {
            // addResource also assigns the index used by colony resource arrays.
            AccessTools.DeclaredMethod(typeof(ResourceTypeList), "addResource")
                .Invoke(__instance, new object[] {
                    new ReinforcedSemiconductors(___mTypeList.Find(entry => entry is Semiconductors)) });
        }
    }

    // ResourceType's constructor calls its nonvirtual string loader before our constructor.
    [HarmonyPatch(typeof(ResourceType), "initStrings")]
    internal static class ReinforcedResourceStrings
    {
        private static bool Prefix(ResourceType __instance)
        {
            return !(__instance is ReinforcedSemiconductors);
        }
    }

    [HarmonyPatch(typeof(TechList), MethodType.Constructor)]
    internal static class RegisterReinforcedPatent
    {
        private static void Postfix(TechList __instance, List<Tech> ___mTypeList)
        {
            ReinforcedRegistration.Add<Tech, TechList>(__instance,
                new TechReinforcedRobotics(___mTypeList.Find(entry => entry is TechConstructorBot)));
        }
    }

    [HarmonyPatch(typeof(ComponentTypeList), MethodType.Constructor)]
    internal static class RegisterReinforcedMachines
    {
        private static void Postfix(ComponentTypeList __instance, List<ComponentType> ___mTypeList)
        {
            ReinforcedRegistration.Add<ComponentType, ComponentTypeList>(__instance,
                new ReinforcementFoundry(___mTypeList.Find(entry => entry is SemiconductorFoundry)));
            ReinforcedRegistration.Add<ComponentType, ComponentTypeList>(__instance,
                new ReinforcedBotWorkshop(___mTypeList.Find(entry => entry is BotWorkshop)));
        }
    }

    internal static class ReinforcedRegistration
    {
        internal static void Add<T, TList>(TList list, T entry) where TList : TypeList<T, TList>, new()
        {
            AccessTools.DeclaredMethod(typeof(TypeList<T, TList>), "add").Invoke(list, new object[] { entry });
        }

        internal static ComponentType[] Append(ComponentType[] entries, ComponentType entry)
        {
            var result = new List<ComponentType>(entries);
            result.Add(entry);
            return result.ToArray();
        }
    }

    [HarmonyPatch(typeof(ModuleTypeFactory), MethodType.Constructor)]
    internal static class FactoryReinforcementMenu
    {
        private static void Postfix(ref ComponentType[] ___mComponentTypes)
        {
            ___mComponentTypes = ReinforcedRegistration.Append(___mComponentTypes,
                ComponentTypeList.find<ReinforcementFoundry>());
        }
    }

    [HarmonyPatch(typeof(ModuleTypeRoboticsFacility), MethodType.Constructor)]
    internal static class RoboticsReinforcementMenu
    {
        private static void Postfix(ref ComponentType[] ___mComponentTypes)
        {
            ___mComponentTypes = ReinforcedRegistration.Append(___mComponentTypes,
                ComponentTypeList.find<ReinforcedBotWorkshop>());
        }
    }

    [HarmonyPatch(typeof(ConstructionComponent), "produceItem")]
    internal static class ReinforcedProduction
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var create = AccessTools.Method(typeof(Character), "create",
                new[] { typeof(Specialization), typeof(Vector3), typeof(Location) });
            int replaced = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(create))
                {
                    // Keep the original spawn position, recipe, work, limits, and bot specialization.
                    var owner = new CodeInstruction(OpCodes.Ldarg_0);
                    owner.labels.AddRange(instruction.labels);
                    owner.blocks.AddRange(instruction.blocks);
                    yield return owner;
                    yield return new CodeInstruction(OpCodes.Call,
                        AccessTools.Method(typeof(ReinforcedProduction), "Create"));
                    replaced++;
                }
                else
                    yield return instruction;
            }
            if (replaced != 1)
                throw new InvalidOperationException("Reinforced robot production: expected one vanilla bot spawn.");
        }

        private static Character Create(Specialization specialization, Vector3 position, Location location,
            ConstructionComponent workshop)
        {
            var character = Character.create(specialization, position, location);
            if (FeatureSettings.Robots && workshop.getComponentType() is ReinforcedBotWorkshop)
                ReinforcedRobots.Mark((Bot)character);
            return character;
        }
    }

    [HarmonyPatch(typeof(Character), "decayIndicator")]
    internal static class ReinforcedWear
    {
        private static void Prefix(Character __instance, CharacterIndicator __0, ref float __1)
        {
            if (FeatureSettings.Robots && (__0 == CharacterIndicator.Condition || __0 == CharacterIndicator.Integrity)
                && __1 > 0f && __1 < 1f && ReinforcedRobots.IsReinforced(__instance as Bot))
                __1 *= .5f;
            // Full depletion (e.g. exhausted integrity) must still be fatal normally.
        }
    }

    [HarmonyPatch(typeof(Bot), "serialize")]
    internal static class ReinforcedBotSave
    {
        private static void Postfix(Bot __instance, XmlNode parent)
        {
            if (ReinforcedRobots.IsReinforced(__instance))
                Serialization.serializeBool(parent.LastChild, ReinforcedRobots.SaveKey, true);
        }
    }

    [HarmonyPatch(typeof(Bot), "deserialize")]
    internal static class ReinforcedBotLoad
    {
        private static void Prefix(Bot __instance, XmlNode node)
        {
            // Set identity before Character.deserialize creates the visual model.
            bool reinforced;
            var flag = node[ReinforcedRobots.SaveKey];
            ReinforcedRobots.Set(__instance, flag != null
                && Boolean.TryParse(flag.GetAttribute("value"), out reinforced) && reinforced);
        }
    }

    [HarmonyPatch(typeof(Character), "createModel")]
    internal static class ReinforcedBotModel
    {
        private static void Postfix(Character __instance)
        {
            var bot = __instance as Bot;
            if (FeatureSettings.Robots && ReinforcedRobots.IsReinforced(bot))
                ReinforcedArt.Armour(bot);
        }
    }

    [HarmonyPatch(typeof(GuiStatsWindow), "addSpecializationItem")]
    internal static class ReinforcedBotStats
    {
        private static void Postfix(Specialization specialization, GuiWindowItem parentItem)
        {
            // Driller completes the native bot row. Decide visibility for all roles together.
            if (!FeatureSettings.Robots || !(specialization is Driller)) return;

            var carrier = SpecializationList.find<Carrier>();
            var constructor = SpecializationList.find<Constructor>();
            int carriers = CountReinforced(carrier);
            int constructors = CountReinforced(constructor);
            int drillers = CountReinforced(specialization);
            if (carriers + constructors + drillers == 0
                && !TechManager.getInstance().isAcquired(TechList.find<TechReinforcedRobotics>()))
                return;

            foreach (var child in parentItem.getChildren())
            {
                var label = child as GuiLabelItem;
                if (label == null) continue;
                var icon = label.getIcon();
                if (icon == carrier.getIcon()) Split(label, carrier, carriers);
                else if (icon == constructor.getIcon()) Split(label, constructor, constructors);
                else if (icon == specialization.getIcon()) Split(label, specialization, drillers);
            }
        }

        private static int CountReinforced(Specialization role)
        {
            var bots = Character.getSpecializationCharacters(role);
            int count = 0;
            if (bots != null)
                foreach (var bot in bots)
                    if (ReinforcedRobots.IsReinforced(bot as Bot)) count++;
            return count;
        }

        private static void Split(GuiLabelItem label, Specialization role, int reinforced)
        {
            int normal = Character.getCountOfSpecialization(role) - reinforced;
            label.setText(normal + " / " + reinforced);
            label.setTooltip(role.getNamePlural() + " (Normal: " + normal + ", Reinforced: " + reinforced + ")");
        }
    }

    [HarmonyPatch(typeof(Bot), "getSubtitle")]
    internal static class ReinforcedBotSubtitle
    {
        private static void Postfix(Bot __instance, ref string __result)
        {
            if (FeatureSettings.Robots && ReinforcedRobots.IsReinforced(__instance))
                __result = "Reinforced " + __result;
        }
    }

    [HarmonyPatch(typeof(ResourceType), "createModel")]
    internal static class ReinforcedChipModel
    {
        private static void Postfix(ResourceType __instance, GameObject __result)
        {
            if (__instance is ReinforcedSemiconductors)
                ReinforcedArt.Chip(__result);
        }
    }
}
