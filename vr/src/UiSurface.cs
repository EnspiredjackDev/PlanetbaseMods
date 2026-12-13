using System;
using System.Reflection;
using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseVR
{
    internal static class UiSurface
    {
        internal static RenderTexture Texture;
        internal static bool Visible = true;
        internal static bool KeyboardVisible;
        internal static bool FullPanel;
        internal static bool FloatingPanel { get; private set; }
        internal static bool LoadingScreen
        {
            get
            {
                var manager = GameManager.getInstance();
                var game = manager.getGameState();
                return game is GameStateGame && game.shouldShowLoadingScreen()
                    && (GameManager.State)ManagerState.GetValue(manager) != GameManager.State.Updating;
            }
        }
        internal static bool UiGesture;
        internal static Vector3 PanelPosition { get { return panelLocal; } }
        internal static Quaternion PanelRotation { get { return panelRotation; } }
        private static bool customPanelPose;
        internal static Rect MoveHandleRect
        {
            get
            {
                float scale = Mathf.Max(1f, Screen.height / 900f);
                return new Rect(Screen.width * 0.5f - 290f * scale, 20f * scale, 580f * scale, 36f * scale);
            }
        }
        internal static Rect SizeRect { get { return LinkRect; } }
        internal static bool NativeUiInput { get { return FloatingPanel || VrSession.UiHit || UiGesture || VrSession.DiagnosticPreview; } }
        internal static Rect ControlsRect
        {
            get
            {
                float scale = Mathf.Max(1f, Screen.height / 900f);
                return new Rect(Screen.width * 0.5f - 290f * scale, 70f * scale, 580f * scale, 40f * scale);
            }
        }
        internal static Rect LinkRect
        {
            get
            {
                float scale = Mathf.Max(1f, Screen.height / 900f);
                return new Rect(Screen.width * 0.5f - 110f * scale, 115f * scale, 220f * scale, 36f * scale);
            }
        }
        private static GameObject root, panel, comfortObject, laserObject;
        private static Camera uiCamera, comfortCamera;
        private static Material panelMaterial, colourMaterial;
        private static Mesh panelMesh, comfortMesh;
        private static LineRenderer laser;
        private static Vector3 panelLocal;
        private static Quaternion panelRotation;
        private static float width, height;
        private static int lastWidth, lastHeight;
        private static bool capturing;
        private static RenderTexture previousTarget;
        private static Vector2 previousMouse;
        private static bool mouseRedirected;
        private static GUIStyle continueStyle, triggerStyle;
        private static readonly FieldInfo ManagerState = AccessTools.Field(typeof(GameManager), "mState");
        private static readonly string[] keyRows = { "1234567890", "qwertyuiop", "asdfghjkl", "zxcvbnm" };

        internal static void Create()
        {
            root = new GameObject("Planetbase VR presentation");
            root.tag = "RootObject";
            panel = new GameObject("Floating native interface");
            panel.transform.SetParent(root.transform, false);
            panel.layer = 31;
            panelMesh = new Mesh();
            panelMesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            panelMesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            panelMesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            panelMesh.RecalculateNormals();
            panel.AddComponent<MeshFilter>().sharedMesh = panelMesh;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) throw new InvalidOperationException("Native Sprites/Default shader unavailable.");
            panelMaterial = new Material(shader);
            panel.AddComponent<MeshRenderer>().sharedMaterial = panelMaterial;
            WristHud.Create(root.transform, panelMaterial);
            uiCamera = new GameObject("VR interface camera").AddComponent<Camera>();
            uiCamera.transform.SetParent(root.transform, false);
            uiCamera.cullingMask = 1 << 31;
            uiCamera.clearFlags = CameraClearFlags.Depth;
            uiCamera.depth = 1000f;
            uiCamera.nearClipPlane = 0.01f;
            uiCamera.farClipPlane = 500f;
            colourMaterial = new Material(shader);
            colourMaterial.mainTexture = Texture2D.whiteTexture;
            colourMaterial.color = new Color(0.25f, 1f, 0.65f, 1f);
            laserObject = new GameObject("Right hand laser");
            laserObject.transform.SetParent(root.transform, false);
            laserObject.layer = 31;
            laser = laserObject.AddComponent<LineRenderer>();
            laser.sharedMaterial = colourMaterial;
            laser.positionCount = 2;
            laser.useWorldSpace = true;
            laser.enabled = false;
            comfortCamera = new GameObject("VR comfort camera").AddComponent<Camera>();
            comfortCamera.transform.SetParent(root.transform, false);
            comfortCamera.cullingMask = 1 << 30;
            comfortCamera.clearFlags = CameraClearFlags.Depth;
            comfortCamera.depth = 2000f;
            comfortCamera.nearClipPlane = 0.01f;
            comfortCamera.farClipPlane = 1000f;
            comfortObject = new GameObject("Movement comfort aperture");
            comfortObject.transform.SetParent(root.transform, false);
            comfortObject.layer = 30;
            comfortMesh = new Mesh();
            comfortObject.AddComponent<MeshFilter>().sharedMesh = comfortMesh;
            Material black = new Material(colourMaterial);
            black.color = Color.black;
            comfortObject.AddComponent<MeshRenderer>().sharedMaterial = black;
            Visible = true;
            FullPanel = false;
            FloatingPanel = false;
            EnsureTexture();
        }

        internal static void EnsureTexture()
        {
            // Native HUD sizing uses Screen.width/height; keep the texture identical
            // instead of changing global resolution or the player's display settings.
            if (Texture != null && lastWidth == Screen.width && lastHeight == Screen.height) return;
            if (Texture != null) { Texture.Release(); UnityEngine.Object.Destroy(Texture); }
            lastWidth = Math.Max(1, Screen.width);
            lastHeight = Math.Max(1, Screen.height);
            Texture = new RenderTexture(lastWidth, lastHeight, 0, RenderTextureFormat.ARGB32);
            Texture.name = "Planetbase VR native UI";
            Texture.Create();
            panelMaterial.mainTexture = Texture;
        }

        internal static void Recenter()
        {
            PanelGrab.Clear();
            customPanelPose = false;
            panelLocal = VrSession.HeadPosition + VrSession.HeadRotation * Vector3.forward * Plugin.PanelDistance.Value;
            panelRotation = Quaternion.LookRotation(VrSession.HeadRotation * Vector3.forward,
                VrSession.HeadRotation * Vector3.up);
        }

        internal static void MovePanel(Vector3 position, Quaternion rotation)
        {
            panelLocal = position;
            panelRotation = rotation;
            customPanelPose = true;
        }

        internal static void UpdatePose()
        {
            if (root == null) return;
            EnsureTexture();
            float scale = Plugin.Scale.Value;
            root.transform.position = VrSession.Origin;
            root.transform.rotation = VrSession.Heading;
            root.transform.localScale = Vector3.one * scale;
            width = Plugin.PanelWidth.Value;
            height = width * lastHeight / lastWidth;
            var game = GameManager.getInstance().getGameState() as GameStateGame;
            bool loading = LoadingScreen;
            bool floating = loading || (Visible && (game == null || WristHud.HasDialog(game) || FullPanel ||
                VrSession.ShowSettings || KeyboardVisible));
            if (floating && !loading && !FloatingPanel && !customPanelPose) Recenter();
            FloatingPanel = floating;
            panel.transform.localPosition = loading
                ? VrSession.HeadPosition + VrSession.HeadRotation * Vector3.forward * Plugin.PanelDistance.Value
                : panelLocal;
            panel.transform.localRotation = loading ? VrSession.HeadRotation : panelRotation;
            panel.transform.localScale = new Vector3(width, height, 1f);
            panel.SetActive(floating);
            WristHud.UpdatePose(Visible && !floating);
            laser.startWidth = 0.0025f * scale;
            laser.endWidth = 0.001f * scale;
            // Both overlay cameras share the world's tracking origin, not the
            // already tracked eye pose (which would apply head motion twice).
            uiCamera.transform.localPosition = VrSession.HeadPosition;
            uiCamera.transform.localRotation = VrSession.HeadRotation;
            comfortCamera.transform.localPosition = VrSession.HeadPosition;
            comfortCamera.transform.localRotation = VrSession.HeadRotation;
            VrSession.ApplyTrackingScale(uiCamera);
            VrSession.ApplyTrackingScale(comfortCamera);
        }

        internal static bool Hit(Ray ray, out Vector2 uv, out float distance)
        {
            uv = Vector2.zero; distance = 0f;
            if (FloatingPanel)
                return panel != null && VrMath.PanelHit(ray, panel.transform.worldToLocalMatrix,
                    1f, 1f, out uv, out distance);
            return Visible && WristHud.Hit(ray, out uv, out distance);
        }

        internal static void SetLaser(Ray ray, bool valid, float distance, bool onPanel)
        {
            if (laser == null) return;
            laser.enabled = valid;
            if (!valid) return;
            laser.SetPosition(0, ray.origin);
            laser.SetPosition(1, ray.GetPoint(Mathf.Clamp(distance, 0.02f, 1000f)));
            colourMaterial.color = onPanel ? new Color(0.25f, 1f, 0.65f) : Color.cyan;
        }

        internal static void SetComfort(float amount, float angle)
        {
            if (comfortObject == null) return;
            comfortObject.SetActive(amount > 0.001f);
            comfortCamera.enabled = amount > 0.001f;
            if (amount <= 0.001f) return;
            const int segments = 80;
            const float distance = 10f;
            float radius = Mathf.Tan(Mathf.Lerp(89f, angle * 0.5f, amount) * Mathf.Deg2Rad) * distance;
            Vector3[] vertices = new Vector3[segments * 2];
            int[] triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                Vector3 direction = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                vertices[i * 2] = direction * radius + Vector3.forward * distance;
                vertices[i * 2 + 1] = direction * 1000f + Vector3.forward * distance;
                int j = ((i + 1) % segments) * 2;
                int t = i * 6;
                triangles[t] = i * 2; triangles[t + 1] = j; triangles[t + 2] = i * 2 + 1;
                triangles[t + 3] = j; triangles[t + 4] = j + 1; triangles[t + 5] = i * 2 + 1;
            }
            comfortMesh.Clear();
            comfortMesh.vertices = vertices;
            comfortMesh.triangles = triangles;
            comfortMesh.RecalculateBounds();
            comfortObject.transform.localPosition = VrSession.HeadPosition;
            comfortObject.transform.localRotation = VrSession.HeadRotation;
        }

        internal static void BeginGui()
        {
            if (!VrSession.Active || Texture == null) return;
            if (!NativeUiInput || PanelGrab.Active)
            {
                previousMouse = Event.current.mousePosition;
                Event.current.mousePosition = new Vector2(-10000f, -10000f);
                mouseRedirected = true;
            }
            if (Event.current.type != EventType.Repaint) return;
            previousTarget = RenderTexture.active;
            Graphics.SetRenderTarget(Texture);
            GL.Clear(false, true, Color.clear);
            capturing = true;
        }

        internal static void EndGui()
        {
            if (mouseRedirected && Event.current != null)
            {
                Event.current.mousePosition = previousMouse;
                mouseRedirected = false;
            }
            if (!capturing) return;
            Graphics.SetRenderTarget(previousTarget);
            previousTarget = null;
            capturing = false;
        }

        internal static void DrawControls()
        {
            if (!VrSession.Active)
            {
                if (VrSession.Status.StartsWith("VR unavailable") || VrSession.Status.StartsWith("VR stopped"))
                    GUI.Box(new Rect(10, Screen.height - 100, Screen.width - 20, 80), VrSession.Status);
                return;
            }
            if (LoadingScreen)
            {
                if (Event.current.type == EventType.Repaint
                    && (GameManager.State)ManagerState.GetValue(GameManager.getInstance()) == GameManager.State.Waiting)
                    DrawContinuePrompt();
                return;
            }
            // All controls are captured with the existing game's GUI and receive
            // the same genuine pointer events as vanilla buttons and sliders.
            Matrix4x4 oldMatrix = GUI.matrix;
            float uiScale = Mathf.Max(1f, Screen.height / 900f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            float x = Screen.width / uiScale * 0.5f - 290f;
            float y = 70f;
            if (FloatingPanel)
                GUI.Box(new Rect(x, 20f, 580f, 36f), PanelGrab.Active
                    ? "Moving menu — left stick: closer / farther — release to drop"
                    : "MOVE MENU — point here and hold right trigger");
            if (GUI.Button(new Rect(x, y, 110, 36), "VR settings")) VrSession.ShowSettings = !VrSession.ShowSettings;
            if (GUI.Button(new Rect(x + 115, y, 145, 36),
                Plugin.Comfort.Value ? "Comfort Mask: ON" : "Comfort Mask: OFF"))
                Plugin.Comfort.Value = !Plugin.Comfort.Value;
            if (GUI.Button(new Rect(x + 265, y, 80, 36), "Keyboard")) KeyboardVisible = !KeyboardVisible;
            if (GUI.Button(new Rect(x + 350, y, 110, 36), FloatingPanel ? "Back to wrist" : "Hide HUD"))
            {
                if (!FloatingPanel) Visible = false;
                FullPanel = false; KeyboardVisible = false; VrSession.ShowSettings = false;
            }
            if (GUI.Button(new Rect(x + 465, y, 110, 36), "Recenter")) VrSession.Recenter();
            var game = GameManager.getInstance().getGameState() as GameStateGame;
            ModuleType placing = BuildingSize.CurrentType;
            if (placing != null)
            {
                bool oldEnabled = GUI.enabled;
                GUI.enabled = oldEnabled && BuildingSize.Current > placing.getMinSize();
                if (GUI.Button(new Rect(x + 180f, 115f, 50f, 36f), "−")) BuildingSize.Queue(-1);
                GUI.enabled = oldEnabled;
                GUI.Label(new Rect(x + 235f, 119f, 120f, 30f), "Size " + (BuildingSize.Current + 1));
                GUI.enabled = oldEnabled && BuildingSize.Current < placing.getMaxSize();
                if (GUI.Button(new Rect(x + 350f, 115f, 50f, 36f), "+")) BuildingSize.Queue(1);
                GUI.enabled = oldEnabled;
            }
            else if (game != null && Selection.isLinkable()
                && GUI.Button(new Rect(x + 180f, 115f, 220f, 36f), "Connect buildings"))
            {
                game.onButtonLink(null);
                // Native renderLinkButton normally protects its GUI release too.
                AccessTools.Field(typeof(GameStateGame), "mSelectionCooldown").SetValue(game, 0.25f);
            }
            if (!VrSession.Active) { GUI.matrix = oldMatrix; return; }
            if (VrSession.ShowSettings)
            {
                Rect box = new Rect(x, y + 90f, 575, 290);
                GUI.Box(box, "Planetbase VR");
                Plugin.Comfort.Value = GUI.Toggle(new Rect(x + 20, y + 120, 500, 26), Plugin.Comfort.Value,
                    "Comfort Mask: narrow your view while moving");
                GUI.Label(new Rect(x + 20, y + 155, 220, 25), "Ground speed: " + Plugin.Speed.Value.ToString("0.0"));
                Plugin.Speed.Value = GUI.HorizontalSlider(new Rect(x + 250, y + 163, 280, 22), Plugin.Speed.Value, 0.5f, 300f);
                GUI.Label(new Rect(x + 20, y + 190, 220, 25), "Moving visible angle: " + Plugin.ComfortAngle.Value.ToString("0"));
                Plugin.ComfortAngle.Value = GUI.HorizontalSlider(new Rect(x + 250, y + 198, 280, 22),
                    Plugin.ComfortAngle.Value, 35f, 100f);
                if (GUI.Button(new Rect(x + 20, y + 225, 530, 30),
                    Plugin.FlyWithController.Value ? "Flight direction: RIGHT CONTROLLER (F11)" : "Flight direction: HEAD (F11)"))
                    Plugin.FlyWithController.Value = !Plugin.FlyWithController.Value;
                GUI.Label(new Rect(x + 20, y + 265, 220, 25), "Wrist size: " + Plugin.WristWidth.Value.ToString("0.00") + " m");
                Plugin.WristWidth.Value = GUI.HorizontalSlider(new Rect(x + 250, y + 273, 280, 22),
                    Plugin.WristWidth.Value, Plugin.WristWidthRange.MinValue, Plugin.WristWidthRange.MaxValue);
                Plugin.WristAutoHide.Value = GUI.Toggle(new Rect(x + 20, y + 300, 530, 26),
                    Plugin.WristAutoHide.Value, "Hide HUD when wrist is lowered");
                GUI.Label(new Rect(x + 20, y + 340, 530, 25), "F9 / left trigger: toggle Comfort Mask   Right stick: fly");
            }
            if (KeyboardVisible) DrawKeyboard(x, y + (VrSession.ShowSettings ? 390f : 50f));
            GUI.matrix = oldMatrix;
        }

        private static void DrawContinuePrompt()
        {
            if (continueStyle == null)
            {
                continueStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    font = StringList.getFontTitles(),
                    wordWrap = true
                };
                continueStyle.normal.textColor = Color.white;
                triggerStyle = new GUIStyle(continueStyle) { font = GUI.skin.label.font };
            }
            float scale = Screen.height / 900f;
            float width = Mathf.Min(Screen.width * 0.9f, 680f * scale);
            float x = (Screen.width - width) * 0.5f;
            float y = Screen.height * 0.5f - 75f * scale;
            Color oldColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.92f);
            GUI.DrawTexture(new Rect(x, y, width, 150f * scale), Texture2D.whiteTexture);
            GUI.color = Color.white;
            continueStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(40f * scale));
            triggerStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(24f * scale));
            GUI.Label(new Rect(x, y + 10f * scale, width, 84f * scale),
                StringList.get("press_any_key"), continueStyle);
            GUI.Label(new Rect(x, y + 94f * scale, width, 46f * scale),
                "Squeeze the right trigger to continue", triggerStyle);
            GUI.color = oldColor;
        }

        private static void DrawKeyboard(float x, float y)
        {
            GUI.Box(new Rect(x, y, 575, 230), "Keyboard");
            for (int row = 0; row < keyRows.Length; row++)
                for (int col = 0; col < keyRows[row].Length; col++)
                {
                    char key = keyRows[row][col];
                    if (GUI.Button(new Rect(x + 12 + col * 55, y + 27 + row * 35, 50, 31), key.ToString()))
                        DesktopInput.Key((byte)char.ToUpperInvariant(key));
                }
            if (GUI.Button(new Rect(x + 12, y + 173, 150, 35), "Space")) DesktopInput.Key(0x20);
            if (GUI.Button(new Rect(x + 170, y + 173, 150, 35), "Backspace")) DesktopInput.Key(0x08);
            if (GUI.Button(new Rect(x + 328, y + 173, 150, 35), "Enter")) DesktopInput.Key(0x0D);
        }

        internal static void Destroy()
        {
            EndGui();
            WristHud.Destroy();
            TooltipCapture.Destroy();
            if (comfortObject != null)
                UnityEngine.Object.Destroy(comfortObject.GetComponent<MeshRenderer>().sharedMaterial);
            if (root != null) UnityEngine.Object.Destroy(root);
            if (panelMaterial != null) UnityEngine.Object.Destroy(panelMaterial);
            if (colourMaterial != null) UnityEngine.Object.Destroy(colourMaterial);
            if (panelMesh != null) UnityEngine.Object.Destroy(panelMesh);
            if (comfortMesh != null) UnityEngine.Object.Destroy(comfortMesh);
            if (Texture != null) { Texture.Release(); UnityEngine.Object.Destroy(Texture); }
            root = null; panel = null; Texture = null;
            panelMaterial = null; colourMaterial = null;
            continueStyle = null; triggerStyle = null;
            KeyboardVisible = false;
            FloatingPanel = false;
            FullPanel = false;
            UiGesture = false;
            customPanelPose = false;
            PanelGrab.Clear();
        }
    }

    [HarmonyPatch(typeof(GameBehaviour), "OnGUI")]
    internal static class GuiCapturePatch
    {
        private static void Prefix() { UiSurface.BeginGui(); }
        private static void Postfix() { UiSurface.DrawControls(); }
        private static Exception Finalizer(Exception __exception)
        {
            UiSurface.EndGui();
            return __exception;
        }
    }
}
