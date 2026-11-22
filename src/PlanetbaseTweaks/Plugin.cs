using BepInEx;
using HarmonyLib;
using Planetbase;
using System;
using System.Reflection;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [BepInPlugin("local.planetbase.tweaks", "Planetbase Tweaks", "1.5.1")]
    public sealed class Tweaks : BaseUnityPlugin
    {
        private void Awake()
        {
            IntroSkip.Log = Logger;
            new Harmony("local.planetbase.tweaks").PatchAll(typeof(Tweaks).Assembly);
            Logger.LogInfo("Intro skip ready; press Escape during the colony ship landing");
            Logger.LogInfo("Telescope hazard countdowns ready");
            Logger.LogInfo("Reinforced Robotics patent and production ready");
            Logger.LogInfo("Trading fleet, shipbuilding and solid propellant ready");
            Logger.LogInfo("Server rack earnings combined into one end-of-day payout");
        }
    }
}
