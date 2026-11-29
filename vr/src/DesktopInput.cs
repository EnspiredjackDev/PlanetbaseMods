using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PlanetbaseVR
{
    // Use genuine window events so native IMGUI sliders, text fields, hot-control,
    // custom game buttons and other mods all share the same input path.
    internal static class DesktopInput
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Point { public int x, y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int left, top, right, bottom; }
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint x, uint y, int data, UIntPtr extra);
        [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
        private static bool leftHeld, rightHeld;
        private static float scrollRemainder;
        private static int acquiredFrame;
        private static bool armed;

        internal static void Update(Vector2 uv, bool valid, bool click, bool back, float scroll)
        {
            if (!Application.isFocused) { Release(); return; }
            IntPtr window = GetActiveWindow();
            Rect rect;
            if (window == IntPtr.Zero || !GetClientRect(window, out rect)) { Release(); return; }
            Point point = new Point { x = Mathf.RoundToInt(uv.x * (rect.right - rect.left - 1)),
                y = Mathf.RoundToInt((1f - uv.y) * (rect.bottom - rect.top - 1)) };
            if (!ClientToScreen(window, ref point) || !SetCursorPos(point.x, point.y)) { Release(); return; }
            // Require a released trigger after focus/tracking returns; never turn a
            // previously held trigger into a click in a newly visible window.
            if (!armed)
            {
                if (!click && !back && valid) { armed = true; acquiredFrame = Time.frameCount; }
                return;
            }
            bool ready = valid && Time.frameCount > acquiredFrame;
            SetButton(ref leftHeld, ready && click, 0x0002, 0x0004);
            SetButton(ref rightHeld, ready && back, 0x0008, 0x0010);
            scrollRemainder += ready ? scroll : 0f;
            int ticks = (int)scrollRemainder;
            if (ticks != 0)
            {
                mouse_event(0x0800, 0, 0, ticks * 120, UIntPtr.Zero);
                scrollRemainder -= ticks;
            }
        }

        private static void SetButton(ref bool previous, bool next, uint down, uint up)
        {
            if (next != previous) mouse_event(next ? down : up, 0, 0, 0, UIntPtr.Zero);
            previous = next;
        }

        internal static void Key(byte code)
        {
            if (!Application.isFocused) return;
            keybd_event(code, 0, 0, UIntPtr.Zero);
            keybd_event(code, 0, 2, UIntPtr.Zero);
        }

        internal static void Release()
        {
            SetButton(ref leftHeld, false, 0x0002, 0x0004);
            SetButton(ref rightHeld, false, 0x0008, 0x0010);
            scrollRemainder = 0f;
            armed = false;
        }
    }
}
