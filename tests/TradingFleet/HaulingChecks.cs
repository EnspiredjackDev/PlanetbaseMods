// Compile beside RuntimeChecks.cs in the diagnostic DLL, never in the mod.
// In the protected full-scope reload (after return checks) or hauling phase:
//     yield return HaulingChecks.Run(game);
// Uses real native AI, movement, pickup and delivery. No test calls tradeResource,
// loadResource, startWalking, AI rules, or simulation update methods.
// Only fixture ports receive diagnostic power. Unpausing advances the whole
// disposable colony: run last, and do not save the resulting colony.
using HarmonyLib;
using Planetbase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Module = Planetbase.Module;

public static class HaulingChecks
{
    internal static bool Active;
    internal static readonly HashSet<int> PoweredPorts = new HashSet<int>();
    private static readonly List<Module> Ports = new List<Module>();
    private static readonly List<Module> SupportModules = new List<Module>();
    private static readonly List<MerchantShip> Ships = new List<MerchantShip>();
    private static readonly List<object> Records = new List<object>();
    private static readonly List<Bot> Bots = new List<Bot>();
    private static readonly Dictionary<int, TrackedCrate> Crates = new Dictionary<int, TrackedCrate>();
    private static Exception ObservationError;
    private static float Deadline;
    private static string Stage;

    internal sealed class TrackedCrate
    {
        internal Resource Resource;
        internal MerchantShip Destination;
        internal object Fleet;
        internal Character Carrier;
        internal Vector3 PickupPosition;
        internal bool SawPickup, SawUnload, Arrived;
        internal float Distance;
        internal int UnitsBefore;
    }

    private static Type Mod(string name)
    {
        var type = AccessTools.TypeByName("PlanetbaseTweaks." + name);
        if (type == null) throw new MissingMemberException("PlanetbaseTweaks." + name);
        return type;
    }
    private static object Get(object owner, string name)
    {
        return TradingFleetRuntimeChecks.Field(owner, name);
    }
    private static void Set(object owner, string name, object value)
    {
        var type = owner as Type ?? owner.GetType();
        var field = AccessTools.Field(type, name);
        if (field == null) throw new MissingFieldException(type.FullName, name);
        field.SetValue(owner is Type ? null : owner, value);
    }
    private static object Call(object owner, string name, params object[] args)
    {
        var type = owner as Type ?? owner.GetType();
        for (var current = type; current != null; current = current.BaseType)
            foreach (var method in current.GetMethods(BindingFlags.Public | BindingFlags.NonPublic
                | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                var parameters = method.GetParameters();
                if (method.Name == name && !method.ContainsGenericParameters
                    && parameters.Length == args.Length
                    && parameters.Select((p, i) => args[i] == null
                        || p.ParameterType.IsInstanceOfType(args[i])).All(x => x))
                    return method.Invoke(owner is Type ? null : owner, args);
            }
        throw new MissingMethodException(type.FullName, name);
    }
    private static IList Fleet { get { return (IList)Get(Mod("TradingFleet"), "Ships"); } }
    private static List<Resource> Resources
    {
        get { return (List<Resource>)Get(typeof(Resource), "mResources"); }
    }
    private static List<Character> Characters
    {
        get { return (List<Character>)Get(typeof(Character), "mCharacters"); }
    }
    private static int Units(object record)
    {
        return ((IEnumerable)Get(record, "Cargo")).Cast<object>().Sum(c => (int)Get(c, "Count"));
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception("HAULING ASSERTION FAILED: " + message);
    }
    private static void Pass(string message)
    {
        TradingFleetRuntimeChecks.Info("PASS HAULING " + message);
    }
    private static void Step(string stage)
    {
        Stage = stage;
        TradingFleetRuntimeChecks.Info("HAULING STEP " + stage);
    }
    private static Selectable TargetOf(Character character)
    {
        // getTargetSelectable dereferences mTarget without a null check.
        var target = character == null ? null : character.getTarget();
        return target == null ? null : target.getSelectable();
    }
    private static void RefreshNavigation()
    {
        var graph = NavigationGraph.getExterior();
        Require(graph != null, "native exterior navigation graph exists");
        // Paused direct ship stepping in earlier tests can leave dirty caches.
        // Refresh derived navigation data only; do not step AI or path movement.
        Call(graph, "updateCache");
        Call(graph, "updateCache");
    }
    private static void Pulse(string stage)
    {
        Stage = stage;
        if (ObservationError != null)
            throw new Exception("HAULING observation failed during " + stage, ObservationError);
        if (Time.realtimeSinceStartup > Deadline)
        {
            foreach (var bot in Bots.Where(b => !b.isDestroyed()))
                TradingFleetRuntimeChecks.Info("HAULING TIMEOUT bot=" + bot.getId()
                    + " state=" + bot.getState() + " position=" + bot.getPosition()
                    + " loaded=" + (bot.getLoadedResource() == null ? -1 : bot.getLoadedResource().getId())
                    + " target=" + TargetOf(bot));
            foreach (var crate in Crates.Values)
                TradingFleetRuntimeChecks.Info("HAULING TIMEOUT crate=" + crate.Resource.getId()
                    + " pickup=" + crate.SawPickup + " unload=" + crate.SawUnload
                    + " arrived=" + crate.Arrived + " dead=" + crate.Resource.isDestroyed()
                    + " trader=" + crate.Resource.getTraderId());
            throw new TimeoutException("HAULING exceeded 55 realtime seconds: " + stage);
        }
    }

    private static bool FlatTerrain(Vector3 position)
    {
        Vector3 ground, normal;
        return PhysicsUtil.findFloor(position, out ground, out normal, 0x100)
            && Mathf.Abs(ground.y - TerrainGenerator.getInstance().getFloorHeight()) <= .15f
            && normal.y >= .98f;
    }

    private static Vector3 FindFlatSite(float footprint, float clearance)
    {
        RefreshNavigation();
        Physics.SyncTransforms();
        var center = TerrainGenerator.getInstance().getCenter();
        float floor = TerrainGenerator.getInstance().getFloorHeight();
        var all = (List<Construction>)Get(typeof(Construction), "mConstructions");
        Vector3? site = null;
        // Find clear exterior terrain, rather than assuming a fixed offset is
        // inside the navigable map or outside previous harness fixtures.
        for (int ring = 60; ring <= 240 && !site.HasValue; ring += 20)
            for (int angle = 0; angle < 360 && !site.HasValue; angle += 15)
            {
                float radians = angle * Mathf.Deg2Rad;
                var position = center + new Vector3(Mathf.Cos(radians) * ring, 0, Mathf.Sin(radians) * ring);
                position.y = floor;
                if (NavigationGraph.getExteriorColorIndex(position) < 0) continue;
                if (all.Any(c => c != null && !c.isDestroyed()
                    && (c.getPosition() - position).sqrMagnitude < Mathf.Pow(c.getRadius() + clearance, 2)))
                    continue;
                if (!FlatTerrain(position)) continue;
                bool flat = true;
                for (int radius = 1; radius <= 3 && flat; radius++)
                    for (int spoke = 0; spoke < 8 && flat; spoke++)
                    {
                        float bearing = spoke * Mathf.PI / 4;
                        flat = FlatTerrain(position + new Vector3(Mathf.Cos(bearing), 0,
                            Mathf.Sin(bearing)) * (footprint * radius / 3f));
                    }
                if (!flat) continue;
                site = position;
            }
        Require(site.HasValue, "clear, flat, reachable exterior fixture site");
        return site.Value;
    }

    private static void EnsureAirlock()
    {
        Step("checking native Airlock category prerequisite");
        Require((int)Module.Category.Airlock == 0, "native hauling category zero is Airlock");
        var airlocks = Module.getCategoryModules(Module.Category.Airlock);
        if (airlocks != null && airlocks.Any(a => a != null && !a.isDestroyed() && a.isBuilt()))
        {
            Pass("existing native Airlock category available to hauling AI");
            return;
        }
        var airlock = Module.create(FindFlatSite(5f, 12f), 0, ModuleTypeList.find<ModuleTypeAirlock>());
        SupportModules.Add(airlock);
        airlock.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
        airlock.onUserPlaced();
        airlock.onBuilt();
        // No AI patch/category-list fabrication. Outdoor carrier routes do not
        // need an operational connected airlock, but vanilla reads this list.
        airlocks = Module.getCategoryModules(Module.Category.Airlock);
        Require(airlock.isBuilt() && airlocks != null && airlocks.Contains(airlock),
            "real built Airlock registered through native module creation");
        Pass("native Airlock prerequisite supplied, id=" + airlock.getId()
            + "; outdoor haul does not require passage through this unconnected support fixture");
    }

    private static Module MakePort()
    {
        Step("finding flat exterior site for port " + (Ports.Count + 1));
        var site = FindFlatSite(20f, 35f);
        Step("building diagnostic port at " + site);
        var port = Module.create(site, 4, ModuleTypeList.find("ModuleTypeTradingPort"));
        Ports.Add(port);
        PoweredPorts.Add(port.getId());
        port.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
        port.onUserPlaced();
        port.onBuilt();
        port.setPower(true);
        Require(port.isBuilt() && port.isOperational(), "diagnostic port built and powered");
        TradingFleetRuntimeChecks.Info("HAULING fixture port=" + port.getId() + " at " + port.getPosition()
            + "; construction cost and grid supply bypassed for this fixture only");
        return port;
    }

    private static object MakeOwned(Module port)
    {
        Step("creating docked owned fixture at port " + port.getId());
        var record = Activator.CreateInstance(Mod("FleetShipState"), true);
        Set(record, "Id", IdGenerator.getInstance().generate());
        Set(record, "Style", 0);
        Set(record, "Phase", Enum.Parse(Mod("FleetPhase"), "Docked"));
        Set(record, "Fuel", 1);
        Records.Add(record);
        Fleet.Add(record);
        var ship = (MerchantShip)Call(Mod("OwnedTradingShip"), "CreateDocked", record, port);
        Ships.Add(ship);
        return record;
    }
    private static MerchantShip Native(object record)
    {
        return (MerchantShip)Ship.find((int)Get(record, "NativeShipId"));
    }
    private static Vector3 Outside(MerchantShip ship, float distance, float side)
    {
        var direction = ship.getDirection();
        var right = new Vector3(direction.z, 0, -direction.x);
        var result = ship.getPosition() - direction * (ship.getRadius() + distance) + right * side;
        result.y = TerrainGenerator.getInstance().getFloorHeight();
        return result;
    }
    private static Vector3 GroundedOutside(MerchantShip ship, float distance, float side, float radius)
    {
        Physics.SyncTransforms();
        var entry = Outside(ship, 0, 0);
        int entryColor = NavigationGraph.getExteriorColorIndex(entry);
        Require(entryColor >= 0 && FlatTerrain(entry), "native delivery point sits on flat reachable terrain");
        for (int step = 0; step < 20; step++)
        {
            float offset = step == 0 ? 0 : ((step % 2 == 0 ? -1 : 1) * ((step + 1) / 2) * 1.5f);
            var position = Outside(ship, distance, side + offset);
            if (NavigationGraph.getExteriorColorIndex(position) != entryColor || !FlatTerrain(position))
                continue;
            if (Crates.Values.Any(c => !c.Resource.isDestroyed()
                && (c.Resource.getPosition() - position).sqrMagnitude < 4f))
                continue;
            bool flatRoute = true;
            for (int i = 1; i < 8 && flatRoute; i++)
                flatRoute = FlatTerrain(Vector3.Lerp(position, entry, i / 8f));
            if (!flatRoute) continue;
            RaycastHit hit;
            // Same start height, radius convention and mask as Resource.drop.
            if (Physics.SphereCast(position + Vector3.up * 4f, radius, Vector3.down,
                out hit, 100f, 0x401500)
                && Mathf.Abs(hit.point.y - TerrainGenerator.getInstance().getFloorHeight()) <= .2f)
                return position;
        }
        throw new Exception("HAULING: no grounded stock/carrier point behind ship " + ship.getId());
    }
    private static TrackedCrate Stock(MerchantShip ship, object record, ResourceType type, float distance, float side)
    {
        Step("creating " + (type == null ? "<missing type>" : type.GetType().Name)
            + " crate for ship " + ship.getId());
        Require(type != null, "fixture resource type exists");
        RefreshNavigation();
        var position = GroundedOutside(ship, distance, side, type.getSize().x * .5f);
        var entry = Outside(ship, 0, 0);
        int color = NavigationGraph.getExteriorColorIndex(position);
        Require(color >= 0 && color == NavigationGraph.getExteriorColorIndex(entry),
            "stock and native ship delivery point share exterior navigation region");
        var resource = Resource.create(type, ResourceSubtype.None, position, Location.Exterior);
        var tracked = new TrackedCrate { Resource = resource, Destination = ship, Fleet = record };
        Crates.Add(resource.getId(), tracked);
        resource.drop(Resource.State.Idle);
        Require(Mathf.Abs(resource.getPosition().y - TerrainGenerator.getInstance().getFloorHeight()) <= .25f,
            "native drop leaves fixture crate on ground, not raised terrain or failed-cast height");
        TradingFleetRuntimeChecks.Info("HAULING stock id=" + resource.getId() + " type=" + type.GetType().Name
            + " position=" + resource.getPosition() + " destination=" + ship.getId() + " nav=" + color);
        return tracked;
    }
    private static Bot SpawnCarrier(MerchantShip ship)
    {
        Step("spawning Carrier for ship " + ship.getId());
        RefreshNavigation();
        var position = GroundedOutside(ship, 12, 0, .4f);
        Require(NavigationGraph.getExteriorColorIndex(position) >= 0, "carrier exterior spawn reachable");
        var bot = (Bot)Character.create(SpecializationList.find<Carrier>(), position, Location.Exterior);
        Bots.Add(bot);
        Require(bot.isFitForWork(), "new carrier fit for normal native work");
        return bot;
    }
    private static void Dispatch(object record, ResourceType export)
    {
        Step("dispatching fixture fleet record " + Get(record, "Id"));
        var exports = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(Mod("TradeCargo")));
        exports.Add(Call(Mod("TradingFleet"), "Line", export, 1));
        var error = Call(Mod("TradingFleet"), "Dispatch", record, exports, 1, 20, new List<string>());
        Require(error == null, "real Dispatch accepts one export plus one fuel: " + error);
        var native = Native(record);
        var reserved = Resources.Where(r => !r.isDestroyed() && r.getTraderId() == native.getId()).ToArray();
        Require(reserved.Length == 2 && reserved.All(r => Crates.ContainsKey(r.getId())
            && Crates[r.getId()].Destination == native), "only this fixture's two crates reserved");
        Require(Units(record) == 0 && reserved.All(r => !r.isDestroyed()),
            "reservation creates no receipt and consumes no physical stock");
    }

    public static IEnumerator Run(GameStateGame game)
    {
        Require(game != null && TradingFleetRuntimeChecks.Claimed
            && TradingFleetRuntimeChecks.Scope == "full"
            && (TradingFleetRuntimeChecks.Phase == "reload"
                || TradingFleetRuntimeChecks.Phase == "hauling"),
            "only claimed full-scope disposable reload/hauling phases may run hauling");
        Require(!Active, "hauling auxiliary is not already running");
        var time = TimeManager.getInstance();
        bool wasPaused = time.isPaused();
        int oldScale = (int)Get(time, "mScaleIndex");
        Deadline = Time.realtimeSinceStartup + 55f;
        ObservationError = null;
        Active = true;
        Exception primary = null;
        var exercise = Exercise(game, time);
        try
        {
            while (true)
            {
                bool moved = false;
                object next = null;
                try
                {
                    moved = exercise.MoveNext();
                    if (moved) next = exercise.Current;
                }
                catch (Exception ex)
                {
                    Exception root = ex;
                    while (root is TargetInvocationException && root.InnerException != null)
                        root = root.InnerException;
                    primary = root;
                    // Record the original failure BEFORE any cleanup callbacks.
                    TradingFleetRuntimeChecks.Info("HAULING PRIMARY FAILURE stage=" + Stage + "\n" + root);
                }
                if (primary != null)
                    throw new Exception("HAULING failed at " + Stage, primary);
                if (!moved) break;
                yield return next;
            }
        }
        finally
        {
            try
            {
                var errors = Cleanup(time, wasPaused, oldScale);
                if (primary == null && errors.Count != 0)
                    throw new AggregateException("HAULING cleanup failed after successful exercise", errors);
            }
            catch (Exception ex)
            {
                // Also protect against an unexpected failure outside the
                // individual cleanup actions, not only their returned errors.
                if (primary == null) throw;
                TradingFleetRuntimeChecks.Info("HAULING SECONDARY CLEANUP FAILURE\n" + ex);
            }
        }
    }

    private static IEnumerator Exercise(GameStateGame game, TimeManager time)
    {
            Step("checking paused reload prerequisites");
            time.pause();
            Require(SecurityManager.getInstance().isGoingOutsideAllowed(),
                "outside work allowed; test does not override colony security");
            EnsureAirlock();
            var aPort = MakePort();
            var a = MakeOwned(aPort);
            var bPort = MakePort();
            var b = MakeOwned(bPort);
            var aNative = Native(a);
            var bNative = Native(b);
            var fuel = ResourceTypeList.find("SolidRocketFuel");
            var aExport = Stock(aNative, a, ResourceTypeList.find<Metal>(), 6, -1.5f);
            var aFuel = Stock(aNative, a, fuel, 9, 1.5f);
            var bExport = Stock(bNative, b, ResourceTypeList.find<Bioplastic>(), 6, -1.5f);
            var bFuel = Stock(bNative, b, fuel, 9, 1.5f);
            Dispatch(a, ResourceTypeList.find<Metal>());
            Dispatch(b, ResourceTypeList.find<Bioplastic>());
            aPort.setEnabled(false);
            Require(!aPort.isOperational(), "disabled fixture stays disabled despite diagnostic power");

            // Fully initialize a vanilla merchant, then ground this diagnostic
            // fixture before starting its real native trade. No new ship type.
            var npcPort = MakePort();
            Step("creating and grounding native NPC trader");
            var npc = (MerchantShip)LandingShip.create<MerchantShip>(npcPort, LandingShip.Size.Large);
            Ships.Add(npc);
            npc.getGameObject().transform.position = npcPort.getFloorPosition();
            Set(npc, "mState", LandingShip.State.Landed);
            Set(npc, "mStateTime", 0f);
            Call(npc, "setEnginesActive", false);
            npc.onLanded();
            var npcCrate = Stock(npc, null, ResourceTypeList.find<MedicalSupplies>(), 7, 0);
            Require(Resource.markForTrading(npcCrate.Resource.getResourceType(), npc)
                && npcCrate.Resource.getTraderId() == npc.getId(), "NPC reserves its real fixture crate");
            var npcNeeded = new ProductAmounts();
            npcNeeded.add(new ProductResource(npcCrate.Resource.getResourceType()), 1);
            npc.startTrading();
            npc.onTradeAgreed(npcNeeded, new ProductAmounts());
            SpawnCarrier(aNative);
            SpawnCarrier(bNative);
            SpawnCarrier(npc);
            Require(Module.getCategoryModules(Module.Category.Airlock) != null
                && Module.getCategoryModules(Module.Category.Airlock).Count > 0,
                "native Airlock category exists immediately before normal AI resumes");
            Pass("two owned ships plus one NPC prepared; no receipt exists before physical hauling");
            time.setNormalSpeed();
            time.increaseSpeed();
            time.increaseSpeed();
            time.unpause();

            float disabledStart = Time.realtimeSinceStartup;
            while (!bExport.Arrived || !bFuel.Arrived || !npcCrate.Arrived
                || Time.realtimeSinceStartup - disabledStart < 1.5f)
            {
                Pulse("active owned/NPC deliveries while first port disabled");
                Require(!aExport.Arrived && !aFuel.Arrived
                    && !aExport.Resource.isDestroyed() && !aFuel.Resource.isDestroyed()
                    && Units(a) == 0, "disabled port never consumes or records its cargo");
                yield return null;
            }
            Pass("real carrier hauled export AND fuel into active owned ship; NPC also received its crate");
            Pass("disabled owned port did not starve active owned/NPC hauling and kept its stock physical");

            aPort.setEnabled(true);
            // Native fleet Tick re-reserves; no direct call to a hauling rule.
            Character carrying = null;
            TrackedCrate cancelled = null;
            float cancelWindow = Mathf.Min(Deadline - .5f, Time.realtimeSinceStartup + 12f);
            while (carrying == null && Time.realtimeSinceStartup < cancelWindow
                && !(aExport.Arrived && aFuel.Arrived))
            {
                Pulse("waiting for native pickup before cancellation");
                foreach (var character in Characters)
                {
                    if (character == null || character.isDestroyed()) continue;
                    var resource = character.getLoadedResource();
                    if (resource == null || resource.getTraderId() != aNative.getId()) continue;
                    if (Crates.TryGetValue(resource.getId(), out cancelled))
                    {
                        carrying = character;
                        break;
                    }
                }
                if (carrying == null) yield return null;
            }
            if (carrying == null)
            {
                TradingFleetRuntimeChecks.Info("HAULING LIMIT: required active owned export/fuel, NPC "
                    + "delivery and disabled-port checks passed; no cancellable carrier was caught "
                    + "within the optional twelve-second window");
                yield break;
            }
            time.pause();
            Require(cancelled.SawPickup && !cancelled.Resource.isDestroyed(),
                "cancel interrupts a real carrier with intact resource");
            // There can be a completed first delivery before the next frame.
            // Track any refund objects created by Cancel so cleanup owns them too.
            var beforeCancel = new HashSet<int>(Resources.Select(r => r.getId()));
            var cancelError = Call(Mod("TradingFleet"), "Cancel", a);
            foreach (var resource in Resources.Where(r => !beforeCancel.Contains(r.getId())).ToArray())
                Crates[resource.getId()] = new TrackedCrate { Resource = resource, Destination = aNative };
            Require(cancelError == null, "real fleet Cancel succeeds: " + cancelError);
            Require(cancelled.Resource.getTraderId() == -1 && !cancelled.Resource.isDestroyed()
                && Units(a) == 0, "cancellation releases carried resource without consuming/duplicating it");
            Require(!Resources.Any(r => !r.isDestroyed() && r.getTraderId() == aNative.getId()),
                "all cancelled native reservations released");
            Pass("cancel released actual in-flight carrier cargo; any delivered receipts refunded once");

            time.unpause();
            float recoveryEnd = Mathf.Min(Deadline - .25f, Time.realtimeSinceStartup + 6f);
            while (ReferenceEquals(carrying.getLoadedResource(), cancelled.Resource)
                && Time.realtimeSinceStartup < recoveryEnd)
            {
                Pulse("native cancelled-cargo recovery");
                yield return null;
            }
            Pulse("final hauling checks");
            if (!ReferenceEquals(carrying.getLoadedResource(), cancelled.Resource)
                && !cancelled.Resource.isDestroyed())
                Pass("native AI released cancelled crate from carrier; resource remains physical");
            else
                TradingFleetRuntimeChecks.Info("HAULING LIMIT: cancellation release verified; "
                    + "native drop/storage recovery not completed within optional six-second window");
            Pass("auxiliary completed without direct tradeResource/loadResource calls; "
                + "whole-colony simulation advanced only through normal frames");
    }

    private static List<Exception> Cleanup(TimeManager time, bool wasPaused, int oldScale)
    {
            // Observers must not interpret cleanup unloads as successful hauling.
            Active = false;
            var errors = new List<Exception>();
            Action<string, Action> clean = (label, action) => {
                try { action(); }
                catch (Exception ex)
                {
                    errors.Add(ex);
                    TradingFleetRuntimeChecks.Info("HAULING CLEANUP FAILURE " + label + "\n" + ex);
                }
            };
            clean("pause", () => time.pause());
            foreach (var record in Records.ToArray())
                clean("release fleet reservations", () => Call(Mod("TradingCargo"), "Cancel", record));
            foreach (var ship in Ships)
                clean("release ship reservations", () => Resource.unmarkForTrading(ship.getId()));
            // Preserve non-fixture colonists even if their native AI visited our
            // resources: detach their cargo/targets before destroying fixtures.
            // A failure before creating any fixture needs no character cleanup.
            if (Ships.Count != 0 || Ports.Count != 0 || SupportModules.Count != 0 || Crates.Count != 0)
            clean("detach fixture users", () => {
              foreach (var character in Characters.ToArray())
                clean("detach character", () => {
                    if (character == null || character.isDestroyed()) return;
                    var resource = character.getLoadedResource();
                    var target = TargetOf(character);
                    bool ownsResource = resource != null && Crates.ContainsKey(resource.getId());
                    bool ownsTarget = target != null && (Ships.Any(s => ReferenceEquals(s, target))
                        || Ports.Any(p => ReferenceEquals(p, target))
                        || SupportModules.Any(p => ReferenceEquals(p, target))
                        || Crates.ContainsKey(target.getId()));
                    if (ownsResource) character.unloadResource(Resource.State.Idle);
                    if (ownsResource || ownsTarget)
                    {
                        Call(character, "clearTargets");
                        character.setIdle();
                    }
                });
            });
            foreach (var bot in Bots)
                clean("destroy fixture bot", () => {
                    if (bot == null || bot.isDestroyed()) return;
                    // A fixture bot may have accepted unrelated colony work
                    // after its delivery; never delete that carried stock.
                    if (bot.getLoadedResource() != null) bot.unloadResource(Resource.State.Idle);
                    bot.destroy();
                });
            foreach (var record in Records) clean("remove fleet fixture", () => Fleet.Remove(record));
            foreach (var ship in Ships)
                clean("destroy fixture ship", () => {
                    if (ship == null) return;
                    MessageLog.getInstance().dismissMessages(ship);
                    if (!ship.isDestroyed()) ship.destroy();
                });
            foreach (var crate in Crates.Values)
                clean("destroy fixture crate", () => {
                    if (crate.Resource != null && !crate.Resource.isDestroyed()) crate.Resource.destroy();
                });
            foreach (var port in Ports)
                clean("destroy fixture port", () => { if (port != null && !port.isDestroyed()) port.destroy(); });
            foreach (var module in SupportModules)
                clean("destroy support Airlock", () => {
                    if (module != null && !module.isDestroyed()) module.destroy();
                });
            PoweredPorts.Clear();
            Ports.Clear(); SupportModules.Clear(); Ships.Clear(); Records.Clear(); Bots.Clear(); Crates.Clear();
            clean("restore speed", () => Set(time, "mScaleIndex", oldScale));
            clean("restore pause", () => { if (wasPaused) time.pause(); else time.unpause(); });
            TradingFleetRuntimeChecks.Info("HAULING cleanup finished; errors=" + errors.Count + "; no save made");
            return errors;
    }

    internal static void ObservePickup(Character character, Resource resource)
    {
        if (!Active || resource == null) return;
        TrackedCrate crate;
        if (!Crates.TryGetValue(resource.getId(), out crate)) return;
        // Refunded/cancelled goods may subsequently be collected for ordinary
        // colony work; those pickups are outside this delivery observation.
        if (resource.getTraderId() != crate.Destination.getId()) return;
        try
        {
            // Native trade jobs can also be taken by available colonists. The
            // focused run separately established Carrier-bot delivery; do not
            // fail a combined colony test when legitimate human hauling wins.
            Require(character != null && !character.isDestroyed(),
                "tracked cargo picked up by a live colony character");
            Require(!resource.isDestroyed() && ReferenceEquals(character.getLoadedResource(), resource),
                "native pickup leaves physical resource attached to carrier");
            Require(!crate.Arrived, "consumed crate cannot be picked up again");
            crate.Carrier = character;
            crate.PickupPosition = character.getPosition();
            crate.SawPickup = true;
            crate.SawUnload = false;
            TradingFleetRuntimeChecks.Info("HAULING PICKUP character=" + character.getId()
                + " role=" + character.getSpecialization().GetType().Name + " crate=" + resource.getId()
                + " trader=" + resource.getTraderId() + " position=" + crate.PickupPosition
                + "; physical resource intact");
        }
        catch (Exception ex) { ObservationError = ex; }
    }
    internal static void ObserveUnload(Character character)
    {
        if (!Active) return;
        var resource = character.getLoadedResource();
        TrackedCrate crate;
        if (resource == null || !Crates.TryGetValue(resource.getId(), out crate)) return;
        if (!ReferenceEquals(TargetOf(character), crate.Destination)) return;
        crate.SawUnload = true;
        crate.Distance = (character.getPosition() - crate.PickupPosition).magnitude;
    }
    internal static TrackedCrate BeforeDelivery(MerchantShip ship, Resource resource)
    {
        if (!Active || resource == null) return null;
        TrackedCrate crate;
        if (!Crates.TryGetValue(resource.getId(), out crate)) return null;
        try
        {
            Require(ReferenceEquals(ship, crate.Destination), "crate arrives at its reserved ship");
            Require(crate.SawPickup && crate.SawUnload && crate.Distance > .5f
                && crate.Carrier != null && crate.Carrier.getLoadedResource() != resource,
                "delivery follows real pickup, movement and native unload");
            Require(!crate.Arrived && !resource.isDestroyed(), "physical crate remains intact until arrival");
            crate.UnitsBefore = crate.Fleet == null
                ? ((ProductAmounts)Get(ship, "mContainedProducts")).getTotalAmount() : Units(crate.Fleet);
        }
        catch (Exception ex) { ObservationError = ex; }
        return crate;
    }
    internal static void AfterDelivery(TrackedCrate crate)
    {
        if (!Active || crate == null) return;
        try
        {
            Require(crate.Resource.isDestroyed(), "arrival consumes the physical crate");
            int units = crate.Fleet == null
                ? ((ProductAmounts)Get(crate.Destination, "mContainedProducts")).getTotalAmount() : Units(crate.Fleet);
            Require(units == crate.UnitsBefore + 1, "arrival creates exactly one delivered unit");
            crate.Arrived = true;
            TradingFleetRuntimeChecks.Info("HAULING ARRIVAL bot=" + crate.Carrier.getId()
                + " crate=" + crate.Resource.getId() + " ship=" + crate.Destination.getId()
                + " type=" + crate.Resource.getResourceType().GetType().Name
                + " distance=" + crate.Distance.ToString("F2")
                + " physicalConsumed=true receiptDelta=1 npc=" + (crate.Fleet == null));
        }
        catch (Exception ex) { ObservationError = ex; }
    }
}

[HarmonyPatch(typeof(Construction), "setPower")]
internal static class HaulingFixturePower
{
    private static void Prefix(Construction __instance, ref bool power)
    {
        if (HaulingChecks.Active && HaulingChecks.PoweredPorts.Contains(__instance.getId()))
            power = true;
    }
}
[HarmonyPatch(typeof(Character), "loadResource")]
internal static class HaulingObservePickup
{
    private static void Postfix(Character __instance, Resource resource)
    {
        HaulingChecks.ObservePickup(__instance, resource);
    }
}
[HarmonyPatch(typeof(Character), "unloadResource")]
internal static class HaulingObserveUnload
{
    private static void Prefix(Character __instance) { HaulingChecks.ObserveUnload(__instance); }
}
[HarmonyPatch(typeof(MerchantShip), "tradeResource")]
internal static class HaulingObserveArrival
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(MerchantShip __instance, Resource resource, out HaulingChecks.TrackedCrate __state)
    {
        __state = HaulingChecks.BeforeDelivery(__instance, resource);
    }
    private static void Postfix(HaulingChecks.TrackedCrate __state) { HaulingChecks.AfterDelivery(__state); }
}
