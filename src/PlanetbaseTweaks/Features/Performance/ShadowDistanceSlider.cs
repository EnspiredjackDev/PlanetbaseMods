using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // Both the title screen and the paused copy call the same row renderer.
    [HarmonyPatch(typeof(GameStateSettings), "renderSetting")]
    internal static class ShadowDistanceSlider
    {
        private const int Step = 5;
        private const int Original = DistantShadows.Maximum + Step;
        private static GUIStyle thumb;

        private static void Prefix(Setting setting, float x, ref float y, float height, float width,
            List<Setting> ___mVideoSettings, List<Setting> ___mAudioSettings,
            Setting ___mVSyncSetting, GuiRenderer ___mGuiRenderer)
        {
            // Share the spare space above Video and between sections without
            // moving Language, the workshop shortcut or the footer buttons.
            if (___mVideoSettings.Contains(setting)) y -= height * .4f;
            else if (___mAudioSettings.Contains(setting)) y += height * .37f;
            if (setting != ___mVSyncSetting) return;
            Draw(___mGuiRenderer, x - width, y + height * 1.1f, width, height);
        }

        private static void Draw(GuiRenderer renderer, float left, float y, float width, float height)
        {
            var color = GUI.color;
            bool enabled = GUI.enabled;
            try
            {
                GUI.enabled = enabled && DistantShadows.Ultra;
                var label = renderer.getLabelStyle(FontSize.VeryLarge, FontStyle.Bold,
                    TextAnchor.MiddleRight, FontType.Title);
                GUI.color = GUI.enabled ? color : Color.gray;
                GUI.Label(new Rect(left - width - GuiStyles.getIconMargin(), y, width, height),
                    "Shadow Distance", label);

                int current = DistantShadows.Enabled ? DistantShadows.Distance : Original;
                float track = width - height * 1.95f;
                if (thumb == null) thumb = new GUIStyle();
                thumb.fixedWidth = height * .28f;
                thumb.fixedHeight = height * .55f;
                var rect = new Rect(left, y + (height - thumb.fixedHeight) / 2, track, thumb.fixedHeight);
                float raw = GUI.HorizontalSlider(rect, current, DistantShadows.Minimum, Original, GUIStyle.none, thumb);
                if (GUI.enabled && raw != current)
                {
                    current = Mathf.RoundToInt(raw / Step) * Step;
                    DistantShadows.SetDistance(current);
                }

                float offset = (track - thumb.fixedWidth) * Mathf.InverseLerp(DistantShadows.Minimum, Original, current);
                var bar = new Rect(left, y + height * .45f, track, height * .1f);
                GUI.color = Color.gray;
                GUI.DrawTexture(bar, Texture2D.whiteTexture);
                GUI.color = GUI.enabled ? (Color)GuiStyles.UiColorMain : Color.gray;
                bar.width = offset;
                GUI.DrawTexture(bar, Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(left + offset, rect.y, thumb.fixedWidth, rect.height), Texture2D.whiteTexture);
                GUI.color = GUI.enabled ? color : Color.gray;
                GUI.Label(new Rect(left + track, y, width - track, height),
                    current == Original ? "Original" : current.ToString(),
                    renderer.getLabelStyle(FontSize.Large, FontStyle.Bold, TextAnchor.MiddleRight, FontType.Title));
            }
            finally
            {
                GUI.enabled = enabled;
                GUI.color = color;
            }
        }
    }
}
