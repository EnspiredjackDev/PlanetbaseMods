using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.XR;
using Valve.VR;

namespace PlanetbaseVR
{
    internal static class OpenVrBackend
    {
        private static XRDisplaySubsystem display;
        private static XRInputSubsystem input;
        private static readonly Dictionary<string, ulong> actions = new Dictionary<string, ulong>();
        private static VRActiveActionSet_t[] activeSet;
        private static readonly TrackedDevicePose_t[] headPoses = new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
        internal static bool Running { get { return display != null && display.running; } }

        [StructLayout(LayoutKind.Sequential)]
        private struct Settings
        {
            public ushort stereoRenderingMode, initializationType, mirrorViewMode;
            [MarshalAs(UnmanagedType.LPStr)] public string editorAppKey;
            [MarshalAs(UnmanagedType.LPStr)] public string actionManifestPath;
            [MarshalAs(UnmanagedType.LPStr)] public string applicationName;
        }

        [DllImport("XRSDKOpenVR", CallingConvention = CallingConvention.StdCall)]
        private static extern void SetUserDefinedSettings(Settings settings);
        [DllImport("XRSDKOpenVR", CallingConvention = CallingConvention.StdCall)]
        private static extern int GetInitializationResult();

        internal static void Start()
        {
            try
            {
                if (Environment.GetEnvironmentVariable("PROTON_USE_WINED3D") == "1"
                    || Environment.GetEnvironmentVariable("PROTON_USE_WINED3D11") == "1")
                    throw new InvalidOperationException("WineD3D cannot submit this game's VR eye textures. Close the game and use vr/launch.sh.");
                var displays = new List<XRDisplaySubsystemDescriptor>();
                var inputs = new List<XRInputSubsystemDescriptor>();
                SubsystemManager.GetSubsystemDescriptors(displays);
                SubsystemManager.GetSubsystemDescriptors(inputs);
                XRDisplaySubsystemDescriptor dd = displays.Find(d => d.id == "OpenVR Display");
                XRInputSubsystemDescriptor id = inputs.Find(d => d.id == "OpenVR Input");
                if (dd == null || id == null)
                    throw new InvalidOperationException("OpenVR subsystem missing. Reinstall Planetbase VR and restart the game.");
                // Never take over a different mod's active XR subsystem.
                var existing = new List<XRDisplaySubsystem>();
                SubsystemManager.GetInstances(existing);
                if (existing.Exists(d => d.running))
                    throw new InvalidOperationException("Another XR display is already running.");
                string manifest = Path.Combine(Application.streamingAssetsPath, "PlanetbaseVR/actions.json");
                SetUserDefinedSettings(new Settings {
                    stereoRenderingMode = 0, initializationType = 1, mirrorViewMode = 1,
                    editorAppKey = "", actionManifestPath = manifest, applicationName = "Planetbase VR"
                });
                display = dd.Create();
                int result = GetInitializationResult();
                if (result != 0 || display == null)
                    throw new InvalidOperationException("SteamVR initialization failed: " + result
                        + " (" + ((EVRInitError)result).ToString() + "). Check SteamVR and the Proton VR bridge.");
                input = id.Create();
                if (input == null) throw new InvalidOperationException("OpenVR input subsystem could not be created.");
                display.Start();
                input.Start();
                input.TrySetTrackingOriginMode(TrackingOriginModeFlags.Device);
                display.scaleOfAllRenderTargets = 0.8f;
                if (!Running) throw new InvalidOperationException("SteamVR display did not start.");
                if (OpenVR.Input == null) throw new InvalidOperationException("SteamVR action interface unavailable.");
                Check(OpenVR.Input.SetActionManifestPath(manifest));
                ulong handle = 0;
                Check(OpenVR.Input.GetActionSetHandle("/actions/planetbase", ref handle));
                activeSet = new[] { new VRActiveActionSet_t { ulActionSet = handle } };
                foreach (string name in new[] { "move", "liftturn", "click", "back",
                    "panel", "comfort", "recenter", "menu", "pause", "keyboard", "rightpose", "leftpose" })
                {
                    handle = 0;
                    Check(OpenVR.Input.GetActionHandle("/actions/planetbase/in/" + name, ref handle));
                    actions[name] = handle;
                }
                Plugin.Log.LogInfo("OpenVR display and actions started; graphics: " + SystemInfo.graphicsDeviceType);
            }
            catch { Stop(); throw; }
        }

        private static void Check(EVRInputError error)
        {
            if (error != EVRInputError.None) throw new InvalidOperationException("SteamVR input: " + error);
        }

        internal static bool Poll()
        {
            return Running && OpenVR.Input != null &&
                OpenVR.Input.UpdateActionState(activeSet, (uint)Marshal.SizeOf(typeof(VRActiveActionSet_t))) == EVRInputError.None;
        }

        internal static Vector2 Axis(string name)
        {
            InputAnalogActionData_t data = new InputAnalogActionData_t();
            EVRInputError result = OpenVR.Input.GetAnalogActionData(actions[name], ref data,
                (uint)Marshal.SizeOf(typeof(InputAnalogActionData_t)), 0);
            return result == EVRInputError.None && data.bActive ? new Vector2(data.x, data.y) : Vector2.zero;
        }

        internal static bool Button(string name, bool edge)
        {
            InputDigitalActionData_t data = new InputDigitalActionData_t();
            EVRInputError result = OpenVR.Input.GetDigitalActionData(actions[name], ref data,
                (uint)Marshal.SizeOf(typeof(InputDigitalActionData_t)), 0);
            return result == EVRInputError.None && data.bActive && data.bState && (!edge || data.bChanged);
        }

        internal static bool Head(out Vector3 position, out Quaternion rotation)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            position = Vector3.zero;
            rotation = Quaternion.identity;
            bool tracked;
            if (device.isValid && device.TryGetFeatureValue(CommonUsages.isTracked, out tracked) && tracked
                && device.TryGetFeatureValue(CommonUsages.devicePosition, out position)
                && device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation)) return true;
            // The scene may keep OpenVR tracking while Unity temporarily reports
            // no XRNode.Head. Use the same seated tracking origin as the hand ray.
            if (OpenVR.System == null) return false;
            OpenVR.System.GetDeviceToAbsoluteTrackingPose(ETrackingUniverseOrigin.TrackingUniverseSeated, 0f, headPoses);
            TrackedDevicePose_t pose = headPoses[OpenVR.k_unTrackedDeviceIndex_Hmd];
            if (!pose.bPoseIsValid || !pose.bDeviceIsConnected) return false;
            Pose(pose.mDeviceToAbsoluteTracking, out position, out rotation);
            return true;
        }

        internal static bool Pointer(out Vector3 position, out Quaternion rotation)
        {
            return HandPose("rightpose", out position, out rotation);
        }

        internal static bool LeftHand(out Vector3 position, out Quaternion rotation)
        {
            return HandPose("leftpose", out position, out rotation);
        }

        private static bool HandPose(string action, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            InputPoseActionData_t data = new InputPoseActionData_t();
            if (OpenVR.Input.GetPoseActionDataForNextFrame(actions[action], ETrackingUniverseOrigin.TrackingUniverseSeated,
                ref data, (uint)Marshal.SizeOf(typeof(InputPoseActionData_t)), 0) != EVRInputError.None
                || !data.bActive || !data.pose.bPoseIsValid) return false;
            Pose(data.pose.mDeviceToAbsoluteTracking, out position, out rotation);
            return true;
        }

        private static void Pose(HmdMatrix34_t m, out Vector3 position, out Quaternion rotation)
        {
            position = new Vector3(m.m3, m.m7, -m.m11);
            rotation = Quaternion.LookRotation(new Vector3(-m.m2, -m.m6, m.m10),
                new Vector3(m.m1, m.m5, -m.m9));
        }

        internal static void Stop()
        {
            actions.Clear();
            activeSet = null;
            if (input != null) { input.Stop(); input.Destroy(); input = null; }
            if (display != null) { display.Stop(); display.Destroy(); display = null; }
        }
    }
}
