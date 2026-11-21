// Compile with RuntimeChecks.cs, AnimationModule and ParticleSystemModule.
// Main harness integration (main owns RuntimeChecks.cs):
// - accept flight-save / flight-reload; use a NEW protected scratch directory;
// - flight-save starts a new colony; flight-reload loads scratch/trading-fleet.sav;
// - after pausing, yield return FlightChecks.Save(game, Scratch) or Reload(...);
// - bypass the ordinary expected.xml/content/hauling branches for these phases.
// Save uses the existing SaveAllowed + SavePath whitelist and end-of-frame save.
// No launches, installs, player-file mutations, or broad gameplay checks here.
//
// Four actors are staged through real native update transitions. Animation clocks
// are advanced explicitly while the colony is paused, then sampled. This tests
// persistence and transitions, not real-time animation timing or physical hauling.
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

public static class FlightChecks
{
    private const float Step = .05f;
    private const int MaxSteps = 12000;
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    private static readonly Dictionary<string, int> Events = new Dictionary<string, int>();
    private static int Frame;

    private static Type Mod(string name) { return AccessTools.TypeByName("PlanetbaseTweaks." + name); }
    private static object Get(object owner, string name) { return TradingFleetRuntimeChecks.Field(owner, name); }
    private static void Set(object owner, string name, object value)
    {
        AccessTools.Field(owner.GetType(), name).SetValue(owner, value);
    }
    private static object Call(object owner, string name, params object[] args)
    {
        var type = owner as Type ?? owner.GetType();
        return AccessTools.Method(type, name).Invoke(owner is Type ? null : owner, args);
    }
    private static IList Fleet { get { return (IList)Get(Mod("TradingFleet"), "Ships"); } }
    private static string Phase(object record) { return Get(record, "Phase").ToString(); }
    private static MerchantShip Native(object record) { return Ship.find((int)Get(record, "NativeShipId")) as MerchantShip; }
    private static LandingShip.State State(MerchantShip ship) { return (LandingShip.State)Get(ship, "mState"); }
    private static GameObject Model(MerchantShip ship) { return (GameObject)Get(ship, "mModel"); }
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception("FLIGHT ASSERTION FAILED: " + message);
    }
    private static void Pass(string message) { TradingFleetRuntimeChecks.Info("PASS FLIGHT " + message); }
    private static string Stamp()
    {
        var p = Process.GetCurrentProcess();
        return p.Id + ":" + p.StartTime.ToUniversalTime().Ticks;
    }
    private static XmlElement Node(XmlNode parent, string name)
    {
        var child = parent.OwnerDocument.CreateElement(name);
        parent.AppendChild(child);
        return child;
    }
    private static void Put(XmlElement n, string key, object value)
    {
        n.SetAttribute(key, value is float ? ((float)value).ToString("R", Culture)
            : Convert.ToString(value, Culture));
    }
    private static int Int(XmlElement n, string key) { return Int32.Parse(n.GetAttribute(key), Culture); }
    private static float Float(XmlElement n, string key) { return Single.Parse(n.GetAttribute(key), Culture); }
    private static void Vector(XmlElement n, string key, Vector3 v)
    {
        Put(n, key + "x", v.x); Put(n, key + "y", v.y); Put(n, key + "z", v.z);
    }
    private static Vector3 Vector(XmlElement n, string key)
    {
        return new Vector3(Float(n, key + "x"), Float(n, key + "y"), Float(n, key + "z"));
    }
    private static void Rotation(XmlElement n, Quaternion q)
    {
        Put(n, "qx", q.x); Put(n, "qy", q.y); Put(n, "qz", q.z); Put(n, "qw", q.w);
    }
    private static Quaternion Rotation(XmlElement n)
    {
        return new Quaternion(Float(n, "qx"), Float(n, "qy"), Float(n, "qz"), Float(n, "qw"));
    }
    private static void Near(float a, float b, string message)
    {
        Require(!Single.IsNaN(a) && Mathf.Abs(a - b) <= .001f, message + ": " + a + " / " + b);
    }
    private static string NodeKey(NavigationNode n)
    {
        var p = n.getPosition();
        return p.x.ToString("F3", Culture) + "," + p.y.ToString("F3", Culture) + "," + p.z.ToString("F3", Culture);
    }
    private static void RefreshNavigation()
    {
        var graph = NavigationGraph.getExterior();
        Require(graph != null, "native exterior navigation graph exists");
        // Match the tested hauling fixture: refresh derived caches while paused,
        // without advancing colony AI or the staged flight actors.
        Call(graph, "updateCache");
        Call(graph, "updateCache");
    }
    private static bool FlatTerrain(Vector3 position)
    {
        Vector3 ground, normal;
        return PhysicsUtil.findFloor(position, out ground, out normal, 0x100)
            && Mathf.Abs(ground.y - TerrainGenerator.getInstance().getFloorHeight()) <= .15f
            && normal.y >= .98f;
    }
    private static Vector3 FindFlatSite()
    {
        RefreshNavigation();
        Physics.SyncTransforms();
        var center = TerrainGenerator.getInstance().getCenter();
        float floor = TerrainGenerator.getInstance().getFloorHeight();
        var all = (List<Construction>)Get(typeof(Construction), "mConstructions");
        // Same bounded search and 20-unit footprint / 35-unit clearance used by
        // HaulingChecks. A fixed offset from the landing crew can be a mountain.
        for (int ring = 60; ring <= 240; ring += 20)
            for (int angle = 0; angle < 360; angle += 15)
            {
                float radians = angle * Mathf.Deg2Rad;
                var position = center + new Vector3(Mathf.Cos(radians) * ring, 0, Mathf.Sin(radians) * ring);
                position.y = floor;
                if (NavigationGraph.getExteriorColorIndex(position) < 0) continue;
                if (all.Any(c => c != null && !c.isDestroyed()
                    && (c.getPosition() - position).sqrMagnitude < Mathf.Pow(c.getRadius() + 35f, 2)))
                    continue;
                if (!FlatTerrain(position)) continue;
                bool flat = true;
                for (int radius = 1; radius <= 3 && flat; radius++)
                    for (int spoke = 0; spoke < 8 && flat; spoke++)
                    {
                        float bearing = spoke * Mathf.PI / 4f;
                        flat = FlatTerrain(position + new Vector3(Mathf.Cos(bearing), 0,
                            Mathf.Sin(bearing)) * (20f * radius / 3f));
                    }
                if (flat) return position;
            }
        throw new Exception("FLIGHT ASSERTION FAILED: no clear, flat, reachable fixture site in bounded search");
    }
    private static Dictionary<string, NavigationNode> Nodes(Module port)
    {
        var result = new Dictionary<string, NavigationNode>();
        var cells = (NavigationCell[,])Get(NavigationGraph.getExterior(), "mCells");
        foreach (var cell in cells)
            foreach (var node in cell.getNodes())
            {
                var delta = node.getPosition() - port.getPosition();
                delta.y = 0;
                if (delta.sqrMagnitude <= 144f) result[NodeKey(node)] = node;
            }
        Require(result.Count > 4, "port has exterior navigation samples");
        return result;
    }
    private static bool[] Emission(MerchantShip ship)
    {
        return ((IEnumerable)Get(ship, "mEngineParticles")).Cast<ParticleSystemData>()
            .SelectMany(p => p.getGameObject().GetComponentsInChildren<ParticleSystem>(true))
            .Select(p => p.emission.enabled).ToArray();
    }
    private static void Pose(XmlNode parent, Transform prefab, Transform model, string path)
    {
        var n = Node(parent, "part");
        Put(n, "path", path);
        Vector(n, "p", model.localPosition); Vector(n, "s", model.localScale); Rotation(n, model.localRotation);
        for (int i = 0; i < prefab.childCount; i++)
            Pose(parent, prefab.GetChild(i), model.GetChild(i), path == "" ? i.ToString(Culture) : path + "/" + i);
    }
    private static Transform Part(Transform root, string path)
    {
        if (path != "")
            foreach (var index in path.Split('/')) root = root.GetChild(Int32.Parse(index, Culture));
        return root;
    }
    private static void SampleAnimation(MerchantShip ship, float dt)
    {
        var animation = Model(ship).GetComponent<Animation>();
        if (animation == null) return;
        foreach (var state in AnimationStates(ship))
        {
            state.speed = 0f; // No render-frame drift between staged actors.
            if (state.enabled) state.time += dt;
        }
        animation.Sample();
    }
    private static List<AnimationState> AnimationStates(MerchantShip ship)
    {
        var found = new HashSet<AnimationState>();
        var animation = Model(ship).GetComponent<Animation>();
        if (animation != null)
            foreach (AnimationState state in animation)
                if (state.enabled) found.Add(state);
        foreach (var queued in (IEnumerable)Get(ship, "queuedClips"))
        {
            var state = (AnimationState)Get(queued, "State");
            if (state) found.Add(state);
        }
        return found.OrderBy(s => s.enabled ? 0 : 1).ThenBy(s => s.clip.name)
            .ThenBy(s => s.time).ToList();
    }

    internal static void Observe(MethodBase method, object record)
    {
        string phase = TradingFleetRuntimeChecks.Phase;
        if (phase != "flight-save" && phase != "flight-reload") return;
        string key = Get(record, "Id") + ":" + method.Name;
        int count;
        Events.TryGetValue(key, out count);
        Events[key] = count + 1;
    }
    private static int Count(object record, string method)
    {
        int count;
        Events.TryGetValue(Get(record, "Id") + ":" + method, out count);
        return count;
    }

    public static IEnumerator Save(GameStateGame game, string scratchPath)
    {
        Require(TradingFleetRuntimeChecks.Claimed, "harness owns disposable session");
        TimeManager.getInstance().pause();
        Require(Fleet.Count == 0, "flight-save starts with an empty fleet");
        string save = Path.Combine(scratchPath, "trading-fleet.sav");
        string expected = Path.Combine(scratchPath, "flight-expected.xml");
        Require(!File.Exists(save) && !File.Exists(expected), "flight fixture paths are unused");
        Require(Path.GetFullPath(save) == Path.GetFullPath(TradingFleetRuntimeChecks.SavePath), "save whitelist matches");
        var document = new XmlDocument();
        document.AppendChild(document.CreateElement("flight"));
        Put(document.DocumentElement, "process", Stamp());
        var wanted = new[] { LandingShip.State.Landing, LandingShip.State.OpeningDoor,
            LandingShip.State.ClosingDoor, LandingShip.State.TakingOff };
        var actors = new List<MerchantShip>();
        for (int i = 0; i < wanted.Length; i++)
        {
            var port = Module.create(FindFlatSite(), 4, ModuleTypeList.find("ModuleTypeTradingPort"));
            port.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
            port.onUserPlaced(); port.onBuilt(); port.setPower(true);
            Require(port.isOperational(), "fixture port operational");
            Physics.SyncTransforms();
            RefreshNavigation();
            Pass("fixture port " + port.getId() + " at flat site " + port.getPosition());
            var row = Node(document.DocumentElement, "ship");
            Put(row, "port", port.getId()); Put(row, "state", (int)wanted[i]);
            var nav = Node(row, "navigation");
            foreach (var pair in Nodes(port))
            {
                var n = Node(nav, "node"); Put(n, "key", pair.Key);
                Put(n, "baseline", pair.Value.getBlockerCount());
            }
            var record = Activator.CreateInstance(Mod("FleetShipState"), true);
            Set(record, "Id", IdGenerator.getInstance().generate());
            Set(record, "Style", i % ResourceList.getInstance().Ships.MerchantLarge.Length);
            Set(record, "Remaining", 1000000f); // Outbound trips cannot return during this check.
            Set(record, "Phase", Enum.Parse(Mod("FleetPhase"), i < 2 ? "Landing" : "Departing"));
            Fleet.Add(record);
            var ship = (MerchantShip)Call(Mod("OwnedTradingShip"),
                i < 2 ? "CreateLanding" : "CreateDocked", record, port);
            actors.Add(ship);
            if (i >= 2) Call(ship, "BeginDeparture");
            float deadline = Time.realtimeSinceStartup + 150f;
            int steps = 0;
            while (State(ship) != wanted[i] && steps++ < MaxSteps && Time.realtimeSinceStartup < deadline)
            {
                ship.update(Step);
                SampleAnimation(ship, Step);
                yield return null;
            }
            Require(State(ship) == wanted[i], "native transition reached " + wanted[i] + " within bound");
            // Door phases are near completion; TakingOff remains before its gear-in threshold.
            int extra = i == 1 || i == 2 ? 55 : i == 3 ? 4 : 20;
            for (int s = 0; s < extra; s++)
            {
                ship.update(Step); SampleAnimation(ship, Step); yield return null;
            }
            Require(State(ship) == wanted[i], "staging retains " + wanted[i]);
            Put(row, "fleet", Get(record, "Id"));
            Require(Count(record, "OnLanded") == 0 && Count(record, "OnDeparted") == 0,
                "staging emits no completed-flight callbacks");
        }
        // Let the native animation queue settle at the sampled clocks, with every
        // clip's speed zero, then capture the same rendered frame that is saved.
        yield return new WaitForEndOfFrame();
        for (int i = 0; i < actors.Count; i++)
            Snapshot((XmlElement)document.DocumentElement.ChildNodes[i], actors[i]);
        TradingFleetRuntimeChecks.SaveAllowed = true;
        try { game.saveGame(save); }
        finally { TradingFleetRuntimeChecks.SaveAllowed = false; }
        Require(File.Exists(save), "flight save written");
        document.Save(expected);
        Pass("SAVE READY: Landing / OpeningDoor / ClosingDoor / TakingOff; fresh process required");
    }

    private static void Snapshot(XmlElement row, MerchantShip ship)
    {
        var port = (Module)Get(ship, "mTargetModule");
        Put(row, "native", ship.getId()); Put(row, "style", Get(ship, "style"));
        Put(row, "time", Get(ship, "mStateTime")); Put(row, "gear", Get(ship, "mGearDeployed"));
        Vector(row, "p", ship.getPosition()); Rotation(row, ship.getGameObject().transform.rotation);
        Vector(row, "v", (Vector3)Get(ship, "mVelocity"));
        Put(row, "renderers", Model(ship).GetComponentsInChildren<Renderer>(true).Length);
        Put(row, "emission", String.Join(",", Emission(ship).Select(b => b ? "1" : "0").ToArray()));
        Require(port.getTargeterCount() == 1 && port.isTargeter(ship), "exactly one pad reservation");
        var nodes = Nodes(port);
        foreach (XmlElement n in row["navigation"].ChildNodes)
            Put(n, "saved", nodes[n.GetAttribute("key")].getBlockerCount());
        Pose(Node(row, "pose"), ResourceList.getInstance().Ships.MerchantLarge[(int)Get(ship, "style")].transform,
            Model(ship).transform, "");
        var clips = Node(row, "active");
        foreach (var clip in AnimationStates(ship))
        {
            var n = Node(clips, "clip"); Put(n, "name", clip.clip.name);
            Put(n, "enabled", clip.enabled);
            Put(n, "time", clip.time); Put(n, "weight", clip.weight);
        }
        CheckBlockers(row, ship, State(ship) == LandingShip.State.ClosingDoor);
    }

    private static void CheckBlockers(XmlElement row, MerchantShip ship, bool grounded)
    {
        var port = (Module)Construction.find(Int(row, "port"));
        var nodes = Nodes(port);
        Vector3 centre = grounded ? ship.getPosition() + ship.getDirection() : Vector3.zero;
        float radius2 = grounded ? ship.getRadius() * ship.getRadius() : 0;
        foreach (XmlElement n in row["navigation"].ChildNodes)
        {
            var node = nodes[n.GetAttribute("key")];
            var delta = node.getPosition() - centre; delta.y = 0;
            int extra = grounded && delta.sqrMagnitude <= radius2 ? 1 : 0;
            Require(node.getBlockerCount() == Int(n, "baseline") + extra,
                "exact blocker contribution at " + n.GetAttribute("key"));
        }
    }

    public static IEnumerator Reload(GameStateGame game, string scratchPath)
    {
        Require(TradingFleetRuntimeChecks.Claimed, "harness owns disposable session");
        TimeManager.getInstance().pause();
        var document = new XmlDocument(); document.XmlResolver = null;
        document.Load(Path.Combine(scratchPath, "flight-expected.xml"));
        Require(document.DocumentElement.GetAttribute("process") != Stamp(), "full process restart");
        Require(Fleet.Count == 4, "exactly four saved flight records");
        var rows = document.DocumentElement.SelectNodes("ship").Cast<XmlElement>().ToArray();
        foreach (var row in rows)
        {
            var record = Call(Mod("TradingFleet"), "Find", Int(row, "fleet"));
            var ship = Native(record);
            Require(ship != null && ship.getId() == Int(row, "native"), "native ID survives restart");
            Require((int)State(ship) == Int(row, "state") && (int)Get(ship, "style") == Int(row, "style"),
                "native state and style survive restart");
            Near((float)Get(ship, "mStateTime"), Float(row, "time"), "state timer");
            Near(Vector3.Distance(ship.getPosition(), Vector(row, "p")), 0f, "world position");
            Require(Quaternion.Angle(ship.getGameObject().transform.rotation, Rotation(row)) < .05f,
                "world orientation");
            Near(Vector3.Distance((Vector3)Get(ship, "mVelocity"), Vector(row, "v")), 0f, "velocity");
            Require((bool)Get(ship, "mGearDeployed") == Boolean.Parse(row.GetAttribute("gear")), "saved gear flag");
            var port = (Module)Get(ship, "mTargetModule");
            Require(port.getId() == Int(row, "port") && port.getTargeterCount() == 1 && port.isTargeter(ship),
                "target pad restored once");
            Require(ship.getGameObject().transform.Cast<Transform>().Count(t => t.name == "Landing Ship Model") == 1,
                "exactly one native model");
            Require(Model(ship).GetComponentsInChildren<Renderer>(true).Length == Int(row, "renderers"), "renderer count");
            Require(String.Join(",", Emission(ship).Select(b => b ? "1" : "0").ToArray())
                == row.GetAttribute("emission"), "engine emission restored");
            var actualClips = AnimationStates(ship);
            Require(actualClips.Count == row["active"].ChildNodes.Count, "active and queued clip count");
            for (int i = 0; i < actualClips.Count; i++)
            {
                var clip = actualClips[i];
                var n = (XmlElement)row["active"].ChildNodes[i];
                Require(clip.clip.name == n.GetAttribute("name")
                    && clip.enabled == Boolean.Parse(n.GetAttribute("enabled")), "active/queued clip identity");
                Near(clip.time, Float(n, "time"), "saved animation clock");
                Near(clip.weight, Float(n, "weight"), "saved animation weight");
            }
            foreach (XmlElement n in row["pose"].ChildNodes)
            {
                var part = Part(Model(ship).transform, n.GetAttribute("path"));
                Near(Vector3.Distance(part.localPosition, Vector(n, "p")), 0f, "part position");
                Near(Vector3.Distance(part.localScale, Vector(n, "s")), 0f, "part scale");
                Require(Quaternion.Angle(part.localRotation, Rotation(n)) < .05f, "part rotation");
            }
            var nodes = Nodes(port);
            foreach (XmlElement n in row["navigation"].ChildNodes)
                Require(nodes[n.GetAttribute("key")].getBlockerCount() == Int(n, "saved"),
                    "saved navigation count restored without duplicate blocker");
            CheckBlockers(row, ship, State(ship) == LandingShip.State.ClosingDoor);
            Require(Count(record, "OnLanded") == 0 && Count(record, "OnDeparted") == 0
                && Count(record, "OnPortLost") == 0, "load emits no fleet callbacks");
            Pass("initial restart snapshot " + State(ship) + " native=" + ship.getId());
        }
        float deadline = Time.realtimeSinceStartup + 150f;
        bool done = false;
        for (int step = 0; step < MaxSteps && Time.realtimeSinceStartup < deadline; step++)
        {
            foreach (var row in rows) ((Module)Construction.find(Int(row, "port"))).setPower(true);
            Ship.updateAll(Step, Frame++);
            foreach (var record in Fleet.Cast<object>())
            {
                var actor = Native(record);
                if (actor != null) SampleAnimation(actor, Step);
            }
            done = Fleet.Cast<object>().All(r => Phase(r) == "Docked" || Phase(r) == "Trading");
            if (done) break;
            yield return null;
        }
        Require(done, "all four flights finish within bounded native steps");
        foreach (var row in rows)
        {
            var record = Call(Mod("TradingFleet"), "Find", Int(row, "fleet"));
            bool inbound = Int(row, "state") <= (int)LandingShip.State.OpeningDoor;
            Require(Count(record, "OnLanded") == (inbound ? 1 : 0)
                && Count(record, "OnDeparted") == (inbound ? 0 : 1)
                && Count(record, "OnPortLost") == 0, "exactly one appropriate completion callback");
            var ship = Native(record);
            var port = (Module)Construction.find(Int(row, "port"));
            Require(inbound ? ship != null && ship.isLanded() && port.getTargeterCount() == 1
                : ship == null && port.getTargeterCount() == 0, "final actor and pad reservation");
            CheckBlockers(row, ship, inbound);
        }
        for (int i = 0; i < 20; i++) Ship.updateAll(Step, Frame++);
        Require(Events.Values.Sum() == 4, "subsequent ticks do not replay completion callbacks");
        Pass("RELOAD COMPLETE: IDs/pose/style/timers/gear and four transitions, no duplicate callbacks/blockers");
    }
}

[HarmonyPatch]
internal static class FlightChecksObserveLifecycle
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        var type = AccessTools.TypeByName("PlanetbaseTweaks.TradingFleet");
        return new[] { "OnLanded", "OnDeparted", "OnPortLost" }
            .Select(name => (MethodBase)AccessTools.Method(type, name));
    }
    private static void Prefix(MethodBase __originalMethod, object __0)
    {
        FlightChecks.Observe(__originalMethod, __0);
    }
}
