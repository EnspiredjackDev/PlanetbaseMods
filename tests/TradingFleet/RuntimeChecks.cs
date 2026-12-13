// Retained diagnostic, never part of the playable build.
// Compile separately using docs/TESTING.md, adding UnityEngine.ScreenCaptureModule.dll.
// Output: build/tests/TradingFleetRuntimeChecks.dll (do not install while a user session runs).
//
// Invocation after protecting player Saves/Settings/Profile:
//   Place TradingFleetRuntimeChecks.path beside this DLL, containing an absolute
//   Windows scratch directory OUTSIDE Documents/Planetbase. Within scratch:
//   phase.txt = new | reload | old | hauling | flight-save | flight-reload;
//   optional scope.txt = content | full (default).
//   new refuses to overwrite trading-fleet.sav or expected.xml.
//   reload requires those files from a DIFFERENT process, with the same scope.
//   old requires an untouched COPY named old.sav without fleet metadata.
//   hauling requires scope=full, loads original trading-fleet.sav, compares
//   expected.xml, then runs HaulingChecks.Run(game) without return/purchase fixtures.
//   Flight phases require scope=full and a DIFFERENT protected scratch directory:
//   flight-save starts a new colony and calls FlightChecks.Save(game, Scratch);
//   flight-reload loads that directory's trading-fleet.sav and calls Reload.
//   FlightChecks owns flight-expected.xml; ordinary fixture checks are bypassed.
//
// Only a title-screen launch claimed by this harness may start/quit a test.
// Autosaving is suppressed in that test session; saveGame accepts only this
// harness's explicit scratch save. This does not replace the player-data backup.
// Each invocation gets unique logs, result markers, and screenshots.
//
// Full scope uses Build/Dispatch/Cancel and Update(float) or Tick(float) by
// reflection. Missing lifecycle contracts report BLOCKED, never ALL PASS.
// Content scope can run before lifecycle implementation settles and explicitly
// reports lifecycle NOT RUN. Compilation is NOT runtime verification.
// Full reload first compares the untouched saved fixture, then exercises return,
// alternate-port selection and exactly-once unloading without saving those changes.
//
// Fixtures bypass construction costs by finishing buildings, embed recipe
// inputs, attach a real engineer InteractionWork, and call native production.
// Fleet loading creates real crates, invokes TradingCargo.Begin/Reconcile,
// then MerchantShip.tradeResource ONLY after native trader-ID reservation.
// These are controlled arrival callbacks, not a physical carrier/pathfinding test.
using BepInEx;
using HarmonyLib;
using Planetbase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using UnityEngine;
using Module = Planetbase.Module;
using Object = UnityEngine.Object;

[BepInPlugin("local.planetbase.trading-fleet-checks", "Trading Fleet Runtime Checks", "1.0.0")]
[BepInDependency("local.planetbase.tweaks")]
public sealed class TradingFleetRuntimeChecks : BaseUnityPlugin
{
    internal static bool Enabled, Claimed, Running, Finished, SaveAllowed, EscDown, EscUp;
    internal static string Scratch, Phase, Scope, RunId;
    private static string LogPath;
    private static BepInEx.Logging.ManualLogSource Log;
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    private static readonly List<ConstructionComponent> Machines = new List<ConstructionComponent>();
    private static int FixtureIndex, Frame;
    // Native landing is a feedback controller, not an arbitrary-delta timer.
    // Keep flight integration near normal fixed-update steps and yield every
    // step so a timeout does not hide a physics/animation readiness failure.
    private const float FlightStep = .05f;
    private const float FlightTimeout = 150f;
    private const int FlightMaxSteps = 24000;
    private static Vector3 Origin;
    private static MethodInfo FleetStep;
    private static XmlDocument Expected;
    private static readonly string[] StateFields = {
        "Id", "NativeShipId", "Style", "PortId", "Phase", "Progress", "Remaining",
        "Fuel", "Commission", "BuyType", "BuyPercent", "Seed", "Voyages", "Coins", "Report"
    };
    private static readonly string[] CargoFields = { "Type", "Subtype", "Count", "UnitValue", "Durability", "NativeDurability" };

    private void Awake()
    {
        Log = Logger;
        try
        {
            var path = Path.ChangeExtension(typeof(TradingFleetRuntimeChecks).Assembly.Location, ".path");
            if (!File.Exists(path)) { Log.LogInfo("INERT: no explicit scratch .path"); return; }
            var requested = File.ReadAllText(path).Trim();
            if (!Path.IsPathRooted(requested)) throw new Exception("Scratch must be absolute.");
            Scratch = Path.GetFullPath(requested).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var player = Path.GetFullPath(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Planetbase"));
            if (!Directory.Exists(Scratch) || Scratch.Length <= 3
                || Scratch.Equals(player, StringComparison.OrdinalIgnoreCase)
                || Scratch.StartsWith(player + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new Exception("Use an existing scratch directory outside the player Planetbase directory.");
            Phase = File.ReadAllText(Path.Combine(Scratch, "phase.txt")).Trim();
            var scopePath = Path.Combine(Scratch, "scope.txt");
            Scope = File.Exists(scopePath) ? File.ReadAllText(scopePath).Trim() : "full";
            if ((Phase != "new" && Phase != "reload" && Phase != "old" && Phase != "hauling"
                    && Phase != "flight-save" && Phase != "flight-reload")
                || (Scope != "full" && Scope != "content"))
                throw new Exception("Unknown phase or scope.");
            if ((Phase == "hauling" || Phase == "flight-save" || Phase == "flight-reload") && Scope != "full")
                throw new Exception("Focused hauling/flight phases require scope=full.");
            RunId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", Culture) + "-"
                + Process.GetCurrentProcess().Id;
            LogPath = Path.Combine(Scratch, "assertions-" + Phase + "-" + RunId + ".log");
            if (Phase == "new" && (File.Exists(SavePath) || File.Exists(ExpectedPath)))
                throw new Exception("new requires unused scratch save and expected.xml paths.");
            if (Phase == "flight-save" && (File.Exists(SavePath) || File.Exists(ExpectedPath)
                || File.Exists(Path.Combine(Scratch, "flight-expected.xml"))))
                throw new Exception("flight-save requires a fresh protected scratch directory; existing fixtures are preserved.");
            if (Phase == "flight-reload" && !File.Exists(SavePath))
                throw new Exception("flight-reload requires this scratch directory's trading-fleet.sav.");
            if (Phase == "reload" || Phase == "hauling")
            {
                Expected = LoadXml(ExpectedPath);
                var root = Expected.DocumentElement;
                if (!File.Exists(SavePath) || root.GetAttribute("scope") != Scope)
                    throw new Exception("Missing save or mismatched reload scope.");
                // PID alone can be recycled. Include process start time.
                if (root.GetAttribute("process") == ProcessStamp())
                    throw new Exception("reload requires a full process restart.");
            }
            if (Phase == "old")
            {
                var old = LoadXml(Path.Combine(Scratch, "old.sav"));
                if (old.SelectSingleNode("//tweaks-trading-fleet") != null)
                    throw new Exception("old.sav must be a pre-fleet copy.");
            }
            new Harmony("local.planetbase.trading-fleet-checks").PatchAll(typeof(TradingFleetRuntimeChecks).Assembly);
            Enabled = true;
            Info("READY phase=" + Phase + " scope=" + Scope + "; runtime assertions have not run");
        }
        catch (Exception ex) { Log.LogError("INERT: " + ex); }
    }

    internal static string SavePath { get { return Path.Combine(Scratch, "trading-fleet.sav"); } }
    private static string ExpectedPath { get { return Path.Combine(Scratch, "expected.xml"); } }
    private static string ProcessStamp()
    {
        var process = Process.GetCurrentProcess();
        return process.Id + ":" + process.StartTime.ToUniversalTime().Ticks;
    }
    private static XmlDocument LoadXml(string path)
    {
        var doc = new XmlDocument();
        doc.XmlResolver = null;
        doc.Load(path);
        return doc;
    }
    internal new static void Info(string message)
    {
        Log.LogInfo(message);
        if (LogPath != null) File.AppendAllText(LogPath, message + Environment.NewLine);
    }
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception("ASSERTION FAILED: " + message);
        Info("PASS " + message);
    }
    private static void Near(float actual, float expected, string message)
    {
        Check(Mathf.Abs(actual - expected) < .0001f, message + ": " + actual + " expected " + expected);
    }
    internal static object Field(object owner, string name)
    {
        var type = owner as Type ?? owner.GetType();
        var field = AccessTools.Field(type, name);
        if (field == null) throw new MissingFieldException(type.FullName, name);
        return field.GetValue(owner is Type ? null : owner);
    }
    private static void Set(object owner, string name, object value)
    {
        var type = owner as Type ?? owner.GetType();
        var field = AccessTools.Field(type, name);
        if (field == null) throw new MissingFieldException(type.FullName, name);
        field.SetValue(owner is Type ? null : owner, value);
    }
    private static Type Mod(string name)
    {
        var type = AccessTools.TypeByName("PlanetbaseTweaks." + name);
        if (type == null) throw new MissingMemberException("PlanetbaseTweaks." + name);
        return type;
    }
    private static object Call(object owner, string name, params object[] args)
    {
        var type = owner as Type ?? owner.GetType();
        for (var current = type; current != null; current = current.BaseType)
        {
            var method = current.GetMethods(BindingFlags.Public | BindingFlags.NonPublic
                | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .FirstOrDefault(m => m.Name == name && !m.ContainsGenericParameters
                    && m.GetParameters().Length == args.Length
                    && m.GetParameters().Select((p, i) => args[i] == null
                        || p.ParameterType.IsInstanceOfType(args[i])).All(x => x));
            if (method != null) return method.Invoke(owner is Type ? null : owner, args);
        }
        throw new MissingMethodException(type.FullName, name);
    }
    private static List<Character> Characters
    {
        get { return (List<Character>)Field(typeof(Character), "mCharacters"); }
    }
    private static List<ConstructionComponent> Components
    {
        get { return (List<ConstructionComponent>)Field(typeof(ConstructionComponent), "mComponents"); }
    }
    private static IList Fleet { get { return (IList)Field(Mod("TradingFleet"), "Ships"); } }
    private static List<Resource> Resources
    {
        get { return (List<Resource>)Field(typeof(Resource), "mResources"); }
    }
    private static List<Ship> NativeShips { get { return (List<Ship>)Field(typeof(Ship), "mShips"); } }
    private static Indicator Progress(ConstructionComponent machine)
    {
        return (Indicator)Field(machine, "mProductionProgress");
    }
    private static string FleetPhase(object ship) { return Field(ship, "Phase").ToString(); }
    private static MerchantShip Native(object ship)
    {
        return Ship.find((int)Field(ship, "NativeShipId")) as MerchantShip;
    }
    private static int Units(object ship)
    {
        return ((IEnumerable)Field(ship, "Cargo")).Cast<object>().Sum(c => (int)Field(c, "Count"));
    }
    private static Module Building(ModuleType type, int size)
    {
        int index = FixtureIndex++;
        var position = Origin + new Vector3(30 + index % 4 * 38, 0, index / 4 * 38);
        var module = Module.create(position, size, type);
        module.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
        module.onUserPlaced();
        module.onBuilt();
        module.setPower(true);
        Check(module.isBuilt(), type.getName() + " fixture built");
        return module;
    }
    private static ConstructionComponent Place(Module module, ComponentType type)
    {
        var component = ConstructionComponent.create(module, type);
        bool valid = false;
        for (int z = -5; z <= 5 && !valid; z++)
            for (int x = -5; x <= 5 && !valid; x++)
            {
                component.setPosition(module.getPosition() + new Vector3(x * .65f, .1f, z * .65f));
                valid = module.canPlaceComponent(component);
            }
        Check(valid, type.getName() + " accepted by native component placement");
        module.addComponent(component); // Required for the parent's native save.
        component.onUserPlaced();
        component.onBuilt();
        Machines.Add(component);
        return component;
    }
    private static void Embed(ConstructionComponent machine, ResourceType type)
    {
        machine.embedResource(Resource.create(type, ResourceSubtype.None,
            machine.getPosition(), machine.getLocation()));
    }
    private static void Fill(ConstructionComponent machine)
    {
        foreach (var type in machine.getComponentType().getResourceConsumption()) Embed(machine, type);
    }
    private static void Costs(ResourceAmounts costs, int metal, int bioplastic, int chips, string name)
    {
        Check(costs.getAmount(ResourceTypeList.find<Metal>()) == metal
            && costs.getAmount(ResourceTypeList.find<Bioplastic>()) == bioplastic
            && costs.getAmount(ResourceTypeList.find<Semiconductors>()) == chips, name + " exact costs");
    }
    private static void Registration()
    {
        var parts = ResourceTypeList.find("RocketParts");
        var fuel = ResourceTypeList.find("SolidRocketFuel");
        var workshop = ComponentTypeList.find("RocketPartsWorkshop");
        var press = ComponentTypeList.find("SolidFuelPress");
        var port = ModuleTypeList.find("ModuleTypeTradingPort");
        var shipbuilding = TechList.find("TechOrbitalShipbuilding");
        var propellant = TechList.find("TechSolidPropellant");
        Check(parts != null && fuel != null && workshop != null && press != null
            && port != null && shipbuilding != null && propellant != null, "seven persistent content types registered");
        var all = ((IEnumerable)Field(ResourceTypeList.getInstance(), "mTypeList")).Cast<ResourceType>().ToArray();
        Check(all.Select(t => t.getTypeIndex()).Distinct().Count() == all.Length
            && parts.getTypeIndex() >= 0 && fuel.getTypeIndex() >= 0
            && parts.getTypeIndex() < all.Length && fuel.getTypeIndex() < all.Length,
            "resources have unique valid array indices (not assumed last)");
        Check(parts.getValue() == 80 && fuel.getValue() == 35, "resource base values 80/35");
        Check(shipbuilding.getValue() == 1600 && propellant.getValue() == 1200, "patent base values 1600/1200");
        Check(shipbuilding.getMerchantCategory() == TechList.find<TechConstructorBot>().getMerchantCategory()
            && propellant.getMerchantCategory() == shipbuilding.getMerchantCategory(), "native patent merchant category");
        Check(workshop.getRequiredTech() == shipbuilding && press.getRequiredTech() == propellant,
            "native machine patent gates");
        Check(workshop.getResourceConsumption().Count(t => t is Metal) == 2
            && workshop.getResourceConsumption().Count == 4, "parts recipe records two physical metal crates");
        Check(press.getResourceConsumption().Any(t => t is MedicinalPlants)
            && press.getResourceConsumption().Count == 3, "fuel recipe uses native MedicinalPlants");
        Costs(workshop.getConstructionCosts(), 6, 4, 3, "Workshop");
        Costs(press.getConstructionCosts(), 4, 4, 2, "Press");
        Costs(port.calculateCost(4), 30, 20, 12, "Port");
        Check(workshop.getPowerGeneration() == -3000 && press.getPowerGeneration() == -2000, "machine 3/2 kW draws");
        Near(workshop.getResourceProductionPeriod(), 360, "workshop base work period");
        Near(press.getResourceProductionPeriod(), 240, "press base work period");
        Check(port.isExterior() && (int)Field(port, "mMinSize") == 4
            && (int)Field(port, "mMaxSize") == 4 && (int)Field(port, "mDefaultSize") == 4,
            "separate exterior port restricted to size 4");
        Check(!port.hasFlag(ModuleType.FlagLandingPad) && !port.hasFlag(ModuleType.FlagStarport)
            && port.hasFlag(ModuleType.FlagBlinkingLights), "port retains lights without native arrival flags");
        Check(port.getRequiredModuleType() == ModuleTypeList.find<ModuleTypeStarport>(),
            "port requires a native Starport");
    }
    private static void ContentNew(GameStateGame game)
    {
        Check(Characters.Count > 0, "new disposable colony has crew");
        Origin = Characters[0].getPosition();
        var factory = Building(ModuleTypeList.find<ModuleTypeFactory>(), 1);
        var menu = (GuiMenuSystem)Field(game, "mMenuSystem");
        var engineer = Characters.First(c => c.getSpecialization() == SpecializationList.find<Engineer>());
        string[] types = { "RocketPartsWorkshop", "SolidFuelPress" };
        string[] patents = { "TechOrbitalShipbuilding", "TechSolidPropellant" };
        for (int i = 0; i < types.Length; i++)
        {
            var type = ComponentTypeList.find(types[i]);
            var patent = TechList.find(patents[i]);
            Check(!TechManager.getInstance().isAcquired(patent), patents[i] + " initially locked");
            menu.setEditMenu(factory);
            Check(!menu.getCurrentMenu().getItems().Single(item => item.getParameter() == type).isEnabled(),
                types[i] + " native edit menu locked");
            new ProductTech(patent).instantiate(Vector3.zero, 1);
            menu.setEditMenu(factory);
            Check(menu.getCurrentMenu().getItems().Single(item => item.getParameter() == type).isEnabled(),
                types[i] + " native edit menu unlocked by patent delivery");
            // Use a separate Factory if the native model occupies the first one's remaining space.
            var home = i == 0 ? factory : Building(ModuleTypeList.find<ModuleTypeFactory>(), 1);
            Production(Place(home, type), home, engineer, i == 0);
        }
        var port = Building(ModuleTypeList.find("ModuleTypeTradingPort"), 4);
        Check(port.isOperational(), "powered port operational");
        Near(port.getSizeFactor(), 5.5f, "native size-four power factor");
        Check(port.getMaxPowerGeneration() == -8000, "actual port maximum draw exactly 8 kW after size factor");
        Info("CONTENT COMPLETE; fixture placement/cost bypass and controlled work are not physical mouse/logistics tests");
    }
    private static void Production(ConstructionComponent machine, Module home, Character engineer, bool parts)
    {
        var output = ResourceTypeList.find(parts ? "RocketParts" : "SolidRocketFuel");
        var limits = ManufactureLimits.getInstance().getResourceLimit(output);
        Check(limits != null, output.getName() + " native manufacturing limit exists");
        limits.set(Int32.MaxValue);
        int before = Resource.getTotalAmounts().getAmount(output);
        var work = Interaction.create<InteractionWork>(engineer, machine);
        try
        {
            if (parts)
            {
                Embed(machine, ResourceTypeList.find<Metal>());
                Embed(machine, ResourceTypeList.find<Semiconductors>());
                Embed(machine, ResourceTypeList.find<Bioplastic>());
                Progress(machine).setValue(.999f);
                Check(!machine.canProduce(), "one metal cannot satisfy two-metal recipe");
                Check(machine.getNeededResources().Contains(ResourceTypeList.find<Metal>()),
                    "second metal requested after first arrives");
                var predicted = machine.getPredictedNeededResources(engineer);
                Check(predicted != null && predicted.Contains(ResourceTypeList.find<Metal>()),
                    "native delivery prediction requests second metal");
                Call(machine, "updateProduction", 1000f);
                Near(Progress(machine).getValue(), .999f, "one metal cannot complete even near end of work");
                Check(Resource.getTotalAmounts().getAmount(output) == before, "no underpaid parts output");
                Embed(machine, ResourceTypeList.find<Metal>());
            }
            else Fill(machine);
            Check(machine.canProduce(), output.getName() + " full recipe accepted");
            Progress(machine).setValue(.25f);
            machine.setEnabled(false);
            Call(machine, "updateProduction", 100f);
            Near(Progress(machine).getValue(), .25f, "disabled machine pauses");
            machine.setEnabled(true);
            home.setPower(false);
            Call(machine, "updateProduction", 100f);
            Near(Progress(machine).getValue(), .25f, "power outage pauses machine");
            home.setPower(true);
            home.setEnabled(false);
            Call(machine, "updateProduction", 100f);
            Near(Progress(machine).getValue(), .25f, "disabled Factory pauses machine");
            home.setEnabled(true);
            work.destroy();
            work = null;
            Call(machine, "updateProduction", 100f);
            Near(Progress(machine).getValue(), .25f, "no engineer pauses machine");
            work = Interaction.create<InteractionWork>(engineer, machine);
            Call(machine, "updateProduction", 1f);
            Check(Progress(machine).getValue() > .25f, "real engineer interaction advances native work");
            // Advance from actual accumulated progress, not by injecting a finished indicator.
            for (int step = 0; step < 4000 && Resource.getTotalAmounts().getAmount(output) == before; step++)
                Call(machine, "updateProduction", 1f);
            Check(Resource.getTotalAmounts().getAmount(output) == before + 1, "exactly one native output produced");
            foreach (var input in machine.getComponentType().getResourceConsumption().Distinct())
                Check(machine.getResourceContainer().getCountOf(input) == 0, input.getName() + " recipe quantity consumed");
            Check(!machine.canProduce(), "finished recipe cannot run without new inputs");
            var produced = machine.extractResource(output);
            if (produced != null)
            {
                produced.setPosition(machine.getPosition() + new Vector3(3, 0, 0));
                produced.drop(Resource.State.Idle);
            }
            Fill(machine);
            Progress(machine).setValue(parts ? .37f : .43f);
        }
        finally { if (work != null) work.destroy(); }
    }

    private static void Contracts()
    {
        var type = Mod("TradingFleet");
        foreach (string name in new[] { "Build", "Dispatch", "Cancel" })
            if (AccessTools.Method(type, name) == null) throw new MissingMethodException(type.FullName, name);
        FleetStep = AccessTools.Method(type, "Update", new[] { typeof(float) })
            ?? AccessTools.Method(type, "Tick", new[] { typeof(float) });
        if (FleetStep == null) throw new MissingMethodException(type.FullName, "Update(float) / Tick(float)");
        Info("LIFECYCLE adapter " + FleetStep.Name + "(float); native cargo Begin/Reconcile + tradeResource");
    }
    private static void Advance(float seconds)
    {
        // TradingFleetUpdate's postfix calls Tick itself; never advance it twice.
        Ship.updateAll(seconds, Frame++);
    }
    private sealed class FlightTrace
    {
        private readonly object record;
        private readonly string label;
        private readonly float started = Time.realtimeSinceStartup;
        private string lastState = "";
        private float nextLog;
        internal int Steps;

        internal FlightTrace(object record, string label)
        {
            this.record = record;
            this.label = label;
            Sample("begin", true);
        }
        internal void Step()
        {
            Advance(FlightStep);
            Steps++;
            Sample("step", false);
        }
        internal void End() { Sample("loop-end", true); }
        private void Sample(string reason, bool force)
        {
            // Diagnostic collection must not replace the original assertion if
            // a damaged native object can no longer expose all of its fields.
            try
            {
                var native = Native(record);
                string state = FleetPhase(record) + "/" + (native == null ? "no-native" : Text(Field(native, "mState")));
                if (!force && state == lastState && Time.realtimeSinceStartup < nextLog) return;
                lastState = state;
                nextLog = Time.realtimeSinceStartup + 5f;
                string detail = "FLIGHT " + label + " " + reason + " phase/native=" + state
                    + " steps=" + Steps + " dt=" + Text(FlightStep)
                    + " simulated=" + Text(Steps * FlightStep)
                    + " realtime=" + Text(Time.realtimeSinceStartup - started)
                    + " fleetId=" + Text(Field(record, "Id"))
                    + " nativeId=" + Text(Field(record, "NativeShipId"))
                    + " portId=" + Text(Field(record, "PortId"))
                    + " remaining=" + Text(Field(record, "Remaining"))
                    + " cargo=" + Units(record) + " pendingCoins=" + Text(Field(record, "Coins"))
                    + " colonyCoins=" + ColonyCoins()
                    + " paused=" + TimeManager.getInstance().isPaused()
                    + " timeScale=" + Text(TimeManager.getInstance().getTimeScale());
                if (native != null)
                {
                    var target = Field(native, "mTargetModule") as Module;
                    detail += " destroyed=" + native.isDestroyed()
                        + " landed=" + native.isLanded()
                        + " stateTime=" + Text(Field(native, "mStateTime"))
                        + " position=" + VectorText(native.getPosition())
                        + " velocity=" + VectorText((Vector3)Field(native, "mVelocity"))
                        + " thrust=" + VectorText((Vector3)Field(native, "mThrust"))
                        + " rotationSpeed=" + Text(Field(native, "mRotationSpeed"))
                        + " rotationThrust=" + Text(Field(native, "mRotationThrust"))
                        + " rotation=" + VectorText(native.getTransform().eulerAngles)
                        + " finalRotation=" + VectorText(((Quaternion)Field(native, "mFinalRotation")).eulerAngles)
                        + " gear=" + Text(Field(native, "mGearDeployed"))
                        + " door=" + Text(Field(native, "mDoorDeployed"));
                    if (target == null) detail += " target=null";
                    else
                        detail += " targetId=" + target.getId()
                            + " targetType=" + target.getModuleType().GetType().Name
                            + " targetDestroyed=" + target.isDestroyed()
                            + " targetBuilt=" + target.isBuilt()
                            + " targetEnabled=" + target.isEnabled()
                            + " targetPowered=" + target.isPowered()
                            + " targetOperational=" + target.isOperational()
                            + " targeters=" + target.getTargeterCount()
                            + " targetPosition=" + VectorText(target.getPosition())
                            + " targetFloor=" + VectorText(target.getFloorPosition())
                            + " terrainFloor=" + Text(TerrainGenerator.getInstance().getFloorHeight())
                            + " landingDistance=" + Text(Vector3.Distance(native.getPosition(), target.getFloorPosition()));
                }
                Info(detail);
                if (force)
                    Info("FLIGHT " + label + " cargo-manifest="
                        + String.Join(";", ManifestUnits((IEnumerable)Field(record, "Cargo")).ToArray()));
            }
            catch (Exception ex) { Info("FLIGHT DIAGNOSTIC ERROR " + label + " " + ex); }
        }
    }
    private static string VectorText(Vector3 vector)
    {
        return "(" + Text(vector.x) + "," + Text(vector.y) + "," + Text(vector.z) + ")";
    }
    private static void ApiSuccess(object result, string name)
    {
        Check(result == null || (result is string && String.IsNullOrEmpty((string)result)), name + " accepted");
    }
    private static object Build(Module port)
    {
        ApiSuccess(Call(Mod("TradingFleet"), "Build", port), "Build(port)");
        var ship = Call(Mod("TradingFleet"), "AtPort", port.getId());
        Check(ship != null && FleetPhase(ship) == "LoadingParts", "Build creates assembly delivery state");
        Check((int)Field(ship, "Style") >= 0
            && (int)Field(ship, "Style") < ResourceList.getInstance().Ships.MerchantLarge.Length,
            "Build chooses a valid native random style");
        return ship;
    }
    private static void Deliver(object ship, int maximum)
    {
        var pending = (ResourceAmounts)Call(Mod("TradingCargo"), "Pending", ship);
        Check(pending != null, "cargo demand is valid");
        var native = Native(ship);
        Check(native != null && native.isLanded(), "delivery uses a real docked merchant ship");
        var created = new List<Resource>();
        foreach (var amount in pending)
            for (int i = 0; i < amount.getAmount() && created.Count < maximum; i++)
            {
                var resource = Resource.create(amount.getResourceType(), ResourceSubtype.None,
                    native.getPosition() + new Vector3(4, 0, 0), Location.Exterior);
                resource.drop(Resource.State.Idle);
                created.Add(resource);
            }
        Check((bool)Call(Mod("TradingCargo"), "Begin", ship), "native cargo reservations started");
        int count = 0;
        // Reservation choice is native: it may select existing loose colony crates.
        foreach (var crate in Resources.ToArray())
        {
            if (count >= maximum || crate.isDestroyed() || crate.getTraderId() != native.getId()) continue;
            int before = Units(ship);
            Call(native, "tradeResource", crate);
            Check(crate.isDestroyed() && Units(ship) == before + 1, "reserved physical crate becomes one receipt");
            Call(native, "tradeResource", crate);
            Check(Units(ship) == before + 1, "repeated arrival cannot duplicate receipt");
            count++;
        }
        Check(count > 0, "at least one genuinely reserved crate delivered");
        Call(Mod("TradingCargo"), "Reconcile", ship);
    }
    private static void Assemble(object ship)
    {
        Deliver(ship, 100);
        Advance(.01f);
        Check(FleetPhase(ship) == "Building", "delivered build recipe starts assembly");
        float duration = EnvironmentManager.getInstance().getTime1Day() * 2;
        for (int i = 0; i < 220 && FleetPhase(ship) == "Building"; i++) Advance(duration / 200f);
        Check(FleetPhase(ship) == "Docked", "powered two-day assembly finishes");
        Check(!(bool)Call(Native(ship), "canTakeOff"), "owned ship cannot take off while docked");
    }
    private static IList Exports(ResourceType type, int amount)
    {
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(Mod("TradeCargo")));
        list.Add(Call(Mod("TradingFleet"), "Line", type, amount));
        return list;
    }
    private static void Dispatch(object ship)
    {
        // Dispatch validates available stock before it creates native reservations.
        foreach (var type in new[] { ResourceTypeList.find<Metal>(), ResourceTypeList.find("SolidRocketFuel") })
            EnsureStock(ship, type, type is Metal ? 3 : 2);
        ApiSuccess(Call(Mod("TradingFleet"), "Dispatch", ship,
            Exports(ResourceTypeList.find<Metal>(), 3), 2, 20, new List<string>()), "Dispatch");
        Check(FleetPhase(ship) == "LoadingCargo", "dispatch starts physical cargo loading");
    }
    private static void EnsureStock(object ship, ResourceType type, int needed)
    {
        int available = (int)Call(Mod("TradingCargo"), "Available", type);
        for (int i = available; i < needed; i++)
        {
            var resource = Resource.create(type, ResourceSubtype.None,
                Native(ship).getPosition() + new Vector3(5, 0, 0), Location.Exterior);
            resource.drop(Resource.State.Idle);
        }
    }
    private static IEnumerator LifecycleNew()
    {
        Contracts();
        var type = ModuleTypeList.find("ModuleTypeTradingPort");
        var buildingPort = Building(type, 4);
        var loadingPort = Building(type, 4);
        var tradingPort = Building(type, 4);

        // Sample the production Build API, rather than assigning style by hand.
        var styles = new HashSet<int>();
        for (int i = 0; i < 24; i++)
        {
            var sample = Build(buildingPort);
            styles.Add((int)Field(sample, "Style"));
            ApiSuccess(Call(Mod("TradingFleet"), "Cancel", sample), "Cancel assembly loading");
            Check(Call(Mod("TradingFleet"), "AtPort", buildingPort.getId()) == null,
                "cancelled construction frees port");
            Advance(0f);
        }
        Check(styles.Count > 1, "24 independent Build requests choose more than one style (statistical smoke check)");

        var loading = Build(loadingPort);
        Assemble(loading);
        Dispatch(loading);
        Deliver(loading, 1);
        Check(FleetPhase(loading) == "LoadingCargo"
            && !(bool)Call(Mod("TradingCargo"), "IsComplete", loading), "partial cargo remains loading");
        ApiSuccess(Call(Mod("TradingFleet"), "Cancel", loading), "Cancel voyage loading");
        Check(FleetPhase(loading) == "Docked", "cancelled voyage returns docked ship");
        // Simulate a prior return of the same type as the incoming delivery.
        ((IList)Field(loading, "Cargo")).Add(Call(Mod("TradingFleet"), "Line", ResourceTypeList.find<Metal>(), 2));
        Dispatch(loading);
        ((List<string>)Field(loading, "Preferences")).Add("Starch");
        Deliver(loading, 1); // Persist an actual partial receipt and remaining demand.

        var trading = Build(tradingPort);
        Assemble(trading);
        Dispatch(trading);
        Deliver(trading, 100);
        var departureTrace = new FlightTrace(trading, "new-departure");
        float departureDeadline = Time.realtimeSinceStartup + FlightTimeout;
        for (int i = 0; i < FlightMaxSteps && FleetPhase(trading) != "Trading"
            && Time.realtimeSinceStartup < departureDeadline; i++)
        {
            departureTrace.Step();
            yield return null; // Native door/gear animation needs rendered frames.
        }
        departureTrace.End();
        Check(FleetPhase(trading) == "Trading", "native takeoff reaches trading phase");
        Check(Native(trading) == null, "outbound native model removed while persistent fleet record remains");

        var building = Build(buildingPort);
        Deliver(building, 100);
        Advance(.01f);
        Check(FleetPhase(building) == "Building", "final assembly fixture begins after delivery");
        float partial = EnvironmentManager.getInstance().getTime1Day() * .2f;
        buildingPort.setPower(false);
        float progress = (float)Field(building, "Progress");
        Advance(partial);
        Near((float)Field(building, "Progress"), progress, "port outage pauses fleet assembly");
        buildingPort.setPower(true);
        buildingPort.setEnabled(false);
        Advance(partial);
        Near((float)Field(building, "Progress"), progress, "disabled port pauses fleet assembly");
        buildingPort.setEnabled(true);
        Advance(partial);
        Check((float)Field(building, "Progress") > progress && (float)Field(building, "Progress") < 1,
            "powered assembly resumes to partial progress");
        Check(Fleet.Cast<object>().Count(s => FleetPhase(s) == "Building") == 1
            && Fleet.Cast<object>().Count(s => FleetPhase(s) == "LoadingCargo") == 1
            && Fleet.Cast<object>().Count(s => FleetPhase(s) == "Trading") == 1 && Fleet.Count == 3,
            "save fixture contains exactly building/loading/trading states");
        Info("LIFECYCLE FIXTURE READY; ship animation stepping is controlled, physical hauling is not tested");
    }

    private static IEnumerator Styles()
    {
        var port = Building(ModuleTypeList.find("ModuleTypeTradingPort"), 4);
        int count = ResourceList.getInstance().Ships.MerchantLarge.Length;
        Check(count > 0, "native large merchant styles available");
        for (int style = 0; style < count; style++)
        {
            var record = Activator.CreateInstance(Mod("FleetShipState"), true);
            Set(record, "Id", 1000000 + style);
            Set(record, "Style", style);
            Set(record, "Phase", Enum.Parse(Mod("FleetPhase"), "Docked"));
            Fleet.Add(record);
            var native = (MerchantShip)Call(Mod("OwnedTradingShip"), "CreateDocked", record, port);
            try
            {
                Check((GameObject)Call(native, "getPrefab") == ResourceList.getInstance().Ships.MerchantLarge[style],
                    "style " + style + " selects its actual native prefab");
                var model = (GameObject)Field(native, "mObject");
                Check(model != null && model.GetComponentsInChildren<Renderer>(true).Length > 0,
                    "style " + style + " has instantiated renderers");
                Check(!(bool)Call(native, "canTakeOff"), "style " + style + " docked departure gate");
                native.update(30f);
                Check(native.isLanded(), "style " + style + " remains docked after native update");
                FrameShip(native);
                yield return SettleCamera();
                string file = Path.Combine(Scratch, "style-" + style + "-" + RunId + ".png");
                yield return Capture(file);
            }
            finally
            {
                Fleet.Remove(record);
                native.destroy(); // Queued callback has no surviving record to mutate.
            }
        }
        Ship.updateAll(0f, Frame++);
        port.destroy();
    }

    private static XmlElement Node(XmlNode parent, string name)
    {
        var node = parent.OwnerDocument.CreateElement(name);
        parent.AppendChild(node);
        return node;
    }
    private static string Text(object value)
    {
        return value is float ? ((float)value).ToString("R", Culture) : Convert.ToString(value, Culture);
    }
    private static XmlDocument Snapshot()
    {
        var doc = new XmlDocument();
        var root = doc.CreateElement("expected");
        doc.AppendChild(root);
        root.SetAttribute("scope", Scope);
        root.SetAttribute("process", ProcessStamp());
        root.SetAttribute("run", RunId);
        var fleet = Node(root, "fleet");
        foreach (var ship in Fleet.Cast<object>().OrderBy(s => (int)Field(s, "Id")))
        {
            var node = Node(fleet, "ship");
            foreach (var field in StateFields) node.SetAttribute(field, Text(Field(ship, field)));
            var preferences = (List<string>)Field(ship, "Preferences");
            if (preferences != null && preferences.Count > 0)
                node.SetAttribute("preferences", String.Join(",", preferences.ToArray()));
            foreach (string manifest in new[] { "Cargo", "Order", "Retained" })
            {
                if (manifest == "Retained" && ((IList)Field(ship, manifest)).Count == 0) continue;
                var cargo = Node(node, manifest);
                foreach (var item in ((IEnumerable)Field(ship, manifest)).Cast<object>())
                {
                    var line = Node(cargo, "item");
                    foreach (string field in CargoFields) line.SetAttribute(field, Text(Field(item, field)));
                }
            }
        }
        var machines = Node(root, "machines");
        foreach (var machine in Components.Where(c => c.getComponentType().GetType().Name == "RocketPartsWorkshop"
            || c.getComponentType().GetType().Name == "SolidFuelPress").OrderBy(c => c.getId()))
        {
            var node = Node(machines, "machine");
            node.SetAttribute("id", Text(machine.getId()));
            node.SetAttribute("type", machine.getComponentType().GetType().Name);
            node.SetAttribute("progress", Text(Progress(machine).getValue()));
            foreach (var type in machine.getComponentType().getResourceConsumption().Distinct())
                node.SetAttribute(type.GetType().Name, Text(machine.getResourceContainer().getCountOf(type)));
        }
        var resources = Node(root, "resources");
        foreach (var type in ((IEnumerable)Field(ResourceTypeList.getInstance(), "mTypeList")).Cast<ResourceType>())
            resources.SetAttribute(type.GetType().Name, Text(Resource.getTotalAmounts().getAmount(type)));
        var native = Node(root, "native");
        foreach (var ship in NativeShips.Where(s => s.GetType().Name == "OwnedTradingShip").OrderBy(s => s.getId()))
        {
            var node = Node(native, "ship");
            node.SetAttribute("id", Text(ship.getId()));
            node.SetAttribute("fleet", Text(Field(ship, "fleetId")));
            node.SetAttribute("style", Text(Field(ship, "style")));
        }
        var patents = Node(root, "patents");
        foreach (string name in new[] { "TechOrbitalShipbuilding", "TechSolidPropellant" })
            patents.SetAttribute(name, Text(TechManager.getInstance().isAcquired(TechList.find(name))));
        return doc;
    }
    private static void CheckReload()
    {
        var actual = Snapshot();
        foreach (string section in new[] { "fleet", "machines", "resources", "native", "patents" })
            Check(actual.DocumentElement[section].OuterXml == Expected.DocumentElement[section].OuterXml,
                "fresh restart preserves exact " + section + " (including no duplicates)");
        if (Scope == "full")
        {
            Check(Fleet.Count == 3, "three fleet states restored");
            foreach (var ship in Fleet.Cast<object>())
            {
                var native = Native(ship);
                if (FleetPhase(ship) == "Trading")
                    Check(native == null, "trading record does not spawn an extra docked ship");
                else
                {
                    Check(native != null, "local fleet state restores its native ship");
                    Check((int)Field(native, "style") == (int)Field(ship, "Style"), "native appearance matches saved fleet style");
                    Check(!(bool)Call(native, "canTakeOff"), "reloaded building/loading ship cannot take off early");
                }
            }
        }
        Info("RELOAD state/seed/style/progress/manifests/coins comparison complete before simulation advances");
    }
    private static void FrameShip(MerchantShip ship)
    {
        FramePosition(ship.getPosition(), Mathf.Max(22f, ship.getRadius() * 3f));
    }
    private static void FramePosition(Vector3 position, float distance)
    {
        var camera = CameraManager.getInstance().getTransform();
        camera.position = position + new Vector3(0, distance * .85f, distance);
        camera.LookAt(position + new Vector3(0, 2, 0));
        // Set the rendered transform AND the manager's interpolation destination.
        CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
    }
    private static IEnumerator SettleCamera()
    {
        for (int frame = 0; frame < 15; frame++) yield return null;
        yield return new WaitForSecondsRealtime(.35f);
    }
    private static IEnumerator Capture(string file)
    {
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(file);
        float deadline = Time.realtimeSinceStartup + 10f;
        while ((!File.Exists(file) || new FileInfo(file).Length == 0)
            && Time.realtimeSinceStartup < deadline) yield return null;
        Check(File.Exists(file) && new FileInfo(file).Length > 0, "rendered capture written " + file);
        Info("VISUAL REVIEW REQUIRED " + file);
    }
    private static IEnumerator CaptureWindow(GameStateGame game, object target, string label)
    {
        var gui = (GameGui)Field(game, "mGameGui");
        gui.setWindow(null);
        var port = target as Module;
        if (port != null) FramePosition(port.getPosition(), 28f);
        else
        {
            var ship = Native(target);
            if (ship != null) FrameShip(ship);
        }
        yield return SettleCamera();
        string before = Snapshot().DocumentElement["fleet"].OuterXml;
        Call(Mod("TradingFleetUi"), "Open", target);
        try
        {
            Check(gui.isWindowVisible() && gui.getWindow() != null
                && gui.getWindow().GetType().DeclaringType == Mod("TradingFleetUi"),
                label + " opens the native FleetWindow");
            for (int frame = 0; frame < 3; frame++) yield return null;
            yield return Capture(Path.Combine(Scratch, label + "-" + RunId + ".png"));
        }
        finally { gui.setWindow(null); }
        Check(Snapshot().DocumentElement["fleet"].OuterXml == before,
            label + " inspection/closing does not change persisted fleet state");
    }
    private static int ColonyCoins()
    {
        return Resource.getTotalAmounts().getAmount(ResourceTypeList.find<Coins>());
    }
    private static List<string> ManifestUnits(IEnumerable cargo)
    {
        var result = new List<string>();
        foreach (var line in cargo.Cast<object>())
        {
            string key = String.Join("|", CargoFields.Where(f => f != "Count")
                .Select(f => Text(Field(line, f))).ToArray());
            for (int unit = 0; unit < (int)Field(line, "Count"); unit++) result.Add(key);
        }
        result.Sort(StringComparer.Ordinal);
        return result;
    }
    private static List<string> PhysicalUnits(IEnumerable<Resource> resources)
    {
        var result = new List<string>();
        foreach (var resource in resources)
            result.Add(String.Join("|", new[] {
                resource.getResourceType().GetType().Name,
                Text((int)resource.getSubtype()), Text(resource.getResourceType().getValue()),
                Text(((Indicator)Field(resource, "mConditionIndicator")).getValue()),
                Text(Convert.ToInt32(Field(resource, "mDurability"), Culture))
            }));
        result.Sort(StringComparer.Ordinal);
        return result;
    }
    private static IEnumerator ReturnIntegration(GameStateGame game)
    {
        Contracts();
        var trading = Fleet.Cast<object>().Single(s => FleetPhase(s) == "Trading");
        var loading = Fleet.Cast<object>().Single(s => FleetPhase(s) == "LoadingCargo");
        var alternate = (Module)Call(Mod("TradingFleet"), "Port", (int)Field(loading, "PortId"));
        Check(alternate != null && Native(loading) != null,
            "alternate return port is initially occupied by the other loaded fixture");
        int style = (int)Field(trading, "Style");
        int seed = (int)Field(trading, "Seed");
        int voyages = (int)Field(trading, "Voyages");
        var ports = ((IEnumerable)Call(Mod("TradingFleet"), "Ports")).Cast<Module>().ToArray();
        foreach (var port in ports) port.setEnabled(false);
        alternate.setEnabled(true); // Occupied, so this does not make a free return slot.
        alternate.setPower(true);

        // Real vanilla pads remain available while all custom ports are blocked.
        // Keep these extra test fixtures separate from the saved content factories.
        Origin = Characters[0].getPosition() + new Vector3(-180, 0, 0);
        FixtureIndex = 0;
        var ordinaryPad = Building(ModuleTypeList.find<ModuleTypeLandingPad>(), 2);
        var ordinaryStarport = Building(ModuleTypeList.find<ModuleTypeStarport>(), 4);
        Check(ordinaryPad.isOperational() && ordinaryStarport.isOperational(),
            "ordinary native pads available as negative return-selection controls");

        yield return CaptureWindow(game, alternate, "reload-fleet-window");
        yield return CaptureWindow(game, trading, "reload-voyage-window");
        int beforeCoins = ColonyCoins();
        // MarketChecks owns the quote math. Here its result is the integration
        // expectation for later physical delivery/credit, using the saved seed.
        var quote = Call(Mod("TradingFleet"), "Quote", trading, unchecked(seed + voyages * 104729));
        int expectedCoins = (int)Field(quote, "Coins");
        var expectedCargo = ManifestUnits((IEnumerable)Field(quote, "Cargo"));
        Advance((float)Field(trading, "Remaining") + .01f);
        Check(FleetPhase(trading) == "Waiting" && Native(trading) == null,
            "completed voyage waits in orbit while every Trading Port is blocked");
        Check(ColonyCoins() == beforeCoins, "orbiting sale proceeds are not credited before unloading");
        Check((int)Field(trading, "Coins") == expectedCoins
            && ManifestUnits((IEnumerable)Field(trading, "Cargo")).SequenceEqual(expectedCargo),
            "resolved saved-seed quote remains in the persistent return manifest");
        for (int step = 0; step < 12; step++) Advance(1f);
        Check(FleetPhase(trading) == "Waiting" && Native(trading) == null
            && (int)Field(trading, "Voyages") == voyages + 1 && ColonyCoins() == beforeCoins,
            "repeated blocked ticks neither reroll nor credit the voyage");
        Check(ordinaryPad.getTargeterCount() == 0 && ordinaryStarport.getTargeterCount() == 0,
            "owned return never targets available vanilla landing pad/starport");

        // Cancel genuinely delivered loading cargo, then retire ONLY this
        // diagnostic blocker. Leaving its record would make OnPortLost respawn
        // it into the released slot ahead of the returning vessel.
        var blocker = Native(loading);
        var retained = ManifestUnits((IEnumerable)Field(loading, "Retained"));
        ApiSuccess(Call(Mod("TradingFleet"), "Cancel", loading), "Cancel blocker loading");
        Check(FleetPhase(loading) == "Docked"
            && ManifestUnits((IEnumerable)Field(loading, "Cargo")).SequenceEqual(retained),
            "cancel after restart refunds new receipts and keeps prior cargo aboard");
        if (retained.Count > 0)
            ApiSuccess(Call(Mod("TradingFleet"), "Unload", loading, null), "Unload retained goods after restart");
        Fleet.Remove(loading);
        blocker.destroy();
        Advance(0f); // Flush the now-orphaned native destruction event without fleet time.
        Check(alternate.getTargeterCount() == 0 && alternate.isOperational(),
            "previously occupied alternate custom port is now the only available one");
        Info("FIXTURE retirement: removed cancelled blocker record after refund; saved expected fixture unchanged");
        var beforeResources = new HashSet<int>(Resources.Where(r => !r.isDestroyed()).Select(r => r.getId()));
        beforeCoins = ColonyCoins(); // Cancellation itself must not pay a trading reward.
        Advance(.01f);
        Check(FleetPhase(trading) == "Landing" && Native(trading) != null,
            "waiting voyage creates its native arrival when an alternate port opens");
        var arrival = Native(trading);
        Check((int)Field(trading, "PortId") == alternate.getId()
            && Object.ReferenceEquals(Field(arrival, "mTargetModule"), alternate),
            "native return targets the former loading ship's custom port");
        Check((int)Field(arrival, "style") == style && (int)Field(trading, "Seed") == seed,
            "alternate-port return preserves native appearance and voyage seed");
        Check(ColonyCoins() == beforeCoins, "beginning native landing does not credit proceeds");
        FramePosition(alternate.getPosition(), 30f);
        yield return SettleCamera();
        yield return Capture(Path.Combine(Scratch, "return-landing-" + RunId + ".png"));
        bool sawUnload = false;
        var returnTrace = new FlightTrace(trading, "saved-voyage-return");
        float deadline = Time.realtimeSinceStartup + FlightTimeout;
        for (int step = 0; step < FlightMaxSteps && FleetPhase(trading) != "Docked"
            && Time.realtimeSinceStartup < deadline; step++)
        {
            returnTrace.Step();
            sawUnload |= FleetPhase(trading) == "Unloading";
            yield return null;
        }
        returnTrace.End();
        Check(FleetPhase(trading) == "Docked" && Native(trading) == arrival && arrival.isLanded(),
            "real native landing callbacks and unload updates finish docked");
        Check(Units(trading) == expectedCargo.Count && !Resources.Any(r => !r.isDestroyed()
            && !beforeResources.Contains(r.getId())), "arrival retains all physical goods aboard");
        if (expectedCargo.Count > 0)
            ApiSuccess(Call(Mod("TradingFleet"), "Unload", trading, null), "Unload all");
        Check(Units(trading) == 0 && (int)Field(trading, "Coins") == 0,
            "unload clears delivered cargo and outstanding coin credit");
        Check(ColonyCoins() == beforeCoins + expectedCoins, "colony receives precisely the saved-seed proceeds once");
        var spawned = Resources.Where(r => !r.isDestroyed() && !beforeResources.Contains(r.getId())).ToArray();
        Check(PhysicalUnits(spawned).SequenceEqual(expectedCargo),
            "physical returned crates exactly match subtype, value, condition and native durability manifest");
        if (expectedCoins == 0) Info("COVERAGE LIMIT saved seed produced zero coins; positive-credit case not established");
        if (expectedCargo.Count == 0) Info("COVERAGE LIMIT saved seed returned no crates; nonempty unloading not established");
        Info("RETURN OBSERVATION intermediate Unloading visible=" + sawUnload
            + ", crates=" + expectedCargo.Count + ", coins=" + expectedCoins);
        int countAfter = Resources.Count(r => !r.isDestroyed());
        int coinsAfter = ColonyCoins();
        int nativeAfter = NativeShips.Count(s => s.GetType().Name == "OwnedTradingShip");
        for (int step = 0; step < 30; step++) Advance(1f);
        Check(ColonyCoins() == coinsAfter && Resources.Count(r => !r.isDestroyed()) == countAfter
            && NativeShips.Count(s => s.GetType().Name == "OwnedTradingShip") == nativeAfter
            && Units(trading) == 0 && (int)Field(trading, "Coins") == 0
            && (int)Field(trading, "Voyages") == voyages + 1,
            "extra docked ticks produce no duplicate coins, cargo, models or voyage resolution");
        Check(!(bool)Call(arrival, "canTakeOff"), "returned ship stays docked until a new dispatch");
        FrameShip(arrival);
        yield return SettleCamera();
        yield return Capture(Path.Combine(Scratch, "return-docked-" + RunId + ".png"));
        yield return CaptureWindow(game, trading, "reload-returned-ship-window");
        Info("RETURN INTEGRATION COMPLETE; no fixture save/expected data was overwritten; no physical hauling claim");
    }
    private static IEnumerator RapidExportClicks(GameStateGame game, object ship, ResourceType metal)
    {
        var gui = (GameGui)Field(game, "mGameGui");
        Call(Mod("TradingFleetUi"), "Open", ship);
        try
        {
            var window = gui.getWindow();
            window.getRootItem().getChildren().OfType<GuiLabelItem>()
                .Single(l => l.getText().StartsWith("Choose exports", StringComparison.Ordinal)).invokeCallback();
            for (int page = 0; page < ResourceTypeList.get().Count; page++)
            {
                yield return null;
                Check(gui.getWindow() != window, "navigation completes at the next render");
                window = gui.getWindow();
                var rows = window.getRootItem().getChildren().OfType<GuiRowItem>();
                var row = rows.FirstOrDefault(r => r.getChildren().OfType<GuiLabelItem>()
                    .Any(l => l.getIcon() == metal.getIcon()));
                if (row != null)
                {
                    var selector = row.getChildren().OfType<GuiAmountSelector>().Single();
                    for (int i = 0; i < 8; i++) selector.onPlus();
                    window.update();
                    Check(gui.getWindow() == window && selector.getCurrent() == 8,
                        "eight rapid increments survive update without replacing the page");
                    var draft = Call(Field(window, "session"), "GetDraft", ship);
                    Check((int)((IDictionary)Field(draft, "Exports"))[metal.GetType().Name] == 8,
                        "export draft matches the visible selector");
                    yield return Capture(Path.Combine(Scratch, "exports-" + RunId + ".png"));
                    window.getRootItem().getChildren().OfType<GuiLabelItem>()
                        .Single(l => l.getText() == "Ship details").invokeCallback();
                    yield return null;
                    gui.getWindow().getRootItem().getChildren().OfType<GuiLabelItem>()
                        .Single(l => l.getText().StartsWith("Preferred returns", StringComparison.Ordinal)).invokeCallback();
                    yield return null;
                    var choices = gui.getWindow().getRootItem().getChildren().OfType<GuiLabelItem>()
                        .Where(l => l.getText().StartsWith("[ ]", StringComparison.Ordinal)).Take(2).ToArray();
                    foreach (var choice in choices) choice.invokeCallback();
                    Check(((List<string>)Field(draft, "Preferences")).Count == 2, "two preferences selected");
                    yield return Capture(Path.Combine(Scratch, "preferences-" + RunId + ".png"));
                    yield break;
                }
                var next = rows.SelectMany(r => r.getChildren()).OfType<GuiLabelItem>()
                    .Single(l => l.getText() == "Next");
                Check(next.getIcon() != ResourceList.StaticIcons.More, "next page does not use ellipsis");
                next.invokeCallback();
            }
            throw new InvalidOperationException("Metal not found on export pages.");
        }
        finally { gui.setWindow(null); }
    }

    private static IEnumerator BarterIntegration(GameStateGame game)
    {
        var ship = Fleet.Cast<object>().Single(s => FleetPhase(s) == "Docked");
        int style = (int)Field(ship, "Style");
        int oldSeed = (int)Field(ship, "Seed");
        int voyages = (int)Field(ship, "Voyages");
        var metal = ResourceTypeList.find<Metal>();
        var fuel = ResourceTypeList.find("SolidRocketFuel");
        var purchase = ResourceTypeList.find<Starch>();
        const int exports = 12, fuelUnits = 1, commission = 20;
        Info("FIXTURE INTERVENTION after exact saved-state/first-return comparisons: "
            + "supply 12 physical metal and 1 fuel as needed, dispatch a second voyage "
            + "preferring Starch, and choose a diagnostic seed from 1..64 "
            + "to guarantee positive coins and imported crates. No save/expected file changes.");
        EnsureStock(ship, metal, exports);
        EnsureStock(ship, fuel, fuelUnits);
        yield return RapidExportClicks(game, ship, metal);
        ApiSuccess(Call(Mod("TradingFleet"), "Dispatch", ship, Exports(metal, exports),
            fuelUnits, commission, new List<string> { purchase.GetType().Name }), "barter diagnostic Dispatch");
        Check(FleetPhase(ship) == "LoadingCargo", "purchase voyage uses ordinary loading phase");
        Deliver(ship, 100);
        Check(Units(ship) == exports + fuelUnits, "purchase voyage receives all physical exports plus fuel");
        var departureTrace = new FlightTrace(ship, "purchase-departure");
        float deadline = Time.realtimeSinceStartup + FlightTimeout;
        for (int step = 0; step < FlightMaxSteps && FleetPhase(ship) != "Trading"
            && Time.realtimeSinceStartup < deadline; step++)
        {
            departureTrace.Step();
            yield return null;
        }
        departureTrace.End();
        Check(FleetPhase(ship) == "Trading" && Native(ship) == null, "purchase voyage reaches orbit through native takeoff");
        Check(Units(ship) == exports && !((IEnumerable)Field(ship, "Cargo")).Cast<object>()
            .Any(c => (string)Field(c, "Type") == "SolidRocketFuel"),
            "fuel is consumed separately from the twelve-unit trade hold");

        object quote = null;
        int chosenSeed = 0;
        for (int candidate = 1; candidate <= 64; candidate++)
        {
            var trial = Call(Mod("TradingFleet"), "Quote", ship, unchecked(candidate + voyages * 104729));
            bool imported = ((IEnumerable)Field(trial, "Cargo")).Cast<object>()
                .Any(c => (string)Field(c, "Type") == purchase.GetType().Name && (int)Field(c, "Count") > 0);
            if ((int)Field(trial, "Coins") > 0 && imported && (int)Field(trial, "Sold") < exports)
            {
                chosenSeed = candidate;
                quote = trial;
                break;
            }
        }
        Check(quote != null, "bounded diagnostic seed search supplies positive proceeds and purchases");
        Set(ship, "Seed", chosenSeed);
        Info("FIXTURE diagnostic seed old=" + oldSeed + " new=" + chosenSeed
            + "; saved seed was independently verified before this intervention");
        var expected = ManifestUnits((IEnumerable)Field(quote, "Cargo"));
        int expectedCoins = (int)Field(quote, "Coins");
        int sold = (int)Field(quote, "Sold");
        int importedUnits = ((IEnumerable)Field(quote, "Cargo")).Cast<object>()
            .Where(c => (string)Field(c, "Type") == purchase.GetType().Name).Sum(c => (int)Field(c, "Count"));
        int unsold = exports - sold;
        Check(expectedCoins > 0 && importedUnits > 0 && expected.Count >= unsold + importedUnits
            && expected.Count <= 30, "return includes preferred goods, unsold cargo and coins");
        int beforeCoins = ColonyCoins();
        var beforeResources = new HashSet<int>(Resources.Where(r => !r.isDestroyed()).Select(r => r.getId()));
        Advance((float)Field(ship, "Remaining") + .01f);
        Check(FleetPhase(ship) == "Waiting" && ColonyCoins() == beforeCoins,
            "positive sale proceeds remain pending before return landing");
        Check((int)Field(ship, "Coins") == expectedCoins
            && ManifestUnits((IEnumerable)Field(ship, "Cargo")).SequenceEqual(expected),
            "real lifecycle stores the positive coin and purchase quote exactly");
        Advance(.01f);
        Check(FleetPhase(ship) == "Landing" && Native(ship) != null, "purchase return uses native landing");
        var arrival = Native(ship);
        bool checkedDoorGate = false;
        var purchaseTrace = new FlightTrace(ship, "purchase-return");
        deadline = Time.realtimeSinceStartup + FlightTimeout;
        for (int step = 0; step < FlightMaxSteps && FleetPhase(ship) != "Docked"
            && Time.realtimeSinceStartup < deadline; step++)
        {
            purchaseTrace.Step();
            if (!arrival.isLanded())
            {
                bool gated = ColonyCoins() == beforeCoins
                    && !Resources.Any(r => !r.isDestroyed() && !beforeResources.Contains(r.getId()));
                if (!gated || !checkedDoorGate)
                    Check(gated, "landing/closed-door ship cannot credit coins or create import crates");
                checkedDoorGate = true;
            }
            yield return null;
        }
        purchaseTrace.End();
        Check(checkedDoorGate && FleetPhase(ship) == "Docked" && arrival.isLanded(),
            "positive purchase return waits for native landed readiness before completing");
        Check(Units(ship) == expected.Count && (int)Field(ship, "Coins") == 0, "return credits only coins");
        var gui = (GameGui)Field(game, "mGameGui");
        Call(Mod("TradingFleetUi"), "Open", ship);
        try
        {
            gui.getWindow().getRootItem().getChildren().OfType<GuiLabelItem>()
                .Single(l => l.getText().StartsWith("Manifest / unload", StringComparison.Ordinal)).invokeCallback();
            yield return null;
            yield return Capture(Path.Combine(Scratch, "unload-" + RunId + ".png"));
        }
        finally { gui.setWindow(null); }
        var starch = ((IEnumerable)Field(ship, "Cargo")).Cast<object>()
            .Single(c => (string)Field(c, "Type") == purchase.GetType().Name);
        ApiSuccess(Call(Mod("TradingFleet"), "Unload", ship, starch), "Unload preferred stack");
        Check(Units(ship) == expected.Count - importedUnits, "only preferred stack unloaded");
        EnsureStock(ship, fuel, 1);
        foreach (var resource in Resources.Where(r => r.getResourceType() == fuel && !r.isDestroyed()))
            beforeResources.Add(resource.getId());
        var empty = Exports(metal, 0);
        ApiSuccess(Call(Mod("TradingFleet"), "Dispatch", ship, empty, 1, 20, new List<string>()), "Resell");
        Check(((IList)Field(ship, "Order")).Count == 1, "resale requests only fuel");
        ApiSuccess(Call(Mod("TradingFleet"), "Cancel", ship), "Cancel resale");
        Check(Units(ship) == expected.Count - importedUnits, "cancel preserves retained cargo");
        ApiSuccess(Call(Mod("TradingFleet"), "Unload", ship, null), "Unload remaining cargo");
        Check(ColonyCoins() == beforeCoins + expectedCoins, "positive purchase proceeds credited exactly once");
        var actual = Resources.Where(r => !r.isDestroyed() && !beforeResources.Contains(r.getId())).ToArray();
        Check(PhysicalUnits(actual).SequenceEqual(expected), "Resource.create returns exact purchased and unsold physical crates with metadata");
        Check(actual.Count(r => r.getResourceType() == purchase) == importedUnits
            && actual.Count(r => r.getResourceType() == metal) >= unsold && actual.Length <= 30,
            "physical imports and unsold exports conserve the thirty-unit hold capacity");
        Check(actual.Where(r => r.getResourceType() == purchase).All(r => r.getSubtype() == ResourceSubtype.None
            && Mathf.Abs(((Indicator)Field(r, "mConditionIndicator")).getValue() - 1f) < .0001f
            && Convert.ToInt32(Field(r, "mDurability"), Culture) == 0),
            "purchased native resources have normal subtype, condition and durability");
        var afterIds = Resources.Where(r => !r.isDestroyed()).Select(r => r.getId()).OrderBy(id => id).ToArray();
        int afterCoins = ColonyCoins();
        for (int step = 0; step < 60; step++) Advance(1f);
        Check(ColonyCoins() == afterCoins
            && Resources.Where(r => !r.isDestroyed()).Select(r => r.getId()).OrderBy(id => id).SequenceEqual(afterIds)
            && (int)Field(ship, "Voyages") == voyages + 1
            && (int)Field(ship, "Style") == style,
            "extra ticks cannot duplicate positive proceeds, purchased crates or voyage completion");
        FrameShip(arrival);
        yield return SettleCamera();
        yield return Capture(Path.Combine(Scratch, "purchase-return-" + RunId + ".png"));
        yield return CaptureWindow(game, ship, "reload-purchased-cargo-window");
        Info("POSITIVE PURCHASE RETURN COMPLETE coins=" + expectedCoins + " imports=" + importedUnits
            + " unsold=" + unsold + "; native receipts/flight/imports tested, physical hauling remains separate");
    }
    private static void CheckOld()
    {
        Check(Characters.Count > 0, "copied old colony loads with crew");
        Check(Fleet.Count == 0 && !NativeShips.Any(s => s.GetType().Name == "OwnedTradingShip"),
            "old save creates no fleet or owned native ships");
        Check(!TechManager.getInstance().isAcquired(TechList.find("TechOrbitalShipbuilding"))
            && !TechManager.getInstance().isAcquired(TechList.find("TechSolidPropellant")),
            "old save grants neither new patent");
    }
    // Optional helper files share this assembly and expose Run(GameStateGame).
    // Dedicated phases require their helper; combined reload logs an explicit
    // omission while a helper is not yet available. Never report an absent
    // focused diagnostic as successful.
    private static IEnumerator RunHelper(string name, GameStateGame game, bool required)
    {
        var helper = AccessTools.TypeByName(name);
        if (helper == null)
        {
            if (required) throw new MissingMemberException(name + " is not compiled into this diagnostic.");
            Info("NOT RUN " + name + ": helper is not compiled into this diagnostic");
            yield break;
        }
        Info("BEGIN " + name + " phase=" + Phase);
        var checks = Call(helper, "Run", game) as IEnumerator;
        if (checks == null)
            throw new MissingMethodException(name, "Run(GameStateGame) returning IEnumerator");
        yield return checks;
        Info("COMPLETE " + name + "; consult its assertions for coverage");
    }
    private static IEnumerator Execute(GameStateGame game)
    {
        float deadline = Time.realtimeSinceStartup + 90;
        while (CameraManager.getInstance().isCinematic() && Time.realtimeSinceStartup < deadline) yield return null;
        Check(!CameraManager.getInstance().isCinematic(), "landing/loading cinematic finished before deadline");
        TimeManager.getInstance().pause();
        if (Phase == "flight-save" || Phase == "flight-reload")
        {
            var helper = AccessTools.TypeByName("FlightChecks");
            if (helper == null) throw new MissingMemberException("FlightChecks is not compiled into this diagnostic.");
            string method = Phase == "flight-save" ? "Save" : "Reload";
            Info("FOCUSED FLIGHT " + method + "; bypassing ordinary content/expected.xml/return/art/hauling branches");
            var checks = Call(helper, method, game, Scratch) as IEnumerator;
            if (checks == null) throw new MissingMethodException("FlightChecks", method + "(GameStateGame, string)");
            yield return checks;
            Complete("ALL PASS " + Phase);
            yield break;
        }
        Registration();
        if (Phase == "old") CheckOld();
        else if (Phase == "hauling")
        {
            CheckReload();
            Info("FOCUSED HAULING: original saved fixture verified; return/purchase integration intentionally not rerun");
            yield return RunHelper("HaulingChecks", game, true);
        }
        else if (Phase == "reload")
        {
            CheckReload();
            if (Scope == "full")
            {
                yield return ReturnIntegration(game);
                yield return BarterIntegration(game);
                // Visual checks, when supplied, run before physical hauling
                // deliberately unpauses/mutates the disposable colony.
                yield return RunHelper("ArtChecks", game, false);
                yield return RunHelper("HaulingChecks", game, false);
            }
        }
        else
        {
            ContentNew(game);
            if (Scope == "full")
            {
                Contracts();
                yield return Styles();
                yield return LifecycleNew();
            }
            yield return new WaitForEndOfFrame();
            Expected = Snapshot();
            SaveAllowed = true;
            try { game.saveGame(SavePath); }
            finally { SaveAllowed = false; }
            Check(File.Exists(SavePath), "explicit scratch save written");
            // Compare the live state after save: serialization must not replay rewards.
            var after = Snapshot();
            foreach (string section in new[] { "fleet", "machines", "resources", "native", "patents" })
                Check(after.DocumentElement[section].OuterXml == Expected.DocumentElement[section].OuterXml,
                    "save does not mutate " + section);
            Expected.Save(ExpectedPath);
            Info("SAVE READY " + SavePath + "; fresh-process reload still required");
        }
        yield return new WaitForEndOfFrame();
        var capture = Path.Combine(Scratch, "phase-" + Phase + "-" + RunId + ".png");
        ScreenCapture.CaptureScreenshot(capture);
        yield return null;
        yield return null;
        Info("CAPTURE REQUESTED " + capture + "; not a visual acceptance result");
        Complete(Scope == "full" ? "ALL PASS " + Phase : "PASS CONTENT " + Phase + "; lifecycle NOT RUN");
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
        float deadline = Time.realtimeSinceStartup + 600;
        while (stack.Count > 0 && !Finished)
        {
            object next = null;
            bool moved = false;
            Exception error = null;
            try
            {
                if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("Harness exceeded 600 seconds.");
                moved = stack.Peek().MoveNext();
                if (moved) next = stack.Peek().Current;
            }
            catch (Exception ex) { error = ex; }
            if (error != null)
            {
                while (error is TargetInvocationException && error.InnerException != null) error = error.InnerException;
                Complete((error is MissingMemberException ? "BLOCKED CONTRACT " : "FAIL ") + error);
                yield break;
            }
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
        Info("TEST SESSION CLAIMED at title");
        try
        {
            if (Phase == "new" || Phase == "flight-save")
                GameManager.getInstance().setGameStateGameNew(711944, 0, false, null);
            else GameManager.getInstance().setGameStateGameLoad(
                Phase == "old" ? Path.Combine(Scratch, "old.sav") : SavePath, 0, null);
        }
        catch (Exception ex) { Complete("FAIL START " + ex); }
    }
}

[HarmonyPatch(typeof(GameStateTitle), "update")]
internal static class TradingChecksStart
{
    private static void Postfix() { TradingFleetRuntimeChecks.StartAtTitle(); }
}
[HarmonyPatch(typeof(Input), "get_anyKey")]
internal static class TradingChecksLoading
{
    private static void Postfix(ref bool __result)
    {
        if (TradingFleetRuntimeChecks.Claimed && !TradingFleetRuntimeChecks.Finished
            && GameManager.getInstance().getGameState() is GameStateGame
            && TradingFleetRuntimeChecks.Field(GameManager.getInstance(), "mState").ToString() == "Waiting")
            __result = true;
    }
}
[HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
internal static class TradingChecksBegin
{
    private static void Prefix()
    {
        if (TradingFleetRuntimeChecks.Claimed && TradingFleetRuntimeChecks.Phase != "new"
            && TradingFleetRuntimeChecks.Phase != "flight-save")
            TimeManager.getInstance().pause();
    }
    private static void Postfix(GameStateGame __instance)
    {
        if (!TradingFleetRuntimeChecks.Claimed || TradingFleetRuntimeChecks.Running
            || TradingFleetRuntimeChecks.Finished) return;
        TradingFleetRuntimeChecks.Running = true;
        Object.FindObjectOfType<GameBehaviour>().StartCoroutine(TradingFleetRuntimeChecks.Guarded(__instance));
    }
}
[HarmonyPatch(typeof(Input), "GetKeyDown", new[] { typeof(KeyCode) })]
internal static class TradingChecksEscapeDown
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (TradingFleetRuntimeChecks.Claimed && !TradingFleetRuntimeChecks.Finished
            && key == KeyCode.Escape && !TradingFleetRuntimeChecks.EscDown
            && CameraManager.getInstance().getCinematic() is IntroCinemetic)
        { TradingFleetRuntimeChecks.EscDown = true; __result = true; }
    }
}
[HarmonyPatch(typeof(Input), "GetKeyUp", new[] { typeof(KeyCode) })]
internal static class TradingChecksEscapeUp
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (TradingFleetRuntimeChecks.Claimed && !TradingFleetRuntimeChecks.Finished
            && key == KeyCode.Escape && TradingFleetRuntimeChecks.EscDown && !TradingFleetRuntimeChecks.EscUp)
        { TradingFleetRuntimeChecks.EscUp = true; __result = true; }
    }
}
[HarmonyPatch(typeof(GameStateGame), "updateAutoSave")]
internal static class TradingChecksNoAutosave
{
    private static bool Prefix() { return !TradingFleetRuntimeChecks.Claimed; }
}
[HarmonyPatch(typeof(GameStateGame), "saveGame")]
internal static class TradingChecksScratchSaveOnly
{
    private static bool Prefix(string path)
    {
        if (!TradingFleetRuntimeChecks.Claimed) return true;
        return TradingFleetRuntimeChecks.SaveAllowed
            && String.Equals(Path.GetFullPath(path), TradingFleetRuntimeChecks.SavePath, StringComparison.OrdinalIgnoreCase);
    }
}
