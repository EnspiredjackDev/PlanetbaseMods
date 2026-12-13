using System;
using Planetbase;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace PlanetbaseVR
{
    internal static class VrSession
    {
        internal static bool Active { get; private set; }
        internal static Vector3 Origin;
        internal static Quaternion Heading = Quaternion.identity;
        internal static Vector3 HeadPosition;
        internal static Quaternion HeadRotation = Quaternion.identity;
        internal static Ray Pointer;
        internal static bool PointerValid, UiHit;
        internal static bool ShowSettings;
        internal static string Status = "F8: enter VR";
        private static bool attemptedAutoStart;
        private static bool preview;
        internal static bool DiagnosticPreview { get { return preview; } }
        private static bool snapLatched;
        private static bool hadFocus;
        private static float vignette;
        private static Camera camera;
        private static CameraSnapshot cameraState;
        private static CameraSnapshot skyState;
        private static GameState state;
        private static bool awaitingGameplayCamera;
        private static bool oldBackground;
        private static int oldVsync, oldTargetRate;
        private static float nextDiagnostic;
        private static Vector2 lastUiUv;
        private static bool previousClick;

        internal static void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                if (Active) Stop(); else Start(false);
            }
            if (!attemptedAutoStart && GameManager.getInstance().getGameState() is GameStateTitle)
            {
                attemptedAutoStart = true;
                if (Plugin.StartEnabled.Value || Environment.GetEnvironmentVariable("PLANETBASE_VR_SESSION") == "1")
                    Start(false);
            }
            if (Input.GetKeyDown(KeyCode.F9)) Plugin.Comfort.Value = !Plugin.Comfort.Value;
            if (Input.GetKeyDown(KeyCode.F11)) Plugin.FlyWithController.Value = !Plugin.FlyWithController.Value;
            if (!Active) return;
            try
            {
                CaptureCamera();
                if (camera == null) return;
                bool headTracked = preview || (OpenVrBackend.Poll() &&
                    OpenVrBackend.Head(out HeadPosition, out HeadRotation));
                bool canInput = headTracked && (preview ? Application.isFocused :
                    Valve.VR.OpenVR.System != null && Valve.VR.OpenVR.System.IsInputAvailable());
                Vector3 position = Vector3.zero;
                Quaternion rotation = Quaternion.identity;
                PointerValid = canInput && !preview && OpenVrBackend.Pointer(out position, out rotation);
                if (!headTracked && !preview && !OpenVrBackend.Running)
                {
                    Status = "SteamVR stopped. F8: retry";
                    Stop();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.F10)) Recenter();
                if (canInput && !hadFocus) Recenter();
                hadFocus = canInput;
                Vector2 move = Vector2.zero, lift = Vector2.zero, scroll = Vector2.zero;
                if (!preview && canInput)
                {
                    move = VrMath.Deadzone(OpenVrBackend.Axis("move"), 0.18f);
                    lift = VrMath.Deadzone(OpenVrBackend.Axis("liftturn"), 0.22f);
                    if (OpenVrBackend.Button("panel", true))
                    {
                        UiSurface.Visible = true;
                        UiSurface.FullPanel = !UiSurface.FullPanel;
                        if (!UiSurface.FullPanel) { ShowSettings = false; UiSurface.KeyboardVisible = false; }
                    }
                    if (OpenVrBackend.Button("comfort", true)) Plugin.Comfort.Value = !Plugin.Comfort.Value;
                    if (OpenVrBackend.Button("recenter", true)) Recenter();
                    if (OpenVrBackend.Button("menu", true)) DesktopInput.Key(0x1B);
                    if (OpenVrBackend.Button("pause", true)) DesktopInput.Key(0x20);
                    if (OpenVrBackend.Button("keyboard", true)) UiSurface.KeyboardVisible = !UiSurface.KeyboardVisible;
                }
                if (PointerValid)
                    Pointer = new Ray(Origin + Heading * position * Plugin.Scale.Value, Heading * rotation * Vector3.forward);
                UiSurface.UpdatePose();
                bool movingPanel = !preview && PanelGrab.Process(Pointer, PointerValid && !UiSurface.LoadingScreen,
                    canInput && OpenVrBackend.Button("click", false), lift.y, Time.unscaledDeltaTime);
                if (movingPanel) { move = Vector2.zero; lift = Vector2.zero; }
                else
                {
                    bool sizing = !preview && canInput && BuildingSize.Placing && !UiSurface.FloatingPanel;
                    if (sizing)
                    {
                        BuildingSize.Stick(lift.y, Time.realtimeSinceStartup);
                        lift.y = 0f;
                    }
                    else if (!preview) BuildingSize.Stick(0f, Time.realtimeSinceStartup);
                    scroll = UiSurface.NativeUiInput && !sizing ? lift : Vector2.zero;
                    if (UiSurface.NativeUiInput) lift = Vector2.zero;
                }
                bool canFly = OwnsGameplayCamera(CameraManager.getInstance());
                if (canFly && canInput)
                {
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.25f);
                    float floorHeight = TerrainGenerator.getInstance().getFloorHeight();
                    float height = Origin.y + (Heading * HeadPosition).y * Plugin.Scale.Value - floorHeight;
                    float speed = Plugin.HeightSpeed.Value ? VrMath.FlightSpeed(Plugin.Speed.Value,
                        height, Plugin.AltitudeScale.Value, Plugin.MaxSpeed.Value) : Plugin.Speed.Value;
                    if (Plugin.FlyWithController.Value && !PointerValid) move = Vector2.zero;
                    Quaternion direction = VrMath.FlightHeading(Plugin.FlyWithController.Value, HeadRotation, rotation);
                    Origin += VrMath.Flight(move, Heading * direction, speed, dt);
                    Origin += Vector3.up * lift.y * speed * dt;
                    if (Mathf.Abs(lift.x) > 0.65f && !snapLatched)
                    {
                        // Rotate around the head, rather than orbiting the tracking origin.
                        Vector3 head = Origin + Heading * HeadPosition * Plugin.Scale.Value;
                        Heading = Quaternion.AngleAxis(Mathf.Sign(lift.x) * 30f, Vector3.up) * Heading;
                        Origin = head - Heading * HeadPosition * Plugin.Scale.Value;
                        snapLatched = true;
                    }
                    if (Mathf.Abs(lift.x) < 0.35f) snapLatched = false;
                    float floor = TerrainGenerator.getInstance().getFloorHeight() + Plugin.Scale.Value * 0.3f;
                    Origin.y = Mathf.Max(Origin.y, floor - (Heading * HeadPosition).y * Plugin.Scale.Value);
                }
                else { move = Vector2.zero; lift = Vector2.zero; snapLatched = false; }
                float target = Plugin.Comfort.Value && (move.sqrMagnitude > 0f || Mathf.Abs(lift.y) > 0f) ? 1f : 0f;
                vignette = Mathf.MoveTowards(vignette, target, Time.unscaledDeltaTime * 5f);
                ApplyCamera();
                UiSurface.UpdatePose();
                if (PointerValid)
                    Pointer = new Ray(Origin + Heading * position * Plugin.Scale.Value, Heading * rotation * Vector3.forward);
                Vector2 uv = new Vector2(0.5f, 0.5f);
                float distance = 40f;
                UiHit = PointerValid && UiSurface.Hit(Pointer, out uv, out distance);
                // C# definite assignment also covers a temporarily lost pointer.
                if (UiHit) lastUiUv = uv;
                if (!UiHit) { uv = UiSurface.UiGesture ? lastUiUv : new Vector2(0.5f, 0.5f); distance = 40f; }
                UiSurface.SetLaser(Pointer, PointerValid, distance, UiHit);
                if (!preview && canInput && PointerValid)
                {
                    bool click = OpenVrBackend.Button("click", false);
                    bool back = OpenVrBackend.Button("back", false);
                    // Retain the source of a press through release: a wrist click
                    // cannot turn into a world-placement release if the hand moves.
                    if (movingPanel) UiSurface.UiGesture = true;
                    else if (!previousClick && (click || back)) UiSurface.UiGesture = UiHit || UiSurface.FloatingPanel;
                    else if (!previousClick && !click && !back) UiSurface.UiGesture = false;
                    bool worldInput = !movingPanel && !UiHit && !UiSurface.UiGesture && !UiSurface.FloatingPanel;
                    WorldButtons.Frame(click, back, worldInput);
                    if (movingPanel) DesktopInput.Release();
                    else DesktopInput.Update(uv, UiHit || UiSurface.UiGesture || !UiSurface.FloatingPanel,
                            UiSurface.UiGesture && click, UiSurface.UiGesture && back,
                            scroll.y * Time.unscaledDeltaTime * 8f);
                    previousClick = click || back;
                }
                else if (!preview) { DesktopInput.Release(); WorldButtons.Clear(); }
                UiSurface.SetComfort(vignette, Plugin.ComfortAngle.Value);
                if (!preview && Time.realtimeSinceStartup >= nextDiagnostic)
                {
                    nextDiagnostic = Time.realtimeSinceStartup + 10f;
                    Plugin.Log.LogInfo("VR tracking=" + headTracked + " input=" + canInput
                        + " leftHud=" + WristHud.Tracked + " floatingUI=" + UiSurface.FloatingPanel
                        + " head=" + HeadPosition.ToString("F2") + " heading=" + HeadRotation.eulerAngles.ToString("F1")
                        + " move=" + move.ToString("F2") + " frameMs=" + (Time.unscaledDeltaTime * 1000f).ToString("F0"));
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogError("VR stopped: " + error);
                Status = "VR stopped: " + error.Message;
                Stop();
            }
        }

        // Diagnostic preview is reachable only by the separately compiled harness.
        internal static void Start(bool diagnosticPreview)
        {
            if (Active) return;
            try
            {
                preview = diagnosticPreview;
                if (!preview) OpenVrBackend.Start();
                oldBackground = Application.runInBackground;
                oldVsync = QualitySettings.vSyncCount;
                oldTargetRate = Application.targetFrameRate;
                Application.runInBackground = true;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                Active = true;
                Application.onBeforeRender += BeforeRender;
                HeadPosition = Vector3.zero;
                HeadRotation = Quaternion.identity;
                CaptureCamera();
                UiSurface.Create();
                Recenter();
                Status = preview ? "Diagnostic preview (no headset)" : "VR active";
                Plugin.Log.LogInfo(Status);
            }
            catch (Exception error)
            {
                Stop();
                Status = "VR unavailable: " + error.Message;
                Plugin.Log.LogWarning(Status);
            }
        }

        private static void CaptureCamera()
        {
            var manager = CameraManager.getInstance();
            Camera current = manager.getCamera().GetComponent<Camera>();
            GameState currentState = GameManager.getInstance().getGameState();
            if (current == camera && currentState == state) return;
            // State changes normally reuse the camera. Don't restore the old
            // state's pose over the new state's native setup.
            if (cameraState != null) cameraState.Restore(current != camera);
            if (skyState != null) skyState.Restore(current != camera);
            camera = current;
            state = currentState;
            awaitingGameplayCamera = currentState is GameStateGame;
            if (camera == null) return;
            cameraState = new CameraSnapshot(camera);
            GameObject sky = HarmonyLib.AccessTools.Field(typeof(CameraManager), "mSkydomeCamera")
                .GetValue(manager) as GameObject;
            skyState = sky == null ? null : new CameraSnapshot(sky.GetComponent<Camera>());
            ReadNativePose();
            UiSurface.Recenter();
        }

        private static void ReadNativePose()
        {
            Origin = camera.transform.position;
            Heading = Quaternion.Euler(0f, camera.transform.eulerAngles.y, 0f);
        }

        internal static bool OwnsGameplayCamera(CameraManager manager)
        {
            return Active && !awaitingGameplayCamera && state is GameStateGame
                && state == GameManager.getInstance().getGameState() && !manager.isCinematic();
        }

        internal static void AfterCameraUpdate(CameraManager manager)
        {
            if (!Active) return;
            if (state != GameManager.getInstance().getGameState()) CaptureCamera();
            // This update runs only after loading. For a new colony, wait
            // for the landing cinematic and its final native camera transition.
            if (awaitingGameplayCamera && camera != null && !manager.isCinematic() && !manager.isTransitioning())
            {
                ReadNativePose();
                cameraState.SavePose();
                if (skyState != null) skyState.SavePose();
                awaitingGameplayCamera = false;
                UiSurface.Recenter();
            }
            ApplyCamera();
        }

        internal static void ApplyCamera()
        {
            if (!Active) return;
            if (state != GameManager.getInstance().getGameState()) CaptureCamera();
            if (camera == null) return;
            bool nativePose = awaitingGameplayCamera || CameraManager.getInstance().isCinematic();
            if (nativePose)
            {
                // Render from the native pose without writing the head offset
                // back into the transform the next native update will read.
                ReadNativePose();
            }
            else
            {
                camera.transform.position = Origin + Heading * HeadPosition * Plugin.Scale.Value;
                camera.transform.rotation = Heading * HeadRotation;
            }
            camera.stereoTargetEye = preview ? StereoTargetEyeMask.None : StereoTargetEyeMask.Both;
            camera.nearClipPlane = 0.05f * Plugin.Scale.Value;
            camera.cullingMask &= ~((1 << 30) | (1 << 31));
            camera.ResetWorldToCameraMatrix();
            ApplyTrackingScale(camera);
            // Native camera code updates the sky separately. Give it the same
            // tracking origin; Unity's XR renderer supplies both eye transforms.
            GameObject sky = HarmonyLib.AccessTools.Field(typeof(CameraManager), "mSkydomeCamera")
                .GetValue(CameraManager.getInstance()) as GameObject;
            if (sky != null)
            {
                if (!nativePose)
                    sky.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                ApplyTrackingScale(sky.GetComponent<Camera>());
            }
        }

        internal static void ApplyTrackingScale(Camera target)
        {
            if (preview)
            {
                target.ResetStereoViewMatrices();
                return;
            }
            foreach (Camera.StereoscopicEye eye in new[] { Camera.StereoscopicEye.Left, Camera.StereoscopicEye.Right })
            {
                if (Valve.VR.OpenVR.System == null) return;
                Valve.VR.HmdMatrix34_t offset = Valve.VR.OpenVR.System.GetEyeToHeadTransform(
                    eye == Camera.StereoscopicEye.Left ? Valve.VR.EVREye.Eye_Left : Valve.VR.EVREye.Eye_Right);
                Vector3 eyeOffset = new Vector3(offset.m3, offset.m7, -offset.m11);
                Vector3 position = Origin + Heading * (HeadPosition + HeadRotation * eyeOffset) * Plugin.Scale.Value;
                Quaternion rotation = Heading * HeadRotation;
                Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) *
                    Matrix4x4.TRS(position, rotation, Vector3.one).inverse;
                target.SetStereoViewMatrix(eye, view);
            }
        }

        private static void BeforeRender()
        {
            if (!Active || preview) return;
            Vector3 position;
            Quaternion rotation;
            if (OpenVrBackend.Head(out position, out rotation))
            {
                HeadPosition = position;
                HeadRotation = rotation;
            }
            ApplyCamera();
            UiSurface.UpdatePose();
        }

        internal static void Recenter()
        {
            UiSurface.Recenter();
            DesktopInput.Release();
        }

        internal static void Stop()
        {
            Application.onBeforeRender -= BeforeRender;
            WorldButtons.Clear();
            BuildingSize.Clear();
            PanelGrab.Clear();
            DesktopInput.Release();
            PointerValid = false;
            UiHit = false;
            if (Active)
            {
                UiSurface.Destroy();
                bool restorePose = !awaitingGameplayCamera && !CameraManager.getInstance().isCinematic()
                    && state == GameManager.getInstance().getGameState();
                if (cameraState != null) cameraState.Restore(restorePose);
                if (skyState != null) skyState.Restore(restorePose);
                Application.runInBackground = oldBackground;
                QualitySettings.vSyncCount = oldVsync;
                Application.targetFrameRate = oldTargetRate;
            }
            Active = false;
            preview = false;
            cameraState = null;
            skyState = null;
            camera = null;
            state = null;
            awaitingGameplayCamera = false;
            vignette = 0f;
            hadFocus = false;
            previousClick = false;
            OpenVrBackend.Stop();
        }

        private sealed class CameraSnapshot
        {
            private readonly Camera camera;
            private Vector3 position;
            private Quaternion rotation;
            private readonly float near;
            private readonly int mask;
            private readonly StereoTargetEyeMask eye;
            internal CameraSnapshot(Camera value)
            {
                camera = value;
                SavePose();
                near = value.nearClipPlane; mask = value.cullingMask; eye = value.stereoTargetEye;
            }
            internal void SavePose()
            {
                position = camera.transform.position;
                rotation = camera.transform.rotation;
            }
            internal void Restore(bool restorePose)
            {
                if (camera == null) return;
                if (restorePose) camera.transform.SetPositionAndRotation(position, rotation);
                camera.nearClipPlane = near; camera.cullingMask = mask; camera.stereoTargetEye = eye;
                camera.ResetWorldToCameraMatrix();
                camera.ResetStereoViewMatrices();
            }
        }
    }
}
