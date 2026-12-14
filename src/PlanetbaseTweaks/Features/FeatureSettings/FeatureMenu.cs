using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(GameStateSettings), "onGui")]
    internal static class FeatureMenu
    {
        private const string Title = "Planetbase Tweaks";
        private static bool open;

        // The pause menu reverse-patches the original settings screen, not this title-only footer.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var button = AccessTools.Method(typeof(GuiRenderer), "renderTitleButton");
            int matches = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(button))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(FeatureMenu), "Footer");
                    matches++;
                }
                yield return instruction;
            }
            if (matches != 1) throw new InvalidOperationException("Expected one Controls button in Settings.");
        }

        private static bool Footer(GuiRenderer renderer, Rect rect, string text, FontSize size, bool sound)
        {
            float center = rect.center.x;
            rect.y -= Screen.height * .018f;
            rect.width = Screen.height * .17f;
            rect.x = center - Screen.height * .225f;
            bool controls = renderer.renderTitleButton(rect, text, size, sound);
            rect.x = center - Screen.height * .035f;
            rect.width = Screen.height * .28f;
            if (renderer.renderTitleButton(rect, Title, FontSize.Large)) open = true;
            return controls;
        }

        private static bool Prefix(GuiRenderer ___mGuiRenderer)
        {
            if (!open) return true;
            if (Input.GetKey(KeyCode.Space)) return false;
            var renderer = ___mGuiRenderer;
            var background = ResourceList.getInstance().Title.BackgroundSettingsRight;
            float scale = Screen.height / 1080f;
            GUI.DrawTexture(new Rect(Screen.width - background.width * scale, Screen.height - background.height * scale,
                background.width * scale, background.height * scale), background);
            var origin = TitleScene.getInstance().getSettingsLocation();
            float x = origin.x - 175f * scale;
            float y = origin.y;
            float width = 540f * scale;
            float height = GuiRenderer.getMenuButtonSize(FontSize.Huge).y;
            GUI.Label(new Rect(x - width / 2, y, width, height), Title,
                renderer.getLabelStyle(FontSize.VeryLarge, FontStyle.Bold, TextAnchor.MiddleCenter, FontType.Title));
            y += height * 1.3f;
            foreach (string name in FeatureSettings.Names)
            {
                GUI.Label(new Rect(x - width * .68f, y, width * .84f, height), name,
                    renderer.getLabelStyle(FontSize.VeryLarge, FontStyle.Bold, TextAnchor.MiddleRight, FontType.Title));
                if (renderer.renderTitleButton(new Rect(x + width * .2f, y, width / 4, height),
                    FeatureSettings.Enabled(name) ? "On" : "Off", FontSize.Large))
                    FeatureSettings.Toggle(name);
                y += height * 1.15f;
            }
            GUI.Label(new Rect(x - width / 2, y, width, height), "Applies to all new and loaded colonies.",
                renderer.getLabelStyle(FontSize.Normal, FontStyle.Normal, TextAnchor.MiddleCenter));
            if (renderer.renderBackButton(new Vector2(x, y + height * 1.2f)) ||
                (Event.current.type == EventType.KeyUp && Event.current.keyCode == KeyCode.Escape))
                open = false;
            return false;
        }
    }
}
