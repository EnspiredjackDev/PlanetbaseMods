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

        // The bulkhead matches the native inner door frame height so the two
        // lane frames and the divider read as one constructed wall.
        private const float WallTop = 2.62f;
        private const float WallBottom = .02f;
        private const float WallHalfThickness = .15f;
        private const float WallFrontZ = .30f;
        private const float WallBackZ = -2.30f;

        // Native airlock atlas patches (v is measured from the image bottom):
        // an ivory faceted panel and the painted orange structure.
        private static readonly Vector2 PanelU = new Vector2(.050f, .150f);
        private static readonly Vector2 PanelV = new Vector2(.620f, .720f);
        private static readonly Vector2 TrimU = new Vector2(.710f, .790f);
        private static readonly Vector2 TrimV = new Vector2(.340f, .440f);
        private const float PanelTile = 1.20f;
        private const float TrimTile = .80f;

        private static Mesh wallMesh;
        private static Mesh trimMesh;

        internal static GameObject Create()
        {
            // The native shell itself is the model root. Native construction code
            // hides every child of the model except direct children tagged
            // DomeFloor while the building is under construction, and only
            // registers build tasks for tagged objects parented directly to the
            // model, so a wrapper object would leave the site invisible and the
            // building would appear in one piece when it finished.
            var model = ModuleTypeList.find<ModuleTypeAirlock>().createModel(0);
            model.name = "Twin airlock model";
            var root = model.transform;

            var animation = model.GetComponent<Animation>();
            if (animation != null)
            {
                animation.playAutomatically = false;
                animation.Stop();
                animation.enabled = false;
            }

            // The native airlock tags its opaque mesh DomeStatic. The cutaway
            // system wants a DomeOpaque object, so retag the shell and leave a
            // bounds proxy for the native DomeStatic uses. The proxy sits under
            // a container so it is not offered to the build-task list, which
            // ignores objects whose parent is not the model.
            var shellOpaque = root.Find("airlock_opaque");
            if (shellOpaque != null)
            {
                shellOpaque.gameObject.tag = "DomeOpaque";
                var bounds = new GameObject("airlock_static_bounds");
                bounds.tag = "DomeStatic";
                var holder = new GameObject("Native bounds");
                holder.transform.SetParent(root, false);
                bounds.transform.SetParent(holder.transform, false);
                var boundsFilter = bounds.AddComponent<MeshFilter>();
                var sourceFilter = shellOpaque.GetComponent<MeshFilter>();
                if (sourceFilter != null) boundsFilter.sharedMesh = sourceFilter.sharedMesh;
            }

            // Root points remain centred on the colony connection for native
            // callers; interactions receive the lane points below.
            foreach (string name in PointNames)
            {
                var source = root.Find(name);
                var point = new GameObject(name).transform;
                point.SetParent(root, false);
                point.localPosition = source != null ? source.localPosition : Vector3.zero;
                if (source != null) Object.Destroy(source.gameObject);
            }

            for (int lane = 0; lane < 2; lane++)
            {
                var chamber = new GameObject("Chamber" + lane).transform;
                chamber.SetParent(root, false);
                for (int i = 0; i < PointNames.Length; i++)
                {
                    var point = new GameObject(PointNames[i]).transform;
                    point.SetParent(chamber, false);
                    point.localPosition = LanePoint(lane, i);
                }
                CreateDoorVisuals(root, chamber, lane);
            }

            // The lane doors above are clones of the native doors, so the
            // originals are cleared only afterwards. They stay as animation
            // samples for the native door clips.
            RemoveNativeDoorVisuals(root);
            CreateBulkhead(model);
            return model;
        }

        // Native code reveals the finished model with setVisibleRecursive, which
        // re-enables every renderer it can find, so disabling the native doors
        // only lasts until the building is finished. Their meshes are cleared
        // instead and the transforms stay behind as animation samples.
        private static void RemoveNativeDoorVisuals(Transform model)
        {
            foreach (string name in new[] { "outer_door", "inner_door01", "inner_door02", "inner_door_frame" })
            {
                var node = model.Find(name);
                if (node == null) continue;
                var renderers = node.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = false;
                var filters = node.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < filters.Length; i++) filters[i].sharedMesh = null;
                // The native exterior door shares the dome's tag, so clear it
                // rather than letting it compete with the dome for build tasks
                // and cutaway lookups.
                node.gameObject.tag = "Untagged";
            }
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

        private static void CreateDoorVisuals(Transform root, Transform chamber, int lane)
        {
            var outerSource = root.Find("outer_door");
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
                var source = root.Find(name);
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

            // Each lane gets its own native door frame; the full-width original
            // is hidden, so every lane has its own doorway.
            var frameSource = root.Find("inner_door_frame");
            if (frameSource != null)
            {
                var frame = Object.Instantiate(frameSource.gameObject);
                frame.name = "inner_door_frame";
                frame.transform.SetParent(chamber, false);
                var frameFilter = frame.GetComponent<MeshFilter>();
                float frameCenter = frameFilter != null && frameFilter.sharedMesh != null
                    ? frameFilter.sharedMesh.bounds.center.x : 0f;
                frame.transform.localPosition = new Vector3(
                    InnerLaneX[lane] - frameCenter * InnerDoorScale,
                    frameSource.localPosition.y, frameSource.localPosition.z);
                frame.transform.localRotation = Quaternion.identity;
                frame.transform.localScale = new Vector3(InnerDoorScale, 1, 1);
                EnableVisual(frame);
            }
        }

        private static void EnableVisual(GameObject door)
        {
            var renderers = door.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = true;
        }

        private static void CreateBulkhead(GameObject model)
        {
            var root = model.transform;
            var frame = root.Find("inner_door_frame");
            var body = root.Find("airlock_opaque");
            if (frame == null || body == null) return;
            var bodyRenderer = body.GetComponent<Renderer>();
            if (bodyRenderer == null) return;

            // The divider reuses the shell's own atlas so the ivory panels and
            // painted frame come from the same artwork as the airlock. Its layer
            // must be one of the module layers (11-13, 22) so the colony colour
            // is applied to it like the rest of the shell.
            var material = bodyRenderer.sharedMaterial;
            int layer = body.gameObject.layer;
            if (wallMesh == null) wallMesh = BuildWall();
            if (trimMesh == null) trimMesh = BuildTrim();

            var wall = new GameObject("Central pressure bulkhead");
            wall.transform.SetParent(root, false);
            wall.AddComponent<MeshFilter>().sharedMesh = wallMesh;
            wall.AddComponent<MeshRenderer>().sharedMaterial = material;
            wall.layer = layer;

            var trim = new GameObject("Bulkhead framing");
            trim.transform.SetParent(root, false);
            trim.AddComponent<MeshFilter>().sharedMesh = trimMesh;
            trim.AddComponent<MeshRenderer>().sharedMaterial = material;
            trim.layer = layer;
        }

        private static Mesh BuildWall()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            AppendBox(normals, verts, tris, uvs,
                new Vector3(0, (WallBottom + WallTop) * .5f, (WallFrontZ + WallBackZ) * .5f),
                new Vector3(WallHalfThickness * 2, WallTop - WallBottom, WallFrontZ - WallBackZ),
                PanelU, PanelV, PanelTile);
            return Finish("Twin airlock bulkhead", verts, tris, uvs, normals);
        }

        private static Mesh BuildTrim()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            float midZ = (WallFrontZ + WallBackZ) * .5f;
            float length = WallFrontZ - WallBackZ;
            float midY = (WallBottom + WallTop) * .5f;
            float height = WallTop - WallBottom;

            // Base skirt, capping rail and posts stand slightly proud of the
            // panel so the bulkhead reads as a framed structure, as native
            // corridor segments do.
            AppendBox(normals, verts, tris, uvs,
                new Vector3(0, WallBottom + .16f, midZ),
                new Vector3(.36f, .32f, length), TrimU, TrimV, TrimTile);
            AppendBox(normals, verts, tris, uvs,
                new Vector3(0, WallTop - .09f, midZ),
                new Vector3(.36f, .18f, length), TrimU, TrimV, TrimTile);
            float[] posts = { WallFrontZ - .09f, -.65f, -1.50f, WallBackZ + .09f };
            for (int i = 0; i < posts.Length; i++)
                AppendBox(normals, verts, tris, uvs,
                    new Vector3(0, midY, posts[i]),
                    new Vector3(.36f, height, .18f), TrimU, TrimV, TrimTile);
            return Finish("Twin airlock bulkhead framing", verts, tris, uvs, normals);
        }

        private static Mesh Finish(string name, List<Vector3> verts, List<int> tris,
            List<Vector2> uvs, List<Vector3> normals)
        {
            var mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.normals = normals.ToArray();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void AppendBox(List<Vector3> normals, List<Vector3> verts, List<int> tris,
            List<Vector2> uvs, Vector3 center, Vector3 size,
            Vector2 uRange, Vector2 vRange, float tile)
        {
            float hx = size.x * .5f, hy = size.y * .5f, hz = size.z * .5f;
            Vector3 p000 = center + new Vector3(-hx, -hy, -hz);
            Vector3 p100 = center + new Vector3(hx, -hy, -hz);
            Vector3 p110 = center + new Vector3(hx, hy, -hz);
            Vector3 p010 = center + new Vector3(-hx, hy, -hz);
            Vector3 p001 = center + new Vector3(-hx, -hy, hz);
            Vector3 p101 = center + new Vector3(hx, -hy, hz);
            Vector3 p111 = center + new Vector3(hx, hy, hz);
            Vector3 p011 = center + new Vector3(-hx, hy, hz);

            // Faces are given explicit outward normals: quad winding alone is
            // easy to get backwards and leaves the mesh lit from inside.
            AddQuad(normals, verts, tris, uvs, p000, p100, p110, p010,
                Vector3.back, 0, 1, uRange, vRange, tile);
            AddQuad(normals, verts, tris, uvs, p001, p011, p111, p101,
                Vector3.forward, 0, 1, uRange, vRange, tile);
            AddQuad(normals, verts, tris, uvs, p000, p010, p011, p001,
                Vector3.left, 2, 1, uRange, vRange, tile);
            AddQuad(normals, verts, tris, uvs, p100, p101, p111, p110,
                Vector3.right, 2, 1, uRange, vRange, tile);
            AddQuad(normals, verts, tris, uvs, p000, p001, p101, p100,
                Vector3.down, 0, 2, uRange, vRange, tile);
            AddQuad(normals, verts, tris, uvs, p010, p110, p111, p011,
                Vector3.up, 0, 2, uRange, vRange, tile);
        }

        private static void AddQuad(List<Vector3> normals, List<Vector3> verts, List<int> tris,
            List<Vector2> uvs, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            int uAxis, int vAxis, Vector2 uRange, Vector2 vRange, float tile)
        {
            int start = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            normals.Add(normal); normals.Add(normal); normals.Add(normal); normals.Add(normal);
            uvs.Add(PatchUv(a, uAxis, vAxis, uRange, vRange, tile));
            uvs.Add(PatchUv(b, uAxis, vAxis, uRange, vRange, tile));
            uvs.Add(PatchUv(c, uAxis, vAxis, uRange, vRange, tile));
            uvs.Add(PatchUv(d, uAxis, vAxis, uRange, vRange, tile));
            // Unity treats clockwise triangles as front facing, so wind the
            // quad away from the viewer for outward-facing normals.
            tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
            tris.Add(start); tris.Add(start + 3); tris.Add(start + 2);
        }

        private static Vector2 PatchUv(Vector3 point, int uAxis, int vAxis,
            Vector2 uRange, Vector2 vRange, float tile)
        {
            float u = Mathf.Repeat(point[uAxis] / tile, 1f);
            float v = Mathf.Repeat(point[vAxis] / tile, 1f);
            return new Vector2(Mathf.Lerp(uRange.x, uRange.y, u),
                Mathf.Lerp(vRange.x, vRange.y, v));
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
