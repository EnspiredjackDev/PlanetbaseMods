// Diagnostic plugin. Run only on a disposable late colony, as described in README.md.
using BepInEx;
using HarmonyLib;
using Planetbase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

[BepInPlugin("local.planetbase.raid-checks", "Raid Checks", "1.0.0")]
[BepInDependency("local.planetbase.tweaks")]
[HarmonyPatch]
public sealed class IntruderRaidsRuntimeChecks : BaseUnityPlugin
{
    private static bool claimed, started, saving, menu;
    private static string scratch, phase;
    private static Type raids;
    private static object State { get { return Field(raids, "history"); } }
    private static int Value(string name) { return (int)Field(State, name); }
    private static double WatchUntil { get { return (double)Field(State, "WatchUntil"); } }
    private static Dictionary<Character, Target> Orders
    {
        get { return (Dictionary<Character, Target>)Field(AccessTools.TypeByName("PlanetbaseTweaks.GuardResponse"), "Orders"); }
    }

    private static int Warnings()
    {
        var log = MessageLog.getInstance();
        return Enumerable.Range(0, log.getMessageCount()).Count(i =>
            log.getMessage(i).getDescription().Contains("Suspicious transmission"));
    }
    private static List<Character> Invaders
    {
        get { return Character.getSpecializationCharacters(SpecializationList.IntruderInstance) ?? new List<Character>(); }
    }

    private void Awake()
    {
        var marker = Path.ChangeExtension(typeof(IntruderRaidsRuntimeChecks).Assembly.Location, ".path");
        if (!File.Exists(marker)) return;
        scratch = Path.GetFullPath(File.ReadAllText(marker).Trim());
        phase = Path.GetFileName(scratch);
        var player = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Planetbase");
        if (scratch.StartsWith(player, StringComparison.OrdinalIgnoreCase)
            || !File.Exists(Path.Combine(scratch, "colony.sav"))) throw new Exception("Missing scratch colony");
        raids = AccessTools.TypeByName("PlanetbaseTweaks.IntruderRaids");
        new Harmony("local.planetbase.raid-checks").PatchAll(typeof(IntruderRaidsRuntimeChecks).Assembly);
    }

    private static object Field(object obj, string name)
    {
        var type = obj as Type;
        return AccessTools.Field(type ?? obj.GetType(), name).GetValue(type == null ? obj : null);
    }

    private static void Report(string text)
    {
        File.AppendAllText(Path.Combine(scratch, "assertions.log"), text + "\n");
    }

    private static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
        Report("PASS " + description);
    }

    private static void Load()
    {
        GameManager.getInstance().setGameStateGameLoad(Path.Combine(scratch, "colony.sav"), 0, null);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GameStateTitle), "update")]
    private static void Title()
    {
        if (claimed) return;
        claimed = true;
        if (phase == "approach") GameManager.getInstance().setGameStateSettings();
        else Load();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GameStateSettings), "update")]
    private static void Settings()
    {
        if (menu) return;
        menu = true;
        UnityEngine.Object.FindObjectOfType<GameBehaviour>().StartCoroutine(Run(Menu()));
    }

    private static string click;
    private static int index;
    [HarmonyPostfix, HarmonyPatch(typeof(GuiRenderer), "renderTitleButton")]
    private static void Click(string text, ref bool __result)
    {
        if (click == null || Event.current.type != EventType.Repaint) return;
        if (text == "Planetbase Tweaks" && click == text ||
            ((text == "On" || text == "Off") && ++index == 9 && click == text))
        {
            click = null;
            __result = true;
        }
    }

    private static IEnumerator Menu()
    {
        var settings = AccessTools.TypeByName("PlanetbaseTweaks.FeatureSettings");
        foreach (var label in new[] {"Planetbase Tweaks", "On", "Off"})
        {
            for (int i = 0; i < 15; i++) yield return null;
            index = 0;
            click = label;
            for (int i = 0; i < 120 && click != null; i++) yield return null;
            Check(click == null, "Title button " + label);
            for (int i = 0; i < 10; i++) yield return null;
            Check((bool)AccessTools.Property(settings, "Raids").GetValue(null, null) == (label != "On"),
                "Ninth switch state after " + label);
            yield return new WaitForEndOfFrame();
            Capture("settings-" + label);
        }
        AccessTools.Field(AccessTools.TypeByName("PlanetbaseTweaks.FeatureMenu"), "open").SetValue(null, false);
        Load();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Input), "get_anyKey")]
    private static void Continue(ref bool __result)
    {
        if (claimed && !started && GameManager.getInstance().getGameState() is GameStateGame
            && Field(GameManager.getInstance(), "mState").ToString() == "Waiting") __result = true;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
    private static void StartChecks()
    {
        if (started || !claimed) return;
        started = true;
        TimeManager.getInstance().pause();
        UnityEngine.Object.FindObjectOfType<GameBehaviour>().StartCoroutine(Run(Execute()));
    }

    [HarmonyPrefix, HarmonyPatch(typeof(GameStateGame), "saveGame")]
    private static bool Save() { return saving; }

    [HarmonyPrefix, HarmonyPatch(typeof(GameStateGame), "updateAutoSave")]
    private static bool NoAutosave() { return false; }

    private static IEnumerator Run(IEnumerator steps)
    {
        while (true)
        {
            bool more;
            try { more = steps.MoveNext(); }
            catch (Exception ex) { Report("FAIL " + ex); Application.Quit(); yield break; }
            if (!more) break;
            yield return steps.Current;
        }
        if (!started) yield break;
        Report("ALL PASS");
        Application.Quit();
    }

    private static void Capture(string name)
    {
        var shot = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(scratch, name + ".jpg"), shot.EncodeToJPG(90));
        UnityEngine.Object.Destroy(shot);
    }

    private static void SaveAs(string name)
    {
        saving = true;
        try { ((GameStateGame)GameManager.getInstance().getGameState()).saveGame(Path.Combine(scratch, name + ".sav")); }
        finally { saving = false; }
    }

    private static void Look(Vector3 target, float height, float angle)
    {
        var camera = CameraManager.getInstance().getTransform();
        camera.position = target + Quaternion.Euler(0, angle, 0) * new Vector3(0, height, height * .7f);
        camera.LookAt(target + Vector3.up);
        CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
    }

    private static bool photo;
    [HarmonyPostfix, HarmonyPatch(typeof(Input), "GetKey", typeof(KeyCode))]
    private static void HideHud(KeyCode __0, ref bool __result)
    {
        if (photo && __0 == KeyCode.Space) __result = true;
    }

    private static IEnumerator Disembark(LandingShip ship)
    {
        var clock = TimeManager.getInstance();
        var camera = CameraManager.getInstance().getTransform();
        var origin = ship.getPosition();
        var forward = -ship.getTransform().forward;
        var start = Colony.getInstance().getGameTime();
        photo = true;
        clock.setNormalSpeed();
        for (int step = 0; step < 5; step++)
        {
            double until = start + step * .4;
            while (Colony.getInstance().getGameTime() < until) yield return null;
            clock.pause();
            var groupCentre = Invaders.Aggregate(Vector3.zero, (pos, c) => pos + c.getPosition()) / Invaders.Count;
            foreach (int angle in new[] { -49, -30, -15, 8, 24, 39 })
            {
                var target = Vector3.Lerp(origin, groupCentre, .76f);
                var dir = Quaternion.Euler(0, angle, 0) * forward;
                camera.position = target + dir * 10.4f + Vector3.up * (angle == 8 || angle == -30 ? 2.9f : 4.6f);
                camera.LookAt(target + Vector3.up * 1.4f);
                CameraManager.getInstance().setCameraTransform(new SimpleTransform(camera));
                for (int f = 0; f < 4; f++) yield return null;
                yield return new WaitForEndOfFrame();
                Capture("arrival-" + step + "-" + angle);
            }
            clock.unpause();
        }
        photo = false;
    }

    private static IEnumerator Execute()
    {
        var colony = Colony.getInstance();
        var clock = TimeManager.getInstance();
        int people = Character.getCountOfType<Colonist>();
        int armed = Character.getArmedCount(SpecializationList.find<Guard>());
        Report("phase=" + phase + " colonists=" + people + " armed=" + armed);
        bool warning = phase == "warning" || phase == "art";
        bool responding = warning || phase == "resume";
        LandingShip arrival = null;
        if (phase == "approach" || phase == "ordinary" || phase == "off" || warning)
        {
            Check(Value("Defences") == 0 && !Invaders.Any(), "old save begins without raid history");
            clock.unpause();
            double waitUntil = colony.getGameTime() + 4;
            float timeout = Time.realtimeSinceStartup + 30;
            while (colony.getGameTime() < waitUntil && Time.realtimeSinceStartup < timeout) yield return null;
            Check(colony.getGameTime() >= waitUntil, "simulation running");
            clock.pause();
            Report("prestige=" + colony.getPrestigeIndicator().getValue() + " staffed=" +
                AccessTools.Method(raids, "StaffedConsole").Invoke(null, null));
            if (warning)
            {
                var console = ConstructionComponent.findOperational(ComponentTypeList.find<SecurityConsole>());
                Check(console != null, "powered console");
                if (!console.anyInteractions())
                {
                    var guard = Character.getSpecializationCharacters(SpecializationList.find<Guard>())
                        .First(g => !g.isKo() && !g.anyInteractions() && g.getLocation() == Location.Interior);
                    Interaction.create<InteractionOperate>(guard, console);
                }
                Check((bool)AccessTools.Method(raids, "StaffedConsole").Invoke(null, null), "console in use");
            }
            colony.getPrestigeIndicator().setValue(900);
            if (phase != "ordinary") AccessTools.Field(State.GetType(), "Defences").SetValue(State, 6);
            var pad = LandingShipManager.findLandingModule(LandingShip.Size.Regular);
            Check(pad != null, "free pad");
            var ship = phase == "ordinary" || warning ? LandingShip.create<ColonistShip>(pad, LandingShip.Size.Regular)
                : LandingShip.create<VisitorShip>(pad, LandingShip.Size.Regular);
            int seed = 0;
            do { Random.InitState(++seed); } while (Random.Range(0, 100) < 97 || Random.Range(19, 21) != 20);
            Random.InitState(seed);
            ship.setIntruders();
            if (warning)
            {
                Check(Warnings() == 1 && WatchUntil > colony.getGameTime(), "one early warning");
                Check(!Invaders.Any() && (phase == "art" ? Value("Escort") == 0 : Ship.find(Value("Escort")) is ColonistShip),
                    "warning before landing with the expected number of ships");
                arrival = ship;
                Report("orders=" + Orders.Count + " posts=" + String.Join(",", Orders.Values.Select(t => t.getSelectable().getId().ToString()).Distinct().ToArray()));
                Check(Orders.Count > 0 && Orders.Count <= 12 && Orders.All(p => p.Key.getTarget() == p.Value
                    && p.Key.hasStatusFlag(Character.StatusFlagArmed) && p.Key.getSpecialization() is Guard
                    && !p.Key.anyInteractions() && p.Key.getLocation() == Location.Interior
                    && p.Value.getLocation() == Location.Interior && !((Module)p.Value.getSelectable()).hasFlag(ModuleType.FlagAirlock)),
                    "available armed guards sent to interior rooms without booking the airlocks");
                Check((bool)AccessTools.Method(raids, "StaffedConsole").Invoke(null, null), "operator still at console");
                if (phase == "warning")
                {
                    yield return new WaitForEndOfFrame();
                    SaveAs("warned");
                }
            }
            else Check(WatchUntil == 0 && Orders.Count == 0, "no deployment without a warning");
            if (phase == "approach")
            {
                Check(Value("Total") == 20 && Value("Primary") == ship.getId(), "20 in one assault");
                var escort = Ship.find(Value("Escort"));
                Check(escort is VisitorShip && Field(escort, "mTargetModule") != pad, "visitor escort reserves different pad");
                yield return new WaitForEndOfFrame();
                SaveAs("incoming");
                yield break;
            }
            if (!warning) Check(Value("Total") == 0 && Value("Escort") == 0, "ordinary raid stays native");
            if (phase == "off") Check(!HelpManager.getInstance().findItem("tweaks-guide").getLinks().Contains("tweaks-intruder-raids"), "no disabled help topic");
        }
        else if (phase == "landed")
        {
            Check(Value("Population") > 0 && !Invaders.Any(i => i.isDead()) && Invaders.Count == 20
                && Value("Primary") == 0 && Value("Escort") == 0, "active battle restored without another landing");
        }
        else
        {
            Check(Value("Total") == 20 && Ship.find(Value("Primary")) != null && Ship.find(Value("Escort")) != null,
                "two native ship IDs and 20 attackers restored on restart");
            if (phase == "resume") Check(WatchUntil > colony.getGameTime() && Warnings() == 0, "watch restored silently");
        }

        Construction.setRenderTops(false, true);
        clock.setNormalSpeed();
        clock.increaseSpeed();
        clock.increaseSpeed();
        clock.unpause();
        var game = (GameStateGame)GameManager.getInstance().getGameState();
        if ((bool)Field(game, "mRenderTops")) game.onButtonRenderTops(null);
        float deadline = Time.realtimeSinceStartup + 175;
        int maximum = 0, captures = 0, seen = 0;
        bool ran = false, arrived = false;
        int posts = 0;
        double next = 0;
        while (Time.realtimeSinceStartup < deadline)
        {
            yield return null;
            var live = Invaders.Where(i => !i.isDead()).ToList();
            double now = colony.getGameTime();
            if (phase == "cancel" && Orders.Count != 0)
                throw new Exception("disabled feature issued a guard order");
            if (responding && maximum == 0)
            {
                posts = Math.Max(posts, Orders.Values.Select(t => t.getSelectable()).Distinct().Count());
                if (!ran) ran = Orders.Any(p => p.Key.getTarget() == p.Value
                    && (float)Field(p.Key, "mCurrentSpeed") > p.Key.getMaxSpeed() * 1.45f
                    && (CharacterAnimationType)AccessTools.Method(typeof(Character), "getWalkAnimationType").Invoke(p.Key, null) == CharacterAnimationType.Run);
                if (!arrived) arrived = Orders.Any(p => p.Key.getCurrentConstruction() == p.Value.getSelectable() && p.Key.isFree());
            }
            if (Invaders.Count > maximum)
            {
                maximum = Invaders.Count;
                Report("Landed " + maximum + " at " + now);
                if (phase == "cancel")
                {
                    Check(WatchUntil == 0 && Orders.Count == 0 && Warnings() == 0 && maximum <= 10,
                        "disabled in flight, no warning or guard orders and a normal landing");
                    yield break;
                }
                if (responding)
                {
                    if (phase == "resume") Check(Warnings() == 0, "no repeat warning");
                    Report("ran=" + ran + " arrived=" + arrived + " posts=" + posts + " orders=" + Orders.Count);
                    Check(ran && arrived && posts == (phase == "art" ? 1 : 2), "guards ran and reached a post before touchdown");
                    Check(!live.Any(i => i.hasStatusFlag(Character.StatusFlagDetected)), "passengers still disguised");
                    if (phase == "art")
                    {
                        Check(maximum == 20, "all 20 arrived on one ship");
                        var frames = Disembark(arrival);
                        while (frames.MoveNext()) yield return frames.Current;
                        yield break;
                    }
                }
                if (phase == "ordinary" || phase == "off")
                {
                    Check(maximum >= 1 && maximum <= 10 && (Value("Population") > 0) == (phase == "ordinary"),
                        "vanilla landing count and correct tracking state");
                    yield break;
                }
                if (maximum == 20)
                {
                    Check(Value("Population") > 0 && Value("Primary") == 0 && Value("Escort") == 0, "all landed once");
                    yield return new WaitForEndOfFrame();
                    SaveAs("landed");
                }
            }
            if (maximum > 0 && Value("Population") == 0) break;
            if (live.Count == 0 || now < next) continue;
            var inside = live.Where(i => i.getLocation() == Location.Interior).ToList();
            var detected = inside.Where(i => i.hasStatusFlag(Character.StatusFlagDetected)).ToList();
            seen = Math.Max(seen, detected.Count);
            if (captures >= (phase == "resume" ? 4 : 28)) { if (clock.getTimeScale() < 4) clock.increaseSpeed(); continue; }
            if ((captures > 0 && inside.Count == 0) || (captures > 1 && detected.Count == 0)) continue;
            var group = detected.Count > 0 ? detected : inside.Count > 0 ? inside : live;
            var guards = Character.getSpecializationCharacters(SpecializationList.find<Guard>());
            var focus = group.OrderByDescending(c => group.Count(a => Vector3.Distance(c.getPosition(), a.getPosition()) < 10) * 2
                + guards.Count(a => Vector3.Distance(c.getPosition(), a.getPosition()) < 10)).First();
            Look(focus.getPosition(), captures == 0 ? 20 : 8 + (captures % 4) * 2, 60 + captures * 55);
            Construction.setRenderTops(false, true);
            next = now + (detected.Count > 0 ? 1.6 : 4);
            Report("frame=" + captures + " live=" + live.Count + " inside=" + inside.Count + " detected=" + detected.Count);
            for (int f = 0; f < 6; f++) yield return null;
            yield return new WaitForEndOfFrame();
            Capture("raid-" + captures++);
        }
        // The native headcount still includes bodies awaiting removal.
        var characters = (List<Character>)Field(typeof(Character), "mCharacters");
        int survivors = characters.Count(c => c is Colonist && !c.isDead());
        Report("Losses=" + (people - survivors) + " recovery=" + Value("Recovery"));
        Check(maximum == 20 && seen > 0, "20 arrived and native detection worked");
        Check(WatchUntil == 0 && Orders.Count == 0, "guard orders cleared");
        bool heavy = people - survivors >= 3 && (people - survivors) * 50 >= people;
        Check(Value("Population") == 0 && Value("Recovery") == (heavy ? 2 : 1)
            && Value("Defences") == (heavy ? 4 : 7), "resolved once with the expected recovery period");
        yield return new WaitForEndOfFrame();
        SaveAs("finished");
    }
}
