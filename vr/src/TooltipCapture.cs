using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseVR
{
    internal static class TooltipCapture
    {
        internal static RenderTexture Texture;
        internal static Rect Bounds;
        internal static int LastFrame = -10;
        private static RenderTexture previousTarget;
        private static Vector2 previousMouse;
        private static bool capturing;
        internal static bool Available { get { return Texture != null && Time.frameCount - LastFrame <= 1 && Bounds.width > 1f; } }

        internal static void Ensure()
        {
            if (Texture != null && Texture.width == Screen.width && Texture.height == Screen.height) return;
            Destroy();
            Texture = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            Texture.name = "Planetbase VR full tooltip";
            Texture.Create();
        }

        internal static void Begin()
        {
            if (!VrSession.Active || UiSurface.FloatingPanel || Event.current.type != EventType.Repaint) return;
            Ensure();
            Bounds = new Rect();
            previousTarget = RenderTexture.active;
            previousMouse = Event.current.mousePosition;
            // Native build tooltips grow upwards. Reserve the screen's height,
            // independent of the original hovered button's cropped position.
            Event.current.mousePosition = new Vector2(Screen.width * 0.25f, Screen.height * 0.90f);
            Graphics.SetRenderTarget(Texture);
            GL.Clear(false, true, Color.clear);
            capturing = true;
        }

        public static void Box(Rect rect, string text, GUIStyle style)
        {
            if (capturing)
            {
                Bounds = rect;
                LastFrame = Time.frameCount;
            }
            GUI.Box(rect, text, style);
        }

        internal static void End()
        {
            if (!capturing) return;
            Event.current.mousePosition = previousMouse;
            Graphics.SetRenderTarget(previousTarget);
            previousTarget = null;
            capturing = false;
        }

        internal static void Destroy()
        {
            if (capturing) End();
            if (Texture != null) { Texture.Release(); UnityEngine.Object.Destroy(Texture); }
            Texture = null;
            Bounds = new Rect();
            LastFrame = -10;
        }
    }

    [HarmonyPatch(typeof(GuiRenderer), "renderTooltip")]
    internal static class TooltipTargetPatch
    {
        private static void Prefix() { TooltipCapture.Begin(); }
        private static Exception Finalizer(Exception __exception) { TooltipCapture.End(); return __exception; }
    }

    [HarmonyPatch]
    internal static class TooltipBoundsPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GuiRenderer), "renderTextTooltip");
            yield return AccessTools.Method(typeof(GuiRenderer), "renderBuildableTooltip");
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo box = AccessTools.Method(typeof(GUI), "Box", new[] { typeof(Rect), typeof(string), typeof(GUIStyle) });
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(box)) instruction.operand = AccessTools.Method(typeof(TooltipCapture), "Box");
                yield return instruction;
            }
        }
    }

    [HarmonyPatch(typeof(GameStateGame), "renderLinkButton")]
    internal static class LinkPresentationPatch
    {
        private static bool Prefix() { return !VrSession.Active; }
    }
}
