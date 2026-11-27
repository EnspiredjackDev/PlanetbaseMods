using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetbaseTweaks
{
    internal static class TwinAirlockArt
    {
        private static readonly Dictionary<string, Mesh> Shells = new Dictionary<string, Mesh>();
        private static Mesh wallMesh;
        private static Material wallMaterial;
        internal static GameObject Create()
        {
            var root = new GameObject("Twin airlock model");
            var chambers = new GameObject[2];
            for (int i = 0; i < 2; i++)
            {
                var chamber = ModuleTypeList.find<ModuleTypeAirlock>().createModel(0);
                chamber.name = "Chamber" + i;
                chamber.transform.SetParent(root.transform, false);
                chamber.transform.localScale = new Vector3(.5f, 1, 1);
                chamber.transform.localPosition = new Vector3(i == 0 ? -2.05f : 2.05f, 0, 0);
                chamber.GetComponent<Animation>().playAutomatically = false;
                chamber.GetComponent<Animation>().Stop();
                chambers[i] = chamber;
            }
            // Keep one native-tagged roof/floor/base so cutaway, selection and
            // construction tint apply to both halves together.
            foreach (string name in new[] { "airlock_base", "airlock_floor", "airlock_opaque", "airlock_translucent" })
            {
                var first = chambers[0].transform.Find(name);
                var combined = Object.Instantiate(first.gameObject);
                combined.name = name;
                combined.transform.SetParent(root.transform, false);
                combined.transform.localPosition = Vector3.zero;
                combined.transform.localRotation = Quaternion.identity;
                combined.transform.localScale = Vector3.one;
                if (name == "airlock_opaque") combined.tag = "DomeOpaque";
                if (name == "airlock_translucent") combined.tag = "DomeTranslucent";
                Mesh mesh;
                if (!Shells.TryGetValue(name, out mesh) || mesh == null)
                {
                    var parts = new CombineInstance[2];
                    for (int i = 0; i < 2; i++)
                    {
                        var source = chambers[i].transform.Find(name);
                        parts[i].mesh = source.GetComponent<MeshFilter>().sharedMesh;
                        parts[i].transform = root.transform.worldToLocalMatrix * source.localToWorldMatrix;
                    }
                    mesh = new Mesh();
                    mesh.name = "Twin " + name;
                    mesh.CombineMeshes(parts, true, true);
                    Shells[name] = mesh;
                }
                combined.GetComponent<MeshFilter>().sharedMesh = mesh;
                var cache = combined.GetComponent<MeshComponent>();
                if (cache != null) cache.setMesh(mesh, false);
                for (int i = 0; i < 2; i++)
                {
                    var source = chambers[i].transform.Find(name);
                    // Destroy is deferred; prevent native model setup from
                    // caching a soon-to-be-destroyed roof instead of the merge.
                    source.tag = "Untagged";
                    source.gameObject.SetActive(false);
                    Object.Destroy(source.gameObject);
                }
            }
            // Shared navigation endpoints stay centred on the colony connection.
            foreach (string name in new[] { "entry_point", "change_point", "decompression_point", "exit_point" })
            {
                var point = new GameObject(name).transform;
                point.SetParent(root.transform, false);
                point.localPosition = chambers[0].transform.Find(name).localPosition;
            }
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Central pressure bulkhead";
            wall.transform.SetParent(root.transform, false);
            wall.transform.localPosition = new Vector3(0, 1.55f, -.2f);
            wall.transform.localScale = new Vector3(.18f, 2.7f, 6.3f);
            Object.Destroy(wall.GetComponent<Collider>());
            if (wallMaterial == null)
            {
                var console = ComponentTypeList.find<SecurityConsole>().createModel();
                wallMaterial = new Material(console.GetComponentInChildren<Renderer>().sharedMaterial);
                wallMaterial.name = "Twin airlock native ivory bulkhead";
                Object.Destroy(console);
                wallMesh = Object.Instantiate(wall.GetComponent<MeshFilter>().sharedMesh);
                var uv = wallMesh.uv;
                for (int i = 0; i < uv.Length; i++)
                    uv[i] = new Vector2((250 + uv[i].x * 100) / 1024, (820 + uv[i].y * 90) / 1024);
                wallMesh.uv = uv;
            }
            wall.GetComponent<MeshFilter>().sharedMesh = wallMesh;
            wall.GetComponent<Renderer>().sharedMaterial = wallMaterial;
            // Like the native inner door frames, this stays separate from dome
            // clipping and the corridor's automatic decorative-prop removal.
            wall.tag = "Untagged";
            wall.layer = 11;
            return root;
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
