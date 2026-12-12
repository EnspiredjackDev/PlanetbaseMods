using UnityEngine;

namespace PlanetbaseVR
{
    // The world uses Unity's polled input, whereas IMGUI uses window events.
    // Supply controller edges to the game's call sites directly, once per frame;
    // desktop mouse focus/event delivery is no longer required to place a site.
    internal static class WorldButtons
    {
        private static readonly bool[] held = new bool[2];
        private static readonly bool[] down = new bool[2];
        private static readonly bool[] up = new bool[2];
        private static bool world;
        private static int frame = -1;

        internal static void Frame(bool left, bool right, bool worldInput)
        {
            frame = Time.frameCount;
            bool wasWorld = world;
            world = worldInput;
            bool[] next = { world && left, world && right };
            for (int i = 0; i < 2; i++)
            {
                down[i] = next[i] && !held[i];
                // Cancel a world press when tracking/UI ownership changes.
                up[i] = world && wasWorld && held[i] && !next[i];
                held[i] = next[i];
            }
        }

        public static bool Held(int button) { return Read(button, 0); }
        public static bool Down(int button) { return Read(button, 1); }
        public static bool Up(int button) { return Read(button, 2); }
        public static bool WorldHeld(int button) { return WorldRead(button, 0); }
        public static bool WorldDown(int button) { return WorldRead(button, 1); }
        public static bool WorldUp(int button) { return WorldRead(button, 2); }
        private static bool WorldRead(int button, int kind)
        {
            if (VrSession.Active && (UiSurface.FloatingPanel || UiSurface.UiGesture || VrSession.UiHit || PanelGrab.Active))
                return false;
            return Read(button, kind);
        }
        private static bool Read(int button, int kind)
        {
            if (VrSession.Active && frame == Time.frameCount && world && button >= 0 && button < 2)
                return kind == 0 ? held[button] : kind == 1 ? down[button] : up[button];
            return kind == 0 ? Input.GetMouseButton(button) :
                kind == 1 ? Input.GetMouseButtonDown(button) : Input.GetMouseButtonUp(button);
        }
        internal static void Clear()
        {
            world = false; frame = -1;
            for (int i = 0; i < 2; i++) held[i] = down[i] = up[i] = false;
        }
    }
}
