using BepInEx.Configuration;
using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class DistantShadows
    {
        internal const int Minimum = 30, Maximum = 180;
        private static ConfigEntry<bool> enabled;
        private static ConfigEntry<int> distance;
        internal static bool Enabled { get { return enabled.Value; } }
        internal static int Distance { get { return distance.Value; } }
        internal static bool Ultra { get { return QualitySettings.GetQualityLevel() == 3; } }
        private const float DomeStrength = .75f; // Construction.updateLight
        private static readonly List<Light> Domes = new List<Light>();
        private static Light sun;
        private static float[] originalDistances;
        private static int appliedDistance;

        internal static void Configure(ConfigFile config)
        {
            enabled = config.Bind("Performance", "OptimizeDistantShadows", true,
                "Limit distant shadows on Ultra. The Original slider position disables this.");
            distance = config.Bind("Performance", "ShadowDistance", 90,
                new ConfigDescription("Ultra dome and small-object shadow cutoff in world units.",
                    new AcceptableValueRange<int>(Minimum, Maximum)));
        }

        internal static void SetDistance(int value)
        {
            if (!Ultra) return;
            if (value <= Maximum && Enabled && Distance == value) return;
            if (value <= Maximum) distance.Value = value;
            enabled.Value = value <= Maximum;
            Refresh();
        }

        internal static void Refresh()
        {
            // The pause settings window skips the normal camera update.
            if (originalDistances != null) Update(CameraManager.getInstance());
        }

        [HarmonyPatch(typeof(GameStateSettings), "onSettingChanged")]
        internal static class ShadowQualityChanged
        {
            private static void Postfix(Setting __0, Setting ___mQualitySetting)
            {
                if (__0 == ___mQualitySetting) DistantShadows.Refresh();
            }
        }

        internal static void Begin()
        {
            if (originalDistances != null) return;
            // MainLight is shared with the title scene. Only change shadow
            // casting for small details, never the camera's visibility layers.
            sun = MainLight.getInstance().getLightComponent();
            if (sun == null || sun.type != LightType.Directional) return;
            originalDistances = sun.layerShadowCullDistances;
            ApplyDistance(Enabled && Ultra ? Distance : 0);
        }

        private static void ApplyDistance(int cutoff)
        {
            if (sun == null || originalDistances == null || appliedDistance == cutoff) return;
            appliedDistance = cutoff;
            if (cutoff == 0)
            {
                sun.layerShadowCullDistances = originalDistances;
                return;
            }
            var distances = (float[])originalDistances.Clone();
            foreach (var name in new[] { "LayerResources", "LayerProps", "LayerCharacters", "LayerComponents" })
            {
                int layer = LayerMask.NameToLayer(name);
                if (layer >= 0 && (distances[layer] == 0 || distances[layer] > cutoff))
                    distances[layer] = cutoff;
            }
            sun.layerShadowCullDistances = distances;
        }

        internal static void Track(Light light)
        {
            if (light != null && light.type == LightType.Point) Domes.Add(light);
        }

        internal static void Update(CameraManager camera)
        {
            if (originalDistances == null) return;
            int cutoff = Enabled && Ultra ? Distance : 0;
            ApplyDistance(cutoff);
            if (Domes.Count == 0) return;
            // Native fixed updates reapply hard shadows. Follow the rendered
            // camera once per frame, including when paused or panning.
            Vector3 eye = camera.getPosition();
            bool allowed = ExtraQualitySettings.getQualityLevelSettings().PointLightShadows;
            float fadeStart = cutoff * (65f / 90f);
            for (int i = Domes.Count - 1; i >= 0; i--)
            {
                var light = Domes[i];
                if (light == null)
                {
                    // The game destroys these at dawn and on loss of power.
                    Domes.RemoveAt(i);
                    continue;
                }
                float squared = cutoff == 0 ? 0 : (light.transform.position - eye).sqrMagnitude;
                if (!allowed || (cutoff != 0 && squared >= cutoff * cutoff))
                {
                    if (light.shadows != LightShadows.None) light.shadows = LightShadows.None;
                    continue;
                }
                float strength = squared <= fadeStart * fadeStart ? DomeStrength :
                    Mathf.SmoothStep(DomeStrength, 0, (Mathf.Sqrt(squared) - fadeStart) / (cutoff - fadeStart));
                if (light.shadowStrength != strength) light.shadowStrength = strength;
                if (light.shadows != LightShadows.Hard) light.shadows = LightShadows.Hard;
            }
        }

        internal static void End()
        {
            Domes.Clear();
            ApplyDistance(0);
            appliedDistance = 0;
            originalDistances = null;
            sun = null;
        }
    }

    [HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
    internal static class ColonyShadowStart
    {
        private static void Postfix() { DistantShadows.Begin(); }
    }

    [HarmonyPatch(typeof(Construction), "createLight")]
    internal static class DomeLightCreated
    {
        private static void Postfix(Light __result) { DistantShadows.Track(__result); }
    }

    [HarmonyPatch(typeof(CameraManager), "update")]
    internal static class DomeShadowCamera
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(CameraManager __instance) { DistantShadows.Update(__instance); }
    }

    [HarmonyPatch(typeof(GameStateGame), "destroy")]
    internal static class ColonyShadowEnd
    {
        private static void Prefix() { DistantShadows.End(); }
    }
}
