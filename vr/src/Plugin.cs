using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseVR
{
    [BepInPlugin("local.planetbase.vr", "Planetbase VR", "0.3.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Comfort;
        internal static ConfigEntry<float> Speed, Scale, PanelDistance, PanelWidth, ComfortAngle, AltitudeScale, MaxSpeed, WristWidth;
        internal static ConfigEntry<bool> StartEnabled, HeightSpeed, FlyWithController, WristAutoHide;

        private void Awake()
        {
            Log = Logger;
            StartEnabled = Config.Bind("VR", "StartEnabled", false,
                "Start SteamVR automatically. Otherwise press F8 in the game to enter/leave VR.");
            Comfort = Config.Bind("Comfort", "MovementVignette", true,
                "Narrow the visible area during stick movement. Toggle with F9 or the VR settings panel.");
            ComfortAngle = Config.Bind("Comfort", "MovingFieldOfView", 60f,
                new ConfigDescription("Visible angle during movement; does not change headset projection.",
                    new AcceptableValueRange<float>(35f, 100f)));
            Speed = Config.Bind("Flight", "Speed", 60f,
                new ConfigDescription("Ground-level game units per real second. Right stick follows your looking direction.",
                    new AcceptableValueRange<float>(0.5f, 300f)));
            HeightSpeed = Config.Bind("Flight", "ScaleSpeedWithHeight", true,
                "Increase flight speed as the viewpoint rises above terrain.");
            FlyWithController = Config.Bind("Flight", "ControllerDirection", false,
                "Fly relative to the right controller instead of your head. Toggle in VR settings or with F11. Tracking loss stops controller-directed flight.");
            AltitudeScale = Config.Bind("Flight", "HeightForDoubleSpeed", 30f,
                new ConfigDescription("Height above terrain that doubles the ground-level speed.",
                    new AcceptableValueRange<float>(5f, 300f)));
            MaxSpeed = Config.Bind("Flight", "MaximumSpeed", 1200f,
                new ConfigDescription("Upper limit for altitude-scaled flight speed.",
                    new AcceptableValueRange<float>(60f, 5000f)));
            Scale = Config.Bind("Flight", "WorldUnitsPerMetre", 1f,
                new ConfigDescription("Tracking scale. Larger values make the colony feel like a miniature.",
                    new AcceptableValueRange<float>(0.1f, 20f)));
            PanelDistance = Config.Bind("UI", "Distance", 1.8f,
                new ConfigDescription("Distance to the floating interface in metres.",
                    new AcceptableValueRange<float>(0.6f, 5f)));
            PanelWidth = Config.Bind("UI", "Width", 2.4f,
                new ConfigDescription("Floating interface width in metres.",
                    new AcceptableValueRange<float>(1f, 5f)));
            WristWidth = Config.Bind("UI", "WristWidth", 0.45f,
                new ConfigDescription("Width in metres of the split HUD docked above the left controller.",
                    new AcceptableValueRange<float>(0.25f, 1.2f)));
            WristAutoHide = Config.Bind("UI", "HideLoweredWrist", true,
                "Hide the wrist dock when your left hand is lowered or outside your view. Raise it and look toward it to show it. Dialogs remain visible.");
            new Harmony("local.planetbase.vr").PatchAll(typeof(Plugin).Assembly);
            Logger.LogInfo("Standalone experimental VR ready. F8: VR, F9: comfort, F10: recenter UI, F11: flight direction.");
        }
    }

    // The game destroys the BepInEx GameObject at startup. Use its own callbacks.
    [HarmonyPatch(typeof(GameBehaviour), "Update")]
    internal static class FramePatch
    {
        private static void Prefix() { VrSession.Update(); }
    }

    [HarmonyPatch(typeof(CameraManager), "update")]
    internal static class CameraPatch
    {
        private static bool Prefix(CameraManager __instance)
        {
            return !VrSession.Active || __instance.isCinematic()
                || !(GameManager.getInstance().getGameState() is GameStateGame);
        }
        private static void Postfix() { VrSession.ApplyCamera(); }
    }

    [HarmonyPatch(typeof(CameraManager), "fixedUpdate")]
    internal static class FixedCameraPatch
    {
        private static bool Prefix(CameraManager __instance)
        {
            return !VrSession.Active || __instance.isCinematic()
                || !(GameManager.getInstance().getGameState() is GameStateGame);
        }
    }

    [HarmonyPatch(typeof(GameBehaviour), "OnApplicationQuit")]
    internal static class QuitPatch
    {
        private static void Prefix() { VrSession.Stop(); }
    }
}
