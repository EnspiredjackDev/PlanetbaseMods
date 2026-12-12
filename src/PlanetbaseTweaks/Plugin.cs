using BepInEx;
using HarmonyLib;
using Planetbase;
using System;
using System.Reflection;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [BepInPlugin("local.planetbase.tweaks", "Planetbase Tweaks", "1.12.0")]
    public sealed class Tweaks : BaseUnityPlugin
    {
        private void Awake()
        {
            IntroSkip.Log = Logger;
            DistantShadows.Enabled = Config.Bind("Performance", "OptimizeDistantShadows", true,
                "Fade distant dome shadows and shorten small-object shadows. Restart Planetbase after changing this.").Value;
            PauseSettings.PrepareScreens();
            new Harmony("local.planetbase.tweaks").PatchAll(typeof(Tweaks).Assembly);
            Logger.LogInfo("Distant shadow optimization enabled: " + DistantShadows.Enabled);
            Logger.LogInfo("Intro skip ready; press Escape during the colony ship landing");
            Logger.LogInfo("Telescope hazard countdowns ready");
            Logger.LogInfo("Reinforced Robotics patent and production ready");
            Logger.LogInfo("Trading fleet, shipbuilding and solid propellant ready");
            Logger.LogInfo("Server rack earnings combined into one end-of-day payout");
            Logger.LogInfo("Nuclear Fission: bot-only uranium mining, fuel rods and cooled reactors ready");
            Logger.LogInfo("Twin Airlock: two independent pressure chambers ready");
            Logger.LogInfo("Multi-Dome fitness, colony games and sports science ready");
            Logger.LogInfo("Oxygen generator upgrades ready");
        }
    }
}
