using UnityEngine;

namespace PlanetbaseVR
{
    internal static class PanelGrab
    {
        internal static bool Active { get; private set; }
        private static bool previousTrigger;
        private static float reach;
        private static Vector3 offset;

        // Returns true through the release frame to consume the whole gesture.
        internal static bool Process(Ray worldRay, bool valid, bool trigger, float depthStick, float seconds)
        {
            bool consumed = Active;
            if (!valid || !UiSurface.FloatingPanel)
            {
                Active = false;
                previousTrigger = trigger;
                return consumed;
            }
            float scale = Plugin.Scale.Value;
            Quaternion inverse = Quaternion.Inverse(VrSession.Heading);
            Ray ray = new Ray(inverse * (worldRay.origin - VrSession.Origin) / scale,
                inverse * worldRay.direction);
            if (!Active && trigger && !previousTrigger)
            {
                Vector2 uv;
                float distance;
                if (UiSurface.Hit(worldRay, out uv, out distance) && UiSurface.MoveHandleRect.Contains(
                    new Vector2(uv.x * Screen.width, (1f - uv.y) * Screen.height)))
                {
                    reach = distance / scale;
                    offset = Quaternion.Inverse(UiSurface.PanelRotation) *
                        (UiSurface.PanelPosition - ray.GetPoint(reach));
                    Active = true;
                    DesktopInput.Release();
                }
            }
            consumed |= Active;
            if (Active && trigger)
            {
                // Up pushes away; down pulls closer. No flight/scroll while held.
                reach = Mathf.Clamp(reach + depthStick * Mathf.Clamp(seconds, 0f, 0.1f) * 1.5f, 0.5f, 5f);
                Vector3 hit = ray.GetPoint(reach);
                Vector3 away = hit - VrSession.HeadPosition;
                Quaternion facing = away.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(away, Vector3.up) : UiSurface.PanelRotation;
                UiSurface.MovePanel(hit + facing * offset, facing);
            }
            if (!trigger) Active = false;
            previousTrigger = trigger;
            return consumed;
        }
        internal static void Clear() { Active = false; previousTrigger = false; }
    }
}
