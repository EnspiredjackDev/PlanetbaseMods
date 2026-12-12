using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(GameStateGame), "onGameMenu")]
    internal static class SettingsButton
    {
        private static void Postfix(GameStateGame __instance, GameGui ___mGameGui)
        {
            var menu = ___mGameGui.getWindow() as GuiGameMenu;
            if (menu == null) return;
            menu.addButton("settings", delegate {
                if (___mGameGui.getWindow() == menu)
                    ___mGameGui.setWindow(new PauseSettings(__instance, ___mGameGui));
            }, true);
            var items = menu.getRootItem().getChildren();
            var settings = items[items.Count - 1];
            items.RemoveAt(items.Count - 1);
            items.Insert(1, settings);
        }
    }

    internal sealed class PauseSettings : GuiWindow
    {
        private readonly GameStateGame game;
        private readonly GameGui gui;
        private GameState page;

        internal PauseSettings(GameStateGame game, GameGui gui) : base(new GuiLabelItem(StringList.get("settings")))
        {
            this.game = game;
            this.gui = gui;
        }

        public override void init()
        {
            TimeManager.getInstance().pause();
            Show(new GameStateSettings());
        }

        public override void destroy()
        {
            page.destroy();
            TimeManager.getInstance().unpause();
        }

        public override Exclusivity getExclusivity() { return Exclusivity.Exclusive; }

        private void Show(GameState next)
        {
            if (page != null) page.destroy();
            page = next;
            // The title slide-in uses scaled time, which stops in the pause menu.
            AccessTools.Field(page.GetType(), "mRightOffset").SetValue(page, 0f);
            page.load();
        }

        internal void Tick(float timeStep)
        {
            page.update(timeStep);
            if (!Input.GetKeyUp(KeyCode.Escape)) return;
            if (page is GameStateControls)
            {
                // The native binding dialog uses Escape to clear a binding.
                if (AccessTools.Field(typeof(GameStateControls), "mKeyInputDialog").GetValue(page) != null) return;
                var confirm = AccessTools.Field(typeof(GameStateControls), "mConfirmWindow");
                if (confirm.GetValue(page) != null)
                {
                    confirm.SetValue(page, null);
                    return;
                }
                Profile.getInstance().save();
                Show(new GameStateSettings());
                return;
            }
            AccessTools.Method(typeof(GameStateSettings), "updateResolution").Invoke(page, null);
            Profile.getInstance().save();
            Back();
        }

        internal void Render()
        {
            var color = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.65f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = color;
            var settings = page as GameStateSettings;
            if (settings != null) DrawSettings(settings, this);
            else DrawControls((GameStateControls)page, this);
        }

        // Copy only the render methods. Never install a title state in GameManager:
        // that would destroy the colony. The main menu keeps its original methods.
        internal static void PrepareScreens()
        {
            var adapt = AccessTools.Method(typeof(PauseSettings), "Adapt");
            Harmony.ReversePatch(AccessTools.Method(typeof(GameStateSettings), "onGui"),
                new HarmonyMethod(typeof(PauseSettings), "DrawSettings"), adapt, null);
            Harmony.ReversePatch(AccessTools.Method(typeof(GameStateControls), "onGui"),
                new HarmonyMethod(typeof(PauseSettings), "DrawControls"), adapt, null);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DrawSettings(GameStateSettings instance, PauseSettings window) { throw new NotImplementedException(); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DrawControls(GameStateControls instance, PauseSettings window) { throw new NotImplementedException(); }

        private static Vector2 Location(TitleScene unused)
        {
            return new Vector2(Screen.width - Screen.height * 0.09f, Screen.height * 0.13f);
        }

        private void Controls() { Show(new GameStateControls()); }
        private void Settings() { Show(new GameStateSettings()); }
        private void Back()
        {
            // isSaveAllowed rejects any open window other than the game menu.
            gui.setWindow(null);
            game.onGameMenu(null);
        }

        private static IEnumerable<CodeInstruction> Adapt(IEnumerable<CodeInstruction> instructions)
        {
            int redirects = 0;
            foreach (var code in instructions)
            {
                if (code.Calls(AccessTools.Method(typeof(TitleScene), "getSettingsLocation")))
                {
                    code.opcode = OpCodes.Call;
                    code.operand = AccessTools.Method(typeof(PauseSettings), "Location");
                }
                else if (code.Calls(AccessTools.Method(typeof(GameManager), "getInstance")))
                {
                    code.opcode = OpCodes.Ldarg_1;
                    code.operand = null;
                }
                else
                {
                    var method = code.operand as MethodInfo;
                    if (method != null && method.DeclaringType == typeof(GameManager))
                    {
                        string target;
                        switch (method.Name)
                        {
                            case "setGameStateControls": target = "Controls"; break;
                            case "setGameStateSettings": target = "Settings"; break;
                            case "setGameStateTitle": target = "Back"; break;
                            default: throw new InvalidOperationException("Unexpected settings navigation: " + method);
                        }
                        code.operand = AccessTools.Method(typeof(PauseSettings), target);
                        redirects++;
                    }
                }
                yield return code;
            }
            if (redirects == 0) throw new InvalidOperationException("Missing settings navigation");
        }
    }

    [HarmonyPatch(typeof(GameStateGame), "update")]
    internal static class PauseSettingsInput
    {
        private static bool Prefix(GameGui ___mGameGui, float timeStep)
        {
            var window = ___mGameGui.getWindow() as PauseSettings;
            if (window == null) return true;
            window.Tick(timeStep);
            return false;
        }
    }

    [HarmonyPatch(typeof(GameStateGame), "onGui")]
    internal static class PauseSettingsDisplay
    {
        private static bool Prefix(GameGui ___mGameGui)
        {
            var window = ___mGameGui.getWindow() as PauseSettings;
            if (window == null) return true;
            window.Render();
            return false;
        }
    }

    [HarmonyPatch(typeof(GameStateSettings), "onSettingChanged")]
    internal static class SettingsCamera
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var title = AccessTools.Method(typeof(CameraManager), "onTitleScene");
            foreach (var code in instructions)
            {
                if (code.Calls(title))
                {
                    code.opcode = OpCodes.Call;
                    code.operand = AccessTools.Method(typeof(SettingsCamera), "RestoreScene");
                }
                yield return code;
            }
        }

        private static void RestoreScene(CameraManager camera)
        {
            if (!(GameManager.getInstance().getGameState() is GameStateGame))
            {
                camera.onTitleScene();
                return;
            }

            camera.onGameStart();
            // Quality replaces the camera, but the colony still caches its old fog material.
            var environment = EnvironmentManager.getInstance();
            var scattering = camera.getCamera().GetComponent<MadrugaScattering>();
            AccessTools.Field(typeof(EnvironmentManager), "mScatteringMaterial")
                .SetValue(environment, scattering.getMaterial());
            environment.setTimeOfDay(environment.getTimeOfDay());
        }
    }
}
