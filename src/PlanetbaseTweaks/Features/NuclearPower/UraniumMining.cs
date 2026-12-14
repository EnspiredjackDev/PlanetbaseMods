using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using Module = Planetbase.Module;

namespace PlanetbaseTweaks
{
    internal static class UraniumMining
    {
        private static readonly FieldInfo Progress = AccessTools.Field(typeof(Module), "mProductionProgressIndicator");
        private static readonly FieldInfo Interactions = AccessTools.Field(typeof(Selectable), "mInteractions");
        private static readonly MethodInfo DropPosition = AccessTools.Method(typeof(Module), "findValidProductionPosition");

        internal static bool Allowed(Character character)
        {
            return FeatureSettings.Nuclear && character is Bot && character.getSpecialization() is Driller;
        }

        internal static bool CanMine(Construction mine, Character character)
        {
            var module = mine as Module;
            return mine.isOperational() && (module == null
                || !(module.getModuleType() is ModuleTypeUraniumMine) || Allowed(character));
        }

        internal static void Update(Module mine, float step)
        {
            var progress = (Indicator)Progress.GetValue(mine);
            if (progress != null) progress.setIcon(ResourceTypeList.find<Uranium>().getIcon());
            // A mine loaded without workers has no interaction list yet.
            if (step <= 0 || !mine.isOperational() || !mine.anyInteractions()) return;
            int workers = 0;
            float speed = 0;
            foreach (var interaction in (List<Interaction>)Interactions.GetValue(mine))
                if (interaction is InteractionWork && Allowed(interaction.getCharacter()))
                {
                    workers++;
                    speed += interaction.getCharacter().getWorkSpeed();
                }
            if (workers == 0) return;
            float value = progress.isValidValue() ? progress.getValue() : 0;
            // Same diminishing multi-worker bonus as native mining, four times slower.
            value = Mathf.Min(1, value + step * (speed / workers) * (.5f + .5f * workers) / 600f);
            progress.setValue(value);
            if (value < 1) return;
            object[] args = { Vector3.zero };
            if (!(bool)DropPosition.Invoke(mine, args)) return; // retain completed work if blocked
            var resource = Resource.create(ResourceTypeList.find<Uranium>(), (Vector3)args[0], Location.Exterior);
            resource.setRotation(mine.getGameObject().transform.rotation);
            resource.drop(Resource.State.Idle);
            progress.setValue(0);
        }
    }

    [HarmonyPatch(typeof(Module), "findMine")]
    internal static class UraniumMineSearch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int count = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(AccessTools.Method(typeof(Construction), "isOperational")))
                {
                    var load = new CodeInstruction(OpCodes.Ldarg_0);
                    load.labels.AddRange(instruction.labels);
                    load.blocks.AddRange(instruction.blocks);
                    yield return load;
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(UraniumMining), "CanMine"));
                    count++;
                }
                else yield return instruction;
            }
            if (count != 1) throw new InvalidOperationException("Uranium mine search: expected one operational check.");
        }
    }

    [HarmonyPatch(typeof(AiRuleMine), "update")]
    internal static class UraniumWorkGate
    {
        private static bool Prefix(Character character, ref bool __result)
        {
            var mine = character.getTargetConstruction() as Module;
            if (mine == null || !(mine.getModuleType() is ModuleTypeUraniumMine) || UraniumMining.Allowed(character))
                return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(InteractionWork), "update")]
    internal static class UraniumLoadedInteractionGate
    {
        private static bool Prefix(Selectable ___mSelectable, Character ___mCharacter, ref bool __result)
        {
            var mine = ___mSelectable as Module;
            if (mine == null || !(mine.getModuleType() is ModuleTypeUraniumMine) || UraniumMining.Allowed(___mCharacter))
                return true;
            __result = true; // release an ineligible worker restored from a save
            return false;
        }
    }

    [HarmonyPatch(typeof(Module), "updateMining")]
    internal static class UraniumProduction
    {
        private static bool Prefix(Module __instance, float timeStep)
        {
            if (!(__instance.getModuleType() is ModuleTypeUraniumMine)) return true;
            if (FeatureSettings.Nuclear) UraniumMining.Update(__instance, timeStep);
            return false;
        }
    }
}
