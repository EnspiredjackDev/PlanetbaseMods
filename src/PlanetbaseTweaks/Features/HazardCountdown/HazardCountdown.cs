using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Xml;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class HazardCountdown
    {
        internal const string SaveFlag = "tweaks-telescope-detected";
        internal static readonly Type[] HazardTypes =
            { typeof(Sandstorm), typeof(Blizzard), typeof(SolarFlare) };
        private static readonly HashSet<Disaster> Detected = new HashSet<Disaster>();
        private static readonly Dictionary<Type, FieldInfo> Timers =
            new Dictionary<Type, FieldInfo>
            {
                { typeof(Sandstorm), AccessTools.Field(typeof(Sandstorm), "mTimeToNextSandstorm") },
                { typeof(Blizzard), AccessTools.Field(typeof(Blizzard), "mTimeToNextBlizzard") },
                { typeof(SolarFlare), AccessTools.Field(typeof(SolarFlare), "mTimeToNextSolarFlare") }
            };

        // Called only at the vanilla detection method's successful warning sites.
        // Keep its probability checks, random draws, and messages unchanged.
        internal static void AddWarning(MessageLog log, Message message, Disaster hazard)
        {
            log.addMessage(message);
            Detected.Add(hazard);
        }

        internal static bool IsDetected(Disaster hazard)
        {
            return Detected.Contains(hazard) && !hazard.isInProgress();
        }

        internal static float SecondsLeft(Disaster hazard)
        {
            return (float)Timers[hazard.GetType()].GetValue(hazard);
        }

        internal static void Forget(Disaster hazard)
        {
            Detected.Remove(hazard);
        }

        internal static void Restore(Disaster hazard)
        {
            Detected.Add(hazard);
        }

        internal static void Reset()
        {
            Detected.Clear();
        }

        internal static string FormatTime(float seconds)
        {
            int total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        internal static string Status(Disaster hazard, float speed)
        {
            float seconds = SecondsLeft(hazard);
            if (hazard is SolarFlare && seconds <= 0f)
            {
                if (EnvironmentManager.getInstance().getTimeOfDay() >= 0.25f)
                    return "Waiting for morning";
                if (DisasterManager.getInstance().anyInProgress())
                    return "Waiting for other hazard";
            }

            string time = FormatTime(seconds / (speed > 0f ? speed : 1f));
            return hazard is SolarFlare ? "Earliest in " + time : "In " + time;
        }

        internal static IEnumerable<MethodBase> Methods(string name)
        {
            foreach (Type type in HazardTypes)
                yield return AccessTools.DeclaredMethod(type, name);
        }
    }

    [HarmonyPatch]
    internal static class TelescopeWarningPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            return HazardCountdown.Methods("updateDetection");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo original = AccessTools.Method(typeof(MessageLog), "addMessage");
            MethodInfo replacement = AccessTools.Method(typeof(HazardCountdown), "AddWarning");
            int replacements = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(original))
                {
                    // Stack already holds MessageLog and Message; add this hazard.
                    var loadHazard = new CodeInstruction(OpCodes.Ldarg_0);
                    loadHazard.labels.AddRange(instruction.labels);
                    loadHazard.blocks.AddRange(instruction.blocks);
                    instruction.labels.Clear();
                    instruction.blocks.Clear();
                    yield return loadHazard;
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                    replacements++;
                }
                yield return instruction;
            }
            if (replacements != 2)
                throw new InvalidOperationException("Expected two telescope warning sites per hazard");
        }
    }

    [HarmonyPatch]
    internal static class HazardStartedPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            return HazardCountdown.Methods("trigger");
        }

        private static void Postfix(Disaster __instance)
        {
            HazardCountdown.Forget(__instance);
        }
    }

    [HarmonyPatch]
    internal static class HazardSavePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            return HazardCountdown.Methods("serialize");
        }

        private static void Postfix(Disaster __instance, XmlNode rootNode, string name)
        {
            // Optional metadata inside the existing hazard node. Vanilla ignores it.
            // The game's timer remains the only source of countdown progress.
            Serialization.serializeBool(rootNode[name], HazardCountdown.SaveFlag,
                HazardCountdown.IsDetected(__instance));
        }
    }

    [HarmonyPatch]
    internal static class HazardLoadPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            return HazardCountdown.Methods("deserialize");
        }

        private static void Postfix(Disaster __instance, XmlNode node)
        {
            HazardCountdown.Forget(__instance);
            XmlNode flag = node == null ? null : node[HazardCountdown.SaveFlag];
            XmlAttribute value = flag == null ? null : flag.Attributes["value"];
            bool detected;
            if (value != null && Boolean.TryParse(value.Value, out detected) &&
                detected && !__instance.isInProgress())
            {
                // Restore knowledge silently; never replay the original message.
                HazardCountdown.Restore(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(DisasterManager), "destroy")]
    internal static class HazardCountdownResetPatch
    {
        private static void Postfix()
        {
            HazardCountdown.Reset();
        }
    }

    [HarmonyPatch(typeof(GameStateGame), "onGui")]
    internal static class HazardCountdownHudPatch
    {
        private static readonly string UrgentColor = Util.colorToHex(GuiStyles.UiColorExtremelyLow);

        private static void Postfix(GameGui ___mGameGui)
        {
            if (!FeatureSettings.Countdowns || Event.current.type != EventType.Repaint || Input.GetKey(KeyCode.Space) ||
                CameraManager.getInstance().isCinematic() ||
                ___mGameGui == null || ___mGameGui.isWindowVisible())
                return;

            var manager = DisasterManager.getInstance();
            Disaster[] hazards = { manager.getSandstorm(), manager.getBlizzard(), manager.getSolarFlare() };
            int count = 0;
            foreach (Disaster hazard in hazards)
                if (HazardCountdown.IsDetected(hazard))
                    count++;
            if (count == 0)
                return;

            var styles = GuiStyles.getInstance();
            var icons = ResourceList.StaticIcons;
            float margin = GuiStyles.getIconMargin();
            float row = GuiStyles.getIconSizeSmall();
            float y = GuiStyles.getIconSize() + 2 * margin;
            float width = 13 * row;
            float speed = TimeManager.getInstance().getTimeScale();
            var title = styles.getLabelStyle(FontSize.Normal, FontStyle.Bold, TextAnchor.MiddleLeft);
            GUI.Box(new Rect(margin, y, width, (count + 1) * row + margin), "", styles.getBoxStyle());
            y += margin / 2;
            GUI.Label(new Rect(2 * margin, y, width - 2 * margin, row),
                speed > 0f ? "Telescope Warnings" : "Telescope Warnings (Paused)", title);
            y += row;
            foreach (Disaster hazard in hazards)
            {
                if (!HazardCountdown.IsDetected(hazard)) continue;
                string name = hazard is Sandstorm ? "Sandstorm" : hazard is Blizzard ? "Blizzard" : "Solar flare";
                var icon = hazard is Sandstorm ? icons.MessageSandstorm
                    : hazard is Blizzard ? icons.MessageBlizzard : icons.MessageSolarFlare;
                float left = HazardCountdown.SecondsLeft(hazard) / (speed > 0f ? speed : 1f);
                GUI.DrawTexture(new Rect(2 * margin, y, row, row), icon);
                string text = name + "   " + HazardCountdown.Status(hazard, speed);
                if (left <= 30f) text = "<color=" + UrgentColor + ">" + text + "</color>";
                GUI.Label(new Rect(2 * margin + row, y, width - 2 * margin - row, row), text, title);
                y += row;
            }
        }
    }
}
