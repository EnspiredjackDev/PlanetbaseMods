using HarmonyLib;
using Planetbase;
using System;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class Mining
    {
        internal static ResourceAmounts Cost(int metal, int bioplastic, int semiconductors)
        {
            var cost = new ResourceAmounts(null);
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
            if (timeStep <= 0f || !__instance.isOperational())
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
                RackPayoutPatch.PendingCoins += cycles * Mining.RateForDay(day);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Construction), "updateAll")]
    internal static class RackPayoutPatch
    {
        internal static int PendingCoins;

        private static void Postfix()
        {
            // Combine racks finishing on the same simulation step into one message.
            int payout = PendingCoins;
            if (payout == 0)
                return;
            PendingCoins = 0;
            var coins = ResourceTypeList.find<Coins>();
            Resource.addInmaterialResource(new ResourceAmount(coins, payout));
            MessageLog.getInstance().addMessage(new Message("Crypto mining: +" + payout + " coins", coins.getIcon(), 0));
        }
    }
}
