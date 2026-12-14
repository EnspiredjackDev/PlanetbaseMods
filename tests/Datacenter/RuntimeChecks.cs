// Separately compiled diagnostic; never included in the playable plugin.
// MiningRuntimeChecks.path points at protected scratch outside the player folder.
// phase.txt: new, reload, paid, old. Each phase needs a full process restart.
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

[BepInPlugin("local.planetbase.mining-checks", "Mining Payout Runtime Checks", "1.0.0")]
[BepInDependency("local.planetbase.tweaks")]
public sealed class MiningRuntimeChecks : BaseUnityPlugin
{
    internal static string Scratch, Phase, RunId;
    internal static bool Enabled, Claimed, Running, Finished, SaveAllowed, EscDown, EscUp;
    internal static int Messages;
    private static BepInEx.Logging.ManualLogSource Log;
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    private static readonly List<ConstructionComponent> Racks = new List<ConstructionComponent>();
    private static readonly List<Module> Homes = new List<Module>();
    private static string SavePath { get { return Path.Combine(Scratch, Phase == "paid" ? "paid.sav" : "pending.sav"); } }
    private static object Ledger { get { return Field(Mod("RackPayoutPatch"), "Earnings"); } }
    private static int Pending { get { return (int)AccessTools.Property(Ledger.GetType(), "PendingCoins").GetValue(Ledger, null); } }
    private static int Coins { get { return Resource.getTotalAmounts().getAmount(ResourceTypeList.find<Coins>()); } }
    private static float DayLength { get { return EnvironmentManager.getInstance().getTime1Day(); } }
    private static int Day { get { return (int)(Colony.getInstance().getGameTime() / DayLength); } }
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
        var marker = Path.ChangeExtension(typeof(MiningRuntimeChecks).Assembly.Location, ".path");
        if (!File.Exists(marker)) return;
        Scratch = Path.GetFullPath(File.ReadAllText(marker).Trim());
        var player = Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Planetbase"));
        if (!Directory.Exists(Scratch) || Scratch.StartsWith(player, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Use protected scratch outside player data.");
        Phase = File.ReadAllText(Path.Combine(Scratch, "phase.txt")).Trim();
        if (!new[] { "new", "reload", "paid", "old" }.Contains(Phase))
            throw new Exception("Unknown mining test phase.");
        if (Phase == "new" && File.Exists(SavePath))
            throw new Exception("Refusing to overwrite an existing fixture.");
        RunId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", Culture);
        new Harmony("local.planetbase.mining-checks").PatchAll(typeof(MiningRuntimeChecks).Assembly);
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
    private static Indicator Progress(ConstructionComponent rack)
    {
        return (Indicator)Field(rack, "mProductionProgress");
    }
    private static void Near(float actual, float expected, string message)
    {
        Check(Math.Abs(actual - expected) < .0001f, message + ": " + actual + " expected " + expected);
    }
    private static void Produce(ConstructionComponent rack, float step)
    {
        Call(rack, "updateProduction", step);
    }
    private static void Queue(ConstructionComponent rack)
    {
        Progress(rack).setValue(.95f);
        Produce(rack, DayLength * .1f);
    }
    private static void Setup()
    {
        var characters = (List<Character>)Field(typeof(Character), "mCharacters");
        Check(characters.Count > 0 && EscDown, "Esc landing skip completed with crew");
        // Landing can end before Colony's 2.6-second population-cache refresh.
        // Refresh it before advancing the fixture clock beyond game-over's grace.
        Call(Colony.getInstance(), "tick", 0f);
        Check(Colony.getInstance().getColonistCount() > 0, "native population cache refreshed after landing");
        var origin = characters[0].getPosition();
        for (int i = 0; i < 2; i++)
        {
            var home = Module.create(origin + new Vector3(35 + i * 22, 0, 0), 1,
                ModuleTypeList.find("ModuleTypeDatacenter"));
            home.setPositionY(TerrainGenerator.getInstance().getFloorHeight());
            home.onUserPlaced();
            home.onBuilt();
            home.setPower(true);
            Homes.Add(home);
            for (int j = 0; j < 2; j++)
            {
                var rack = ConstructionComponent.create(home, ComponentTypeList.find("ServerRack"));
                bool valid = false;
                for (int z = -5; z <= 5 && !valid; z++)
                    for (int x = -5; x <= 5 && !valid; x++)
                    {
                        rack.setPosition(home.getPosition() + new Vector3(x * .65f, .1f, z * .65f));
                        valid = home.canPlaceComponent(rack);
                    }
                Check(valid, "rack accepted by native snapping/placement");
                home.addComponent(rack);
                rack.onUserPlaced();
                rack.onBuilt();
                Check(rack.isOperational(), "fixture rack operational");
                Racks.Add(rack);
            }
        }
    }
    private static void PauseChecks()
    {
        var rack = Racks[0];
        var home = Homes[0];
        home.updatePowerGeneration();
        Check(home.getPowerGeneration() == -19000, "Datacenter with two enabled racks draws 19 kW");
        Progress(rack).setValue(.42f);
        rack.setEnabled(false);
        home.updatePowerGeneration();
        Check(home.getPowerGeneration() == -11000, "disabling one rack removes 8 kW of draw");
        Produce(rack, DayLength);
        Near(Progress(rack).getValue(), .42f, "disabled rack pauses");
        rack.setEnabled(true);
        home.setEnabled(false);
        Produce(rack, DayLength);
        Near(Progress(rack).getValue(), .42f, "disabled Datacenter pauses");
        home.setEnabled(true);
        home.setPower(false);
        Produce(rack, DayLength);
        Near(Progress(rack).getValue(), .42f, "power outage pauses");
        home.setPower(true);
        Produce(rack, 0);
        Near(Progress(rack).getValue(), .42f, "zero timestep pauses");
        Check(Pending == 0, "paused production grants no earnings");
    }
    private static IEnumerator Boundary(int expected, bool fast)
    {
        int before = Coins, notices = Messages;
        int next = Day + 1;
        Set(Colony.getInstance(), "mGameTime", next * (double)DayLength - .15);
        TimeManager.getInstance().setNormalSpeed();
        if (fast) { TimeManager.getInstance().increaseSpeed(); TimeManager.getInstance().increaseSpeed(); }
        TimeManager.getInstance().unpause();
        Info("BOUNDARY start time=" + Colony.getInstance().getGameTime()
            + " dayLength=" + DayLength + " next=" + next
            + " state=" + Field(GameManager.getInstance(), "mState")
            + " scale=" + TimeManager.getInstance().getTimeScale());
        float deadline = Time.realtimeSinceStartup + 10;
        while (Day < next && Time.realtimeSinceStartup < deadline) yield return null;
        // Let native resource-panel refresh and message entrance animation run.
        float showUntil = Time.realtimeSinceStartup + 1.5f;
        while (Time.realtimeSinceStartup < showUntil) yield return null;
        Info("BOUNDARY end time=" + Colony.getInstance().getGameTime()
            + " day=" + Day + " scale=" + TimeManager.getInstance().getTimeScale()
            + " cinematic=" + CameraManager.getInstance().getCinematic()
            + " window=" + ((GameGui)Field(GameManager.getInstance().getGameState(), "mGameGui")).getWindow());
        TimeManager.getInstance().pause();
        Check(Day == next, "normal simulation crossed colony day boundary at " + (fast ? "4x" : "1x"));
        Check(Coins == before + expected, "day-end balance increased by combined " + expected);
        Check(Messages == notices + (expected > 0 ? 1 : 0), "exactly the expected number of mining notifications");
        Check(Pending == 0, "daily payout cleared pending earnings");
        if (expected > 0)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "payout-" + Phase + "-" + RunId + ".png"));
            yield return null;
            yield return null;
        }
        for (int i = 0; i < 5; i++) yield return null;
        Check(Coins == before + expected && Messages == notices + (expected > 0 ? 1 : 0),
            "paused repeated updates cannot duplicate settlement");
    }
    private static XmlDocument Snapshot()
    {
        var doc = new XmlDocument();
        doc.LoadXml("<expected/>");
        var root = doc.DocumentElement;
        root.SetAttribute("coins", Coins.ToString(Culture));
        root.SetAttribute("pending", Pending.ToString(Culture));
        root.SetAttribute("day", Day.ToString(Culture));
        root.SetAttribute("process", ProcessStamp);
        foreach (var rack in Racks)
        {
            var node = doc.CreateElement("rack");
            node.SetAttribute("id", rack.getId().ToString(Culture));
            node.SetAttribute("progress", Progress(rack).getValue().ToString("R", Culture));
            node.SetAttribute("position", rack.getPosition().ToString("F4"));
            root.AppendChild(node);
        }
        return doc;
    }
    private static void CompareSnapshot()
    {
        var doc = new XmlDocument();
        doc.Load(Path.Combine(Scratch, Phase == "paid" ? "paid-expected.xml" : "expected.xml"));
        var root = doc.DocumentElement;
        Check(root.GetAttribute("process").Contains(":") && root.GetAttribute("process") != ProcessStamp,
            "full process restart confirmed");
        Check(Coins == int.Parse(root.GetAttribute("coins")), "saved coin balance restored exactly");
        Check(Pending == int.Parse(root.GetAttribute("pending")), "saved unpaid earnings restored exactly");
        Check(Day == int.Parse(root.GetAttribute("day")), "saved colony day restored");
        var all = (List<ConstructionComponent>)Field(typeof(ConstructionComponent), "mComponents");
        foreach (XmlElement node in root.SelectNodes("rack"))
        {
            var rack = all.Single(r => r.getId() == int.Parse(node.GetAttribute("id")));
            Racks.Add(rack);
            Near(Progress(rack).getValue(), float.Parse(node.GetAttribute("progress"), Culture),
                "saved partial rack progress");
            Check(rack.getPosition().ToString("F4") == node.GetAttribute("position"), "saved rack position retained");
        }
        Check(Racks.Count == 4, "all four saved racks restored without duplicates");
        Check(Messages == 0, "loading did not replay a mining notification");
    }
    private static IEnumerator Execute(GameStateGame game)
    {
        float deadline = Time.realtimeSinceStartup + 90;
        while (CameraManager.getInstance().isCinematic() && Time.realtimeSinceStartup < deadline) yield return null;
        Check(!CameraManager.getInstance().isCinematic(), "landing/loading cinematic completed");
        TimeManager.getInstance().pause();
        if (Phase == "new")
        {
            Setup();
            PauseChecks();
            Set(Colony.getInstance(), "mGameTime", 10.25 * DayLength);
            Construction.updateAll(0, 0);
            int before = Coins, notices = Messages;
            int rate = (int)Call(Mod("Mining"), "RateForDay", Day);
            for (int i = 0; i < Racks.Count; i++)
            {
                Progress(Racks[i]).setValue(.95f - i * .1f);
                Produce(Racks[i], DayLength * (.1f + i * .1f));
                Construction.updateAll(0, 0);
                Check(Pending == (i + 1) * rate, "staggered rack earnings accumulate across Datacenters");
                Check(Coins == before && Messages == notices, "rack completion does not pay or notify mid-day");
            }
            yield return Boundary(4 * rate, false);
            foreach (var rack in Racks) rack.setEnabled(false);
            yield return Boundary(0, true);
            foreach (var rack in Racks) rack.setEnabled(true);
            foreach (var home in Homes) home.setPower(true);
            Queue(Racks[0]);
            Queue(Racks[2]);
            Check(Pending > 0, "new unpaid earnings ready for persistence");
            Racks[0].setEnabled(false);
            Homes[1].setEnabled(false);
            yield return new WaitForEndOfFrame();
            SaveAllowed = true;
            try { game.saveGame(SavePath); }
            finally { SaveAllowed = false; }
            Check(File.Exists(SavePath), "full pending colony save written");
            Snapshot().Save(Path.Combine(Scratch, "expected.xml"));
        }
        else if (Phase == "reload" || Phase == "paid")
        {
            CompareSnapshot();
            int amount = Pending;
            yield return Boundary(amount, Phase == "paid");
            if (Phase == "reload")
            {
                yield return new WaitForEndOfFrame();
                SaveAllowed = true;
                try { game.saveGame(Path.Combine(Scratch, "paid.sav")); }
                finally { SaveAllowed = false; }
                Snapshot().Save(Path.Combine(Scratch, "paid-expected.xml"));
                Check(File.Exists(Path.Combine(Scratch, "paid.sav")), "post-payment colony save written");
            }
        }
        else
        {
            var original = new XmlDocument();
            original.Load(Path.Combine(Scratch, "old.sav"));
            Check(original.SelectSingleNode("//tweaks-mining-payout") == null, "compatibility fixture has no mining metadata");
            Check(Pending == 0 && Messages == 0, "existing colony loads without invented earnings/messages");
            var all = (List<ConstructionComponent>)Field(typeof(ConstructionComponent), "mComponents");
            var savedCoins = original.SelectSingleNode("//resources//amount[resource-type/@value='Coins']/amount");
            Check(savedCoins != null && Coins == int.Parse(savedCoins.Attributes["value"].Value),
                "existing colony coin balance unchanged");
            int count = 0;
            foreach (XmlElement node in original.SelectNodes("//component[component-type/@value='ServerRack']"))
            {
                var rack = all.Single(r => r.getId() == int.Parse(node["id"].GetAttribute("value")));
                Near(Progress(rack).getValue(), float.Parse(node["production-progress"].GetAttribute("value"), Culture),
                    "existing rack partial progress unchanged");
                count++;
            }
            Check(count == all.Count(r => r.getComponentType().GetType().Name == "ServerRack"),
                "existing rack count unchanged");
            Call(Ledger, "Add", 17); // Controlled sentinel solely for lifecycle reset.
            GameManager.getInstance().setGameStateTitle();
            float resetDeadline = Time.realtimeSinceStartup + 10;
            while (GameManager.getInstance().getGameState() is GameStateGame
                && Time.realtimeSinceStartup < resetDeadline) yield return null;
            Check(GameManager.getInstance().getGameState() is GameStateTitle && Pending == 0,
                "return to title clears pending earnings between colonies");
        }
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "mining-" + Phase + "-" + RunId + ".png"));
        yield return null;
        yield return null;
        Complete("ALL PASS " + Phase);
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
internal static class MiningChecksTitle
{
    private static void Postfix() { MiningRuntimeChecks.StartAtTitle(); }
}
[HarmonyPatch(typeof(Input), "get_anyKey")]
internal static class MiningChecksLoading
{
    private static void Postfix(ref bool __result)
    {
        if (MiningRuntimeChecks.Claimed && !MiningRuntimeChecks.Finished
            && GameManager.getInstance().getGameState() is GameStateGame
            && MiningRuntimeChecks.Field(GameManager.getInstance(), "mState").ToString() == "Waiting")
            __result = true;
    }
}
[HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
internal static class MiningChecksBegin
{
    private static void Prefix()
    {
        if (MiningRuntimeChecks.Claimed && MiningRuntimeChecks.Phase != "new")
            TimeManager.getInstance().pause();
    }
    private static void Postfix(GameStateGame __instance)
    {
        if (!MiningRuntimeChecks.Claimed || MiningRuntimeChecks.Running || MiningRuntimeChecks.Finished) return;
        MiningRuntimeChecks.Running = true;
        Object.FindObjectOfType<GameBehaviour>().StartCoroutine(MiningRuntimeChecks.Guarded(__instance));
    }
}
[HarmonyPatch(typeof(Input), "GetKeyDown", new[] { typeof(KeyCode) })]
internal static class MiningChecksEscDown
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (MiningRuntimeChecks.Claimed && !MiningRuntimeChecks.Finished && !MiningRuntimeChecks.EscDown
            && key == KeyCode.Escape && CameraManager.getInstance().getCinematic() is IntroCinemetic)
        { MiningRuntimeChecks.EscDown = true; __result = true; }
    }
}
[HarmonyPatch(typeof(Input), "GetKeyUp", new[] { typeof(KeyCode) })]
internal static class MiningChecksEscUp
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (MiningRuntimeChecks.Claimed && !MiningRuntimeChecks.Finished && MiningRuntimeChecks.EscDown
            && !MiningRuntimeChecks.EscUp && key == KeyCode.Escape)
        { MiningRuntimeChecks.EscUp = true; __result = true; }
    }
}
[HarmonyPatch(typeof(GameStateGame), "updateAutoSave")]
internal static class MiningChecksNoAutosave
{
    private static bool Prefix() { return !MiningRuntimeChecks.Claimed; }
}
[HarmonyPatch(typeof(GameStateGame), "saveGame")]
internal static class MiningChecksScratchSave
{
    private static bool Prefix(string path)
    {
        if (!MiningRuntimeChecks.Claimed) return true;
        return MiningRuntimeChecks.SaveAllowed && new[] { "pending.sav", "paid.sav" }.Any(
            name => String.Equals(Path.GetFullPath(path), Path.Combine(MiningRuntimeChecks.Scratch, name),
                StringComparison.OrdinalIgnoreCase));
    }
}
[HarmonyPatch(typeof(MessageLog), "addMessage")]
internal static class MiningChecksMessages
{
    private static void Prefix(Message message)
    {
        if (MiningRuntimeChecks.Claimed && message.getDescription().StartsWith("Crypto mining:"))
        {
            MiningRuntimeChecks.Messages++;
            MiningRuntimeChecks.Info("OBSERVED " + message.getDescription());
        }
    }
}
