using BepInEx;
using HarmonyLib;
using Planetbase;
using System;
using System.Reflection;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class IntroSkip
    {
        internal static readonly FieldInfo ShipField =
            AccessTools.Field(typeof(IntroCinemetic), "mColonyShip");
        internal static BepInEx.Logging.ManualLogSource Log;
        internal static ColonyShip Ship;
        internal static bool ConsumeEscapeRelease;

        internal static void Reset()
        {
            Ship = null;
            ConsumeEscapeRelease = false;
        }
    }

    [HarmonyPatch(typeof(GameStateGame), "update")]
    internal static class GameUpdatePatch
    {
        private static bool Prefix()
        {
            if (IntroSkip.ConsumeEscapeRelease && Input.GetKeyUp(KeyCode.Escape))
            {
                IntroSkip.ConsumeEscapeRelease = false;
                return false;
            }

            if (!Input.GetKeyDown(KeyCode.Escape))
                return true;

            var intro = CameraManager.getInstance().getCinematic() as IntroCinemetic;
            if (intro == null)
                return true;

            var ship = (ColonyShip)IntroSkip.ShipField.GetValue(intro);
            if (ship != null)
            {
                IntroSkip.Ship = ship;
                IntroSkip.ConsumeEscapeRelease = true;
                IntroSkip.Log.LogInfo("Skipping new-game landing");
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(ColonyShip), "update")]
    internal static class ShipUpdatePatch
    {
        private static bool accelerating;

        private static void Postfix(ColonyShip __instance, float timeStep)
        {
            if (accelerating || !ReferenceEquals(__instance, IntroSkip.Ship))
                return;

            accelerating = true;
            try
            {
                // Run normal ship updates so landing, crew spawning, and cleanup all occur.
                for (int i = 0; i < 80 && !__instance.isDone(); i++)
                    __instance.update(timeStep);
            }
            finally
            {
                accelerating = false;
            }
        }
    }

    [HarmonyPatch(typeof(IntroCinemetic), "update")]
    internal static class IntroUpdatePatch
    {
        private static bool Prefix(IntroCinemetic __instance)
        {
            var ship = IntroSkip.Ship;
            if (ship == null || !ReferenceEquals(IntroSkip.ShipField.GetValue(__instance), ship))
                return true;

            if (!ship.isDone())
                return true;

            var camera = CameraManager.getInstance();
            camera.lookAtColonyShip(ship, 0f);
            camera.setCinematic(null);
            IntroSkip.Ship = null;
            IntroSkip.Log.LogInfo("Landing skipped; colony ship and crew are ready");
            return false;
        }
    }

    [HarmonyPatch(typeof(GameStateGame), "destroy")]
    internal static class GameDestroyPatch
    {
        private static void Prefix()
        {
            IntroSkip.Reset();
        }
    }
}
