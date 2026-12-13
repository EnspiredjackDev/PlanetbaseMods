// Explicitly compiled temporary diagnostic. No player save/load/write calls.
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Planetbase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.XR;

[BepInPlugin("local.planetbase.vr-checks", "Planetbase VR Checks", "0.1.0")]
[BepInDependency("local.planetbase.vr")]
public sealed class VrRuntimeChecks : BaseUnityPlugin
{
    internal static bool InjectWorld, InjectLeft, InjectRight, TooltipFixture;
    internal static Ray WorldRay;
    internal static bool Claimed, Finished, ColonyRequested, Running, EscDown, EscUp;
    internal static bool ContinueWithoutFocus;
    private static bool continueVerified;
    internal static string Scratch;
    internal static bool LoadingFixture;
    internal static Vector3? SavedCameraPosition;
    internal static float SavedCameraYaw;
    private static BepInEx.Logging.ManualLogSource Log;
    private static Type Session { get { return AccessTools.TypeByName("PlanetbaseVR.VrSession"); } }
    private static Type Ui { get { return AccessTools.TypeByName("PlanetbaseVR.UiSurface"); } }
    private static Type MathType { get { return AccessTools.TypeByName("PlanetbaseVR.VrMath"); } }

    private void Awake()
    {
        Log = Logger;
        string marker = Path.ChangeExtension(typeof(VrRuntimeChecks).Assembly.Location, ".path");
        Scratch = Path.GetFullPath(File.ReadAllText(marker).Trim());
        string player = Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Planetbase"));
        if (!Directory.Exists(Scratch) || Scratch.StartsWith(player, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Protected scratch outside player data is required.");
        new Harmony("local.planetbase.vr-checks").PatchAll(typeof(VrRuntimeChecks).Assembly);
        Info("READY");
    }
    internal static object Get(Type type, string name)
    {
        FieldInfo field = AccessTools.Field(type, name);
        return field != null ? field.GetValue(null) : AccessTools.Property(type, name).GetValue(null, null);
    }
    private static void Set(Type type, string name, object value) { AccessTools.Field(type, name).SetValue(null, value); }
    private static object Call(Type type, string name, params object[] args)
    { return AccessTools.Method(type, name).Invoke(null, args); }
    internal static void InjectFrame()
    {
        if (!InjectWorld || Finished) return;
        Set(Session, "PointerValid", true);
        Set(Session, "Pointer", WorldRay);
        Set(Session, "UiHit", false);
        Set(Ui, "UiGesture", false);
        Call(AccessTools.TypeByName("PlanetbaseVR.WorldButtons"), "Frame", InjectLeft, InjectRight, true);
    }
    internal static void TooltipDraw(GameStateGame game)
    {
        if (!TooltipFixture || Finished || Event.current.type != EventType.Repaint) return;
        Type capture = AccessTools.TypeByName("PlanetbaseVR.TooltipCapture");
        Call(capture, "Begin");
        try
        {
            object renderer = AccessTools.Field(typeof(GameStateGame), "mGuiRenderer").GetValue(game);
            AccessTools.Method(typeof(GuiRenderer), "renderBuildableTooltip").Invoke(renderer,
                new object[] { Screen.width * 0.25f, Screen.height * 0.9f, "ModuleTypeOxygenGenerator" });
        }
        finally { Call(capture, "End"); }
    }
    internal new static void Info(string text)
    {
        Log.LogInfo(text);
        File.AppendAllText(Path.Combine(Scratch, "assertions.log"), text + "\n");
    }
    private static void Check(bool success, string text)
    {
        if (!success) throw new Exception("ASSERTION FAILED: " + text);
        Info("PASS " + text);
    }

    internal static void Title()
    {
        if (Claimed) return;
        Claimed = true;
        UnityEngine.Object.FindObjectOfType<GameBehaviour>().StartCoroutine(Guard(TitleChecks()));
    }
    private static IEnumerator TitleChecks()
    {
        yield return null;
        var descriptors = new List<XRDisplaySubsystemDescriptor>();
        SubsystemManager.GetSubsystemDescriptors(descriptors);
        foreach (var descriptor in descriptors) Info("XR display descriptor: " + descriptor.id);
        Check(descriptors.Exists(d => d.id == "OpenVR Display"), "installed OpenVR subsystem is discovered by Unity");
        Camera camera = CameraManager.getInstance().getCamera().GetComponent<Camera>();
        float near = camera.nearClipPlane;
        int mask = camera.cullingMask;
        Call(Session, "Start", true);
        Check((bool)Get(Session, "Active"), "diagnostic preview can start without a headset");
        for (int i = 0; i < 8; i++) yield return null;
        yield return new WaitForEndOfFrame();
        Check((bool)Get(Session, "Active"), "VR callbacks survive native root-object cleanup");
        Check(GameObject.Find("Planetbase VR presentation") != null, "presentation root survives game startup");
        Type grab = AccessTools.TypeByName("PlanetbaseVR.PanelGrab");
        GameObject panel = GameObject.Find("Floating native interface");
        Rect handle = (Rect)Get(Ui, "MoveHandleRect");
        Vector3 point = panel.transform.TransformPoint(new Vector3(handle.center.x / Screen.width - 0.5f,
            0.5f - handle.center.y / Screen.height, 0));
        Ray grabRay = new Ray(camera.transform.position, point - camera.transform.position);
        Call(grab, "Process", grabRay, true, false, 0f, 0.05f);
        Vector3 initialPanel = (Vector3)Get(Ui, "PanelPosition");
        Check((bool)Call(grab, "Process", grabRay, true, true, 0f, 0.05f)
            && (bool)Get(grab, "Active"), "right trigger grabs the menu's visible move handle");
        Ray movedRay = new Ray(grabRay.origin + Vector3.right * 0.25f, grabRay.direction);
        Call(grab, "Process", movedRay, true, true, 0f, 0.05f);
        Vector3 movedPanel = (Vector3)Get(Ui, "PanelPosition");
        Check(Vector3.Distance(initialPanel, movedPanel) > 0.1f, "held menu follows controller movement");
        Call(grab, "Process", movedRay, true, true, -1f, 0.1f);
        Vector3 closer = (Vector3)Get(Ui, "PanelPosition");
        Check(Vector3.Distance(closer, movedRay.origin) < Vector3.Distance(movedPanel, movedRay.origin),
            "left stick down pulls a grabbed menu closer");
        Call(grab, "Process", movedRay, true, true, 1f, 0.1f);
        Check(Vector3.Distance((Vector3)Get(Ui, "PanelPosition"), movedRay.origin)
            > Vector3.Distance(closer, movedRay.origin), "left stick up pushes a grabbed menu farther away");
        Check((bool)Call(grab, "Process", movedRay, true, false, 0f, 0.05f) && !(bool)Get(grab, "Active"),
            "menu release is consumed without a native click");
        Vector3 releasedPanel = (Vector3)Get(Ui, "PanelPosition");
        Call(Ui, "UpdatePose");
        Check(Vector3.Distance(panel.transform.localPosition, releasedPanel) < 0.001f,
            "menu stays at its chosen position after release");
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "moved-menu.png"));
        yield return null;
        Call(grab, "Process", movedRay, false, false, 0f, 0.05f);
        Call(Session, "Recenter");
        Call(Ui, "UpdatePose");
        Check(Vector3.Distance(initialPanel, (Vector3)Get(Ui, "PanelPosition")) < 0.001f,
            "recenter restores a moved menu to its configured distance");
        CaptureTexture("title-ui.png");
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "title-preview.png"));
        yield return null;
        // Real window mouse events, through the same bridge used by the laser.
        // Preview doesn't poll controllers and therefore permits this controlled input.
        Type desktop = AccessTools.TypeByName("PlanetbaseVR.DesktopInput");
        float uiScale = Mathf.Max(1f, Screen.height / 900f);
        Vector2 uv = new Vector2((Screen.width * 0.5f - 235f * uiScale) / Screen.width,
            1f - 88f * uiScale / Screen.height);
        if (Application.isFocused)
        {
            Call(desktop, "Update", uv, true, false, false, 0f);
            for (int i = 0; i < 3; i++) yield return null;
            Call(desktop, "Update", uv, true, true, false, 0f);
            for (int i = 0; i < 3; i++) yield return null;
            Call(desktop, "Update", uv, true, false, false, 0f);
            for (int i = 0; i < 4; i++) yield return null;
            Check((bool)Get(Session, "ShowSettings"), "native window pointer events activate captured VR settings button");
        }
        else Info("LIMIT physical mouse bridge: window is not focused");
        Call(Session, "Stop");
        yield return null;
        Check(!(bool)Get(Session, "Active"), "preview exits cleanly");
        Check(Math.Abs(camera.nearClipPlane - near) < 0.0001f && camera.cullingMask == mask,
            "desktop near plane and layer mask are restored");
        Check(GameObject.Find("Planetbase VR presentation") == null, "presentation objects are removed on exit");
        Vector2 dead = (Vector2)Call(MathType, "Deadzone", new Vector2(0.1f, 0.1f), 0.2f);
        Check(dead == Vector2.zero, "stick deadzone prevents idle drift");
        Check((bool)Call(MathType, "RaisedWrist", Vector3.zero, Quaternion.identity,
            new Vector3(-0.3f, -0.2f, 0.6f), false)
            && !(bool)Call(MathType, "RaisedWrist", Vector3.zero, Quaternion.identity,
                new Vector3(-0.3f, -0.8f, 0.6f), true),
            "watch gesture shows a raised hand and hides a lowered hand");
        Check(!(bool)Call(MathType, "RaisedWrist", Vector3.zero, Quaternion.identity,
            new Vector3(0f, 0f, -0.6f), true),
            "wrist behind the viewer stays hidden");
        Vector3 flight = (Vector3)Call(MathType, "Flight", Vector2.up,
            Quaternion.Euler(-45, 90, 0), 8f, 0.05f);
        Check(flight.x > 0.1f && flight.y > 0.1f && Math.Abs(flight.z) < 0.001f,
            "right-stick forward flight follows looking direction including altitude");
        Vector3 lowFpsFlight = (Vector3)Call(MathType, "Flight", Vector2.up, Quaternion.identity, 24f, 0.2f);
        Check(Math.Abs(lowFpsFlight.z - 4.8f) < 0.001f,
            "flight keeps its real-time speed at five frames per second");
        float groundSpeed = (float)Call(MathType, "FlightSpeed", 60f, 0f, 30f, 1200f);
        float highSpeed = (float)Call(MathType, "FlightSpeed", 60f, 90f, 30f, 1200f);
        Check(groundSpeed == 60f && highSpeed == 240f,
            "altitude scaling quadruples flight speed at 90 units above terrain");
        Quaternion handDirection = Quaternion.Euler(-30, 90, 0);
        Quaternion controllerHeading = (Quaternion)Call(MathType, "FlightHeading", true, Quaternion.identity, handDirection);
        Vector3 controllerFlight = (Vector3)Call(MathType, "Flight", Vector2.up, controllerHeading, 60f, 0.1f);
        Check(controllerFlight.x > 5f && controllerFlight.y > 2f && Mathf.Abs(controllerFlight.z) < 0.001f,
            "controller-relative flight follows the right laser direction including pitch");
        Quaternion changedHead = (Quaternion)Call(MathType, "FlightHeading", true, Quaternion.Euler(0, -90, 0), handDirection);
        Check(Quaternion.Angle(changedHead, controllerHeading) < 0.001f
            && Quaternion.Angle((Quaternion)Call(MathType, "FlightHeading", false, Quaternion.identity, handDirection),
                Quaternion.identity) < 0.001f,
            "turning the head leaves controller flight unchanged and head mode remains selectable");
        Check((float)Call(MathType, "FlightSpeed", 60f, -40f, 30f, 1200f) == 60f &&
            (float)Call(MathType, "FlightSpeed", 60f, 10000f, 30f, 1200f) == 1200f,
            "altitude speed preserves ground minimum and maximum limit");
        Vector2 sourceUv = (Vector2)Call(MathType, "SourceUv", new Rect(100, 50, 200, 100),
            new Vector2(0.25f, 0.75f), 1000f, 500f);
        Check(Vector2.Distance(sourceUv, new Vector2(0.15f, 0.85f)) < 0.0001f,
            "split HUD laser maps cropped coordinates back to the native UI");
        object[] hitArgs = { new Ray(new Vector3(0, 0, -2), Vector3.forward), Matrix4x4.identity,
            2f, 1f, Vector2.zero, 0f };
        Check((bool)AccessTools.Method(MathType, "PanelHit").Invoke(null, hitArgs)
            && Vector2.Distance((Vector2)hitArgs[4], new Vector2(0.5f, 0.5f)) < 0.001f,
            "laser maps panel centre to native screen centre");
        hitArgs[0] = new Ray(new Vector3(3, 0, -2), Vector3.forward);
        Check(!(bool)AccessTools.Method(MathType, "PanelHit").Invoke(null, hitArgs),
            "laser misses outside panel bounds");
        // Probe the real backend separately. A disconnected headset must leave the
        // ordinary game available; an available runtime must stop again cleanly.
        Call(Session, "Start", false);
        Info("BACKEND " + Get(Session, "Status"));
        if ((bool)Get(Session, "Active")) Call(Session, "Stop");
        Check(!(bool)Get(Session, "Active"), "real backend attempt leaves a usable desktop session");
        Call(Session, "Start", true);
        ColonyRequested = true;
        string fixture = Path.Combine(Scratch, "camera-load.sav");
        LoadingFixture = File.Exists(fixture);
        if (LoadingFixture) GameManager.getInstance().setGameStateGameLoad(fixture, 0, null);
        else GameManager.getInstance().setGameStateGameNew(711944, 0, false, null);
        Set(Ui, "Visible", false);
        var manager = GameManager.getInstance();
        var state = AccessTools.Field(typeof(GameManager), "mState");
        float deadline = Time.realtimeSinceStartup + 60f;
        while ((GameManager.State)state.GetValue(manager) != GameManager.State.Waiting
            && Time.realtimeSinceStartup < deadline)
            yield return null;
        Check((GameManager.State)state.GetValue(manager) == GameManager.State.Waiting,
            "colony reaches the native wait-for-input state");
        Vector3 head = new Vector3(0.3f, 0.15f, 0.1f);
        Quaternion look = Quaternion.Euler(12f, 30f, 0f);
        Set(Session, "HeadPosition", head);
        Set(Session, "HeadRotation", look);
        Call(Ui, "UpdatePose");
        panel = GameObject.Find("Floating native interface");
        Check((bool)Get(Ui, "FloatingPanel") && panel != null && !(bool)Get(Ui, "Visible"),
            "loading shows a floating panel even with the HUD hidden");
        Check(Vector3.Angle(panel.transform.localPosition - head, look * Vector3.forward) < 0.1f
            && Quaternion.Angle(panel.transform.localRotation, look) < 0.1f,
            "loading panel stays centered on the view after turning the head");
        Set(Session, "HeadPosition", Vector3.zero);
        Set(Session, "HeadRotation", Quaternion.identity);
        // The panel renders the capture from the preceding GUI pass.
        yield return null;
        yield return new WaitForEndOfFrame();
        CaptureTexture("continue-ui.png");
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "continue-preview.png"));
        yield return null;
        if (Application.isFocused)
        {
            Vector2 offPrompt = new Vector2(0.1f, 0.1f);
            Call(desktop, "Update", offPrompt, true, false, false, 0f);
            yield return null;
            Call(desktop, "Update", offPrompt, true, true, false, 0f);
            for (int i = 0; i < 3; i++) yield return null;
            Call(desktop, "Update", offPrompt, true, false, false, 0f);
        }
        else
        {
            Info("LIMIT native continue click: window is not focused");
            ContinueWithoutFocus = true;
        }
        deadline = Time.realtimeSinceStartup + 5f;
        while (!Running && Time.realtimeSinceStartup < deadline) yield return null;
        Check(Running, "the vanilla continue gate starts the colony without aiming at the prompt");
        continueVerified = true;
    }

    internal static void Colony(GameStateGame game)
    {
        if (!ColonyRequested || Running || Finished) return;
        Running = true;
        UnityEngine.Object.FindObjectOfType<GameBehaviour>().StartCoroutine(Guard(ColonyChecks(game)));
    }

    private static IEnumerator ColonyChecks(GameStateGame game)
    {
        while (!continueVerified) yield return null;
        Call(Ui, "UpdatePose");
        Check(!(bool)Get(Ui, "LoadingScreen") && !(bool)Get(Ui, "FloatingPanel")
            && !(bool)Get(Ui, "Visible"), "the loading panel clears without changing HUD visibility");
        float deadline = Time.realtimeSinceStartup + 90f;
        var manager = CameraManager.getInstance();
        while ((manager.isCinematic() || manager.isTransitioning()
                || (bool)Get(Session, "awaitingGameplayCamera")) && Time.realtimeSinceStartup < deadline)
            yield return null;
        Check(!(bool)Get(Session, "awaitingGameplayCamera"), "VR takes control once the gameplay camera is ready");
        if (LoadingFixture)
        {
            Vector3 loadedOrigin = (Vector3)Get(Session, "Origin");
            Check(SavedCameraPosition.HasValue, "native load restored a saved camera pose");
            Vector3 delta = loadedOrigin - SavedCameraPosition.Value;
            Check(new Vector2(delta.x, delta.z).magnitude < 1f
                && Mathf.Abs(Mathf.DeltaAngle(((Quaternion)Get(Session, "Heading")).eulerAngles.y, SavedCameraYaw)) < 0.1f,
                "loading a colony from VR starts at its saved camera position and yaw");
            Complete("PASS loaded colony camera handoff");
            yield break;
        }
        Check(!manager.isCinematic() && !manager.isTransitioning(),
            "disposable colony completes its native landing and camera transition");
        var ship = Ship.getFirstOfType<ColonyShip>();
        Vector3 anchor = (Vector3)Get(Session, "Origin");
        Vector3 fromShip = anchor - ship.getPosition();
        fromShip.y = 0f;
        Vector3 expectedOffset = ship.getDirection() * 45f;
        expectedOffset.y = 0f;
        Check(Vector3.Distance(fromShip, expectedOffset) < 1f,
            "entering a new colony from VR starts at the native camera offset from the landed ship");
        Vector3 facing = (Quaternion)Get(Session, "Heading") * Vector3.forward;
        Check(Vector3.Dot(facing, -fromShip.normalized) > 0.99f,
            "the VR starting heading faces the landing site");
        Call(Session, "Stop");
        TimeManager.getInstance().pause();
        Camera camera = CameraManager.getInstance().getCamera().GetComponent<Camera>();
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        Call(Session, "Start", true);
        for (int i = 0; i < 6; i++) yield return null;
        Check((bool)Get(Session, "Active"), "VR preview starts in the actual colony");
        Set(Session, "ShowSettings", false);
        Set(Ui, "FullPanel", false);
        Type wrist = AccessTools.TypeByName("PlanetbaseVR.WristHud");
        Set(wrist, "DiagnosticPose", true);
        Set(wrist, "Tracked", true);
        Set(wrist, "Position", new Vector3(-0.30f, -0.22f, 0.85f));
        Set(wrist, "Rotation", Quaternion.identity);
        Call(Ui, "UpdatePose");
        Check(!(bool)Get(Ui, "FloatingPanel"), "ordinary colony HUD has no full-screen floating panel");
        Check((int)Get(wrist, "VisibleTileCount") >= 4, "status, resources, action bar and controls are split at the wrist");
        GameObject dock = GameObject.Find("Left hand HUD dock");
        Message wristMessage = new Message("Wrist notification visibility check",
            ResourceList.getInstance().Ui.Icon, 0);
        MessageLog.getInstance().addMessage(wristMessage);
        // The disposable colony is paused; finish only this fixture's entry
        // animation so a still capture actually contains the notification.
        float totalTime = (float)AccessTools.Field(typeof(Message), "mTotalTime").GetValue(wristMessage);
        AccessTools.Field(typeof(Message), "mTimeLeft").SetValue(wristMessage, totalTime - 1f);
        for (int i = 0; i < 10; i++) yield return null;
        Call(Ui, "UpdatePose");
        Transform notifications = dock.transform.Find("Wrist Messages");
        Transform controls = dock.transform.Find("Wrist VR controls");
        Check(notifications.gameObject.activeSelf && Mathf.Abs(notifications.localPosition.x) < 0.001f
            && notifications.localPosition.y < controls.localPosition.y,
            "notifications sit directly beneath central wrist controls rather than off to the left");
        Transform statusTile = dock.transform.Find("Wrist Colony status");
        var wristWidth = (ConfigEntry<float>)Get(AccessTools.TypeByName("PlanetbaseVR.Plugin"), "WristWidth");
        Check(Mathf.Abs(statusTile.localScale.x - wristWidth.Value) < 0.001f,
            "wrist HUD matches the configured width");
        Vector3 dockPosition = dock.transform.position;
        Set(wrist, "Position", new Vector3(-0.50f, -0.12f, 0.85f));
        Call(Ui, "UpdatePose");
        Check(Vector3.Distance(dockPosition, dock.transform.position) > 0.2f,
            "split HUD follows movement of the left controller");
        Ray wristRay = new Ray(camera.transform.position, statusTile.position - camera.transform.position);
        object[] wristHit = { wristRay, Vector2.zero, 0f };
        Check((bool)AccessTools.Method(wrist, "Hit").Invoke(null, wristHit),
            "right-hand laser can hit a split status tile");
        Set(wrist, "Tracked", false);
        Call(Ui, "UpdatePose");
        Check((int)Get(wrist, "VisibleTileCount") == 0, "lost left-controller tracking hides the wrist HUD");
        Set(wrist, "Tracked", true);
        Call(Ui, "UpdatePose");
        AccessTools.Method(typeof(GameStateGame), "onGameMenu").Invoke(game, new object[] { null });
        Call(Ui, "UpdatePose");
        Check((bool)Get(Ui, "FloatingPanel") && (int)Get(wrist, "VisibleTileCount") == 0,
            "native game menu opens on the larger panel and hides wrist duplicates");
        var nativeGui = (GameGui)AccessTools.Field(typeof(GameStateGame), "mGameGui").GetValue(game);
        nativeGui.setWindow(null);
        Call(Ui, "UpdatePose");
        Check(!(bool)Get(Ui, "FloatingPanel"), "closing a native dialog returns to the wrist HUD");
        Set(wrist, "Position", new Vector3(-0.3f, -0.9f, 0.85f));
        Call(Ui, "UpdatePose");
        Check((int)Get(wrist, "VisibleTileCount") == 0, "lowering the watch hides all wrist sections");
        Set(wrist, "Position", new Vector3(-0.3f, -0.22f, 0.85f));
        Call(Ui, "UpdatePose");
        Check((int)Get(wrist, "VisibleTileCount") >= 4, "raising the watch restores the wrist sections");
        TooltipFixture = true;
        for (int i = 0; i < 4; i++) yield return null;
        Type tooltipCapture = AccessTools.TypeByName("PlanetbaseVR.TooltipCapture");
        Rect tooltipBounds = (Rect)Get(tooltipCapture, "Bounds");
        Call(Ui, "UpdatePose");
        Transform tooltipTile = dock.transform.Find("Wrist Tooltip");
        Check((bool)Get(tooltipCapture, "Available") && tooltipTile.gameObject.activeSelf
            && tooltipBounds.height > 40f && tooltipBounds.width > 100f,
            "full native build tooltip is captured into a separate uncropped wrist card");
        Vector2[] tooltipUvs = tooltipTile.GetComponent<MeshFilter>().sharedMesh.uv;
        Check(Mathf.Abs((tooltipUvs[1].x - tooltipUvs[0].x) * Screen.width - tooltipBounds.width) < 0.01f
            && Mathf.Abs((tooltipUvs[2].y - tooltipUvs[0].y) * Screen.height - tooltipBounds.height) < 0.01f,
            "tooltip card includes the complete native tooltip bounds");
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "build-tooltip.png"));
        yield return null;
        TooltipFixture = false;
        IEnumerator placementChecks = ConstructionChecks(game);
        while (placementChecks.MoveNext()) yield return placementChecks.Current;
        Vector3 origin = (Vector3)Get(Session, "Origin") + new Vector3(3, 4, 5);
        Set(Session, "Origin", origin);
        Call(Session, "ApplyCamera");
        Check(Vector3.Distance(camera.transform.position, origin) < 0.001f, "free-flight origin moves the real world camera");
        Set(Session, "HeadPosition", new Vector3(0.1f, 0.2f, 0.3f));
        Quaternion headRotation = Quaternion.Euler(-20, 35, 0);
        Set(Session, "HeadRotation", headRotation);
        Call(Session, "ApplyCamera");
        Quaternion heading = (Quaternion)Get(Session, "Heading");
        Check(Quaternion.Angle(camera.transform.rotation, heading * headRotation) < 0.01f
            && Vector3.Distance(camera.transform.position, origin + heading * new Vector3(0.1f, 0.2f, 0.3f)) < 0.001f,
            "monitor camera follows tracked head position and rotation");
        Set(Session, "HeadPosition", Vector3.zero);
        Set(Session, "HeadRotation", Quaternion.identity);
        Call(Session, "ApplyCamera");
        Set(Session, "PointerValid", true);
        Ray pointer = new Ray(origin, Vector3.down);
        Set(Session, "Pointer", pointer);
        Set(Ui, "Visible", false);
        Set(Session, "UiHit", false);
        Type pointerType = AccessTools.TypeByName("PlanetbaseVR.WorldPointerPatch");
        Ray selected = (Ray)Call(pointerType, "Ray", camera, Vector3.zero);
        Check(selected.origin == pointer.origin && selected.direction == pointer.direction,
            "world selection receives the controller ray with UI hidden");
        Set(Ui, "Visible", true);
        Set(Session, "UiHit", true);
        selected = (Ray)Call(pointerType, "Ray", camera, Vector3.zero);
        Check(selected.origin.y < -1000f, "aiming at the wrist blocks world selection and construction behind it");
        Set(Session, "UiHit", false);
        yield return new WaitForEndOfFrame();
        CaptureTexture("colony-ui.png");
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "colony-preview.png"));
        yield return null;
        Call(Ui, "SetComfort", 1f, 60f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "comfort-preview.png"));
        yield return null;
        Call(Session, "Stop");
        // Check synchronously: the native desktop camera resumes on the next update.
        Check(Vector3.Distance(camera.transform.position, position) < 0.001f
            && Quaternion.Angle(camera.transform.rotation, rotation) < 0.01f,
            "leaving VR restores the colony's desktop camera");
        for (int i = 0; i < 3; i++) yield return null;
        Check(RenderTexture.active == null, "GUI render target is restored after capture");
        Check(!ErrorManager.hasErrorOcurred(), "no native game error screen occurred");
        Complete("PASS runtime preview, camera, pointer and cleanup checks");
    }

    private static IEnumerator ConstructionChecks(GameStateGame game)
    {
        // These calls choose a build item; placement itself must go through
        // the native per-frame updateUi path and controller release wrapper.
        Type buttons = AccessTools.TypeByName("PlanetbaseVR.WorldButtons");
        float floor = TerrainGenerator.getInstance().getFloorHeight();
        Vector3 centre = TerrainGenerator.getInstance().getCenter();
        var modules = (List<Planetbase.Module>)AccessTools.Field(typeof(Planetbase.Module), "mModules").GetValue(null);
        AccessTools.Method(NavigationGraph.getExterior().GetType(), "updateCache").Invoke(NavigationGraph.getExterior(), null);
        AccessTools.Method(NavigationGraph.getExterior().GetType(), "updateCache").Invoke(NavigationGraph.getExterior(), null);
        Physics.SyncTransforms();
        Vector3 site = Vector3.zero;
        bool found = false;
        for (int ring = 35; ring <= 150 && !found; ring += 10)
            for (int angle = 0; angle < 360 && !found; angle += 15)
            {
                Vector3 candidate = centre + new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad) * ring, 0,
                    Mathf.Sin(angle * Mathf.Deg2Rad) * ring);
                candidate.y = floor;
                bool clear = NavigationGraph.getExteriorColorIndex(candidate) >= 0;
                foreach (Planetbase.Module m in modules)
                    if (Vector3.Distance(candidate, m.getPosition()) < m.getRadius() + 16f) clear = false;
                foreach (Vector3 offset in new[] { Vector3.zero, Vector3.left * 6f, Vector3.right * 6f,
                    Vector3.forward * 6f, Vector3.back * 6f })
                {
                    Vector3 point, normal;
                    if (!PhysicsUtil.findFloor(candidate + offset, out point, out normal, 0x100)
                        || Mathf.Abs(point.y - floor) > 0.15f || normal.y < 0.98f) clear = false;
                }
                if (clear) { site = candidate; found = true; }
            }
        Check(found, "found clear flat terrain for actual controller placement");
        InjectWorld = true; InjectLeft = false; InjectRight = false;
        WorldRay = new Ray(site + Vector3.up * 250f, Vector3.down);
        game.onButtonBuildModule(ModuleTypeList.find("ModuleTypeSolarPanel"));
        AccessTools.Field(typeof(GameStateGame), "mCurrentModuleSize").SetValue(game, 1);
        AccessTools.Field(typeof(GameStateGame), "mSelectionCooldown").SetValue(game, 0f);
        for (int i = 0; i < 4; i++) yield return null;
        var previewModule = AccessTools.Field(typeof(GameStateGame), "mActiveModule").GetValue(game) as Planetbase.Module;
        Check(previewModule != null && previewModule.isValidPosition(),
            "controller ray beyond vanilla's 150-unit limit produces a valid native build preview");
        Type sizing = AccessTools.TypeByName("PlanetbaseVR.BuildingSize");
        Call(Ui, "UpdatePose");
        Check(GameObject.Find("Left hand HUD dock").transform.Find("Wrist Building size").gameObject.activeSelf,
            "module placement displays wrist size controls");
        Call(sizing, "Queue", 1);
        for (int i = 0; i < 3; i++) yield return null;
        Check(previewModule.getSizeIndex() == 2, "wrist larger control changes the real native preview size");
        Call(sizing, "Queue", -1);
        for (int i = 0; i < 3; i++) yield return null;
        Check(previewModule.getSizeIndex() == 1, "wrist smaller control changes the real native preview size");
        Call(sizing, "Stick", 1f, Time.realtimeSinceStartup);
        for (int i = 0; i < 3; i++) yield return null;
        Check(previewModule.getSizeIndex() == 2, "left-stick up grows the native preview through Zoom input");
        Call(sizing, "Stick", 0f, Time.realtimeSinceStartup);
        for (int i = 0; i < 8; i++) Call(sizing, "Queue", 1);
        for (int i = 0; i < 8; i++) yield return null;
        Check(previewModule.getSizeIndex() == previewModule.getModuleType().getMaxSize(),
            "size selection respects the native maximum");
        for (int i = 0; i < 8; i++) Call(sizing, "Queue", -1);
        for (int i = 0; i < 8; i++) yield return null;
        Check(previewModule.getSizeIndex() == previewModule.getModuleType().getMinSize(),
            "size selection respects the native minimum");
        Call(sizing, "Queue", 1);
        for (int i = 0; i < 3; i++) yield return null;
        // Native GUI click during placement must queue the size and never count
        // as a world placement release.
        InjectWorld = false;
        Call(buttons, "Clear");
        Set(Ui, "UiGesture", true);
        Type desktop = AccessTools.TypeByName("PlanetbaseVR.DesktopInput");
        Rect sizeRect = (Rect)Get(Ui, "SizeRect");
        Vector2 largerUv = new Vector2((sizeRect.xMax - sizeRect.width * 0.1f) / Screen.width,
            1f - sizeRect.center.y / Screen.height);
        Call(desktop, "Release");
        Call(desktop, "Update", largerUv, true, false, false, 0f);
        for (int i = 0; i < 3; i++) yield return null;
        Call(desktop, "Update", largerUv, true, true, false, 0f);
        for (int i = 0; i < 3; i++) yield return null;
        Call(desktop, "Update", largerUv, true, false, false, 0f);
        float sizeDeadline = Time.realtimeSinceStartup + 1.0f;
        while (previewModule.getSizeIndex() != 3 && Time.realtimeSinceStartup < sizeDeadline) yield return null;
        Check(AccessTools.Field(typeof(GameStateGame), "mActiveModule").GetValue(game) == previewModule
            && previewModule.getSizeIndex() == 3,
            "clicking wrist plus grows the preview without placing the building");
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "building-size.png"));
        yield return null;
        Call(desktop, "Release");
        Set(Ui, "UiGesture", false);
        InjectWorld = true;
        Call(sizing, "Queue", -1);
        Call(sizing, "Queue", -1);
        for (int i = 0; i < 3; i++) yield return null;
        InjectLeft = true;
        for (int i = 0; i < 3; i++) yield return null;
        Check(AccessTools.Field(typeof(GameStateGame), "mActiveModule").GetValue(game) != null,
            "holding right trigger does not prematurely place the site");
        InjectLeft = false;
        for (int i = 0; i < 3; i++) yield return null;
        Check(AccessTools.Field(typeof(GameStateGame), "mActiveModule").GetValue(game) == null
            && modules.Contains(previewModule) && !previewModule.isDestroyed(),
            "right-trigger release places a real native construction site through updateUi");
        // A second native site provides a compatible cable connection.
        Planetbase.Module other = null;
        foreach (Vector3 offset in new[] { Vector3.right * 20f, Vector3.left * 20f, Vector3.forward * 20f, Vector3.back * 20f })
        {
            var candidate = Planetbase.Module.create(site + offset, 1, ModuleTypeList.find("ModuleTypePowerCollector"));
            candidate.setPositionY(floor);
            if (candidate.canPlaceModule(candidate.getPosition(), Vector3.up, Planetbase.Module.ValidSizes[1]))
            {
                candidate.onUserPlaced();
                if (Connection.canLink(previewModule, candidate)) { other = candidate; break; }
            }
            candidate.destroy();
        }
        Check(other != null, "native rules accept a second module for a connection");
        InjectWorld = false; Call(buttons, "Clear");
        Selection.select(previewModule); Selection.select(other);
        Check(Selection.isLinkable(), "selecting two compatible modules produces native connection eligibility");
        Call(Ui, "UpdatePose");
        GameObject dock = GameObject.Find("Left hand HUD dock");
        Check(dock.transform.Find("Wrist Connect buildings").gameObject.activeSelf,
            "eligible buildings show an explicit wrist Connect buildings button");
        for (int i = 0; i < 4; i++) yield return null;
        yield return new WaitForEndOfFrame();
        CaptureTexture("connection-ui.png");
        ScreenCapture.CaptureScreenshot(Path.Combine(Scratch, "connection-button.png"));
        yield return null;
        Rect rect = (Rect)Get(Ui, "LinkRect");
        Vector2 uv = new Vector2(rect.center.x / Screen.width, 1f - rect.center.y / Screen.height);
        Call(desktop, "Release");
        Call(desktop, "Update", uv, true, false, false, 0f);
        for (int i = 0; i < 3; i++) yield return null;
        Call(desktop, "Update", uv, true, true, false, 0f);
        for (int i = 0; i < 3; i++) yield return null;
        Call(desktop, "Update", uv, true, false, false, 0f);
        for (int i = 0; i < 4; i++) yield return null;
        var links = (List<Construction>)AccessTools.Field(typeof(Construction), "mLinks").GetValue(previewModule);
        bool connected = false;
        foreach (Construction link in links)
        {
            Connection connection = link as Connection;
            if (connection != null && (connection.getModule1() == other || connection.getModule2() == other))
                connected = true;
        }
        Check(!Selection.isLinkable() && connected,
            "native mouse activation of the wrist connection control creates a real cable");
        Call(desktop, "Release");
        Selection.clear();
    }

    private static void CaptureTexture(string name)
    {
        RenderTexture target = (RenderTexture)Get(Ui, "Texture");
        Check(target != null && target.IsCreated(), "native UI render texture exists");
        RenderTexture old = RenderTexture.active;
        Texture2D copy = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
        RenderTexture.active = target;
        copy.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        copy.Apply();
        RenderTexture.active = old;
        Color32[] pixels = copy.GetPixels32();
        int coloured = 0;
        foreach (Color32 pixel in pixels)
            if (pixel.g > 70 || pixel.r > 70 || pixel.b > 70) coloured++;
        Check(coloured > 1000, "captured native UI contains rendered text and icons");
        File.WriteAllBytes(Path.Combine(Scratch, name), copy.EncodeToPNG());
        UnityEngine.Object.Destroy(copy);
    }

    private static IEnumerator Guard(IEnumerator body)
    {
        while (!Finished)
        {
            object next = null;
            bool moved = false;
            Exception error = null;
            try { moved = body.MoveNext(); if (moved) next = body.Current; }
            catch (Exception exception) { error = exception; }
            if (error != null) { Complete("FAIL " + error); yield break; }
            if (!moved) yield break;
            yield return next;
        }
    }
    private static void Complete(string result)
    {
        if (Finished) return;
        Finished = true;
        Info(result);
        File.WriteAllText(Path.Combine(Scratch, "result.txt"), result);
        Call(Session, "Stop");
        Application.Quit();
    }
}

[HarmonyPatch(typeof(GameStateTitle), "update")]
internal static class VrCheckTitle
{ private static void Postfix() { VrRuntimeChecks.Title(); } }
[HarmonyPatch(typeof(GameStateGame), "onStartUpdating")]
internal static class VrCheckColony
{ private static void Postfix(GameStateGame __instance) { VrRuntimeChecks.Colony(__instance); } }
[HarmonyPatch(typeof(CameraManager), "deserialize")]
internal static class VrCheckLoadedCamera
{
    private static void Postfix(CameraManager __instance)
    {
        if (!VrRuntimeChecks.LoadingFixture) return;
        Transform camera = __instance.getTransform();
        VrRuntimeChecks.SavedCameraPosition = camera.position;
        VrRuntimeChecks.SavedCameraYaw = camera.eulerAngles.y;
    }
}
[HarmonyPatch(typeof(GameStateGame), "update")]
internal static class VrCheckWorldFrame
{ private static void Prefix() { VrRuntimeChecks.InjectFrame(); } }
[HarmonyPatch(typeof(GameStateGame), "onGui")]
internal static class VrCheckTooltipDraw
{ private static void Postfix(GameStateGame __instance) { VrRuntimeChecks.TooltipDraw(__instance); } }
[HarmonyPatch(typeof(Input), "get_anyKey")]
internal static class VrCheckLoading
{
    private static void Postfix(ref bool __result)
    {
        if (VrRuntimeChecks.ContinueWithoutFocus && !VrRuntimeChecks.Running && !VrRuntimeChecks.Finished)
            __result = true;
    }
}
[HarmonyPatch(typeof(GameStateGame), "updateAutoSave")]
internal static class VrCheckNoAutosave
{ private static bool Prefix() { return !VrRuntimeChecks.Claimed; } }
[HarmonyPatch(typeof(GameStateGame), "saveGame")]
internal static class VrCheckNoPlayerSave
{ private static bool Prefix() { return !VrRuntimeChecks.Claimed; } }
[HarmonyPatch(typeof(Input), "GetKeyDown", new[] { typeof(KeyCode) })]
internal static class VrCheckSkipDown
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (VrRuntimeChecks.ColonyRequested && !VrRuntimeChecks.EscDown && key == KeyCode.Escape
            && CameraManager.getInstance().getCinematic() is IntroCinemetic)
        { VrRuntimeChecks.EscDown = true; __result = true; }
    }
}
[HarmonyPatch(typeof(Input), "GetKeyUp", new[] { typeof(KeyCode) })]
internal static class VrCheckSkipUp
{
    private static void Postfix(KeyCode key, ref bool __result)
    {
        if (VrRuntimeChecks.EscDown && !VrRuntimeChecks.EscUp && key == KeyCode.Escape)
        { VrRuntimeChecks.EscUp = true; __result = true; }
    }
}
