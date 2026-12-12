// Standalone benchmark. Only load a disposable save from the marker directory.
using BepInEx;
using HarmonyLib;
using Planetbase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using Clock = System.Diagnostics.Stopwatch;

[BepInPlugin("local.planetbase.performance-checks", "Colony Benchmark", "1.0.0")]
[BepInDependency("local.planetbase.tweaks")]
public sealed class PerformanceRuntimeChecks : BaseUnityPlugin
{
    internal static bool Claimed, Running, Finished;
    private static string Scratch, RunId, Phase;
    private static BepInEx.Logging.ManualLogSource Log;
    private static long fixedTicks;
    private static int fixedCalls;
    private new static void Info(string message)
    {
        Log.LogInfo(message);
        File.AppendAllText(Path.Combine(Scratch, RunId + ".log"), message + "\n");
    }
    private void Awake()
    {
        Log = Logger;
        var marker = Path.ChangeExtension(typeof(PerformanceRuntimeChecks).Assembly.Location, ".path");
        if (!File.Exists(marker)) return;
        Scratch = Path.GetFullPath(File.ReadAllText(marker).Trim());
        var player = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Planetbase"));
        if (!File.Exists(Path.Combine(Scratch, "bench.sav")) || Scratch.StartsWith(player, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Use protected scratch outside player data.");
        Phase = File.ReadAllText(Path.Combine(Scratch, "phase.txt")).Trim();
        if (Phase != "baseline" && Phase != "optimized") throw new Exception("Unknown benchmark");
        RunId = Phase + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        new Harmony("local.planetbase.performance-checks").PatchAll(typeof(PerformanceRuntimeChecks).Assembly);
        Info("READY " + RunId);
    }
    [HarmonyPatch(typeof(GameStateGame), "fixedUpdate")]
    private static class FixedTime
    {
        static void Prefix(out long __state) { __state = Clock.GetTimestamp(); }
        static void Postfix(long __state) { fixedTicks += Clock.GetTimestamp() - __state; fixedCalls++; }
    }
    private static IEnumerator Measure(string label, int count, Action<float> move = null)
    {
        for (int i = 0; i < 15; i++) yield return null;
        var samples = new double[count];
        fixedCalls = 0;
        fixedTicks = 0;
        long previous = Clock.GetTimestamp();
        for (int i = 0; i < count; i++)
        {
            if (move != null) move((i + 1f) / count);
            yield return null;
            long now = Clock.GetTimestamp();
            samples[i] = (now - previous) * 1000.0 / Clock.Frequency;
            previous = now;
        }
        Array.Sort(samples);
        Info(String.Format(CultureInfo.InvariantCulture, "{0} n={1} mean={2:F2} median={3:F2} p95={4:F2} fps={5:F2} fixed={6:F2}ms/tick ({7}) camera={8}",
            label, count, samples.Average(), samples[count/2], samples[count*95/100], 1000/samples.Average(),
            fixedTicks*1000.0/Clock.Frequency/Math.Max(1,fixedCalls), fixedCalls, CameraManager.getInstance().getPosition()));
    }
    private static void Check(bool success, string label)
    {
        if (!success) throw new Exception(label);
        Info("PASS " + label);
    }
    private static float[] originalSun;
    private static List<Construction> buildings;
    private static Light[] Lights()
    {
        return buildings.Select(b => Field(b, "mLightComponent") as Light).Where(l => l != null).ToArray();
    }
    private static void CheckLights()
    {
        var lights = Lights();
        var position = CameraManager.getInstance().getPosition();
        int near = 0, fading = 0, far = 0;
        foreach (var light in lights)
        {
            float distance = Vector3.Distance(light.transform.position, position);
            if (distance <= 65) near++;
            else if (distance >= 90) far++;
            else fading++;
            bool full = Phase == "baseline" || distance <= 65;
            bool off = !full && distance >= 90;
            float t = Mathf.Clamp01((distance - 65) / 25);
            float expected = full ? .75f : .75f * (1 - t * t * (3 - 2 * t));
            if (!light.enabled || light.intensity <= 0 || light.shadows != (off ? LightShadows.None : LightShadows.Hard)
                || (!off && Mathf.Abs(light.shadowStrength - expected) > .0001f))
                throw new Exception("Unexpected dome light at " + distance + ": " + light.shadows + " strength=" + light.shadowStrength);
        }
        Check(near > 0 && far > 0 && fading > 0, "lit domes near/fading/far=" + near + "/" + fading + "/" + far);
    }
    private static IEnumerator CheckRecreatedLight()
    {
        var eye = CameraManager.getInstance().getPosition();
        var room = buildings.First(b => Field(b, "mLightComponent") != null && Vector3.Distance(eye, b.getPosition()) > 100);
        var previous = (Light)Field(room, "mLightComponent");
        room.setPower(false);
        room.updateLight(10);
        yield return null;
        Check(previous == null, "power loss destroyed the old light");
        room.setPower(true);
        for (int i = 0; i < 50; i++) room.updateLight(.1f);
        yield return null;
        var replacement = (Light)Field(room, "mLightComponent");
        Check(replacement != null && replacement.intensity > 0, "power restored a distant light");
        CheckLights();
        if (Phase != "optimized") yield break;
        var quality = ExtraQualitySettings.getQualityLevelSettings();
        bool previousSetting = quality.PointLightShadows;
        try
        {
            quality.PointLightShadows = false;
            yield return null;
            Check(Lights().All(l => l.shadows == LightShadows.None), "point shadows stay off when disabled by quality");
        }
        finally { quality.PointLightShadows = previousSetting; }
        yield return null;
        CheckLights();
    }
    private static IEnumerator Execute()
    {
        var manager = CameraManager.getInstance();
        var camera = manager.getCamera().GetComponent<Camera>();
        var clock = TimeManager.getInstance();
        var environment = EnvironmentManager.getInstance();
        var start = camera.transform.position;
        var rotation = camera.transform.rotation;
        var range = camera.layerCullDistances;
        var sun = MainLight.getInstance().getLightComponent();
        var expected = (float[])originalSun.Clone();
        if (Phase == "optimized")
            foreach (int layer in new[] { 10, 13, 14, 15 })
                if (expected[layer] == 0 || expected[layer] > 90) expected[layer] = 90;
        int sync = QualitySettings.vSyncCount;
        int cap = Application.targetFrameRate;
        Info("screen=" + Screen.width + "x" + Screen.height + " sync=" + sync + " quality=" + QualitySettings.GetQualityLevel());
        buildings = (List<Construction>)Field(typeof(Construction), "mConstructions");
        Info("Buildings and connections=" + buildings.Count + " characters=" + ((List<Character>)Field(typeof(Character), "mCharacters")).Count);
        try
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            clock.pause();
            for (int i = 0; i < 45; i++) yield return null;
            Check(expected.SequenceEqual(sun.layerShadowCullDistances), "main light shadow distances");
            clock.setNormalSpeed();
            foreach (bool night in new[] { true, false })
            {
                string label = night ? "night" : "day";
                environment.setTimeOfDay(night ? .93f : .25f);
                clock.unpause();
                double end = Colony.getInstance().getGameTime() + 4;
                float deadline = Time.realtimeSinceStartup + 20;
                while (Colony.getInstance().getGameTime() < end && Time.realtimeSinceStartup < deadline) yield return null;
                clock.pause();
                Check(Colony.getInstance().getGameTime() >= end, label + " simulation advances");
                yield return Measure(label + " paused", 150);
                if (night) CheckLights();
                else Check(Lights().Length == 0, "dome lights removed at daytime");
                ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, RunId + "-" + label + ".png"));
                for (int i = 0; i < 15; i++) yield return null;
                clock.unpause();
                Check(clock.getTimeScale() == 1, "normal simulation speed");
                yield return Measure(label + " running", 240);
                clock.pause();
                if (night)
                {
                    yield return Measure("night pan", 180, t => manager.setCameraTransform(new SimpleTransform(
                        start + rotation * Vector3.right * (40 * Mathf.Sin(t * 2 * Mathf.PI)), rotation)));
                    var target = Lights().OrderByDescending(l => Vector3.Distance(start, l.transform.position)).First();
                    manager.setCameraTransform(new SimpleTransform(target.transform.position + Vector3.up * 10, rotation));
                    for (int i = 0; i < 5; i++) yield return null;
                    Check(target.shadows == LightShadows.Hard && target.shadowStrength == .75f, "paused close-up restores shadows");
                    manager.setCameraTransform(new SimpleTransform(start, rotation));
                    for (int i = 0; i < 5; i++) yield return null;
                    CheckLights();
                    yield return CheckRecreatedLight();
                }
            }
            environment.setTimeOfDay(.90f);
            Construction.setRenderTops(false, true);
            clock.increaseSpeed();
            clock.increaseSpeed();
            clock.unpause();
            Check(clock.getTimeScale() == 4, "fast simulation speed");
            yield return Measure("night cutaway 4x", 240);
            clock.pause();
            CheckLights();
            Check(range.SequenceEqual(camera.layerCullDistances), "object visibility distances unchanged");
        }
        finally
        {
            QualitySettings.vSyncCount = sync;
            Application.targetFrameRate = cap;
        }
        GameManager.getInstance().setGameStateTitle();
    }
    internal static object Field(object owner, string name)
    {
        return AccessTools.Field(owner as Type ?? owner.GetType(), name).GetValue(owner is Type ? null : owner);
    }
    private static void Complete(string result)
    {
        if (Finished) return;
        Finished = true;
        Info(result);
        if (Claimed) Application.Quit();
    }
    internal static IEnumerator Guarded()
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(Execute());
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
    private static int titleFrames;
    internal static void StartAtTitle()
    {
        if (Finished) return;
        if (Claimed)
        {
            if (Running && ++titleFrames == 45) Complete(originalSun.SequenceEqual(MainLight.getInstance().getLightComponent().layerShadowCullDistances)
                ? "ALL PASS " + Phase + " including title restoration" : "FAIL leaked shadow distances");
            return;
        }
        originalSun = MainLight.getInstance().getLightComponent().layerShadowCullDistances;
        Claimed = true;
        Info("Loading scratch save");
        GameManager.getInstance().setGameStateGameLoad(Path.Combine(Scratch, "bench.sav"), 0, null);
    }
}
[HarmonyPatch(typeof(GameStateTitle), "update")]
internal static class PerformanceChecksTitle
{
    private static void Postfix() { PerformanceRuntimeChecks.StartAtTitle(); }
}
[HarmonyPatch(typeof(Input), "get_anyKey")]
internal static class PerformanceChecksLoading
{
    private static void Postfix(ref bool __result)
    {
        if (PerformanceRuntimeChecks.Claimed && !PerformanceRuntimeChecks.Finished
            && GameManager.getInstance().getGameState() is GameStateGame
            && PerformanceRuntimeChecks.Field(GameManager.getInstance(), "mState").ToString() == "Waiting")
            __result = true;
    }
}
[HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
internal static class PerformanceChecksBegin
{
    private static void Prefix()
    {
        if (PerformanceRuntimeChecks.Claimed)
            TimeManager.getInstance().pause();
    }
    private static void Postfix()
    {
        if (!PerformanceRuntimeChecks.Claimed || PerformanceRuntimeChecks.Running || PerformanceRuntimeChecks.Finished) return;
        PerformanceRuntimeChecks.Running = true;
        Object.FindObjectOfType<GameBehaviour>().StartCoroutine(PerformanceRuntimeChecks.Guarded());
    }
}
[HarmonyPatch(typeof(GameStateGame), "updateAutoSave")]
internal static class BenchmarkNoAutoSave { private static bool Prefix() { return !PerformanceRuntimeChecks.Claimed; } }
[HarmonyPatch(typeof(GameStateGame), "saveGame")]
internal static class BenchmarkNoSave
{
    private static bool Prefix() { return !PerformanceRuntimeChecks.Claimed; }
}
