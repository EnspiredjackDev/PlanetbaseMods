using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class DistantShadows
    {
        internal static bool Enabled;
        private const float FadeStart = 65f;
        // The native roof cutaway also stops at 90 units on high quality.
        private const float Distance = 90f;
        private const float DomeStrength = .75f; // Construction.updateLight
        private static readonly List<Light> Domes = new List<Light>();
        private static Light sun;
        private static float[] originalDistances;

        internal static void Begin()
        {
            if (!Enabled || originalDistances != null) return;
            // MainLight is shared with the title scene. Only change shadow
            // casting for small details, never the camera's visibility layers.
            sun = MainLight.getInstance().getLightComponent();
            if (sun == null || sun.type != LightType.Directional) return;
            originalDistances = sun.layerShadowCullDistances;
            var distances = (float[])originalDistances.Clone();
            foreach (var name in new[] { "LayerResources", "LayerProps", "LayerCharacters", "LayerComponents" })
            {
                int layer = LayerMask.NameToLayer(name);
                if (layer >= 0 && (distances[layer] == 0 || distances[layer] > Distance))
                    distances[layer] = Distance;
            }
            sun.layerShadowCullDistances = distances;
        }

        internal static void Track(Light light)
        {
            if (Enabled && light != null && light.type == LightType.Point) Domes.Add(light);
        }

        internal static void Update(CameraManager camera)
        {
            if (Domes.Count == 0) return;
            // Native fixed updates reapply hard shadows. Follow the rendered
            // camera once per frame, including when paused or panning.
            Vector3 eye = camera.getPosition();
            bool allowed = ExtraQualitySettings.getQualityLevelSettings().PointLightShadows;
            for (int i = Domes.Count - 1; i >= 0; i--)
            {
                var light = Domes[i];
                if (light == null)
                {
                    // The game destroys these at dawn and on loss of power.
                    Domes.RemoveAt(i);
                    continue;
                }
                float squared = (light.transform.position - eye).sqrMagnitude;
                if (!allowed || squared >= Distance * Distance)
                {
                    if (light.shadows != LightShadows.None) light.shadows = LightShadows.None;
                    continue;
                }
                float strength = squared <= FadeStart * FadeStart ? DomeStrength :
                    Mathf.SmoothStep(DomeStrength, 0, (Mathf.Sqrt(squared) - FadeStart) / (Distance - FadeStart));
                if (light.shadowStrength != strength) light.shadowStrength = strength;
                if (light.shadows != LightShadows.Hard) light.shadows = LightShadows.Hard;
            }
        }

        internal static void End()
        {
            Domes.Clear();
            if (sun != null && originalDistances != null) sun.layerShadowCullDistances = originalDistances;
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
