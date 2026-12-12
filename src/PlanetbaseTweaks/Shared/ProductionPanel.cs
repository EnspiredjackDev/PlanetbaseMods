using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(GuiInfoPanelRenderer), "render")]
    internal static class ProductionPanel
    {
        private static int InlineSlotLimit(int nativeLimit, GuiInfoPanel panel)
        {
            // Four inputs, two arrows, an operator and an output leave too little room
            // for four slots. Use the native separate row so later controls move too.
            var component = panel.getComponent();
            if (component == null) return nativeLimit;
            var type = component.getComponentType();
            return type is RocketPartsWorkshop || type is ReinforcedBotWorkshop ? 0 : nativeLimit;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var capacity = AccessTools.Method(typeof(ResourceContainer), "getCapacity");
            int matches = 0;
            for (int i = 1; i < code.Count - 1; i++)
            {
                if (!code[i - 1].Calls(capacity) || code[i].opcode != OpCodes.Ldc_I4_6
                    || (code[i + 1].opcode != OpCodes.Bgt_S && code[i + 1].opcode != OpCodes.Bgt))
                    continue;

                code.Insert(++i, new CodeInstruction(OpCodes.Ldarg_1));
                code.Insert(++i, new CodeInstruction(OpCodes.Call,
                    AccessTools.Method(typeof(ProductionPanel), "InlineSlotLimit")));
                matches++;
            }
            if (matches != 1)
                throw new InvalidOperationException("Expected one production panel inline slot limit.");
            return code;
        }
    }
}
