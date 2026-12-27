// Run only on a disposable copy of a colony. The harness blocks all saving.
using BepInEx;
using HarmonyLib;
using Planetbase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

[BepInPlugin("local.planetbase.help-checks", "Help and UI Checks", "1.0.0")]
[BepInDependency("local.planetbase.tweaks")]
public sealed class HelpRuntimeChecks : BaseUnityPlugin
{
    private const string Index = "tweaks-guide";
    internal static bool Claimed, Started;
    internal static string Tooltip;
    private static string scratch, input;
    private static BepInEx.Logging.ManualLogSource log;

    private void Awake()
    {
        log = Logger;
        var marker = Path.ChangeExtension(typeof(HelpRuntimeChecks).Assembly.Location, ".path");
        if (!File.Exists(marker)) return;
        scratch = Path.GetFullPath(File.ReadAllText(marker).Trim());
        string player = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Planetbase");
        if (scratch.StartsWith(player, StringComparison.OrdinalIgnoreCase)) throw new Exception("Use scratch outside player data");
        input = Path.Combine(scratch, "colony.sav");
        if (!File.Exists(input)) throw new Exception("Missing disposable colony.sav");
        new Harmony("local.planetbase.help-checks").PatchAll(typeof(HelpRuntimeChecks).Assembly);
    }

    internal static object Field(object owner, string name)
    {
        var type = owner as Type;
        return AccessTools.Field(type ?? owner.GetType(), name).GetValue(type == null ? owner : null);
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        Report("PASS " + message);
    }

    private static void Report(string message)
    {
        log.LogInfo(message);
        File.AppendAllText(Path.Combine(scratch, "assertions.log"), message + "\n");
    }

    internal static void StartAtTitle()
    {
        if (Claimed) return;
        Claimed = true;
        GameManager.getInstance().setGameStateGameLoad(input, 0, null);
    }

    internal static IEnumerator Run()
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(Execute());
        while (stack.Count > 0)
        {
            object next = null;
            bool moved = false;
            Exception failure = null;
            try { moved = stack.Peek().MoveNext(); if (moved) next = stack.Peek().Current; }
            catch (Exception ex) { failure = ex; }
            if (failure != null) { Report("FAIL " + failure); Application.Quit(); yield break; }
            if (!moved) { stack.Pop(); continue; }
            var nested = next as IEnumerator;
            if (nested == null) yield return next;
            else stack.Push(nested);
        }
        Report("ALL PASS");
        Application.Quit();
    }

    private static IEnumerator Capture(string name)
    {
        for (int i = 0; i < 6; i++) yield return null;
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(scratch, name + ".png"));
        for (int i = 0; i < 6; i++) yield return null;
    }

    private static IEnumerable<GuiHelpLinkItem> Links(GuiWindowItem root)
    {
        var link = root as GuiHelpLinkItem;
        if (link != null) yield return link;
        var children = root.getChildren();
        if (children == null) yield break;
        foreach (var child in children)
            foreach (var item in Links(child)) yield return item;
    }

    private static void Follow(GameGui gui, string title, string destination)
    {
        var link = Links(gui.getWindow().getRootItem()).Single(l => l.getText() == title);
        link.invokeHelpCallback();
        Check(((GuiHelpWindow)gui.getWindow()).getHelpItemId() == destination, "Native help link opens " + destination);
    }

    private static void Select(GuiMenuSystem menu, Selectable item)
    {
        menu.setMainMenu();
        Selection.clear();
        Selection.select(item);
        menu.setActionMenu();
    }

    private static void Open(GuiMenuSystem menu, GameGui gui, Selectable item, string action, string topic)
    {
        Select(menu, item);
        menu.getCurrentMenu().getItems().Single(i => i.getTooltip() == action).invokeCallback();
        Check(gui.getWindow() != null && gui.getWindow().getHelpId() == topic, action + " window has contextual help");
    }

    private static IEnumerator Execute()
    {
        var game = (GameStateGame)GameManager.getInstance().getGameState();
        TimeManager.getInstance().pause();
        var gui = (GameGui)Field(game, "mGameGui");
        var menu = (GuiMenuSystem)Field(game, "mMenuSystem");
        var help = HelpManager.getInstance();
        var home = help.findItem("help");
        var index = help.findItem(Index);
        Check(home.getLinks().Count(id => id == Index) == 1 && home.getLinks().Contains("trading"), "One mod section and existing help topics");
        string[] topics = index.getLinks().ToArray();
        Check(topics.Length == 13 && topics.Distinct().Count() == topics.Length, "Thirteen distinct mod topics");
        foreach (string id in topics)
        {
            var item = help.findItem(id);
            Check(item != null && item.getIcon() != null && !String.IsNullOrEmpty(item.getText())
                && (item.getLinks() == null || item.getLinks().All(link => help.findItem(link) != null)), "Article and links for " + id);
        }
        Check(index.getIcon() != ResourceList.StaticIcons.Help, "Help owns its icon copy");
        Check(help.findItem("OxygenGenerator").getLinks().Contains("tweaks-oxygen"), "Vanilla Oxygen Generator page links to upgrades");
        Check(help.findItem("tweaks-nuclear").getText().Contains("<color="), "Articles use native help emphasis");
        game.onHelp(null);
        yield return Capture("help-home");
        Follow(gui, "Planetbase Tweaks", Index);
        yield return Capture("help-index");
        Follow(gui, "Dynamic Intruder Raids", "tweaks-intruder-raids");
        yield return Capture("help-raids");
        Follow(gui, StringList.get("previous"), Index);
        Follow(gui, "Nuclear Power", "tweaks-nuclear");
        yield return Capture("help-nuclear");
        Follow(gui, StringList.get("previous"), Index);
        Follow(gui, StringList.get("home"), "help");
        gui.setWindow(null);

        var modules = ((List<Module>)Field(typeof(Module), "mModules")).Where(m => m.isBuilt()).ToList();
        var reactor = modules.First(m => m.getModuleType().GetType().Name == "ModuleTypeNuclearPowerPlant" && m.getPowerGeneration() > 0);
        var plantPanel = new GuiInfoPanel(reactor);
        Check(plantPanel.getHelpItem().getId() == "tweaks-nuclear", "Selected reactor links to Nuclear Power");
        Check(plantPanel.getDescriptionItems().Any(i => i.getTooltip() != null && i.getTooltip().Contains("Fuel remaining")), "Reactor shows native fuel indicator");
        Check(!plantPanel.getDescription().Contains("refuelling"), "Reactor selection omits instructions");
        var camera = CameraManager.getInstance().getTransform();
        camera.position = reactor.getPosition() + new Vector3(8, 20, 14);
        camera.LookAt(reactor.getPosition());
        CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
        Select(menu, reactor);
        var panelField = AccessTools.Field(typeof(GameStateGame), "mInfoPanel");
        panelField.SetValue(game, plantPanel);
        yield return Capture("reactor");
        reactor.setHasWater(false);
        Check(plantPanel.getDescription().Trim() == "No cooling water", "Reactor exposes short cooling fault");
        yield return Capture("reactor-cooling");
        reactor.setHasWater(true);
        foreach (string type in new[] { "ModuleTypeSolarPanel", "ModuleTypeNuclearPowerPlant" })
        {
            Tooltip = type;
            yield return Capture("tooltip-" + type);
        }
        Tooltip = null;
        panelField.SetValue(game, null);
        var exterior = (GuiMenu)Field(menu, "mMenuBuildExterior");
        var reactorButton = exterior.getItems().Single(i => i.getModuleType() == reactor.getModuleType());
        var patents = (HashSet<Tech>)Field(TechManager.getInstance(), "mAcquiredTechs");
        var fission = patents.Single(t => t.GetType().Name == "TechNuclearFission");
        Check(reactorButton.isEnabled() && reactorButton.areRequirementsMet(), "Reactor unlocked with Factory and patent");
        patents.Remove(fission);
        Check(!reactorButton.isEnabled() && !reactorButton.areRequirementsMet()
            && reactorButton.getTooltip().Contains(fission.getName()), "Locked reactor names its missing patent");
        patents.Add(fission);
        var generator = modules.First(m => m.getModuleType() is ModuleTypeOxygenGenerator);
        Open(menu, gui, generator, "Upgrade oxygen generator", "tweaks-oxygen");
        yield return Capture("oxygen");
        gui.setWindow(null);

        var terminal = modules.SelectMany(m => m.getComponents()).First(c => c.getComponentType().GetType().Name == "SportsTerminal");
        Check(new GuiInfoPanel(terminal).getHelpItem().getId() == "tweaks-games", "Sports Terminal links to Colony Games");
        Open(menu, gui, terminal, "Colony games", "tweaks-games");
        yield return Capture("sports");
        gui.setWindow(null);
        var person = ((List<Character>)Field(typeof(Character), "mCharacters")).OfType<Colonist>().First(c => !c.isDead());
        Open(menu, gui, person, "Fitness and titles", "tweaks-fitness");
        yield return Capture("fitness");
        gui.setWindow(null);

        var port = modules.First(m => m.getModuleType().GetType().Name == "ModuleTypeTradingPort");
        Check(new GuiInfoPanel(port).getHelpItem().getId() == "tweaks-fleet", "Trading Port links to Trading Fleet");
        Open(menu, gui, port, "Manage fleet", "tweaks-fleet");
        yield return Capture("fleet");
        var ships = (IEnumerable)Field(AccessTools.TypeByName("PlanetbaseTweaks.TradingFleet"), "Ships");
        var ship = ships.Cast<object>().First();
        var phase = AccessTools.Field(ship.GetType(), "Phase");
        phase.SetValue(ship, Enum.Parse(phase.FieldType, "Docked"));
        var label = gui.getWindow().getRootItem().getChildren().OfType<GuiLabelItem>()
            .First(i => i.hasCallback() && i.getText().StartsWith("Trader "));
        label.invokeCallback();
        gui.getWindow().update();
        Check(gui.getWindow().getHelpId() == "tweaks-voyages", "A ship's voyage screen links to Trade Voyages");
        yield return Capture("voyage");
        gui.setWindow(null);
        TimeManager.getInstance().pause();
        var hazard = DisasterManager.getInstance().getSandstorm();
        var countdown = AccessTools.TypeByName("PlanetbaseTweaks.HazardCountdown");
        AccessTools.Field(typeof(Sandstorm), "mTimeToNextSandstorm").SetValue(hazard, 25f);
        AccessTools.Method(countdown, "Restore").Invoke(null, new object[] { hazard });
        var flare = DisasterManager.getInstance().getSolarFlare();
        AccessTools.Field(typeof(SolarFlare), "mTimeToNextSolarFlare").SetValue(flare, 135f);
        AccessTools.Method(countdown, "Restore").Invoke(null, new object[] { flare });
        yield return Capture("countdowns");
        game.onHelp(null);
        yield return Capture("help-hides-countdowns");
    }
}

[HarmonyPatch(typeof(GameStateTitle), "update")]
internal static class StartHelpChecks { private static void Postfix() { HelpRuntimeChecks.StartAtTitle(); } }

[HarmonyPatch(typeof(Input), "get_anyKey")]
internal static class ContinueHelpChecks
{
    private static void Postfix(ref bool __result)
    {
        if (HelpRuntimeChecks.Claimed && !HelpRuntimeChecks.Started
            && GameManager.getInstance().getGameState() is GameStateGame
            && HelpRuntimeChecks.Field(GameManager.getInstance(), "mState").ToString() == "Waiting") __result = true;
    }
}

[HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
internal static class RunHelpChecks
{
    private static void Prefix() { if (HelpRuntimeChecks.Claimed) TimeManager.getInstance().pause(); }
    private static void Postfix()
    {
        if (!HelpRuntimeChecks.Claimed || HelpRuntimeChecks.Started) return;
        HelpRuntimeChecks.Started = true;
        UnityEngine.Object.FindObjectOfType<GameBehaviour>().StartCoroutine(HelpRuntimeChecks.Run());
    }
}

[HarmonyPatch(typeof(GameStateGame), "onGui")]
internal static class CaptureBuildTooltip
{
    private static void Postfix(GuiRenderer ___mGuiRenderer)
    {
        if (HelpRuntimeChecks.Tooltip == null || Event.current.type != EventType.Repaint) return;
        AccessTools.Method(typeof(GuiRenderer), "renderBuildableTooltip").Invoke(___mGuiRenderer,
            new object[] { Screen.width * .15f, Screen.height * .65f, HelpRuntimeChecks.Tooltip });
    }
}

[HarmonyPatch(typeof(GameStateGame), "saveGame")]
internal static class HelpNoSave { private static bool Prefix() { return !HelpRuntimeChecks.Claimed; } }

[HarmonyPatch(typeof(GameStateGame), "updateAutoSave")]
internal static class HelpNoAutoSave { private static bool Prefix() { return !HelpRuntimeChecks.Claimed; } }
