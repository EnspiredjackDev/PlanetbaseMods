using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Xml;
using Random = UnityEngine.Random;

namespace PlanetbaseTweaks
{
    [HarmonyPatch]
    internal static class IntruderRaids
    {
        private static RaidHistory history = new RaidHistory();
        private static readonly System.Reflection.FieldInfo Components =
            AccessTools.Field(typeof(ConstructionComponent), "mComponents");

        private static bool StaffedConsole()
        {
            foreach (var item in (List<ConstructionComponent>)Components.GetValue(null))
                if (item.getComponentType() is SecurityConsole && item.isOperational()
                    && item.getFirstInteraction() is InteractionOperate)
                    return true;
            return false;
        }

        // Only the native manager decides when a passenger flight carries intruders.
        [HarmonyPostfix, HarmonyPatch(typeof(LandingShip), "setIntruders")]
        private static void Plan(LandingShip __instance, Module ___mTargetModule)
        {
            if (!FeatureSettings.Raids || history.Inbound || history.Active) return;
            var colony = Colony.getInstance();
            int limit = history.Limit(Character.getCountOfType<Colonist>(), colony.getPrestigeIndicator().getValue(),
                Character.getArmedCount(SpecializationList.find<Guard>()), colony.getGameTime());
            if (limit < 11 || DisasterManager.getInstance().anyInProgress()) return;
            int total = RaidHistory.Roll(limit, Random.Range(0, 100), Random.Range);
            if (total == 0) return;

            history.Primary = __instance.getId();
            history.Total = total;
            if (total >= RaidHistory.Assault)
            {
                // postInit reserved the first pad. Use the same passenger type and let
                // the game reserve, save and release the other pad as usual.
                var pad = LandingShipManager.findLandingModule(LandingShip.Size.Regular);
                if (pad != null && pad != ___mTargetModule)
                {
                    var escort = __instance is VisitorShip
                        ? LandingShip.create<VisitorShip>(pad, LandingShip.Size.Regular)
                        : LandingShip.create<ColonistShip>(pad, LandingShip.Size.Regular);
                    history.Escort = escort.getId();
                    escort.setIntruders();
                }
            }
            if (total >= RaidHistory.Major && StaffedConsole()
                && (total >= RaidHistory.Assault || Random.Range(0, 2) == 0))
            {
                history.WatchUntil = colony.getGameTime() + 90;
                GuardResponse.Update(history, colony.getGameTime());
                MessageLog.getInstance().addMessage(new Message(
                    "Suspicious transmission from incoming traffic. Guards to the airlocks!",
                    ComponentTypeList.find<SecurityConsole>().getIcon(), 0));
            }
        }

        // Both landing loops add the native extra count to a welfare/ship-size roll.
        // Adjust the resulting total only on that branch. Keep creation, AI and door logic native.
        [HarmonyTranspiler, HarmonyPatch(typeof(ColonistShip), "onLanded")]
        private static IEnumerable<CodeInstruction> Colonists(IEnumerable<CodeInstruction> instructions)
        {
            return AdjustCount(instructions);
        }

        [HarmonyTranspiler, HarmonyPatch(typeof(VisitorShip), "onLandedGeneric")]
        private static IEnumerable<CodeInstruction> Visitors(IEnumerable<CodeInstruction> instructions)
        {
            return AdjustCount(instructions);
        }

        private static IEnumerable<CodeInstruction> AdjustCount(IEnumerable<CodeInstruction> instructions)
        {
            var extra = AccessTools.Method(typeof(LandingShipManager), "getExtraIntruders");
            bool afterExtra = false;
            int matches = 0;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (afterExtra && instruction.opcode == OpCodes.Add)
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(IntruderRaids), "Land"));
                    matches++;
                }
                afterExtra = instruction.Calls(extra);
            }
            if (matches != 1) throw new InvalidOperationException("Expected one intruder count per passenger ship.");
        }

        private static int Land(int vanilla, LandingShip ship)
        {
            // If switched off in flight, the primary gets vanilla numbers and the escort lands empty.
            bool enabled = FeatureSettings.Raids;
            if (!enabled && !history.Inbound) return vanilla;
            bool enhance = enabled && Colony.getInstance().getGameTime() >= history.SafeUntil
                && !DisasterManager.getInstance().anyInProgress();
            return history.Land(ship.getId(), vanilla, enabled ? Character.getCountOfType<Colonist>() : 0, enhance);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Human), "setDead")]
        private static void Casualty(Human __instance)
        {
            if (history.Active && __instance is Colonist) history.Losses++;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Colony), "tick")]
        private static void Tick(Colony __instance)
        {
            if (!FeatureSettings.Raids && !history.Active && !history.Inbound) return;
            if (DisasterManager.getInstance().anyInProgress())
                history.SafeUntil = __instance.getGameTime() + EnvironmentManager.getInstance().getTime1Day();

            // A destroyed pad can cancel a flight before its landing callback.
            if (history.Primary > 0 && Ship.find(history.Primary) == null) history.Primary = 0;
            if (history.Escort > 0 && Ship.find(history.Escort) == null) history.Escort = 0;
            GuardResponse.Update(history, __instance.getGameTime());
            if (history.Inbound) return;
            if (!history.Active) { history.Total = 0; return; }
            var intruders = Character.getSpecializationCharacters(SpecializationList.IntruderInstance);
            if (intruders != null)
                foreach (var intruder in intruders)
                    if (!intruder.isDead()) return;
            history.Finish();
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Colony), MethodType.Constructor)]
        private static void Reset()
        {
            GuardResponse.Reset();
            history = new RaidHistory();
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Colony), "serialize")]
        private static void Save(XmlNode rootNode, string name)
        {
            if (FeatureSettings.Raids || history.Defences > 0 || history.Recovery > 0
                || history.Active || history.Inbound || history.SafeUntil > 0)
                history.Write(rootNode[name]);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Colony), "deserialize")]
        private static void Load(XmlNode node)
        {
            GuardResponse.Reset();
            history = RaidHistory.Read(node);
        }
    }
}
