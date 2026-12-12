using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseVR
{
    // Reuse the game's drawn controls and original pixel coordinates, so native
    // callbacks, production amounts, build menus and other mods keep working.
    internal static class WristHud
    {
        private static GameObject dock;
        private static readonly List<Tile> tiles = new List<Tile>();
        private static readonly FieldInfo resources = AccessTools.Field(typeof(GameStateGame), "mGuiResourcePanel");
        private static readonly FieldInfo menu = AccessTools.Field(typeof(GameStateGame), "mMenuSystem");
        private static readonly FieldInfo info = AccessTools.Field(typeof(GameStateGame), "mInfoPanel");
        private static readonly FieldInfo gui = AccessTools.Field(typeof(GameStateGame), "mGameGui");
        internal static bool Tracked;
        internal static Vector3 Position;
        internal static Quaternion Rotation = Quaternion.identity;
        internal static bool DiagnosticPose;
        private static bool raised;
        private static Material tooltipMaterial;
        internal static int VisibleTileCount { get; private set; }

        internal static bool HasDialog(GameStateGame game)
        {
            GameGui current = gui.GetValue(game) as GameGui;
            return current != null && current.isWindowVisible();
        }

        internal static void Create(Transform parent, Material material)
        {
            dock = new GameObject("Left hand HUD dock");
            dock.transform.SetParent(parent, false);
            foreach (string name in new[] { "Colony status", "Resources", "Action toolbar",
                "Selected object", "Messages", "Warnings", "VR controls", "Connect buildings", "Tooltip", "Building size" })
                tiles.Add(new Tile(name, dock.transform, material));
            tooltipMaterial = new Material(material);
            tiles[8].Object.GetComponent<MeshRenderer>().sharedMaterial = tooltipMaterial;
        }

        internal static void UpdatePose(bool shown)
        {
            if (dock == null) return;
            if (!DiagnosticPose)
                Tracked = OpenVrBackend.Running && OpenVrBackend.LeftHand(out Position, out Rotation);
            var game = GameManager.getInstance().getGameState() as GameStateGame;
            raised = !Plugin.WristAutoHide.Value || UiSurface.UiGesture ||
                VrMath.RaisedWrist(VrSession.HeadPosition, VrSession.HeadRotation, Position, raised);
            bool active = shown && Tracked && game != null && !CameraManager.getInstance().isCinematic()
                && !Input.GetKey(KeyCode.Space) && raised;
            dock.SetActive(active);
            VisibleTileCount = 0;
            if (!active) return;
            // Follow the off hand, keeping text facing the head as the wrist rolls.
            // The hand's orientation supplies the small offset above its grip.
            Vector3 anchor = Position + Rotation * new Vector3(0f, 0.12f, 0.04f);
            dock.transform.localPosition = anchor;
            Vector3 away = anchor - VrSession.HeadPosition;
            if (away.sqrMagnitude < 0.001f) away = VrSession.HeadRotation * Vector3.forward;
            dock.transform.localRotation = Quaternion.LookRotation(away, Vector3.up);

            float w = Screen.width, h = Screen.height;
            float margin = GuiStyles.getIconMargin();
            float icon = GuiStyles.getIconSize();
            float small = GuiStyles.getIconSizeSmall();
            float size = Plugin.WristWidth.Value;
            Rect statusRect = new Rect(0, 0, Mathf.Min(w * 0.49f, h * 0.59f), icon + margin * 2f);
            float cursor = size * 0.32f;
            float statusHeight = size * statusRect.height / statusRect.width;
            Set(0, statusRect, new Vector2(0, cursor - statusHeight * 0.5f), size, true);
            cursor -= statusHeight + size * 0.035f;
            var resource = resources.GetValue(game) as GuiResourcePanel;
            int columns = resource == null ? 4 : Mathf.Max(1, resource.getColumns());
            int count = Resource.getTotalAmounts().getCount();
            float rw = h * 0.315f * columns / 4f + margin;
            float rh = ((Mathf.Max(1, count) - 1) / columns + 1) * (small + margin * 0.75f) + margin * 2f;
            Set(1, new Rect(w - rw, resource == null ? 0 : resource.getYOffset(), rw, rh),
                new Vector2(0, cursor - size * rh / rw * 0.5f), size, resource != null);
            if (resource != null) cursor -= size * rh / rw + size * 0.035f;
            var system = menu.GetValue(game) as GuiMenuSystem;
            GuiMenu currentMenu = system == null ? null : system.getCurrentMenu();
            Rect menuRect = currentMenu == null ? new Rect(0, 0, 1, 1) : Pad(currentMenu.getRect(), margin * 0.5f);
            float menuHeight = size * menuRect.height / Mathf.Max(1f, menuRect.width);
            Set(2, menuRect, new Vector2(0, cursor - menuHeight * 0.5f), size, currentMenu != null);
            if (currentMenu != null) cursor -= menuHeight + size * 0.035f;
            var selected = info.GetValue(game) as GuiInfoPanel;
            Set(3, selected == null ? new Rect() : Pad(selected.getRect(h), margin),
                new Vector2(size * 0.91f, 0), size * 0.72f, selected != null);
            Rect controls = UiSurface.ControlsRect;
            Set(6, controls, new Vector2(0, cursor - size * 0.05f), size * 0.9f, true);
            cursor -= size * 0.11f;
            bool linkable = Selection.isLinkable();
            Set(7, UiSurface.LinkRect, new Vector2(0, cursor - size * 0.06f), size * 0.65f, linkable);
            bool placing = BuildingSize.Placing;
            Set(9, UiSurface.SizeRect, new Vector2(0, cursor - size * 0.06f), size * 0.65f, placing);
            if (linkable || placing) cursor -= size * 0.16f;
            // Keep notifications beneath the central stack rather than making
            // the player turn to a separate column beside the wrist.
            int messages = MessageLog.getInstance().getMessageCount();
            float messageHeight = Mathf.Min(h * 0.48f, Mathf.Max(1, messages) * (icon + margin * 0.5f) + margin);
            float messageWidth = Mathf.Min(w * 0.32f, h * 0.60f);
            float messageWorldHeight = size * 0.9f * messageHeight / messageWidth;
            Set(4, new Rect(0, h - messageHeight, messageWidth, messageHeight),
                new Vector2(0, cursor - messageWorldHeight * 0.5f), size * 0.9f, messages > 0);
            // Warning summaries sit immediately above status, also centred.
            float warningY = icon + margin * 2f;
            float warningHeight = h * 0.20f;
            float warningWidth = Mathf.Min(w * 0.32f, h * 0.55f);
            Set(5, new Rect(0, warningY, warningWidth, warningHeight),
                new Vector2(0, size * 0.36f + size * 0.9f * warningHeight / warningWidth * 0.5f),
                size * 0.9f, HasWarnings());
            bool tooltip = TooltipCapture.Available;
            if (tooltip) tooltipMaterial.mainTexture = TooltipCapture.Texture;
            Rect tooltipRect = TooltipCapture.Bounds;
            float tooltipWidth = size * 1.15f;
            float tooltipHeight = tooltipWidth * tooltipRect.height / Mathf.Max(1f, tooltipRect.width);
            Set(8, tooltipRect, new Vector2(0, size * 0.38f + tooltipHeight * 0.5f),
                tooltipWidth, tooltip);
        }

        private static readonly MethodInfo warningDetected = FindWarningMethod();
        private static MethodInfo FindWarningMethod()
        {
            System.Type type = AccessTools.TypeByName("PlanetbaseTweaks.HazardCountdown");
            return type == null ? null : AccessTools.Method(type, "IsDetected");
        }
        private static bool HasWarnings()
        {
            if (ChallengeManager.getInstance().isChallengeEnabled()) return true;
            if (warningDetected == null) return false;
            DisasterManager manager = DisasterManager.getInstance();
            foreach (Disaster hazard in new Disaster[] { manager.getSandstorm(), manager.getBlizzard(), manager.getSolarFlare() })
                if (hazard != null && (bool)warningDetected.Invoke(null, new object[] { hazard })) return true;
            return false;
        }

        private static Rect Pad(Rect rect, float padding)
        {
            return new Rect(rect.x - padding, rect.y - padding,
                rect.width + padding * 2f, rect.height + padding * 2f);
        }

        private static void Set(int index, Rect rect, Vector2 centre, float width, bool enabled)
        {
            rect = Rect.MinMaxRect(Mathf.Clamp(rect.xMin, 0, Screen.width), Mathf.Clamp(rect.yMin, 0, Screen.height),
                Mathf.Clamp(rect.xMax, 0, Screen.width), Mathf.Clamp(rect.yMax, 0, Screen.height));
            Tile tile = tiles[index];
            enabled &= rect.width > 1 && rect.height > 1;
            tile.Object.SetActive(enabled);
            if (!enabled) return;
            VisibleTileCount++;
            tile.Object.transform.localPosition = new Vector3(centre.x, centre.y, -0.01f * index);
            tile.Object.transform.localScale = new Vector3(width, width * rect.height / rect.width, 1f);
            if (tile.Source != rect) tile.Mesh.uv = new[] {
                VrMath.SourceUv(rect, Vector2.zero, Screen.width, Screen.height),
                VrMath.SourceUv(rect, Vector2.right, Screen.width, Screen.height),
                VrMath.SourceUv(rect, Vector2.up, Screen.width, Screen.height),
                VrMath.SourceUv(rect, Vector2.one, Screen.width, Screen.height)
            };
            tile.Source = rect;
        }

        internal static bool Hit(Ray ray, out Vector2 uv, out float distance)
        {
            uv = Vector2.zero;
            distance = float.MaxValue;
            bool found = false;
            if (dock == null || !dock.activeInHierarchy) return false;
            foreach (Tile tile in tiles)
            {
                // Tooltips are descriptive; don't let their surfaces steal the
                // underlying button's hover and make the tooltip flicker.
                if (tile == tiles[8]) continue;
                Vector2 local;
                float d;
                if (!tile.Object.activeSelf || !VrMath.PanelHit(ray, tile.Object.transform.worldToLocalMatrix,
                    1f, 1f, out local, out d) || d >= distance) continue;
                distance = d;
                uv = VrMath.SourceUv(tile.Source, local, Screen.width, Screen.height);
                found = true;
            }
            return found;
        }

        internal static void Destroy()
        {
            foreach (Tile tile in tiles) UnityEngine.Object.Destroy(tile.Mesh);
            tiles.Clear();
            if (tooltipMaterial != null) UnityEngine.Object.Destroy(tooltipMaterial);
            tooltipMaterial = null;
            if (dock != null) UnityEngine.Object.Destroy(dock);
            dock = null;
            DiagnosticPose = false;
            Tracked = false;
            raised = false;
            VisibleTileCount = 0;
        }

        private sealed class Tile
        {
            internal readonly GameObject Object;
            internal readonly Mesh Mesh;
            internal Rect Source;
            internal Tile(string name, Transform parent, Material material)
            {
                Object = new GameObject("Wrist " + name);
                Object.layer = 31;
                Object.transform.SetParent(parent, false);
                Mesh = new Mesh();
                Mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0),
                    new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
                Mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                Mesh.RecalculateNormals();
                Object.AddComponent<MeshFilter>().sharedMesh = Mesh;
                Object.AddComponent<MeshRenderer>().sharedMaterial = material;
                Object.SetActive(false);
            }
        }
    }
}
