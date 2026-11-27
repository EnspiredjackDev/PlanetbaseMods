// Separately compiled diagnostic; never included in the playable plugin.
// NuclearRuntimeChecks.path points at protected scratch outside the player folder.
// phase.txt: new, reload, old, hauling, art, placement. Each phase needs a full process restart.
using BepInEx;
using HarmonyLib;
using Planetbase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using UnityEngine;
using Module = Planetbase.Module;
using Object = UnityEngine.Object;

[BepInPlugin("local.planetbase.nuclear-checks", "Nuclear Runtime Checks", "1.0.0")]
[BepInDependency("local.planetbase.tweaks")]
public sealed class NuclearRuntimeChecks : BaseUnityPlugin
{
    internal static string Scratch, Phase, RunId;
    internal static bool Enabled, Claimed, Running, Finished, SaveAllowed, EscDown, EscUp;
    private static BepInEx.Logging.ManualLogSource Log;
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    private static string SavePath { get { return Path.Combine(Scratch, "nuclear.sav"); } }
    private static readonly List<Module> Homes = new List<Module>();
    private static Module Reactor, Mine, Plant;
    private static ConstructionComponent Processor;
    private static Vector3 Origin;
    private static float DayLength { get { return EnvironmentManager.getInstance().getTime1Day(); } }
    private static List<Character> Characters { get { return (List<Character>)Field(typeof(Character), "mCharacters"); } }
    private static List<Resource> Resources { get { return (List<Resource>)Field(typeof(Resource), "mResources"); } }
    private static List<Module> Modules { get { return (List<Module>)Field(typeof(Module), "mModules"); } }
    private static ResourceType Uranium { get { return ResourceTypeList.find("Uranium"); } }
    private static ResourceType Rod { get { return ResourceTypeList.find("NuclearFuelRod"); } }
    private static object State { get { return Call(Mod("NuclearReactor"), "State", Reactor); } }
    private static double Fuel { get { return (double)Field(State, "FuelDays"); } set { Set(State, "FuelDays", value); } }
    private static ConstructionComponent Hatch { get { return (ConstructionComponent)Call(Mod("NuclearReactor"), "Hatch", Reactor); } }
    private static string ProcessStamp
    {
        get
        {
            var process = System.Diagnostics.Process.GetCurrentProcess();
            return process.Id + ":" + process.StartTime.ToUniversalTime().Ticks;
        }
    }

    private void Awake()
    {
        Log = Logger;
        var marker = Path.ChangeExtension(typeof(NuclearRuntimeChecks).Assembly.Location, ".path");
        if (!File.Exists(marker)) return;
        Scratch = Path.GetFullPath(File.ReadAllText(marker).Trim());
        var player = Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Planetbase"));
        if (!Directory.Exists(Scratch) || Scratch.StartsWith(player, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Use protected scratch outside player data.");
        Phase = File.ReadAllText(Path.Combine(Scratch, "phase.txt")).Trim();
        if (!new[] { "new", "reload", "old", "hauling", "art", "placement" }.Contains(Phase))
            throw new Exception("Unknown nuclear test phase.");
        if (Phase == "new" && File.Exists(SavePath))
            throw new Exception("Refusing to overwrite an existing fixture.");
        RunId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", Culture);
        new Harmony("local.planetbase.nuclear-checks").PatchAll(typeof(NuclearRuntimeChecks).Assembly);
        Enabled = true;
        Info("READY " + Phase);
    }
    private static Type Mod(string name) { return AccessTools.TypeByName("PlanetbaseTweaks." + name); }
    internal static object Field(object owner, string name)
    {
        return AccessTools.Field(owner as Type ?? owner.GetType(), name).GetValue(owner is Type ? null : owner);
    }
    private static void Set(object owner, string name, object value)
    {
        AccessTools.Field(owner as Type ?? owner.GetType(), name).SetValue(owner is Type ? null : owner, value);
    }
    private static object Call(object owner, string name, params object[] args)
    {
        return AccessTools.Method(owner as Type ?? owner.GetType(), name).Invoke(owner is Type ? null : owner, args);
    }
    internal new static void Info(string message)
    {
        Log.LogInfo(message);
        File.AppendAllText(Path.Combine(Scratch, "assertions-" + Phase + "-" + RunId + ".log"), message + "\n");
    }
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception("ASSERTION FAILED: " + message);
        Info("PASS " + message);
    }

    private static Indicator Progress(ConstructionComponent component) { return (Indicator)Field(component, "mProductionProgress"); }
    private static Indicator MineProgress { get { return (Indicator)Field(Mine, "mProductionProgressIndicator"); } }
    private static Indicator Condition { get { return (Indicator)Field(Reactor, "mConditionIndicator"); } }
    private static void Near(double actual, double expected, string message)
    {
        Check(Math.Abs(actual - expected) < .0001, message + ": " + actual + " expected " + expected);
    }
    private static void Advance(float seconds) { Call(Mod("NuclearReactor"), "Update", Reactor, seconds); }
    private static void Embed(ConstructionComponent component, ResourceType type)
    {
        component.embedResource(Resource.create(type, component.getPosition(), component.getLocation()));
    }
    private static Module Build(string name, int size)
    {
        var module = Module.create(Origin + new Vector3(30 + Homes.Count * 24, 0, 0),
            size, ModuleTypeList.find(name));
        module.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
        module.onUserPlaced();
        module.onBuilt();
        module.setPower(true);
        Homes.Add(module);
        return module;
    }
    private static void Cost(ResourceAmounts cost, int metal, int plastic, int chips, string name)
    {
        Check(cost.getAmount(ResourceTypeList.find<Metal>()) == metal
            && cost.getAmount(ResourceTypeList.find<Bioplastic>()) == plastic
            && cost.getAmount(ResourceTypeList.find<Semiconductors>()) == chips, name + " exact construction costs");
    }
    private static void Setup(GameStateGame game)
    {
        Check(EscDown && Characters.Count > 0, "Esc completes native landing and crew spawning");
        Call(Colony.getInstance(), "tick", 0f);
        Origin = Characters[0].getPosition();
        Build("ModuleTypeFactory", 1);
        Build("ModuleTypeRoboticsFacility", 1);
        Plant = Build("ModuleTypeProcessingPlant", 1);
        var menu = (GuiMenuSystem)Field(game, "mMenuSystem");
        var processorType = ComponentTypeList.find("FuelRodProcessor");
        var patent = TechList.find("TechNuclearFission");
        Check(patent.getValue() == 500 && !TechManager.getInstance().isAcquired(patent), "500-coin patent initially locked");
        Check(patent.getMerchantCategory() == TechList.find<TechConstructorBot>().getMerchantCategory(),
            "patent uses ordinary technology merchant category");
        menu.setEditMenu(Plant);
        Check(!menu.getCurrentMenu().getItems().Single(i => i.getParameter() == processorType).isEnabled(),
            "Processing Plant processor locked before patent");
        menu.setMainMenu();
        Call(menu, "onButtonBuildExterior", new object[] { null });
        foreach (var name in new[] { "ModuleTypeUraniumMine", "ModuleTypeNuclearPowerPlant" })
            Check(!menu.getCurrentMenu().getItems().Single(i => i.getParameter() == ModuleTypeList.find(name)).areRequirementsMet(),
                name + " exterior menu locked before patent");
        new ProductTech(patent).instantiate(Vector3.zero, 1);
        foreach (var name in new[] { "ModuleTypeUraniumMine", "ModuleTypeNuclearPowerPlant" })
            Check(menu.getCurrentMenu().getItems().Single(i => i.getParameter() == ModuleTypeList.find(name)).areRequirementsMet(),
                name + " exterior menu unlocked by native patent delivery");
        menu.setEditMenu(Plant);
        Check(menu.getCurrentMenu().getItems().Single(i => i.getParameter() == processorType).isEnabled(),
            "Processing Plant processor unlocked");
        Processor = ConstructionComponent.create(Plant, processorType);
        bool placed = false;
        for (int z = -5; z <= 5 && !placed; z++)
            for (int x = -5; x <= 5 && !placed; x++)
            {
                Processor.setPosition(Plant.getPosition() + new Vector3(x * .65f, .1f, z * .65f));
                placed = Plant.canPlaceComponent(Processor);
            }
        Check(placed, "native Processing Plant layout accepts rod processor");
        Plant.addComponent(Processor);
        Processor.onUserPlaced(); Processor.onBuilt();
        Mine = Build("ModuleTypeUraniumMine", 1);
        Reactor = Build("ModuleTypeNuclearPowerPlant", 1);
        Advance(0);
        Check(Hatch != null && Hatch.isBuilt(), "reactor creates integral hatch");
        Check(Hatch.getLocation() == Location.Exterior, "fuel hatch exterior logistics location");
        Check(Hatch.getComponentType().isTransformer(), "hatch participates in native transformer hauling");
        bool hatchButton;
        Check(!Hatch.isDeleteable(out hatchButton), "integral hatch cannot be recycled independently");
        Check(Reactor.getMaxPowerGeneration() == 100000 && Reactor.getMaxWaterGeneration() == -10000,
            "actual reactor rated output/cooling 100 kW and 10 water");
        Check(Mine.getMaxPowerGeneration() == -6000 && processorType.getPowerGeneration() == -4000,
            "mine/processor actual draws 6/4 kW");
        Cost(Mine.calculateCost(), 16, 6, 6, "Mine");
        Cost(Reactor.calculateCost(), 40, 20, 16, "Reactor");
        Cost(processorType.getConstructionCosts(), 6, 4, 4, "Processor");
        Check(Reactor.getRepairResource() == ResourceTypeList.find<Spares>(), "native spare repair resource");
        var all = ((IEnumerable)Field(ResourceTypeList.getInstance(), "mTypeList")).Cast<ResourceType>().ToArray();
        Check(all.Select(t => t.getTypeIndex()).Distinct().Count() == all.Length,
            "new resources have unique native resource indices");
    }
    private static void Mining()
    {
        var worker = Characters.First(c => c.getSpecialization() is Worker);
        var driller = Character.create(SpecializationList.find<Driller>(), Mine.getPosition() + Vector3.forward * 5, Location.Exterior);
        var carrier = Character.create(SpecializationList.find<Carrier>(), Mine.getPosition() + Vector3.forward * 6, Location.Exterior);
        Check(!(bool)Call(Mod("UraniumMining"), "Allowed", worker)
            && !(bool)Call(Mod("UraniumMining"), "Allowed", carrier)
            && (bool)Call(Mod("UraniumMining"), "Allowed", driller), "only Driller bots allowed, not human miners/carriers");
        Check(Module.findMine(worker, false, 3) == null, "native mine search excludes uranium for human");
        Check(Module.findMine(driller, false, 3) == Mine, "native mine search selects uranium for Driller");
        var ordinary = Build("ModuleTypeMine", 1);
        Check(Module.findMine(worker, false, 3) == ordinary, "native search still finds ordinary mine for humans");
        MineProgress.setValue(.2f);
        var humanWork = Interaction.create<InteractionWork>(worker, Mine);
        Check(humanWork.update(0), "invalid/restored human mining interaction terminates");
        Call(Mine, "updateMining", 600f);
        Near(MineProgress.getValue(), .2, "human interaction cannot produce uranium");
        humanWork.destroy();
        var work = Interaction.create<InteractionWork>(driller, Mine);
        Mine.setEnabled(false); Call(Mine, "updateMining", 600f);
        Near(MineProgress.getValue(), .2, "disabled uranium mine pauses");
        Mine.setEnabled(true); Mine.setPower(false); Call(Mine, "updateMining", 600f);
        Near(MineProgress.getValue(), .2, "unpowered uranium mine pauses");
        Mine.setPower(true);
        int uranium = Resources.Count(r => r.getResourceType() == Uranium);
        int ore = Resources.Count(r => r.getResourceType() is Ore);
        Call(Mine, "updateMining", 1f);
        Check(MineProgress.getValue() > .2f, "Driller interaction advances uranium mining");
        Call(Mine, "updateMining", 600f);
        Check(Resources.Count(r => r.getResourceType() == Uranium) == uranium + 1
            && Resources.Count(r => r.getResourceType() is Ore) == ore, "uranium mine produces exactly uranium, never ordinary ore");
        work.destroy();
        MineProgress.setValue(.37f);
    }
    private static void Production()
    {
        var engineer = Characters.First(c => c.getSpecialization() is Engineer);
        var type = Processor.getComponentType();
        Check(type.getOperatorSpecialization() is Engineer, "processor requires engineer");
        Near(type.getResourceProductionPeriod(), 360, "processor work period 360 seconds");
        Check(type.getResourceConsumption().Count == 2 && type.getResourceConsumption().Contains(Uranium)
            && type.getResourceConsumption().Contains(ResourceTypeList.find<Metal>()), "exact uranium + metal recipe");
        ManufactureLimits.getInstance().getResourceLimit(Rod).set(Int32.MaxValue);
        Embed(Processor, Uranium);
        Check(!Processor.canProduce(), "uranium alone cannot fabricate rod");
        Embed(Processor, ResourceTypeList.find<Metal>());
        Progress(Processor).setValue(.2f);
        Call(Processor, "updateProduction", 20f);
        Near(Progress(Processor).getValue(), .2, "unstaffed processor pauses");
        var work = Interaction.create<InteractionWork>(engineer, Processor);
        Processor.setEnabled(false); Call(Processor, "updateProduction", 20f);
        Near(Progress(Processor).getValue(), .2, "disabled processor pauses");
        Processor.setEnabled(true); Plant.setPower(false); Call(Processor, "updateProduction", 20f);
        Near(Progress(Processor).getValue(), .2, "unpowered processor pauses");
        Plant.setPower(true);
        int rods = Resources.Count(r => r.getResourceType() == Rod);
        for (int i = 0; i < 4000 && Resources.Count(r => r.getResourceType() == Rod) == rods; i++)
            Call(Processor, "updateProduction", 1f);
        Check(Resources.Count(r => r.getResourceType() == Rod) == rods + 1, "native work creates exactly one fuel rod");
        Check(Processor.getResourceContainer().getCountOf(Uranium) == 0
            && Processor.getResourceContainer().getCountOf(ResourceTypeList.find<Metal>()) == 0, "one of each input consumed");
        work.destroy();
        var rod = Processor.extractResource(Rod);
        if (rod != null) { rod.setPosition(Plant.getPosition() + Vector3.forward * 5); rod.drop(Resource.State.Idle); }
        Embed(Processor, Uranium); Embed(Processor, ResourceTypeList.find<Metal>());
        Progress(Processor).setValue(.43f);
    }
    private static void ReactorChecks()
    {
        Check(Fuel == 0 && Reactor.getPowerGeneration() == 0 && Reactor.getWaterGeneration() == 0, "empty reactor grants no power or water demand");
        Reactor.setPower(false);
        Check(Hatch.isOperational(), "refuelling available during electrical blackout");
        Embed(Hatch, Rod);
        Advance(0);
        Check(Fuel == 0 && Hatch.getResourceContainer().getCountOf(Rod) == 1, "paused reactor does not consume reserve");
        Reactor.setHasWater(true);
        Advance(DayLength * .25f);
        Near(Fuel, 2.75, "one physical rod provides three days minus elapsed burn");
        Check(Hatch.getResourceContainer().getCountOf(Rod) == 0, "active rod removed once");
        Check(Reactor.getPowerGeneration() == 100000 && Reactor.getWaterGeneration() == -10000, "fueled reactor delivers power and cooling demand");
        Reactor.setEnabled(false); Advance(DayLength);
        Near(Fuel, 2.75, "disabled reactor preserves active fuel");
        Check(Reactor.getPowerGeneration() == 0 && Reactor.getWaterGeneration() == 0, "disabled reactor stops power and cooling");
        Reactor.setEnabled(true); Reactor.setHasWater(false); Advance(DayLength);
        Near(Fuel, 2.75, "cooling failure stops fuel burn");
        Check(Reactor.getPowerGeneration() == 0 && Reactor.getWaterGeneration() == -10000, "cooling outage shutdown retains demand for recovery");
        Reactor.setHasWater(true); Condition.setValue(.3f);
        Check(Reactor.getPowerGeneration() == 50000, "native low condition halves reactor output");
        Advance(DayLength * .5f); Near(Fuel, 2.5, "half-power reactor burns half fuel");
        Condition.setValue(.01f); Advance(DayLength);
        Check(Reactor.getPowerGeneration() == 0 && Reactor.getWaterGeneration() == 0, "critical condition shuts down plant");
        Near(Fuel, 2.5, "broken reactor preserves fuel");
        Reactor.repair(1);
        Check(Condition.getValue() > .9f && Reactor.getPowerGeneration() == 100000, "native repair restores full output");
        float before = Condition.getValue();
        Set(Reactor, "mTimeBuilt", 2401d); // vanilla's initial maintenance grace period
        Reactor.updatePowerGeneration();
        Reactor.tick(30);
        Check(Condition.getValue() < before, "native reactor tick wears condition");
        Condition.setValue(1);
        Reactor.setHasWater(true);
        Fuel = .1; Advance(DayLength);
        Check(Fuel == 0 && Reactor.getPowerGeneration() == 0, "fuel exhaustion stops output without negative balance");
        for (int i = 0; i < 4; i++) Advance(DayLength);
        Check(Fuel == 0, "empty hold never grants another rod");
        Embed(Hatch, Rod); Advance(DayLength * .25f);
        Embed(Hatch, Rod);
        Near(Fuel, 2.75, "refuel ready for persistence");
        Check(Hatch.getResourceContainer().getCountOf(Rod) == 1, "one intact reserve stored separately");
        Reactor.setEnabled(false);
    }
    private static void SaveSnapshot()
    {
        var doc = new XmlDocument(); var node = doc.CreateElement("expected"); doc.AppendChild(node);
        node.SetAttribute("process", ProcessStamp);
        node.SetAttribute("reactor", Reactor.getId().ToString());
        node.SetAttribute("hatch", Hatch.getId().ToString());
        node.SetAttribute("mine", Mine.getId().ToString());
        node.SetAttribute("processor", Processor.getId().ToString());
        node.SetAttribute("fuel", Fuel.ToString("R", Culture));
        node.SetAttribute("condition", Condition.getValue().ToString("R", Culture));
        node.SetAttribute("rods", Resources.Count(r => r.getResourceType() == Rod).ToString());
        doc.Save(Path.Combine(Scratch, "expected.xml"));
    }
    private static void Reload()
    {
        var doc = new XmlDocument(); doc.Load(Path.Combine(Scratch, "expected.xml")); var n = doc.DocumentElement;
        Check(ProcessStamp != n.GetAttribute("process"), "full process restart confirmed");
        Reactor = Modules.Single(m => m.getId().ToString() == n.GetAttribute("reactor"));
        Mine = Modules.Single(m => m.getId().ToString() == n.GetAttribute("mine"));
        Processor = ((List<ConstructionComponent>)Field(typeof(ConstructionComponent), "mComponents"))
            .Single(c => c.getId().ToString() == n.GetAttribute("processor"));
        Plant = Processor.getParentConstruction() as Module;
        Check(TechManager.getInstance().isAcquired(TechList.find("TechNuclearFission")), "patent restored");
        Near(Fuel, double.Parse(n.GetAttribute("fuel"), Culture), "active fuel restored exactly");
        Near(Condition.getValue(), double.Parse(n.GetAttribute("condition"), Culture), "reactor condition restored");
        Near(MineProgress.getValue(), .37, "uranium progress restored");
        Near(Progress(Processor).getValue(), .43, "rod fabrication progress restored");
        Check(Hatch.getId().ToString() == n.GetAttribute("hatch") && Reactor.getComponents().Count == 1,
            "same native hatch ID restored without duplicates");
        Check(Hatch.getResourceContainer().getCountOf(Rod) == 1, "reserve rod restored");
        Check(Processor.getResourceContainer().getCountOf(Uranium) == 1
            && Processor.getResourceContainer().getCountOf(ResourceTypeList.find<Metal>()) == 1, "processor ingredients restored");
        Check(Resources.Count(r => r.getResourceType() == Rod).ToString() == n.GetAttribute("rods"), "load creates no duplicate rods");
        for (int i = 0; i < 20; i++) Advance(0);
        Near(Fuel, 2.75, "paused updates cannot refill saved active fuel");
        Reactor.setEnabled(true); Reactor.setHasWater(true); Advance(DayLength);
        Near(Fuel, 1.75, "saved fuel continues normally after reload");
        Check(Hatch.getResourceContainer().getCountOf(Rod) == 1, "partial burn does not consume reserve");
        GridChecks();
    }
    private static void GridChecks()
    {
        var sources = new List<Module>();
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 120 * Mathf.Deg2Rad;
            var water = Module.create(Reactor.getPosition() + new Vector3(Mathf.Cos(angle) * 13, 0,
                Mathf.Sin(angle) * 13), 1, ModuleTypeList.find<ModuleTypeWaterExtractor>());
            water.onUserPlaced(); water.onBuilt(); sources.Add(water);
            var link = Connection.create(Reactor, water); link.onUserPlaced(); link.onBuilt();
        }
        Construction.calculateGrid();
        var grid = Reactor.getGrid();
        Check(grid != null && sources.All(s => s.getGrid() == grid), "real connections join reactor and cooling sources");
        Action balance = delegate {
            foreach (var source in sources) { source.updatePowerGeneration(); source.updateWaterGeneration(); }
            Reactor.updateWaterGeneration(); Reactor.updatePowerGeneration();
            AccessTools.Method(typeof(Planetbase.Grid), "calculateBalance", Type.EmptyTypes).Invoke(grid, null);
        };
        balance(); balance();
        Check(Reactor.hasWater() && Reactor.getPowerGeneration() == 100000, "native grid allocates cooling and enables reactor");
        foreach (var source in sources) source.setEnabled(false);
        balance(); balance();
        Check(!Reactor.hasWater() && Reactor.getPowerGeneration() == 0, "actual grid water shortage shuts reactor down");
        double before = Fuel;
        for (int i = 0; i < 10; i++) { Advance(10); balance(); }
        Near(Fuel, before, "grid cooling outage preserves fuel without oscillation");
        foreach (var source in sources) source.setEnabled(true);
        balance(); balance();
        Check(Reactor.hasWater() && Reactor.getPowerGeneration() == 100000, "native cooling supply restoration restarts reactor");
        for (int i = 0; i < 3; i++) Reactor.calculateRecycleAmounts();
        Cost(Reactor.calculateCost(), 40, 20, 16, "Reactor after repeated recycle previews");
        Check(Reactor.calculateRecycleAmounts().getAmount(Rod) == 1, "recycling refunds intact reserve, not partly burned rod");
        var load = AccessTools.Method(Mod("ReactorLoad"), "Postfix");
        foreach (string text in new[] { "", "NaN", "Infinity", "-1", "3.1", "abc" })
        {
            var xml = new XmlDocument(); xml.LoadXml("<module/>");
            if (text.Length > 0)
            {
                var child = xml.CreateElement("tweaks-nuclear-reactor");
                child.SetAttribute("fuel-days", text); xml.DocumentElement.AppendChild(child);
            }
            load.Invoke(null, new object[] { Reactor, xml.DocumentElement });
            Check(Fuel == 0, "missing/invalid reactor fuel cannot grant energy: " + text);
        }
        Fuel = before;
    }
    private static IEnumerator Capture(string name, Vector3 target, float distance)
    {
        var camera = CameraManager.getInstance().getTransform();
        camera.position = target + new Vector3(distance * .65f, distance * .7f, distance);
        camera.LookAt(target + Vector3.up);
        CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
        for (int i = 0; i < 20; i++) yield return null;
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, name + "-" + RunId + ".png"));
        for (int i = 0; i < 8; i++) yield return null;
    }
    private static IEnumerator Art(GameStateGame game)
    {
        ((GameGui)Field(game, "mGameGui")).setWindow(null);
        Selection.clear();
        // Fresh art-only layout on clear ground; never saved in the art phase.
        if (Phase == "art")
        {
            foreach (var module in new[] { Reactor, Mine, Plant })
            {
                var old = module.getPosition();
                var site = FlatSite(14, 20);
                var components = module.getComponents().ToArray();
                var positions = components.Select(c => c.getPosition()).ToArray();
                module.setPosition(site);
                for (int i = 0; i < components.Length; i++)
                    components[i].setPosition(positions[i] + site - old);
            }
            Reactor.setEnabled(true); Reactor.setPower(true); Reactor.setHasWater(true);
            Advance(0); // refresh native displayed generation after controlled cooling
        }
        foreach (var module in new[] { Reactor, Mine, Plant })
            Call(module, "updateTargetColor", 10f);
        Selection.select(Reactor);
        Set(game, "mInfoPanel", new GuiInfoPanel(Reactor));
        ((GuiMenuSystem)Field(game, "mMenuSystem")).setActionMenu();
        yield return Capture("reactor-close", Reactor.getPosition() + Vector3.up * 3, 13);
        yield return Capture("reactor-play", Reactor.getPosition(), 24);
        Selection.select(Mine);
        Set(game, "mInfoPanel", new GuiInfoPanel(Mine));
        yield return Capture("uranium-mine", Mine.getPosition(), 12);
        Selection.select(Plant);
        Set(game, "mInfoPanel", new GuiInfoPanel(Plant));
        ((GuiMenuSystem)Field(game, "mMenuSystem")).setEditMenu(Plant);
        Plant.setRenderTop(false); Call(Plant, "updateTopRender", 1f, true);
        yield return Capture("processor", Plant.getPosition(), 8);
        Selection.select(Processor);
        Set(game, "mInfoPanel", new GuiInfoPanel(Processor));
        yield return Capture("processor-close", Processor.getPosition(), 4);
        var icons = new[] { ModuleTypeList.find<ModuleTypeMine>().getIcon(), Mine.getIcon(),
            ComponentTypeList.find<MetalProcessor>().getIcon(), Processor.getIcon(),
            ResourceTypeList.find<Ore>().getIcon(), Uranium.getIcon(),
            ResourceTypeList.find<Spares>().getIcon(), Rod.getIcon(),
            Reactor.getIcon(), TechList.find("TechNuclearFission").getIcon() };
        IconPanel.Icons = icons;
        IconPanel.Visible = true;
        yield return Capture("icons", Plant.getPosition(), 12);
        IconPanel.Visible = false;
        Selection.clear();
        Set(game, "mInfoPanel", null);
        var siteForCrates = FlatSite(5, 10);
        var models = new List<GameObject>();
        var crateTypes = new[] { ResourceTypeList.find<Ore>(), Uranium, ResourceTypeList.find<Spares>(), Rod };
        for (int i = 0; i < crateTypes.Length; i++)
        {
            var model = crateTypes[i].createModel();
            model.transform.position = siteForCrates + Vector3.right * ((i - 1.5f) * 1.5f);
            model.transform.rotation = Quaternion.Euler(0, 180, 0);
            models.Add(model);
        }
        yield return Capture("native-nuclear-crates", siteForCrates, 4);
        foreach (var model in models) Object.Destroy(model);
    }
    private static IEnumerator Execute(GameStateGame game)
    {
        float deadline = Time.realtimeSinceStartup + 90;
        while (CameraManager.getInstance().isCinematic() && Time.realtimeSinceStartup < deadline) yield return null;
        Check(!CameraManager.getInstance().isCinematic(), "landing/loading completed");
        TimeManager.getInstance().pause();
        if (Phase == "new")
        {
            Setup(game); Mining(); Production(); ReactorChecks();
            yield return Art(game);
            yield return new WaitForEndOfFrame();
            SaveAllowed = true;
            try { game.saveGame(SavePath); } finally { SaveAllowed = false; }
            SaveSnapshot();
            Check(File.Exists(SavePath), "full nuclear colony fixture saved");
        }
        else if (Phase == "reload") { Reload(); yield return Art(game); }
        else if (Phase == "placement") { Reload(); MinePlacement(); }
        else if (Phase == "art")
        {
            Reactor = Modules.Single(m => m.getModuleType().GetType().Name == "ModuleTypeNuclearPowerPlant");
            Mine = Modules.Single(m => m.getModuleType().GetType().Name == "ModuleTypeUraniumMine");
            Plant = Modules.Single(m => m.getModuleType() is ModuleTypeProcessingPlant);
            Processor = Plant.getComponents().Single(c => c.getComponentType().GetType().Name == "FuelRodProcessor");
            yield return Art(game);
        }
        else if (Phase == "old")
        {
            Check(!TechManager.getInstance().isAcquired(TechList.find("TechNuclearFission")), "old save grants no free patent");
            Check(!Modules.Any(m => m.getModuleType().GetType().Name.StartsWith("ModuleTypeNuclear")), "old save grants no free reactor");
        }
        else if (Phase == "hauling")
        {
            Setup(game);
            yield return Hauling();
        }
        Complete("ALL PASS " + Phase);
    }
    private static IEnumerator Hauling()
    {
        foreach (var home in Homes) home.setEnabled(false);
        var site = FlatSite(24, 30);
        var airlock = Module.create(site + Vector3.left * 24, 0, ModuleTypeList.find<ModuleTypeAirlock>());
        airlock.onUserPlaced(); airlock.onBuilt();
        var support = Module.create(site + Vector3.right * 23, 1, ModuleTypeList.find<ModuleTypeSolarPanel>());
        support.onUserPlaced(); support.onBuilt();
        var neighbour = Module.create(support.getPosition() + Vector3.forward * 20, 1,
            ModuleTypeList.find<ModuleTypeWaterExtractor>());
        neighbour.onUserPlaced(); neighbour.onBuilt();
        var supportLink = Connection.create(support, neighbour);
        supportLink.onUserPlaced(); supportLink.onBuilt();
        Physics.SyncTransforms();
        Reactor = Module.create(site, 1, ModuleTypeList.find("ModuleTypeNuclearPowerPlant"));
        Check(Reactor.canPlaceModule(site, Vector3.up, Module.ValidSizes[1]), "reactor accepts native flat-ground placement");
        Reactor.onUserPlaced(); Reactor.onBuilt(); Advance(0);
        Reactor.setPower(false); Reactor.setHasWater(false);
        Call(NavigationGraph.getExterior(), "updateCache");
        Call(NavigationGraph.getExterior(), "updateCache");
        Physics.SyncTransforms();
        Vector3 pickup = Hatch.getPosition() + Vector3.forward * 8;
        pickup.y = TerrainGenerator.getInstance().getFloorHeight();
        Check(NavigationGraph.getExteriorColorIndex(pickup) >= 0, "fuel pickup is on exterior navigation graph");
        var rod = Resource.create(Rod, pickup, Location.Exterior); rod.drop(Resource.State.Idle);
        var carrier = Character.create(SpecializationList.find<Carrier>(), pickup + Vector3.right * 1.5f, Location.Exterior);
        bool loaded = false, travelled = false;
        Vector3 start = carrier.getPosition();
        TimeManager.getInstance().setNormalSpeed(); TimeManager.getInstance().increaseSpeed();
        TimeManager.getInstance().increaseSpeed(); TimeManager.getInstance().unpause();
        float deadline = Time.realtimeSinceStartup + 55;
        while (Fuel <= 0 && Time.realtimeSinceStartup < deadline)
        {
            if (carrier.getLoadedResource() == rod) loaded = true;
            if (loaded && Vector3.Distance(carrier.getPosition(), start) > 4) travelled = true;
            yield return null;
        }
        TimeManager.getInstance().pause();
        Info("HAUL carrier=" + carrier.getState() + " pos=" + carrier.getPosition() + " hatch=" + Hatch.getPosition()
            + " target=" + (carrier.getTarget() == null ? "none" : Convert.ToString(carrier.getTarget().getSelectable()))
            + " loaded=" + loaded + " moved=" + travelled + " fuel=" + Fuel);
        Check(loaded && travelled && rod.isDestroyed() && Fuel > 0,
            "native AI picks up, carries and delivers fuel to blackout reactor; arrival consumed once");
        Near(Fuel, 3, "no cooling means delivered active rod is preserved");
        // Native maintenance must consume a real spare through the repair interaction.
        support.setEnabled(false); neighbour.setEnabled(false);
        var reactorLink = Connection.create(Reactor, support);
        reactorLink.onUserPlaced(); reactorLink.onBuilt();
        Check(Reactor.anyBuiltLinks(), "reactor connected for native maintenance dispatch");
        Call(NavigationGraph.getExterior(), "updateCache");
        Call(NavigationGraph.getExterior(), "updateCache");
        Condition.setValue(.2f);
        var spare = Resource.create(ResourceTypeList.find<Spares>(), pickup + Vector3.left * 2, Location.Exterior);
        spare.drop(Resource.State.Idle);
        var constructor = Character.create(SpecializationList.find<Constructor>(), pickup + Vector3.right * 3, Location.Exterior);
        bool spareLoaded = false;
        TimeManager.getInstance().unpause();
        deadline = Time.realtimeSinceStartup + 55;
        while ((!spare.isDestroyed() || Condition.getValue() < .99f) && Time.realtimeSinceStartup < deadline)
        {
            if (constructor.getLoadedResource() == spare) spareLoaded = true;
            yield return null;
        }
        TimeManager.getInstance().pause();
        Info("REPAIR constructor=" + constructor.getState() + " spareLoaded=" + spareLoaded + " condition=" + Condition.getValue());
        Check(spareLoaded && spare.isDestroyed() && Condition.getValue() >= .9f,
            "native Constructor bot hauls and consumes a spare to repair reactor");
        MinePlacement();
    }
    private static void MinePlacement()
    {
        var supports = Modules.Where(m => !m.isDestroyed() && m.isBuilt() && m.anyBuiltLinks()).ToArray();
        var mine = Module.create(Vector3.zero, 1, ModuleTypeList.find("ModuleTypeUraniumMine"));
        float floor = TerrainGenerator.getInstance().getFloorHeight();
        Vector3 selected = Vector3.zero;
        bool valid = false;
        foreach (var support in supports)
        {
            for (int z = -36; z <= 36 && !valid; z++)
                for (int x = -36; x <= 36 && !valid; x++)
                {
                    Vector3 point, normal;
                    var sample = support.getPosition() + new Vector3(x, 0, z);
                    if (!PhysicsUtil.findFloor(sample, out point, out normal, 0x100)
                        || point.y < floor + 1 || point.y > floor + 3) continue;
                    valid = mine.canPlaceModule(point, normal, Module.ValidSizes[1]);
                    if (valid) selected = point;
                }
            if (valid) break;
        }
        Check(valid, "uranium mine accepts actual native mountain placement beside a linked colony");
        selected.y = floor; mine.setPosition(selected);
        mine.onUserPlaced(); mine.onBuilt();
        Check(!mine.canPlaceModule(selected, Vector3.up, Module.ValidSizes[1]), "uranium mine rejects flat ground");
        var neighbour = supports.First(m => Connection.canLink(mine, m));
        var link = Connection.create(mine, neighbour); link.onUserPlaced(); link.onBuilt();
        Check(mine.anyBuiltLinks() && mine.getLocation() == Location.Exterior, "mountain mine builds with normal exterior connection/navigation");
    }
    private static Vector3 FlatSite(float footprint, float clearance)
    {
        Call(NavigationGraph.getExterior(), "updateCache");
        Call(NavigationGraph.getExterior(), "updateCache");
        Physics.SyncTransforms();
        Vector3 centre = TerrainGenerator.getInstance().getCenter();
        float floor = TerrainGenerator.getInstance().getFloorHeight();
        for (int ring = 35; ring <= 220; ring += 10)
            for (int angle = 0; angle < 360; angle += 10)
            {
                float radians = angle * Mathf.Deg2Rad;
                var site = centre + new Vector3(Mathf.Cos(radians) * ring, 0, Mathf.Sin(radians) * ring);
                site.y = floor;
                if (Modules.Any(m => !m.isDestroyed() && Vector3.Distance(m.getPosition(), site) < m.getRadius() + clearance))
                    continue;
                if (NavigationGraph.getExteriorColorIndex(site) < 0) continue;
                bool flat = true;
                foreach (var offset in new[] { Vector3.zero, Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    Vector3 ground, normal;
                    if (!PhysicsUtil.findFloor(site + offset * footprint, out ground, out normal, 0x100)
                        || Math.Abs(ground.y - floor) > .15 || normal.y < .98f) { flat = false; break; }
                }
                if (flat) return site;
            }
        throw new Exception("No clear flat fixture site");
    }
    private static void Complete(string result)
    {
        if (Finished) return;
        Finished = true;
        Info(result);
        File.WriteAllText(Path.Combine(Scratch, "result-" + Phase + "-" + RunId + ".txt"), result);
        if (Claimed) Application.Quit();
    }
    internal static IEnumerator Guarded(GameStateGame game)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(Execute(game));
        while (stack.Count > 0 && !Finished)
        {
            object next = null;
            bool moved = false;
            Exception error = null;
            try { moved = stack.Peek().MoveNext(); if (moved) next = stack.Peek().Current; }
            catch (Exception ex) { error = ex; }
            if (error != null) { Complete("FAIL " + error); yield break; }
            if (!moved) { stack.Pop(); continue; }
            var nested = next as IEnumerator;
            if (nested != null) stack.Push(nested);
            else yield return next;
        }
    }
    internal static void StartAtTitle()
    {
        if (!Enabled || Claimed || Finished) return;
        Claimed = true;
        Info("CLAIMED test session at title");
        if ((Phase == "new" || Phase == "hauling")) GameManager.getInstance().setGameStateGameNew(711944, 0, false, null);
        else GameManager.getInstance().setGameStateGameLoad(
            Phase == "old" ? Path.Combine(Scratch, "old.sav") : SavePath, 0, null);
    }
}

[HarmonyPatch(typeof(GameStateTitle), "update")]
internal static class NuclearChecksTitle
{
    private static void Postfix() { NuclearRuntimeChecks.StartAtTitle(); }
}
[HarmonyPatch(typeof(Input), "get_anyKey")]
internal static class NuclearChecksLoading
{
    private static void Postfix(ref bool __result)
    {
        if (NuclearRuntimeChecks.Claimed && !NuclearRuntimeChecks.Finished
            && GameManager.getInstance().getGameState() is GameStateGame
            && NuclearRuntimeChecks.Field(GameManager.getInstance(), "mState").ToString() == "Waiting")
            __result = true;
    }
}
[HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
internal static class NuclearChecksBegin
{
    private static void Prefix()
    {
        if (NuclearRuntimeChecks.Claimed && NuclearRuntimeChecks.Phase != "new" && NuclearRuntimeChecks.Phase != "hauling")
            TimeManager.getInstance().pause();
    }
    private static void Postfix(GameStateGame __instance)
    {
        if (!NuclearRuntimeChecks.Claimed || NuclearRuntimeChecks.Running || NuclearRuntimeChecks.Finished) return;
        NuclearRuntimeChecks.Running = true;
        Object.FindObjectOfType<GameBehaviour>().StartCoroutine(NuclearRuntimeChecks.Guarded(__instance));
    }
}
[HarmonyPatch(typeof(Input), "GetKeyDown", new[] { typeof(KeyCode) })]
internal static class NuclearChecksEscDown
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (NuclearRuntimeChecks.Claimed && !NuclearRuntimeChecks.Finished && !NuclearRuntimeChecks.EscDown
            && key == KeyCode.Escape && CameraManager.getInstance().getCinematic() is IntroCinemetic)
        { NuclearRuntimeChecks.EscDown = true; __result = true; }
    }
}
[HarmonyPatch(typeof(Input), "GetKeyUp", new[] { typeof(KeyCode) })]
internal static class NuclearChecksEscUp
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (NuclearRuntimeChecks.Claimed && !NuclearRuntimeChecks.Finished && NuclearRuntimeChecks.EscDown
            && !NuclearRuntimeChecks.EscUp && key == KeyCode.Escape)
        { NuclearRuntimeChecks.EscUp = true; __result = true; }
    }
}
[HarmonyPatch(typeof(GameStateGame), "updateAutoSave")]
internal static class NuclearChecksNoAutosave
{
    private static bool Prefix() { return !NuclearRuntimeChecks.Claimed; }
}
[HarmonyPatch(typeof(GameStateGame), "saveGame")]
internal static class NuclearChecksScratchSave
{
    private static bool Prefix(string path)
    {
        if (!NuclearRuntimeChecks.Claimed) return true;
        return NuclearRuntimeChecks.SaveAllowed && new[] { "nuclear.sav" }.Any(
            name => String.Equals(Path.GetFullPath(path), Path.Combine(NuclearRuntimeChecks.Scratch, name),
                StringComparison.OrdinalIgnoreCase));
    }
}
[HarmonyPatch(typeof(GameStateGame), "onGui")]
internal static class IconPanel
{
    internal static Texture2D[] Icons;
    internal static bool Visible;
    private static void Postfix()
    {
        if (!Visible) return;
        var old = GUI.color; var matrix = GUI.matrix;
        GUI.matrix = Matrix4x4.identity;
        float x = (Screen.width - 680) / 2, y = (Screen.height - 680) / 2;
        GUI.color = new Color(0, 0, 0, .9f);
        GUI.DrawTexture(new Rect(x, y, 680, 680), Texture2D.whiteTexture);
        var style = new GUIStyle(GUI.skin.label); style.fontSize = 18;
        string[] labels = { "Mine / Uranium mine", "Metal / Fuel processor", "Ore / Uranium", "Spares / Fuel rods", "Reactor / Nuclear patent" };
        for (int row = 0; row < 5; row++)
        {
            float top = y + 40 + row * 120;
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 20, top + 20, 270, 35), labels[row], style);
            for (int col = 0; col < 2; col++)
            {
                GUI.DrawTexture(new Rect(x + 300 + col * 80, top, 64, 64), Icons[row * 2 + col]);
                GUI.DrawTexture(new Rect(x + 480 + col * 48, top + 16, 32, 32), Icons[row * 2 + col]);
                GUI.color = new Color(.45f, .45f, .45f, 1);
                GUI.DrawTexture(new Rect(x + 575 + col * 45, top + 16, 32, 32), Icons[row * 2 + col]);
                GUI.color = Color.white;
            }
        }
        GUI.color = old; GUI.matrix = matrix;
    }
}
