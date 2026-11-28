using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetbaseTweaks
{
    internal static class TwinAirlockArt
    {
        // Lane geometry. The building is one native airlock shell; each lane
        // gets a half-width pair of doors inside the native openings.
        internal static readonly float[] InnerLaneX = { -0.66f, 0.66f };
        internal static readonly float[] OuterLaneX = { -0.53f, 0.53f };
        internal const float InnerDoorScale = 0.5f;
        internal const float OuterDoorScale = 0.47f;
        internal static readonly float[] InnerDoorOffset = { -0.323f, 0.323f };
        internal static readonly float[] InnerDoorSign = { 1f, -1f };
        internal static float InnerSourceClosedX = -1.245f;
        internal static readonly float[,] InnerClosedX = new float[2, 2];

        private static readonly string[] PointNames =
            { "entry_point", "change_point", "decompression_point", "exit_point" };

        // Bulkhead profile in the wall's z/y plane. The top follows the native
        // dome roof with a small clearance; the wall ends at the inner doors.
        private static readonly float[] WallZ =
            { -2.62f, -2.30f, -1.95f, -1.55f, -1.15f, -.75f, -.40f, -.05f, .20f, .33f };
        private static readonly float[] WallTop =
            { 3.00f, 3.28f, 3.52f, 3.72f, 3.86f, 3.96f, 4.05f, 4.35f, 4.48f, 4.42f };
        private const float WallBottom = .18f;
        private const float WallHalfThickness = .09f;

        private static Mesh wallMesh;
        private static Mesh wallCapMesh;
        private static Mesh trimCubeMesh;
        private static Mesh panelCubeMesh;
        private static Material wallMaterial;
        private static Material trimMaterial;
        private static Material panelMaterial;

        internal static GameObject Create()
        {
            var root = new GameObject("Twin airlock model");
            var shell = ModuleTypeList.find<ModuleTypeAirlock>().createModel(0);
            shell.name = "Shell";
            shell.transform.SetParent(root.transform, false);

            var animation = shell.GetComponent<Animation>();
            if (animation != null)
            {
                animation.playAutomatically = false;
                animation.Stop();
                animation.enabled = false;
            }

            // The native airlock shell tags its opaque mesh DomeStatic. The
            // cutaway system wants a DomeOpaque object, so retag the shell and
            // leave a hidden bounds proxy for the native DomeStatic uses.
            var shellOpaque = shell.transform.Find("airlock_opaque");
            if (shellOpaque != null)
            {
                shellOpaque.gameObject.tag = "DomeOpaque";
                var bounds = new GameObject("airlock_static_bounds");
                bounds.tag = "DomeStatic";
                bounds.transform.SetParent(shell.transform, false);
                var boundsFilter = bounds.AddComponent<MeshFilter>();
                var sourceFilter = shellOpaque.GetComponent<MeshFilter>();
                if (sourceFilter != null) boundsFilter.sharedMesh = sourceFilter.sharedMesh;
            }

            // Keep the native doors as animation samples but do not draw them:
            // the visible doors are the half-width pairs under each chamber.
            foreach (string name in new[] { "outer_door", "inner_door01", "inner_door02" })
            {
                var source = shell.transform.Find(name);
                if (source == null) continue;
                var sourceRenderer = source.GetComponent<Renderer>();
                if (sourceRenderer != null) sourceRenderer.enabled = false;
            }

            // Root points remain centred on the colony connection for native
            // callers; interactions receive the lane points below.
            foreach (string name in PointNames)
            {
                var source = shell.transform.Find(name);
                var point = new GameObject(name).transform;
                point.SetParent(root.transform, false);
                point.localPosition = source != null ? source.localPosition : Vector3.zero;
                if (source != null) Object.Destroy(source.gameObject);
            }

            for (int lane = 0; lane < 2; lane++)
            {
                var chamber = new GameObject("Chamber" + lane).transform;
                chamber.SetParent(root.transform, false);
                for (int i = 0; i < PointNames.Length; i++)
                {
                    var point = new GameObject(PointNames[i]).transform;
                    point.SetParent(chamber, false);
                    point.localPosition = LanePoint(lane, i);
                }
                CreateDoorVisuals(shell, chamber, lane);
            }

            CreateBulkhead(root, shell);
            return root;
        }

        private static Vector3 LanePoint(int lane, int index)
        {
            float sign = lane == 0 ? -1f : 1f;
            switch (index)
            {
                // Inside the colony: converge toward the corridor centreline so
                // a person does not finish the cycle inside the connection wall.
                case 0: return new Vector3(sign * .45f, .2f, 4.62f);
                case 1: return new Vector3(sign * .66f, .2f, 2.12f);
                case 2: return new Vector3(sign * .66f, .2f, -1.29f);
                default: return new Vector3(sign * .53f, .2f, -5.5f);
            }
        }

        private static void CreateDoorVisuals(GameObject shell, Transform chamber, int lane)
        {
            var outerSource = shell.transform.Find("outer_door");
            if (outerSource != null)
            {
                var outer = Object.Instantiate(outerSource.gameObject);
                outer.name = "outer_door";
                outer.transform.SetParent(chamber, false);
                var outerFilter = outer.GetComponent<MeshFilter>();
                float outerCenter = outerFilter != null && outerFilter.sharedMesh != null
                    ? outerFilter.sharedMesh.bounds.center.x : 0f;
                outer.transform.localPosition = new Vector3(
                    OuterLaneX[lane] - outerCenter * OuterDoorScale, outerSource.localPosition.y,
                    outerSource.localPosition.z);
                outer.transform.localRotation = Quaternion.identity;
                outer.transform.localScale = new Vector3(OuterDoorScale, 1, 1);
                EnableVisual(outer);
            }
            for (int leaf = 0; leaf < 2; leaf++)
            {
                string name = leaf == 0 ? "inner_door01" : "inner_door02";
                var source = shell.transform.Find(name);
                if (source == null) continue;
                var door = Object.Instantiate(source.gameObject);
                door.name = name;
                door.transform.SetParent(chamber, false);
                var filter = door.GetComponent<MeshFilter>();
                float center = filter != null && filter.sharedMesh != null
                    ? filter.sharedMesh.bounds.center.x : 0f;
                float closed = InnerLaneX[lane] + InnerDoorOffset[leaf] - center * InnerDoorScale;
                door.transform.localPosition = new Vector3(closed, source.localPosition.y,
                    source.localPosition.z);
                door.transform.localRotation = Quaternion.identity;
                door.transform.localScale = new Vector3(InnerDoorScale, 1, 1);
                EnableVisual(door);
                InnerClosedX[lane, leaf] = closed;
                if (lane == 0 && leaf == 0) InnerSourceClosedX = source.localPosition.x;
            }
        }

        private static void EnableVisual(GameObject door)
        {
            var renderers = door.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = true;
        }

        private static void CreateBulkhead(GameObject root, GameObject shell)
        {
            var body = shell.transform.Find("airlock_opaque");
            var basePart = shell.transform.Find("airlock_base");
            var frame = shell.transform.Find("inner_door_frame");
            if (body == null || basePart == null || frame == null) return;
            var bodyRenderer = body.GetComponent<Renderer>();
            var baseRenderer = basePart.GetComponent<Renderer>();
            var frameRenderer = frame.GetComponent<Renderer>();
            if (bodyRenderer == null || baseRenderer == null || frameRenderer == null) return;

            wallMaterial = bodyRenderer.sharedMaterial;
            trimMaterial = baseRenderer.sharedMaterial;
            panelMaterial = frameRenderer.sharedMaterial;
            if (wallMesh == null) wallMesh = BuildWall();
            if (wallCapMesh == null) wallCapMesh = BuildWallCap();
            if (trimCubeMesh == null) trimCubeMesh = BuildTrimCube();
            if (panelCubeMesh == null) panelCubeMesh = BuildPanelCube();

            var wall = new GameObject("Central pressure bulkhead");
            wall.transform.SetParent(root.transform, false);
            wall.AddComponent<MeshFilter>().sharedMesh = wallMesh;
            wall.AddComponent<MeshRenderer>().sharedMaterial = wallMaterial;
            wall.layer = 11;

            var cap = new GameObject("Bulkhead top trim");
            cap.transform.SetParent(root.transform, false);
            cap.AddComponent<MeshFilter>().sharedMesh = wallCapMesh;
            cap.AddComponent<MeshRenderer>().sharedMaterial = trimMaterial;
            cap.layer = 11;

            // A lintel and central mullion tie the two exterior doors together
            // instead of leaving them as two unrelated openings.
            TrimBox("Exterior door mullion", root.transform,
                new Vector3(0, 1.35f, -2.72f), new Vector3(.10f, 2.30f, .22f));
            TrimBox("Exterior door lintel", root.transform,
                new Vector3(0, 2.48f, -2.72f), new Vector3(2.25f, .14f, .22f));
            TrimBox("Interior door mullion", root.transform,
                new Vector3(0, 1.42f, .46f), new Vector3(.10f, 2.50f, .14f));

            // Finish both faces of the bulkhead like native structure: a mid
            // beam, a base skirt, and a recessed service hatch.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .105f;
                TrimBox("Bulkhead beam", root.transform,
                    new Vector3(x, 2.62f, -1.10f), new Vector3(.03f, .10f, 2.90f));
                TrimBox("Bulkhead skirt", root.transform,
                    new Vector3(x, .28f, -1.10f), new Vector3(.03f, .14f, 2.90f));
                PanelBox("Bulkhead service hatch", root.transform,
                    new Vector3(x, 3.15f, -1.10f), new Vector3(.025f, .72f, .72f));
            }
        }

        private static void PanelBox(string name, Transform parent, Vector3 position, Vector3 scale)
        {
            var box = new GameObject(name);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            box.AddComponent<MeshFilter>().sharedMesh = panelCubeMesh;
            box.AddComponent<MeshRenderer>().sharedMaterial = panelMaterial;
            box.layer = 11;
        }

        private static void TrimBox(string name, Transform parent, Vector3 position, Vector3 scale)
        {
            var box = new GameObject(name);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            box.AddComponent<MeshFilter>().sharedMesh = trimCubeMesh;
            box.AddComponent<MeshRenderer>().sharedMaterial = trimMaterial;
            box.layer = 11;
        }

        private static Mesh BuildWall()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();
            float z0 = WallZ[0];
            float z1 = WallZ[WallZ.Length - 1];
            float maxTop = WallTop[0];
            for (int i = 1; i < WallTop.Length; i++)
                if (WallTop[i] > maxTop) maxTop = WallTop[i];

            for (int i = 0; i < WallZ.Length - 1; i++)
            {
                float za = WallZ[i], zb = WallZ[i + 1];
                float ya = WallTop[i], yb = WallTop[i + 1];
                float h = WallHalfThickness;
                // +x face
                AddQuad(verts, tris, uvs,
                    new Vector3(h, WallBottom, za), new Vector3(h, ya, za),
                    new Vector3(h, yb, zb), new Vector3(h, WallBottom, zb), z0, z1, maxTop);
                // -x face
                AddQuad(verts, tris, uvs,
                    new Vector3(-h, WallBottom, za), new Vector3(-h, WallBottom, zb),
                    new Vector3(-h, yb, zb), new Vector3(-h, ya, za), z0, z1, maxTop);
                // bottom
                AddQuad(verts, tris, uvs,
                    new Vector3(-h, WallBottom, za), new Vector3(h, WallBottom, za),
                    new Vector3(h, WallBottom, zb), new Vector3(-h, WallBottom, zb), z0, z1, maxTop);
                // top
                AddQuad(verts, tris, uvs,
                    new Vector3(-h, ya, za), new Vector3(-h, yb, zb),
                    new Vector3(h, yb, zb), new Vector3(h, ya, za), z0, z1, maxTop);
            }
            float half = WallHalfThickness;
            AddQuad(verts, tris, uvs,
                new Vector3(-half, WallBottom, z0), new Vector3(-half, WallTop[0], z0),
                new Vector3(half, WallTop[0], z0), new Vector3(half, WallBottom, z0), z0, z1, maxTop);
            AddQuad(verts, tris, uvs,
                new Vector3(-half, WallBottom, z1), new Vector3(half, WallBottom, z1),
                new Vector3(half, WallTop[WallTop.Length - 1], z1),
                new Vector3(-half, WallTop[WallTop.Length - 1], z1), z0, z1, maxTop);

            var mesh = new Mesh();
            mesh.name = "Twin airlock bulkhead";
            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static Mesh BuildWallCap()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();
            float h = .11f;
            float thickness = .09f;
            Vector2 uv = new Vector2(.06f, .075f);
            for (int i = 0; i < WallZ.Length - 1; i++)
            {
                float za = WallZ[i], zb = WallZ[i + 1];
                float ya = WallTop[i], yb = WallTop[i + 1];
                AddDarkQuad(verts, tris, uvs,
                    new Vector3(h, ya, za), new Vector3(h, ya + thickness, za),
                    new Vector3(h, yb + thickness, zb), new Vector3(h, yb, zb), uv);
                AddDarkQuad(verts, tris, uvs,
                    new Vector3(-h, ya, za), new Vector3(-h, yb, zb),
                    new Vector3(-h, yb + thickness, zb), new Vector3(-h, ya + thickness, za), uv);
                AddDarkQuad(verts, tris, uvs,
                    new Vector3(-h, ya + thickness, za), new Vector3(-h, yb + thickness, zb),
                    new Vector3(h, yb + thickness, zb), new Vector3(h, ya + thickness, za), uv);
            }
            AddDarkQuad(verts, tris, uvs,
                new Vector3(-h, WallTop[0], WallZ[0]),
                new Vector3(-h, WallTop[0] + thickness, WallZ[0]),
                new Vector3(h, WallTop[0] + thickness, WallZ[0]),
                new Vector3(h, WallTop[0], WallZ[0]), uv);
            int last = WallTop.Length - 1;
            AddDarkQuad(verts, tris, uvs,
                new Vector3(-h, WallTop[last], WallZ[last]),
                new Vector3(h, WallTop[last], WallZ[last]),
                new Vector3(h, WallTop[last] + thickness, WallZ[last]),
                new Vector3(-h, WallTop[last] + thickness, WallZ[last]), uv);

            var mesh = new Mesh();
            mesh.name = "Twin airlock bulkhead trim";
            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void AddQuad(List<Vector3> verts, List<int> tris, List<Vector2> uvs,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, float z0, float z1, float maxTop)
        {
            int start = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(WallUv(a, z0, z1, maxTop)); uvs.Add(WallUv(b, z0, z1, maxTop));
            uvs.Add(WallUv(c, z0, z1, maxTop)); uvs.Add(WallUv(d, z0, z1, maxTop));
            tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
            tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
        }

        private static Vector2 WallUv(Vector3 point, float z0, float z1, float maxTop)
        {
            float u = Mathf.InverseLerp(z0, z1, point.z);
            float v = Mathf.InverseLerp(WallBottom, maxTop, point.y);
            // Clean beige panel region of the native airlock opaque atlas.
            return new Vector2(Mathf.Lerp(.66f, .75f, u), Mathf.Lerp(.78f, .94f, v));
        }

        private static void AddDarkQuad(List<Vector3> verts, List<int> tris, List<Vector2> uvs,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uv)
        {
            int start = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(uv); uvs.Add(uv); uvs.Add(uv); uvs.Add(uv);
            tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
            tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
        }

        private static Mesh BuildTrimCube()
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mesh = Object.Instantiate(cube.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(cube);
            var uv = mesh.uv;
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(Mathf.Lerp(.02f, .10f, uv[i].x),
                    Mathf.Lerp(.03f, .12f, uv[i].y));
            mesh.uv = uv;
            mesh.name = "Twin airlock trim cube";
            return mesh;
        }

        private static Mesh BuildPanelCube()
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mesh = Object.Instantiate(cube.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(cube);
            var uv = mesh.uv;
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(Mathf.Lerp(.03f, .27f, uv[i].x),
                    Mathf.Lerp(.70f, .95f, uv[i].y));
            mesh.uv = uv;
            mesh.name = "Twin airlock service hatch cube";
            return mesh;
        }
    }

    [HarmonyPatch(typeof(ModuleType), "createModel")]
    internal static class TwinAirlockModel
    {
        private static bool Prefix(ModuleType __instance, ref GameObject __result)
        {
            if (!(__instance is ModuleTypeTwinAirlock)) return true;
            __result = TwinAirlockArt.Create();
            return false;
        }
    }
}
