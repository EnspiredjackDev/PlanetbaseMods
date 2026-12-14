// Diagnostic plugin only. Compile separately following docs/TESTING.md.
// Place a RuntimeChecks.path beside the diagnostic DLL containing an absolute
// Windows scratch directory. phase.txt selects new, reload, old, or stats.
using BepInEx;
using HarmonyLib;
using Planetbase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Module = Planetbase.Module;
using Object = UnityEngine.Object;

[BepInPlugin("local.planetbase.reinforced-checks", "Reinforced Robotics Checks", "1.0.0")]
[BepInDependency("local.planetbase.tweaks")]
public sealed class ReinforcedChecks : BaseUnityPlugin
{
    internal static string Scratch, Phase;
    internal static bool Started, Running, EscDown, EscUp;
    private static BepInEx.Logging.ManualLogSource Log;
    private void Awake()
    {
        Log = Logger;
        Scratch = File.ReadAllText(Path.ChangeExtension(typeof(ReinforcedChecks).Assembly.Location, ".path")).Trim();
        Phase = File.ReadAllText(Path.Combine(Scratch, "phase.txt")).Trim();
        new Harmony("local.planetbase.reinforced-checks").PatchAll(typeof(ReinforcedChecks).Assembly);
        Info("READY " + Phase);
    }
    internal new static void Info(string value)
    {
        Log.LogInfo(value);
        File.AppendAllText(Path.Combine(Scratch, "assertions-" + Phase + ".log"), value + "\n");
    }
    internal static void Check(bool value, string message)
    {
        if (!value) throw new Exception("ASSERTION FAILED: " + message);
        Info("PASS " + message);
    }
    internal static object Field(object owner, string field)
    {
        return AccessTools.Field(owner is Type ? (Type)owner : owner.GetType(), field)
            .GetValue(owner is Type ? null : owner);
    }
    internal static void Set(object owner, string field, object value)
    {
        AccessTools.Field(owner is Type ? (Type)owner : owner.GetType(), field)
            .SetValue(owner is Type ? null : owner, value);
    }
    internal static object Call(object owner, string name, params object[] args)
    {
        var type = owner is Type ? (Type)owner : owner.GetType();
        var method = AccessTools.GetDeclaredMethods(type).FirstOrDefault(m => m.Name == name
            && m.GetParameters().Length == args.Length
            && m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(x => x));
        if (method == null)
            method = AccessTools.Method(type, name);
        return method.Invoke(owner is Type ? null : owner, args);
    }
    private static List<Character> Characters { get { return (List<Character>)Field(typeof(Character), "mCharacters"); } }
    private static List<ConstructionComponent> Components {
        get { return (List<ConstructionComponent>)Field(typeof(ConstructionComponent), "mComponents"); }
    }
    private static Type Mod(string name) { return AccessTools.TypeByName("PlanetbaseTweaks." + name); }
    private static bool Reinforced(Bot bot) { return (bool)Call(Mod("ReinforcedRobots"), "IsReinforced", bot); }
    private static Indicator IndicatorOf(Character bot, CharacterIndicator type) { return (Indicator)Call(bot, "getIndicator", type); }
    private static Indicator Progress(ConstructionComponent component) { return (Indicator)Field(component, "mProductionProgress"); }
    private static void Near(float actual, float expected, string message)
    {
        Check(Mathf.Abs(actual - expected) < .0001f, message + ": " + actual + " expected " + expected);
    }
    private static void Fill(ConstructionComponent component)
    {
        foreach (var type in component.getComponentType().getResourceConsumption())
            component.embedResource(Resource.create(type, ResourceSubtype.None, component.getPosition(), component.getLocation()));
    }
    private static ConstructionComponent Place(Module module, ComponentType type, Vector3 offset)
    {
        var component = ConstructionComponent.create(module, type);
        bool valid = false;
        for (int z = -4; z <= 4 && !valid; z++)
            for (int x = -4; x <= 4 && !valid; x++)
            {
                component.setPosition(module.getPosition() + new Vector3(x * .8f, .1f, z * .8f) + offset);
                valid = module.canPlaceComponent(component);
            }
        Check(valid, type.getName() + " valid placement");
        module.addComponent(component);
        component.onUserPlaced();
        component.onBuilt();
        Check(component.isBuilt(), type.getName() + " built");
        return component;
    }
    private static Module Building(ModuleType type, Vector3 position)
    {
        var module = Module.create(position, 1, type);
        module.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
        module.onUserPlaced();
        module.onBuilt();
        module.setPower(true);
        return module;
    }
    private static void CheckStats(GuiStatsWindow window, bool split)
    {
        window.update();
        var row = window.getRootItem().getChildren().OfType<GuiSectionItem>()
            .SelectMany(section => section.getChildren()).OfType<GuiRowItem>()
            .Single(item => item.getChildren().OfType<GuiLabelItem>()
                .Any(label => label.getIcon() == ResourceList.StaticIcons.Bot));
        var labels = row.getChildren().OfType<GuiLabelItem>().ToArray();
        Check(labels[0].getText() == Characters.OfType<Bot>().Count().ToString(), "F2 combined total");
        foreach (var role in new Specialization[] { SpecializationList.find<Carrier>(),
            SpecializationList.find<Constructor>(), SpecializationList.find<Driller>() })
        {
            var bots = Characters.OfType<Bot>().Where(b => b.getSpecialization() == role).ToArray();
            var label = labels.Single(l => l.getIcon() == role.getIcon());
            string expected = split ? bots.Count(b => !Reinforced(b)) + " / " + bots.Count(Reinforced)
                : bots.Length.ToString();
            Check(label.getText() == expected && label.getTooltip().Contains("Reinforced:") == split,
                "F2 " + role.getNamePlural() + " " + expected);
        }
    }

    private static void CheckResources(GuiStatsWindow window, params string[] visible)
    {
        window.update();
        var labels = window.getRootItem().getChildren().OfType<GuiSectionItem>().Last()
            .getChildren().OfType<GuiRowItem>().Where(row => row.getChildren() != null)
            .SelectMany(row => row.getChildren())
            .OfType<GuiLabelItem>().ToArray();
        var gated = new[] { "Uranium", "NuclearFuelRod", "ReinforcedSemiconductors", "RocketParts", "SolidRocketFuel" };
        var expected = ResourceTypeList.get().Where(type => !gated.Contains(type.GetType().Name)
            || visible.Contains(type.GetType().Name)).Select(type => type.getIcon());
        Check(labels.Select(label => label.getIcon()).SequenceEqual(expected),
            "F2 resources in order, extras: " + string.Join(", ", visible));
    }

    private static void CheckArmour(Bot bot)
    {
        var skin = ((GameObject)Field(bot, "mBody")).GetComponent<SkinnedMeshRenderer>();
        var guards = skin.bones.Single(b => b.name == "torso").Find("Tweaks reinforced armour");
        Check(guards != null && guards.GetComponent<MeshRenderer>().enabled
            && guards.GetComponent<MeshFilter>().sharedMesh != null, "renderable guards on animated torso");
    }

    private static void RunChecks(GameStateGame state)
    {
        TimeManager.getInstance().pause();
        if (Phase == "stats")
        {
            var window = new GuiStatsWindow();
            CheckStats(window, false);
            CheckResources(window);
            var bot = Characters.OfType<Bot>().First();
            var rod = Resource.create(ResourceTypeList.find("NuclearFuelRod"), bot.getPosition(), bot.getLocation());
            CheckResources(window, "NuclearFuelRod");
            rod.destroy();
            CheckResources(window);
            Call(Mod("ReinforcedRobots"), "Set", bot, true);
            CheckStats(window, true);
            Call(Mod("ReinforcedRobots"), "Set", bot, false);
            CheckStats(window, false);
            new ProductTech(TechList.find("TechReinforcedRobotics")).instantiate(Vector3.zero, 1);
            CheckStats(window, true);
            const string chipId = "ReinforcedSemiconductors";
            CheckResources(window, chipId);
            new ProductTech(TechList.find("TechOrbitalShipbuilding")).instantiate(Vector3.zero, 1);
            CheckResources(window, chipId, "RocketParts");
            new ProductTech(TechList.find("TechSolidPropellant")).instantiate(Vector3.zero, 1);
            CheckResources(window, chipId, "RocketParts", "SolidRocketFuel");
            new ProductTech(TechList.find("TechNuclearFission")).instantiate(Vector3.zero, 1);
            CheckResources(window, chipId, "RocketParts", "SolidRocketFuel", "Uranium", "NuclearFuelRod");
            foreach (var role in new Specialization[] { SpecializationList.find<Carrier>(),
                SpecializationList.find<Constructor>(), SpecializationList.find<Driller>() })
                Call(Mod("ReinforcedRobots"), "Set",
                    Character.create(role, bot.getPosition(), bot.getLocation()), true);
            CheckStats(window, true);
            ((GameGui)Field(state, "mGameGui")).setWindow(window);
            return;
        }
        if (Phase == "reload")
        {
            var expected = File.ReadAllLines(Path.Combine(Scratch, "expected.txt"));
            var bot = Characters.OfType<Bot>().Single(b => b.getId() == int.Parse(expected[0]));
            Check(Reinforced(bot), "reinforced identity survives fresh process");
            Near(IndicatorOf(bot, CharacterIndicator.Condition).getValue(), float.Parse(expected[1], System.Globalization.CultureInfo.InvariantCulture), "saved condition");
            Near(IndicatorOf(bot, CharacterIndicator.Integrity).getValue(), float.Parse(expected[2], System.Globalization.CultureInfo.InvariantCulture), "saved integrity");
            var savedWorkshop = Components.Single(c => c.getComponentType().GetType().Name == "ReinforcedBotWorkshop");
            Near(Progress(savedWorkshop).getValue(), .37f, "partial savedWorkshop production survives restart");
            Check(savedWorkshop.getResourceContainer().getResourceCount() == 4, "four assembly inputs survive restart");
            Check(TechManager.getInstance().isAcquired(TechList.find("TechReinforcedRobotics")), "patent survives restart");
            Check(Characters.OfType<Bot>().Count(Reinforced) == 3, "reload creates no extra reinforced robots");
            float before = IndicatorOf(bot, CharacterIndicator.Integrity).getValue();
            Call(bot, "decayIndicator", CharacterIndicator.Integrity, .1f);
            Near(IndicatorOf(bot, CharacterIndicator.Integrity).getValue(), before - .05f, "reload does not stack durability bonus");
            bot.createModel();
            var body = (GameObject)Field(bot, "mModel");
            Check(body.GetComponentsInChildren<Transform>().Count(t => t.name == "Tweaks reinforced armour") == 1, "armour rebuild remains singular");
            var centre = Characters[0].getPosition() + new Vector3(0, 0, -9f);
            var upgraded = Characters.OfType<Bot>().Where(Reinforced).ToArray();
            for (int i = 0; i < upgraded.Length; i++)
            {
                var position = centre + new Vector3((i - 1) * 2.4f, 0, 0);
                CheckArmour(upgraded[i]);
                upgraded[i].setPosition(position);
                upgraded[i].setRotation(Quaternion.identity);
                Call(upgraded[i], "setLocation", (Location)0);
                var original = Character.create(upgraded[i].getSpecialization(), position + new Vector3(0, 0, 2.4f), (Location)0);
                original.setRotation(Quaternion.identity);
                Check(!((GameObject)Field(original, "mModel")).GetComponentsInChildren<Transform>()
                    .Any(t => t.name == "Tweaks reinforced armour"), "ordinary model has no guards");
            }
            Selection.clear();
            var camera = CameraManager.getInstance().getTransform();
            camera.position = centre + new Vector3(0, 5f, 8f);
            camera.LookAt(centre + new Vector3(0, .5f, 1f));
            CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
            Info("ALL PASS reload");
            return;
        }
        if (Phase == "old")
        {
            Check(Characters.Count > 0, "copied existing save loads");
            Check(!Characters.OfType<Bot>().Any(Reinforced), "old bots do not gain free reinforcement");
            Check(!TechManager.getInstance().isAcquired(TechList.find("TechReinforcedRobotics")), "old save does not gain patent");
            Info("ALL PASS old");
            return;
        }

        var chip = ResourceTypeList.find("ReinforcedSemiconductors");
        var foundryType = ComponentTypeList.find("ReinforcementFoundry");
        var workshopType = ComponentTypeList.find("ReinforcedBotWorkshop");
        var patent = TechList.find("TechReinforcedRobotics");
        Check(chip != null && foundryType != null && workshopType != null && patent != null, "content registered");
        Check(chip.getTypeIndex() >= 0 && chip.getTypeIndex() < ResourceTypeList.getCount()
            && ResourceTypeList.get().Count(t => t.getTypeIndex() == chip.getTypeIndex()) == 1,
            "resource has unique valid index with other custom resources registered");
        Check(ManufactureLimits.getInstance().getResourceLimit(chip) != null, "reinforced chip manufacture limit");
        Check(!TechManager.getInstance().isAcquired(patent), "patent starts locked");
        Check(foundryType.getRequiredTech() == patent && workshopType.getRequiredTech() == patent, "both machines require patent");
        Check(!TechManager.getInstance().isBotSpecializationEnabled(SpecializationList.find<Constructor>()), "constructor still locked");
        Check(!TechManager.getInstance().isBotSpecializationEnabled(SpecializationList.find<Driller>()), "driller still locked");
        Check(patent.getValue() == 800, "800 coin base patent value");
        var origin = Characters[0].getPosition();
        var factory = Building(ModuleTypeList.find<ModuleTypeFactory>(), origin + new Vector3(18, 0, 0));
        var robotics = Building(ModuleTypeList.find<ModuleTypeRoboticsFacility>(), origin + new Vector3(35, 0, 0));
        var menu = (GuiMenuSystem)Field(state, "mMenuSystem");
        menu.setEditMenu(factory);
        Check(!menu.getCurrentMenu().getItems().Single(i => i.getParameter() == foundryType).isEnabled(), "foundry menu locked before patent");
        menu.setEditMenu(robotics);
        Check(!menu.getCurrentMenu().getItems().Single(i => i.getParameter() == workshopType).isEnabled(), "workshop menu locked before patent");
        // Exercise vanilla trader stock generation and actual patent delivery.
        var trader = (MerchantShip)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(MerchantShip));
        Set(trader, "mMerchantCategory", patent.getMerchantCategory());
        Set(trader, "mSize", LandingShip.Size.Large);
        bool offered = false;
        for (int i = 0; i < 100 && !offered; i++)
        {
            Set(trader, "mProducts", new ProductAmounts(null));
            Call(trader, "addTechProducts");
            offered = trader.getProductAmounts().getProductCount(new ProductTech(patent)) > 0;
        }
        Check(offered, "vanilla trader can offer reinforced patent");
        new ProductTech(patent).instantiate(Vector3.zero, 1);
        Check(TechManager.getInstance().isAcquired(patent), "traded patent unlocks machines");
        Check(!TechManager.getInstance().isBotSpecializationEnabled(SpecializationList.find<Constructor>()), "reinforced patent does not bypass constructor patent");
        new ProductTech(TechList.find<TechConstructorBot>()).instantiate(Vector3.zero, 1);
        new ProductTech(TechList.find<TechDrillerBot>()).instantiate(Vector3.zero, 1);

        menu.setEditMenu(factory);
        Check(menu.getCurrentMenu().getItems().Single(i => i.getParameter() == foundryType).isEnabled(), "factory edit menu unlocks foundry");
        menu.setEditMenu(robotics);
        Check(menu.getCurrentMenu().getItems().Single(i => i.getParameter() == workshopType).isEnabled(), "robotics edit menu unlocks reinforced workshop");
        var foundry = Place(factory, foundryType, Vector3.zero);
        var workshop = Place(robotics, workshopType, Vector3.zero);
        Check(foundry.isOperational() && workshop.isOperational(), "powered machines operational");
        Check(foundryType.getConstructionCosts().getAmount(ResourceTypeList.find<Metal>()) == 2
            && workshopType.getConstructionCosts().getAmount(ResourceTypeList.find<Semiconductors>()) == 2, "machine construction costs");
        Check(foundryType.getPowerGeneration() == -1000 && workshopType.getPowerGeneration() == -4000, "1 kW foundry and 4 kW workshop");
        Near(workshopType.getResourceProductionPeriod(), 630f, "assembly time 50 percent above vanilla 420");
        var engineer = Characters.First(c => c.getSpecialization() == SpecializationList.find<Engineer>());
        var work = Interaction.create<InteractionWork>(engineer, foundry);
        Fill(foundry);
        Check(foundry.canProduce(), "foundry accepts semiconductor and metal");
        var originalChipCount = Resource.getTotalAmounts().getAmount(chip);
        Progress(foundry).setValue(.99f);
        Call(foundry, "updateProduction", 10f);
        Check(Resource.getTotalAmounts().getAmount(chip) == originalChipCount + 1, "foundry produces exactly one reinforced semiconductor");
        Check(foundry.getResourceContainer().getCountOf(ResourceTypeList.find<Metal>()) == 0
            && foundry.getResourceContainer().getCountOf(ResourceTypeList.find<Semiconductors>()) == 0, "foundry consumes one of each input");
        work.destroy();
        Check(!foundry.canProduce(), "foundry stops without ingredients");

        work = Interaction.create<InteractionWork>(engineer, workshop);
        var produced = new List<Bot>();
        foreach (int index in new[] { 0, 1, 2 })
        {
            workshop.setProducedItemIndex(index);
            Fill(workshop);
            Check(workshop.canProduce(), "assembly accepts all four ingredients");
            Progress(workshop).setValue(.4f);
            workshop.setEnabled(false);
            Call(workshop, "updateProduction", 100f);
            Near(Progress(workshop).getValue(), .4f, "disabled workshop pauses");
            workshop.setEnabled(true);
            robotics.setPower(false);
            Call(workshop, "updateProduction", 100f);
            Near(Progress(workshop).getValue(), .4f, "power outage pauses");
            robotics.setPower(true);
            work.destroy();
            Call(workshop, "updateProduction", 100f);
            Near(Progress(workshop).getValue(), .4f, "unstaffed workshop pauses");
            work = Interaction.create<InteractionWork>(engineer, workshop);
            var before = new HashSet<Character>(Characters);
            Progress(workshop).setValue(.999f);
            Call(workshop, "updateProduction", 10f);
            var bot = Characters.Except(before).OfType<Bot>().Single();
            Check(Reinforced(bot), "assembled role " + index + " reinforced");
            Check(bot.getSpecialization() == workshopType.getProduction()[index].getBotType(), "vanilla role preserved " + index);
            Check(workshop.getResourceContainer().getResourceCount() == 0, "one of each assembly input consumed");
            Check(bot.getSubtitle().StartsWith("Reinforced "), "reinforced selection label");
            CheckArmour(bot);
            produced.Add(bot);
        }
        work.destroy();
        var reinforcedBot = produced[0];
        var standardWorkshop = Place(robotics, ComponentTypeList.find<BotWorkshop>(), Vector3.zero);
        var standardWorker = Interaction.create<InteractionWork>(engineer, standardWorkshop);
        Fill(standardWorkshop);
        var previous = new HashSet<Character>(Characters);
        Progress(standardWorkshop).setValue(.999f);
        Call(standardWorkshop, "updateProduction", 10f);
        var ordinary = Characters.Except(previous).OfType<Bot>().Single();
        Check(!Reinforced(ordinary), "ordinary workshop still produces ordinary bots");
        standardWorker.destroy();
        workshop.setProducedItemIndex(0);
        var limits = ManufactureLimits.getInstance();
        limits.getBotLimit(SpecializationList.find<Carrier>()).set(Character.getCountOfSpecialization(SpecializationList.find<Carrier>()));
        Check(!limits.isUnderLimit(workshop), "reinforced bots respect shared role manufacturing limit");
        limits.getBotLimit(SpecializationList.find<Carrier>()).set(int.MaxValue);
        float decayRate = (float)Field(ordinary, "mIntegrityDecayRate");
        Set(reinforcedBot, "mIntegrityDecayRate", decayRate);
        IndicatorOf(ordinary, CharacterIndicator.Integrity).setValue(1f);
        IndicatorOf(reinforcedBot, CharacterIndicator.Integrity).setValue(1f);
        ordinary.tick(100f);
        reinforcedBot.tick(100f);
        Near(1f - IndicatorOf(reinforcedBot, CharacterIndicator.Integrity).getValue(),
            (1f - IndicatorOf(ordinary, CharacterIndicator.Integrity).getValue()) * .5f, "actual tick halves permanent wear");
        foreach (var bot in new[] { ordinary, reinforcedBot })
            IndicatorOf(bot, CharacterIndicator.Condition).setValue(1f);
        Call(ordinary, "decayIndicator", CharacterIndicator.Condition, .2f);
        Call(reinforcedBot, "decayIndicator", CharacterIndicator.Condition, .2f);
        Near(IndicatorOf(ordinary, CharacterIndicator.Condition).getValue(), .8f, "ordinary condition loss unchanged");
        Near(IndicatorOf(reinforcedBot, CharacterIndicator.Condition).getValue(), .9f, "reinforced condition loss halved");
        var regularWork = Interaction.create<InteractionWork>(ordinary, foundry);
        var reinforcedWork = Interaction.create<InteractionWork>(reinforcedBot, foundry);
        IndicatorOf(ordinary, CharacterIndicator.Condition).setValue(1f);
        IndicatorOf(reinforcedBot, CharacterIndicator.Condition).setValue(1f);
        ordinary.update(48f);
        reinforcedBot.update(48f);
        Near(IndicatorOf(ordinary, CharacterIndicator.Condition).getValue(), .9f, "ordinary actual working condition wear");
        Near(IndicatorOf(reinforcedBot, CharacterIndicator.Condition).getValue(), .95f, "reinforced actual working condition wear");
        regularWork.destroy();
        reinforcedWork.destroy();
        IndicatorOf(reinforcedBot, CharacterIndicator.Condition).setValue(.01f);
        Check(reinforcedBot.needsRestoring(), "reinforced robot still needs repairs");
        reinforcedBot.restore(1f);
        Near(IndicatorOf(reinforcedBot, CharacterIndicator.Condition).getValue(), 1f, "vanilla engineer repair restores condition");
        IndicatorOf(reinforcedBot, CharacterIndicator.Condition).setValue(.64f);
        IndicatorOf(reinforcedBot, CharacterIndicator.Integrity).setValue(.73f);
        Fill(workshop);
        Progress(workshop).setValue(.37f);
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        File.WriteAllLines(Path.Combine(Scratch, "expected.txt"), new[] {
            reinforcedBot.getId().ToString(), .64f.ToString(invariant), .73f.ToString(invariant) });
        CameraManager.getInstance().focusOnPosition(reinforcedBot.getPosition(), 7f);
        Info("CHECKS COMPLETE new; preparing save and capture");
    }

    internal static IEnumerator Execute(GameStateGame state)
    {
        float deadline = Time.realtimeSinceStartup + 90f;
        while (CameraManager.getInstance().isCinematic() && Time.realtimeSinceStartup < deadline)
            yield return null;
        if (CameraManager.getInstance().isCinematic())
        {
            Info("FAIL landing timeout");
            Application.Quit();
            yield break;
        }
        if (Phase == "stats")
        {
            TimeManager.getInstance().pause();
            var gui = (GameGui)Field(state, "mGameGui");
            gui.setWindow(new GuiStatsWindow());
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "locked-" + DateTime.UtcNow.Ticks + ".png"));
            yield return new WaitForSecondsRealtime(2f);
            gui.setWindow(null);
        }
        // Catch exceptions explicitly so failed assertions cannot silently strand the game.
        try { RunChecks(state); }
        catch (Exception ex) { Info("FAIL " + ex); Application.Quit(); yield break; }
        yield return new WaitForEndOfFrame();
        if (Phase == "stats")
        {
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "stats-" + DateTime.UtcNow.Ticks + ".png"));
            yield return new WaitForSecondsRealtime(2f);
            Info("ALL PASS stats");
        }
        if (Phase == "new")
        {
            try { state.saveGame(Path.Combine(Scratch, "reinforced.sav")); }
            catch (Exception ex) { Info("FAIL SAVE " + ex); Application.Quit(); yield break; }
            yield return new WaitForSecondsRealtime(2f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "reinforced-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".png"));
            yield return new WaitForSecondsRealtime(2f);
            Info("ALL PASS new");
        }
        if (Phase == "reload")
        {
            yield return new WaitForSecondsRealtime(2f);
            yield return new WaitForEndOfFrame();
            var capture = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "comparison-" + capture + "-paused.png"));
            yield return new WaitForSecondsRealtime(2f);
            var camera = CameraManager.getInstance().getTransform();
            var close = new SimpleTransform(camera);
            var target = camera.position + camera.forward * 8.5f;
            camera.position = target + new Vector3(7f, 16f, -15f);
            camera.LookAt(target);
            CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "comparison-" + capture + "-distance.png"));
            yield return new WaitForSecondsRealtime(2f);
            CameraManager.getInstance().setCameraTransform(close);
            TimeManager.getInstance().setNormalSpeed();
            TimeManager.getInstance().unpause();
            yield return new WaitForSecondsRealtime(2f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "comparison-" + capture + "-running.png"));
            yield return new WaitForSecondsRealtime(3f);
            TimeManager.getInstance().pause();
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "comparison-" + capture + "-later.png"));
            Info("VISUAL CAPTURES " + capture + "; game remains open for 15 seconds before exit");
            yield return new WaitForSecondsRealtime(15f);
        }
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }
}

[HarmonyPatch(typeof(GameStateTitle), "update")]
internal static class StartChecks
{
    private static void Postfix()
    {
        if (ReinforcedChecks.Started) return;
        ReinforcedChecks.Started = true;
        if (ReinforcedChecks.Phase == "new" || ReinforcedChecks.Phase == "stats")
            GameManager.getInstance().setGameStateGameNew(711944, 0, false, null);
        else
            GameManager.getInstance().setGameStateGameLoad(Path.Combine(ReinforcedChecks.Scratch,
                ReinforcedChecks.Phase == "old" ? "old.sav" : "reinforced.sav"), 0, null);
    }
}
[HarmonyPatch(typeof(Input), "get_anyKey")]
internal static class ContinueLoading
{
    private static void Postfix(ref bool __result)
    {
        if (GameManager.getInstance().getGameState() is GameStateGame
            && ReinforcedChecks.Field(GameManager.getInstance(), "mState").ToString() == "Waiting")
            __result = true;
    }
}
[HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
internal static class BeginChecks
{
    private static void Postfix(GameStateGame __instance)
    {
        if (ReinforcedChecks.Running) return;
        ReinforcedChecks.Running = true;
        ReinforcedChecks.Info("COLONY READY");
        Object.FindObjectOfType<GameBehaviour>().StartCoroutine(ReinforcedChecks.Execute(__instance));
    }
}
[HarmonyPatch(typeof(Input), "GetKeyDown", new[] { typeof(KeyCode) })]
internal static class EscapeLandingDown
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (key == KeyCode.Escape && !ReinforcedChecks.EscDown
            && CameraManager.getInstance().getCinematic() is IntroCinemetic)
        {
            ReinforcedChecks.EscDown = true;
            __result = true;
        }
    }
}
[HarmonyPatch(typeof(Input), "GetKeyUp", new[] { typeof(KeyCode) })]
internal static class EscapeLandingUp
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (key == KeyCode.Escape && ReinforcedChecks.EscDown && !ReinforcedChecks.EscUp)
        {
            ReinforcedChecks.EscUp = true;
            __result = true;
        }
    }
}
