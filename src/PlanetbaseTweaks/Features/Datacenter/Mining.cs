using HarmonyLib;
using Planetbase;
using System;
using System.Xml;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class Mining
    {
        internal static ResourceAmounts Cost(int metal, int bioplastic, int semiconductors)
        {
            var cost = new ResourceAmounts();
            cost.add(ResourceTypeList.find<Metal>(), metal);
            cost.add(ResourceTypeList.find<Bioplastic>(), bioplastic);
            cost.add(ResourceTypeList.find<Semiconductors>(), semiconductors);
            return cost;
        }

        internal static int RateForDay(int day)
        {
            // A shared rate per colony day keeps the variation bounded and stable on reload.
            unchecked
            {
                uint hash = (uint)day * 0x9E3779B9u;
                hash ^= hash >> 16;
                hash *= 0x85EBCA6Bu;
                hash ^= hash >> 13;
                return 18 + (int)(hash % 5);
            }
        }
    }

    [HarmonyPatch(typeof(ConstructionComponent), "updateProduction")]
    internal static class RackProductionPatch
    {
        private static bool Prefix(ConstructionComponent __instance, float timeStep, Indicator ___mProductionProgress)
        {
            if (!(__instance.getComponentType() is ServerRack))
                return true;
            if (!FeatureSettings.Datacenter || timeStep <= 0f || !__instance.isOperational())
                return false;

            float dayLength = EnvironmentManager.getInstance().getTime1Day();
            if (dayLength <= 0f)
                return false;

            float progress = Math.Max(0f, ___mProductionProgress.getValue()) + timeStep / dayLength;
            int cycles = (int)progress;
            ___mProductionProgress.setValue(progress - cycles);
            if (cycles > 0)
            {
                int day = (int)(Colony.getInstance().getGameTime() / dayLength);
                RackPayoutPatch.Earnings.Add(cycles * Mining.RateForDay(day));
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Construction), "updateAll")]
    internal static class RackPayoutPatch
    {
        internal static MiningPayout Earnings = new MiningPayout();

        private static void Postfix()
        {
            if (!FeatureSettings.Datacenter) return;
            float dayLength = EnvironmentManager.getInstance().getTime1Day();
            if (dayLength <= 0f)
                return;

            // Colony time advances before constructions. Include all racks in the
            // boundary's construction update, then settle once for the whole colony.
            int day = (int)(Colony.getInstance().getGameTime() / dayLength);
            int payout = Earnings.AdvanceToDay(day);
            if (payout == 0)
                return;
            var coins = ResourceTypeList.find<Coins>();
            Resource.addInmaterialResource(new ResourceAmount(coins, payout));
            MessageLog.getInstance().addMessage(new Message("Crypto mining: +" + payout + " coins", coins.getIcon(), 0));
        }
    }

    [HarmonyPatch(typeof(Colony), "serialize")]
    internal static class MiningPayoutSavePatch
    {
        private static void Postfix(XmlNode rootNode, string name)
        {
            RackPayoutPatch.Earnings.Write(rootNode[name]);
        }
    }

    [HarmonyPatch(typeof(Colony), "deserialize")]
    internal static class MiningPayoutLoadPatch
    {
        private static void Postfix(XmlNode node)
        {
            RackPayoutPatch.Earnings = MiningPayout.Read(node);
        }
    }

    [HarmonyPatch(typeof(Colony), MethodType.Constructor)]
    internal static class MiningPayoutNewColonyPatch
    {
        private static void Postfix()
        {
            RackPayoutPatch.Earnings = new MiningPayout();
        }
    }

    [HarmonyPatch(typeof(GameStateGame), "destroy")]
    internal static class MiningPayoutResetPatch
    {
        private static void Postfix()
        {
            RackPayoutPatch.Earnings = new MiningPayout();
        }
    }
}
