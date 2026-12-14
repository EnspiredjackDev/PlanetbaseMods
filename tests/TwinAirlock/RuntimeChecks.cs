// Separately compiled diagnostic; never included in the playable plugin.
// AirlockRuntimeChecks.path points at protected scratch outside the player folder.
// phase.txt: new, reload, old, art. Each phase needs a full process restart.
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

[BepInPlugin("local.planetbase.airlock-checks", "Airlock Runtime Checks", "1.0.0")]
[BepInDependency("local.planetbase.tweaks")]
public sealed class AirlockRuntimeChecks : BaseUnityPlugin
{
    internal static string Scratch, Phase, RunId;
    internal static bool Enabled, Claimed, Running, Finished, SaveAllowed, EscDown, EscUp;
    private static BepInEx.Logging.ManualLogSource Log;
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    private static string SavePath { get { return Path.Combine(Scratch, "airlock.sav"); } }
    private static List<Character> Characters { get { return (List<Character>)Field(typeof(Character), "mCharacters"); } }
    private static List<Module> Modules { get { return (List<Module>)Field(typeof(Module), "mModules"); } }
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
        var marker = Path.ChangeExtension(typeof(AirlockRuntimeChecks).Assembly.Location, ".path");
        if (!File.Exists(marker)) return;
        Scratch = Path.GetFullPath(File.ReadAllText(marker).Trim());
        var player = Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Planetbase"));
        if (!Directory.Exists(Scratch) || Scratch.StartsWith(player, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Use protected scratch outside player data.");
        Phase = File.ReadAllText(Path.Combine(Scratch, "phase.txt")).Trim();
        if (!new[] { "new", "reload", "old", "art" }.Contains(Phase))
            throw new Exception("Unknown nuclear test phase.");
        if (Phase == "new" && File.Exists(SavePath))
            throw new Exception("Refusing to overwrite an existing fixture.");
        RunId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", Culture);
        new Harmony("local.planetbase.airlock-checks").PatchAll(typeof(AirlockRuntimeChecks).Assembly);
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
    private static string MeshBounds(GameObject owner)
    {
        var filter = owner.GetComponent<MeshFilter>();
        var bounds = filter != null && filter.sharedMesh != null ? filter.sharedMesh.bounds : new Bounds();
        return "center=" + bounds.center.ToString("F3") + " size=" + bounds.size.ToString("F3");
    }

    private static Module Twin, Ordinary;
    private static readonly List<InteractionAirlock> Active = new List<InteractionAirlock>();
    private static readonly List<Character> People = new List<Character>();
    private static int Lane(InteractionAirlock interaction) { return (int)Field(Call(Mod("TwinAirlock"), "Get", interaction), "Lane"); }
    private static int Stage(InteractionAirlock interaction) { return Convert.ToInt32(Field(interaction, "mStage")); }
    private static Module Build(string type, Vector3 site)
    {
        var m = Module.create(site, type == "ModuleTypeSolarPanel" ? 1 : 0, ModuleTypeList.find(type));
        m.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
        if (type == "ModuleTypeTwinAirlock")
        {
            Check(m.canPlaceModule(m.getPosition(), Vector3.up, Module.ValidSizes[0]), "native flat-ground placement accepts twin footprint");
            m.onUserPlaced();
            CheckConstructionSite(m);
            m.onBuilt();
            CheckFinishedModel(m);
        }
        else
        {
            m.onUserPlaced();
            m.onBuilt();
        }
        m.setPower(true);
        return m;
    }
    // Regression for an invisible build site: native placement hides every
    // child of the model except direct children tagged DomeFloor, and only
    // registers build tasks for tagged objects parented directly to the model.
    private static void CheckConstructionSite(Module module)
    {
        var model = (GameObject)Field(module, "mModel");
        var floor = model.transform.Find("airlock_floor");
        Check(floor != null && floor.parent == model.transform && floor.CompareTag("DomeFloor"),
            "floor is a direct child of the model so the placement site is kept");
        Check(floor.GetComponent<Renderer>().enabled, "placement site shows the floor like other buildings");
        int hidden = 0;
        foreach (Transform child in model.transform)
        {
            if (child.CompareTag("DomeFloor")) continue;
            foreach (var renderer in child.GetComponentsInChildren<Renderer>(true))
                if (!renderer.enabled) hidden++;
        }
        Check(hidden > 0, "unbuilt twin hides the rest of the shell");
        foreach (string tag in new[] { "DomeBase", "DomeStatic", "DomeStaticTranslucent" })
        {
            bool direct = false;
            foreach (Transform child in model.transform) if (child.CompareTag(tag)) direct = true;
            Check(direct, "native build task part " + tag + " is a direct child of the model");
        }
        foreach (string name in new[] { "outer_door", "inner_door01", "inner_door02", "inner_door_frame" })
            Check(!HasVisibleMesh(model.transform.Find(name)),
                "native " + name + " is not drawn while placing");
        // Build tasks drive the staged rise-into-place animation; they only
        // accept tagged objects parented directly to the model.
        Call(module, "initBuildtasks");
        var tasks = (System.Collections.IList)Field(module, "mBuildTasks");
        Check(tasks != null && tasks.Count == 3, "three native build tasks staged for the shell");
    }
    private static bool HasVisibleMesh(Transform node)
    {
        if (node == null) return true;
        foreach (var filter in node.GetComponentsInChildren<MeshFilter>(true))
            if (filter.sharedMesh != null) return true;
        return false;
    }
    private static void CheckFinishedModel(Module module)
    {
        var model = (GameObject)Field(module, "mModel");
        Check(model.transform.Find("Central pressure bulkhead").GetComponent<Renderer>().enabled,
            "finished model reveals the divider");
        Check(model.transform.Find("Chamber0/outer_door").GetComponentInChildren<Renderer>().enabled,
            "finished model reveals the lane doors");
        // Building completion re-enables every renderer it finds, so the native
        // full-width doors must have no mesh left to come back.
        foreach (string name in new[] { "outer_door", "inner_door01", "inner_door02", "inner_door_frame" })
            Check(!HasVisibleMesh(model.transform.Find(name)),
                "native " + name + " stays hidden after the building is finished");
    }
    private static void Setup(GameStateGame game)
    {
        Check(EscDown && Characters.Count > 0, "native landing and crew spawning complete");
        var site = FlatSite(32, 40);
        var home = Build("ModuleTypeOxygenGenerator", site);
        Twin = Build("ModuleTypeTwinAirlock", site + Vector3.forward * 22);
        Check(Connection.canLink(home, Twin), "native connection accepts Twin Airlock");
        var link = Connection.create(home, Twin); link.onUserPlaced(); link.onBuilt();
        Ordinary = Build("ModuleTypeAirlock", site + Vector3.right * 22);
        var link2 = Connection.create(home, Ordinary); link2.onUserPlaced(); link2.onBuilt();
        var solar = Build("ModuleTypeSolarPanel", site + Vector3.back * 22);
        var powerLink = Connection.create(home, solar); powerLink.onUserPlaced(); powerLink.onBuilt();
        var water = Build("ModuleTypeWaterExtractor", site + Vector3.left * 22);
        var waterLink = Connection.create(home, water); waterLink.onUserPlaced(); waterLink.onBuilt();
        EnvironmentManager.getInstance().setTimeOfDay(.15f);
        Check(Twin.anyBuiltLinks() && Twin.hasFlag(ModuleType.FlagAirlock), "native airlock navigation/category flags and built corridor");
        var menu = (GuiMenuSystem)Field(game, "mMenuSystem"); menu.setMainMenu();
        Call(menu, "onButtonBuildInterior", new object[] { null });
        Check(menu.getCurrentMenu().getItems().Any(i => i.getParameter() == Twin.getModuleType() && i.areRequirementsMet()), "Twin Airlock available in native Build Interior menu without patent");
        menu.setMainMenu();
        for (int i = 0; i < 2; i++) {
            var cost = Twin.calculateCost();
            Check(cost.getAmount(ResourceTypeList.find<Metal>()) == 3 && cost.getAmount(ResourceTypeList.find<Bioplastic>()) == 3, "3 metal / 3 bioplastic construction cost");
            cost.add(ResourceTypeList.find<Metal>(), -1);
        }
        Check(Ordinary.calculateCost().getAmount(ResourceTypeList.find<Metal>()) == 1, "ordinary cost unchanged");
        Check(Twin.getMaxPowerGeneration() == Ordinary.getMaxPowerGeneration(), "same native airlock power draw");
        var model = (GameObject)Field(Twin, "mModel");
        Check(model.transform.Find("airlock_opaque") != null, "twin model root is the native airlock shell");
        Check(model.transform.Find("Chamber0/outer_door") != null && model.transform.Find("Chamber1/outer_door") != null, "two independent exterior doors");
        Check(model.transform.Find("Chamber0/inner_door01") != null && model.transform.Find("Chamber0/inner_door02") != null
            && model.transform.Find("Chamber1/inner_door01") != null && model.transform.Find("Chamber1/inner_door02") != null,
            "two independent inner door pairs");
        for (int lane = 0; lane < 2; lane++)
        {
            var chamber = model.transform.Find("Chamber" + lane);
            var enter = chamber.Find("entry_point").localPosition;
            var exit = chamber.Find("exit_point").localPosition;
            float side = lane == 0 ? -1f : 1f;
            Check(Mathf.Abs(enter.x) <= .7f && Mathf.Abs(exit.x) <= .7f,
                "lane walk points stay inside the connected corridor width");
            Check(side * enter.x > 0 && side * exit.x > 0 && Mathf.Abs(enter.x) < Mathf.Abs(exit.x),
                "lane walk points tighten toward the centreline at the corridor mouth");
        }
    }
    private static InteractionAirlock Person(Module airlock, bool entering)
    {
        var location = entering ? Location.Exterior : Location.Interior;
        var point = airlock.getPoint(entering ? "exit_point" : "entry_point").position;
        var person = Character.create(SpecializationList.find<Engineer>(), point, location);
        People.Add(person);
        var interaction = (InteractionAirlock)(entering ? Interaction.create<InteractionAirlockEnter>(person, airlock) : Interaction.create<InteractionAirlockExit>(person, airlock));
        Active.Add(interaction); return interaction;
    }
    private static void ClearPeople()
    {
        foreach (var interaction in Active.ToArray()) interaction.destroy();
        Active.Clear();
        foreach (var person in People) if (!person.isDestroyed()) person.destroy();
        People.Clear();
    }
    private static void Tick(float dt)
    {
        foreach (var interaction in Active.ToArray())
            if (interaction.update(dt)) { interaction.destroy(); Active.Remove(interaction); }
    }
    private static void Traffic()
    {
        var model = (GameObject)Field(Twin, "mModel");
        var door = model.transform.Find("Chamber0/outer_door");
        Person(Twin, false);
        Tick(.05f);
        var closed = door.localRotation;
        for (int i = 0; i < 400 && Active.Count > 0; i++) Tick(.05f);
        var open = door.localRotation;
        Check(Active.Count == 0, "outbound interaction completed");
        float travel = Quaternion.Angle(open, closed);
        Check(travel > 1f,
            "exiting colonist releases lane before exterior door closes");
        float duration = model.GetComponent<Animation>()["airlock_close_exterior"].length / 3f;
        Twin.update(duration * .5f, 1L);
        float remaining = Quaternion.Angle(door.localRotation, closed);
        Check(remaining > .1f && remaining < travel - .1f,
            "exterior door passes through an intermediate closing pose");
        Twin.update(duration, 2L);
        Check(Quaternion.Angle(door.localRotation, closed) < .1f,
            "exterior door finishes closing after exit");
        ClearPeople();
        foreach (bool opposite in new[] { false, true })
        {
            var first = Person(Twin, true); var second = Person(Twin, !opposite); var third = Person(Twin, true);
            Tick(.1f);
            Check(!first.isWaiting() && !second.isWaiting() && third.isWaiting(), "two simultaneous users, third waits; opposite=" + opposite);
            Check(Lane(first) == 0 && Lane(second) == 1 && Lane(third) == -1, "exclusive lane assignments");
            Check(Vector3.Distance((Vector3)Field(first, "mDecompressionPoint"), (Vector3)Field(second, "mDecompressionPoint")) > .5f, "separate chamber walking targets");
            var firstEntry = Twin.getTransform().InverseTransformPoint((Vector3)Field(first, "mEntryPoint"));
            var secondEntry = Twin.getTransform().InverseTransformPoint((Vector3)Field(second, "mEntryPoint"));
            Check(Mathf.Abs(firstEntry.x) < .8f && Mathf.Abs(secondEntry.x) < .8f, "interior entry points stay inside the corridor mouth");
            Check(firstEntry.x * secondEntry.x < 0, "chambers keep distinct sides of the central bulkhead");
            for (int i = 0; i < 240 && Active.Count > 0; i++) Tick(.1f);
            Check(Active.Count == 0, "all queued people complete cycles; opposite=" + opposite);
            Check(People[0].getLocation() == Location.Interior && People[1].getLocation() == (opposite ? Location.Exterior : Location.Interior), "native suit/location changes finish in correct direction");
            ClearPeople();
        }
        var a = Person(Twin, true); var b = Person(Twin, false); var c = Person(Twin, true);
        Tick(.1f); a.destroy(); Active.Remove(a); Tick(.1f);
        Check(Lane(b) == 1 && Lane(c) == 0 && !c.isWaiting(), "cancellation frees one lane without moving the other occupant");
        ClearPeople();
        a = Person(Ordinary, true); b = Person(Ordinary, true); Tick(.1f);
        Check(!a.isWaiting() && b.isWaiting(), "ordinary airlock still admits only one person");
        ClearPeople();
        a = Person(Twin, true); b = Person(Twin, true); c = Person(Twin, true); Tick(.1f);
        Twin.setPower(false); Tick(.1f);
        Check(!Active.Contains(c) && Active.Contains(a) && Active.Contains(b), "blackout rejects waiting customer while native in-flight cycles finish safely");
        Twin.setPower(true); ClearPeople();
        Twin.setEnabled(false);
        Check(!Twin.isOperational(), "disabled airlock excluded by native operational gating");
        Twin.setEnabled(true);
    }
    private static IEnumerator RunningTraffic()
    {
        // Let the real grid and navigation settle before exercising the AI entry rule.
        TimeManager.getInstance().unpause();
        float deadline = Time.realtimeSinceStartup + 15;
        while (!Twin.isOperational() && Time.realtimeSinceStartup < deadline) yield return null;
        Check(Twin.isOperational(), "connected native solar/water grid powers twin airlock");
        TimeManager.getInstance().pause();
        Call(NavigationGraph.getExterior(), "updateCache");
        var rule = new AiRuleAirlockInteraction();
        var people = new List<Character>(); var receipts = new List<Resource>();
        foreach (bool entering in new[] { true, false })
        {
            var point = Twin.getPoint(entering ? "exit_point" : "entry_point").position;
            var person = Character.create(SpecializationList.find<Engineer>(), point, entering ? Location.Exterior : Location.Interior);
            Call(person, "setTarget", new Target(Twin, point));
            var crate = Resource.create(ResourceTypeList.find<Metal>(), point, person.getLocation());
            person.loadResource(crate); receipts.Add(crate); people.Add(person);
            Check(rule.update(person), "native AI creates airlock interaction for hauling colonist");
        }
        var interactions = ((List<Interaction>)Field(Twin, "mInteractions")).OfType<InteractionAirlock>().ToArray();
        Check(interactions.Length == 2 && Lane(interactions[0]) != Lane(interactions[1]), "native AI assigns both chambers");
        TimeManager.getInstance().unpause();
        yield return null;
        yield return Capture("twin-running-loaded", 14);
        deadline = Time.realtimeSinceStartup + 20;
        while (Twin.getInteractionCount() > 0 && Time.realtimeSinceStartup < deadline) yield return null;
        TimeManager.getInstance().pause();
        Check(Twin.getInteractionCount() == 0, "real simulation update loop completes both journeys");
        Check(people[0].getLocation() == Location.Interior && people[1].getLocation() == Location.Exterior, "real running opposite-direction traffic reaches destination");
        for(int i=0;i<2;i++) {
            Check(!receipts[i].isDestroyed(), "hauling crate survives airlock suit/model changes");
            if (people[i].getLoadedResource() != null) people[i].unloadResource(Resource.State.Idle);
            people[i].destroy(); receipts[i].destroy();
        }
    }
    private static string Snapshot(InteractionAirlock interaction)
    {
        var person = (Character)Field(interaction, "mCharacter");
        return person.getId() + "|" + Lane(interaction) + "|" + Stage(interaction) + "|" + ((float)Field(interaction, "mStageProgress")).ToString("R", Culture)
            + "|" + person.getLocation() + "|" + person.getPosition().ToString("F4") + "|" + ((Vector3)Field(interaction, "mTarget")).ToString("F4");
    }
    private static void CheckShell(bool showTops)
    {
        Twin.setRenderTop(showTops);
        Call(Twin, "updateTopRender", 1f, true);
        var model = (GameObject)Field(Twin, "mModel");
        foreach (string name in new[] { "airlock_opaque", "airlock_translucent" })
        {
            var part = model.transform.Find(name);
            Check(part.gameObject.activeInHierarchy && part.GetComponent<Renderer>().enabled
                && part.GetComponent<MeshFilter>().sharedMesh != null,
                name + " visible with Show Tops " + showTops);
        }
    }
    private static IEnumerator Capture(string name, float distance)
    {
        var model = (GameObject)Field(Twin, "mModel");
        var wall = model.transform.Find("Central pressure bulkhead");
        Check(wall.gameObject.activeInHierarchy && wall.GetComponent<Renderer>().enabled
            && wall.GetComponent<Renderer>().bounds.size.y > 2.5f, "full-height central divider survives native corridor setup");
        var target = Twin.getPosition();
        var camera = CameraManager.getInstance().getTransform(); camera.position = target + new Vector3(distance * .65f, distance * .7f, distance); camera.LookAt(target + Vector3.up);
        CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
        for(int i=0;i<20;i++) yield return null;
        if (Phase == "art") foreach (var construction in (List<Construction>)Field(typeof(Construction), "mConstructions")) construction.setColor(Color.white, true);
        CheckShell(false);
        var opaque = (GameObject)Field(Twin, "mObjectOpaque");
        var baseObject = (GameObject)Field(Twin, "mObjectBase");
        var floorObject = (GameObject)Field(Twin, "mObjectFloor");
        var translucent = (GameObject)Field(Twin, "mObjectTranslucent");
        var shell = model.transform;
        var shellOpaque = shell.Find("airlock_opaque");
        Info("OBJECTS base=" + (baseObject == null ? "null" : baseObject.name)
            + " floor=" + (floorObject == null ? "null" : floorObject.name)
            + " opaque=" + (opaque == null ? "null" : opaque.name)
            + " translucent=" + (translucent == null ? "null" : translucent.name)
            + " shellOpaque=" + (shellOpaque == null ? "null" : shellOpaque.tag));
        Info("CUTAWAY opaque=" + (opaque == null ? "null" : opaque.name + " active=" + opaque.activeSelf)
            + " alpha=" + Field(Twin, "mTopAlpha"));
        // The added divider must keep the colony colour: the game tints only
        // renderers on the module layer mask, so a wrong layer renders dark.
        var wallObject = model.transform.Find("Central pressure bulkhead");
        var wallRenderer = wallObject.GetComponent<Renderer>();
        var block = new MaterialPropertyBlock();
        wallRenderer.GetPropertyBlock(block);
        Info("WALL " + MeshBounds(wallObject.gameObject)
            + " layer=" + wallObject.gameObject.layer
            + " mat=" + wallRenderer.sharedMaterial.name
            + " color=" + block.GetColor(Shader.PropertyToID("_Color"))
            + " trim=" + MeshBounds(model.transform.Find("Bulkhead framing").gameObject));
        Check(wallObject.gameObject.layer == shellOpaque.gameObject.layer,
            "bulkhead shares the shell layer so the colony colour applies");
        Check(model.transform.Find("Chamber0/inner_door_frame") != null
            && model.transform.Find("Chamber1/inner_door_frame") != null, "each lane owns a native inner door frame");
        Check(!HasVisibleMesh(shell.Find("inner_door_frame")), "native full-width frame stays hidden");
        Check(shellOpaque.CompareTag("DomeStatic") && opaque == null,
            "native shell is not registered for cutaway");
        yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, name + "-" + RunId + ".png"));
        for(int i=0;i<10;i++) yield return null;
    }
    private static IEnumerator CaptureSite(string name, Vector3 target, float distance)
    {
        var camera = CameraManager.getInstance().getTransform();
        camera.position = target + new Vector3(distance * .65f, distance * .7f, distance);
        camera.LookAt(target + Vector3.up);
        CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
        for (int i = 0; i < 20; i++) yield return null;
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, name + "-" + RunId + ".png"));
        for (int i = 0; i < 10; i++) yield return null;
    }
    private static Vector2 DoorEdges(GameObject model, int lane)
    {
        var chamber = model.transform.Find("Chamber" + lane);
        var left = chamber.Find("inner_door01");
        var right = chamber.Find("inner_door02");
        return new Vector2(
            left.localPosition.x + left.localScale.x * left.GetComponent<MeshFilter>().sharedMesh.bounds.max.x,
            right.localPosition.x + right.localScale.x * right.GetComponent<MeshFilter>().sharedMesh.bounds.min.x);
    }
    private static IEnumerator CheckDoorMotion()
    {
        var model = (GameObject)Field(Twin, "mModel");
        var camera = CameraManager.getInstance().getTransform();
        camera.position = model.transform.TransformPoint(new Vector3(0, 1.45f, 3.8f));
        camera.LookAt(model.transform.TransformPoint(new Vector3(0, 1.3f, .37f)));
        CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
        for (int i = 0; i < 10; i++) yield return null;
        for (int lane = 0; lane < 2; lane++)
            Call(Mod("TwinAirlock"), "SetDoors", model, lane, "airlock_close_interior", 10f, "airlock_close_exterior", 10f);
        for (int lane = 0; lane < 2; lane++)
        {
            var closed = DoorEdges(model, lane);
            var other = DoorEdges(model, 1 - lane);
            foreach (float time in new[] { 0f, .05f, 10f })
            {
                Call(Mod("TwinAirlock"), "SetDoors", model, lane, "airlock_open_interior", time, "airlock_close_exterior", 10f);
                var edges = DoorEdges(model, lane);
                Info("Lane " + lane + " time " + time + " edges " + edges.ToString("F3"));
                Check(Mathf.Abs(edges.x + edges.y - closed.x - closed.y) < .01f, "opening stays centred");
                Check(DoorEdges(model, 1 - lane) == other, "other chamber is stationary");
                var centre = model.transform.Find(lane == 0 ? "Chamber0/inner_door02" : "Chamber1/inner_door01");
                var bounds = centre.GetComponent<MeshFilter>().sharedMesh.bounds;
                float back = centre.localPosition.x + centre.localScale.x * (lane == 0 ? bounds.max.x : bounds.min.x);
                Check(lane == 0 ? back <= .001f : back >= -.001f, "centre leaf stays out of the other lane");
                if (time == 10f) Check(edges.x < closed.x - .5f && edges.y > closed.y + .5f, "both leaves slide apart");
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "split-" + lane + "-" + time + "-" + RunId + ".png"));
                for (int i = 0; i < 5; i++) yield return null;
            }
            Call(Mod("TwinAirlock"), "SetDoors", model, lane, "airlock_close_interior", 10f, "airlock_close_exterior", 10f);
            Check(Vector2.Distance(DoorEdges(model, lane), closed) < .001f, "leaves close back at the seam");
        }
    }
    private static void CheckDoors()
    {
        var model = (GameObject)Field(Twin, "mModel");
        var left = model.transform.Find("Chamber0/inner_door01");
        var right = model.transform.Find("Chamber1/inner_door01");
        Info("DOORS left=" + left.localPosition + " right=" + right.localPosition);
        Check(Vector3.Distance(left.localPosition, right.localPosition) > .1f, "opposite-direction chambers retain independent inner-door poses");
    }
    private static IEnumerator Icons(GameStateGame game)
    {
        AirlockIconPanel.Icons = new[] { ModuleTypeList.find<ModuleTypeAirlock>().getIcon(), Twin.getModuleType().getIcon() };
        AirlockIconPanel.Visible = true;
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "icons-" + RunId + ".png"));
        for(int i=0;i<10;i++) yield return null;
        AirlockIconPanel.Visible = false;
        var menu = (GuiMenuSystem)Field(game, "mMenuSystem");
        menu.setMainMenu(); Call(menu, "onButtonBuildInterior", new object[] { null });
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "build-menu-" + RunId + ".png"));
        for(int i=0;i<10;i++) yield return null;
        menu.setMainMenu();
    }
    private static IEnumerator Execute(GameStateGame game)
    {
        float deadline = Time.realtimeSinceStartup + 90;
        while (CameraManager.getInstance().isCinematic() && Time.realtimeSinceStartup < deadline) yield return null;
        Check(!CameraManager.getInstance().isCinematic(), "landing/loading completed");
        TimeManager.getInstance().pause();
        if (Phase == "new")
        {
            Setup(game); Traffic();
            yield return RunningTraffic();
            Person(Twin, true); Person(Twin, false); Person(Twin, true);
            for (int i=0;i<23;i++) Tick(.1f);
            Check(Active.Count == 3 && Lane(Active[0]) != Lane(Active[1]), "two mid-cycle occupants and one queued for persistence test");
            yield return Capture("twin-close", 14);
            yield return Capture("twin-play-distance", 25);
            yield return new WaitForEndOfFrame(); SaveAllowed = true;
            try { game.saveGame(SavePath); } finally { SaveAllowed = false; }
            File.WriteAllLines(Path.Combine(Scratch, "expected.txt"), Active.Select(Snapshot).ToArray());
            Check(File.Exists(SavePath), "scratch save written with live airlock interactions");
        }
        else if (Phase == "reload")
        {
            Twin = Modules.Single(m => m.getModuleType().GetType().Name == "ModuleTypeTwinAirlock");
            Active.AddRange(((List<Interaction>)Field(Twin, "mInteractions")).OfType<InteractionAirlock>());
            var actual = Active.Select(Snapshot).ToArray(); var expected = File.ReadAllLines(Path.Combine(Scratch, "expected.txt"));
            for(int i=0;i<actual.Length;i++) Info("RESTORED " + actual[i]);
            Check(actual.SequenceEqual(expected), "fresh process preserves lanes, native stages/progress, positions, targets and suit states");
            yield return Capture("twin-reload-occupied", 14);
            CheckDoors();
            Twin.setPower(true);
            for (int i=0;i<240 && Active.Count>0;i++) Tick(.1f);
            Check(Active.Count == 0, "restored occupants and queue finish without deadlock");
            yield return Capture("twin-reloaded", 14);
            yield return Capture("twin-final-play-distance", 25);
            yield return Icons(game);
        }
        else if (Phase == "art")
        {
            Twin = Modules.Single(m => m.getModuleType().GetType().Name == "ModuleTypeTwinAirlock");
            foreach (var construction in ((List<Construction>)Field(typeof(Construction), "mConstructions")))
            {
                var oxygen = construction.getOxygenIndicator(); if (oxygen != null) oxygen.setValue(1);
                construction.setPower(true); Call(construction, "updateTint");
            }
            // A newly placed building must be visible while it is unbuilt; this
            // is the state the player sees right after placing it.
            var site = Twin.getPosition() + new Vector3(24f, 0, 0);
            var pending = Module.create(site, 0, ModuleTypeList.find("ModuleTypeTwinAirlock"));
            pending.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
            pending.onUserPlaced();
            // A native airlock placed the same way is the reference for "looks
            // like other buildings" while under construction.
            var plainSite = site + new Vector3(-9f, 0, 0);
            var plain = Module.create(plainSite, 0, ModuleTypeList.find("ModuleTypeAirlock"));
            plain.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
            plain.onUserPlaced();
            Check((GameObject)Field(plain, "mModel") != null, "vanilla airlock reference site placed");
            yield return CaptureSite("twin-building-site", site + new Vector3(-4.5f, 0, 0), 22);
            plain.destroy(); pending.destroy();
            yield return CheckDoorMotion();
            yield return Capture("twin-healthy-cutaway", 14);
            yield return Capture("twin-healthy-normal-distance", 25);
            CheckShell(true);
            yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "twin-healthy-roof-" + RunId + ".png"));
            for(int i=0;i<10;i++) yield return null;
            yield return Icons(game);
        }
        else if (Phase == "old")
        {
            Check(!Modules.Any(m => m.getModuleType().GetType().Name == "ModuleTypeTwinAirlock"), "old colony loads without adding airlocks");
        }
        Complete("ALL PASS " + Phase);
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
        if (Phase == "new") GameManager.getInstance().setGameStateGameNew(711944, 0, false, null);
        else GameManager.getInstance().setGameStateGameLoad(
            Phase == "old" ? Path.Combine(Scratch, "old.sav") : SavePath, 0, null);
    }
}

[HarmonyPatch(typeof(GameStateTitle), "update")]
internal static class AirlockChecksTitle
{
    private static void Postfix() { AirlockRuntimeChecks.StartAtTitle(); }
}
[HarmonyPatch(typeof(Input), "get_anyKey")]
internal static class AirlockChecksLoading
{
    private static void Postfix(ref bool __result)
    {
        if (AirlockRuntimeChecks.Claimed && !AirlockRuntimeChecks.Finished
            && GameManager.getInstance().getGameState() is GameStateGame
            && AirlockRuntimeChecks.Field(GameManager.getInstance(), "mState").ToString() == "Waiting")
            __result = true;
    }
}
[HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
internal static class AirlockChecksBegin
{
    private static void Prefix()
    {
        if (AirlockRuntimeChecks.Claimed && AirlockRuntimeChecks.Phase != "new")
            TimeManager.getInstance().pause();
    }
    private static void Postfix(GameStateGame __instance)
    {
        if (!AirlockRuntimeChecks.Claimed || AirlockRuntimeChecks.Running || AirlockRuntimeChecks.Finished) return;
        AirlockRuntimeChecks.Running = true;
        Object.FindObjectOfType<GameBehaviour>().StartCoroutine(AirlockRuntimeChecks.Guarded(__instance));
    }
}
[HarmonyPatch(typeof(Input), "GetKeyDown", new[] { typeof(KeyCode) })]
internal static class AirlockChecksEscDown
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (AirlockRuntimeChecks.Claimed && !AirlockRuntimeChecks.Finished && !AirlockRuntimeChecks.EscDown
            && key == KeyCode.Escape && CameraManager.getInstance().getCinematic() is IntroCinemetic)
        { AirlockRuntimeChecks.EscDown = true; __result = true; }
    }
}
[HarmonyPatch(typeof(Input), "GetKeyUp", new[] { typeof(KeyCode) })]
internal static class AirlockChecksEscUp
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (AirlockRuntimeChecks.Claimed && !AirlockRuntimeChecks.Finished && AirlockRuntimeChecks.EscDown
            && !AirlockRuntimeChecks.EscUp && key == KeyCode.Escape)
        { AirlockRuntimeChecks.EscUp = true; __result = true; }
    }
}
[HarmonyPatch(typeof(GameStateGame), "updateAutoSave")]
internal static class AirlockChecksNoAutosave
{
    private static bool Prefix() { return !AirlockRuntimeChecks.Claimed; }
}
[HarmonyPatch(typeof(GameStateGame), "saveGame")]
internal static class AirlockChecksScratchSave
{
    private static bool Prefix(string path)
    {
        if (!AirlockRuntimeChecks.Claimed) return true;
        return AirlockRuntimeChecks.SaveAllowed && new[] { "airlock.sav" }.Any(
            name => String.Equals(Path.GetFullPath(path), Path.Combine(AirlockRuntimeChecks.Scratch, name),
                StringComparison.OrdinalIgnoreCase));
    }
}

[HarmonyPatch(typeof(GameStateGame), "onGui")]
internal static class AirlockIconPanel
{
    internal static Texture2D[] Icons;
    internal static bool Visible;
    private static void Postfix()
    {
        if (!Visible) return;
        var old = GUI.color; var matrix = GUI.matrix;
        GUI.matrix = Matrix4x4.identity;
        float x = (Screen.width - 620) / 2, y = (Screen.height - 310) / 2;
        GUI.color = new Color(0, 0, 0, .9f); GUI.DrawTexture(new Rect(x,y,620,310), Texture2D.whiteTexture);
        var style = new GUIStyle(GUI.skin.label); style.fontSize = 22;
        for(int row=0;row<2;row++) {
            float top=y+40+row*130; GUI.color=Color.white;
            GUI.Label(new Rect(x+20,top+15,220,40), row==0 ? "Airlock" : "Twin Airlock",style);
            GUI.DrawTexture(new Rect(x+270,top,64,64),Icons[row]);
            GUI.DrawTexture(new Rect(x+380,top+16,32,32),Icons[row]);
            GUI.color=new Color(.45f,.45f,.45f,1);
            GUI.DrawTexture(new Rect(x+470,top,64,64),Icons[row]);
            GUI.DrawTexture(new Rect(x+565,top+16,32,32),Icons[row]);
        }
        GUI.color=old; GUI.matrix=matrix;
    }
}
