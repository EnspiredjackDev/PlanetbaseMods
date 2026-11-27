using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class NuclearArt
    {
        private const string Mark = "Nuclear identification";
        private static readonly Dictionary<Material, Material> Green = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Material> Signs = new Dictionary<Material, Material>();
        private static Texture2D signTexture;
        private static Material trim;
        private static Mesh trimCube, trimCylinder, containment;

        private static bool Trefoil(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            if (r < .14f) return true;
            float angle = Mathf.Repeat(Mathf.Atan2(y, x) * Mathf.Rad2Deg + 30, 120);
            return r > .23f && r < .84f && angle < 60;
        }

        internal static Texture2D Symbol(Color colour)
        {
            const int size = 64, samples = 4;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int covered = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                            if (Trefoil((x + (sx + .5f) / samples - 32) / 30,
                                (y + (sy + .5f) / samples - 32) / 30)) covered++;
                    float shade = Mathf.Lerp(.8f, 1, y / 63f);
                    pixels[y * size + x] = new Color(shade, shade, shade, covered / 16f);
                }
            var mask = new Texture2D(size, size, TextureFormat.RGBA32, false);
            mask.SetPixels(pixels);
            mask.Apply();
            var icon = Util.applyColor(mask, (Color32)colour);
            Object.Destroy(mask);
            icon.name = "Nuclear radiation symbol";
            icon.wrapMode = TextureWrapMode.Clamp;
            return icon;
        }

        internal static Texture2D Icon(Texture2D original, Color colour)
        {
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 54; y++)
                for (int x = 0; x < 54; x++)
                    pixels[(y + 8) * 64 + x] = original.GetPixelBilinear((x + .5f) / 54, (y + .5f) / 54);
            var symbol = Symbol(colour);
            for (int y = 0; y < 27; y++)
                for (int x = 0; x < 27; x++)
                    pixels[y * 64 + x + 37] = symbol.GetPixelBilinear((x + .5f) / 27, (y + .5f) / 27);
            Object.Destroy(symbol);
            var icon = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            icon.SetPixels(pixels);
            icon.Apply();
            icon.wrapMode = TextureWrapMode.Clamp;
            icon.name = "Nuclear " + original.name;
            return icon;
        }

        private static MeshFilter Surface(GameObject model)
        {
            MeshFilter best = null;
            float area = 0;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<Renderer>();
                if (filter.sharedMesh == null || renderer == null || renderer.sharedMaterial == null) continue;
                if (filter.CompareTag("DomeFloor")) continue;
                var size = filter.sharedMesh.bounds.size;
                float value = size.x * size.z;
                if (value > area) { best = filter; area = value; }
            }
            return best;
        }

        private static bool Marked(GameObject model)
        {
            foreach (var child in model.GetComponentsInChildren<Transform>(true))
                if (child.name == Mark) return true;
            return false;
        }

        private static void Tint(GameObject model)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (source == null || !source.HasProperty("_Color")) continue;
                    Material result;
                    if (!Green.TryGetValue(source, out result) || result == null)
                    {
                        result = new Material(source);
                        result.name = "Uranium painted native material";
                        // Construction's selection/power tint overwrites _Color.
                        // Paint a private diffuse copy, retaining its matching normal.
                        if (source.mainTexture != null)
                        {
                            var texture = ReadTexture(source.mainTexture);
                            var pixels = texture.GetPixels();
                            for (int p = 0; p < pixels.Length; p++)
                            {
                                Color c = pixels[p];
                                float grey = c.grayscale;
                                pixels[p] = new Color(grey * .72f, grey * .96f, grey * .55f, c.a);
                            }
                            texture.SetPixels(pixels);
                            texture.Apply(true, true);
                            result.mainTexture = texture;
                        }
                        Green[source] = result;
                    }
                    materials[i] = result;
                }
                renderer.sharedMaterials = materials;
            }
        }

        private static Material Sign(Material source)
        {
            Material result;
            if (Signs.TryGetValue(source, out result) && result != null) return result;
            if (signTexture == null)
            {
                signTexture = new Texture2D(128, 128, TextureFormat.RGBA32, true);
                var pixels = new Color[128 * 128];
                for (int y = 0; y < 128; y++)
                    for (int x = 0; x < 128; x++)
                    {
                        int count = 0;
                        for (int sy = 0; sy < 4; sy++)
                            for (int sx = 0; sx < 4; sx++)
                                if (Trefoil((x + (sx + .5f) / 4 - 64) / 64,
                                    (y + (sy + .5f) / 4 - 64) / 64)) count++;
                        pixels[y * 128 + x] = Color.Lerp(new Color(.77f, .69f, .31f),
                            new Color(.12f, .14f, .12f), count / 16f);
                    }
                signTexture.SetPixels(pixels);
                signTexture.Apply();
                signTexture.wrapMode = TextureWrapMode.Clamp;
            }
            result = new Material(source);
            result.name = "Nuclear safety sign";
            result.mainTexture = signTexture;
            result.mainTextureOffset = Vector2.zero;
            result.mainTextureScale = Vector2.one;
            if (result.HasProperty("_Color")) result.color = Color.white;
            if (result.HasProperty("_BumpMap")) result.SetTexture("_BumpMap", null);
            if (result.HasProperty("_Glossiness")) result.SetFloat("_Glossiness", .15f);
            Signs[source] = result;
            return result;
        }

        private static GameObject Primitive(Transform parent, PrimitiveType type, string name,
            Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.layer = parent.gameObject.layer;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }

        private static void Plaque(MeshFilter surface, float width)
        {
            var bounds = surface.sharedMesh.bounds;
            Primitive(surface.transform, PrimitiveType.Cube, Mark,
                new Vector3(bounds.center.x, bounds.max.y + .015f, bounds.center.z),
                new Vector3(width, .025f, width), Sign(surface.GetComponent<Renderer>().sharedMaterial));
        }

        internal static void Mine(GameObject model)
        {
            if (model == null || Marked(model)) return;
            Tint(model);
            var surface = Surface(model);
            if (surface != null) Plaque(surface, Mathf.Min(2.1f, surface.sharedMesh.bounds.size.x * .3f));
        }

        internal static void Processor(GameObject model)
        {
            if (model == null || Marked(model)) return;
            var surface = Surface(model);
            if (surface == null) return;
            Bounds bounds = new Bounds();
            bool started = false;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    var point = model.transform.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                    if (!started) { bounds = new Bounds(point, Vector3.zero); started = true; }
                    else bounds.Encapsulate(point);
                }
            }
            if (!started) return;
            var material = Sign(surface.GetComponent<Renderer>().sharedMaterial);
            Primitive(model.transform, PrimitiveType.Cube, Mark,
                new Vector3(bounds.center.x, bounds.max.y + .015f, bounds.center.z),
                new Vector3(.4f, .025f, .4f), material);
            // A second small plate remains readable with the roof hidden at low
            // camera angles; do not recolour the native machine's role palette.
            Primitive(model.transform, PrimitiveType.Cube, "Fuel fabrication safety plate",
                new Vector3(bounds.center.x, bounds.center.y, bounds.max.z + .015f),
                new Vector3(.32f, .32f, .025f), material);
        }

        internal static void Crate(GameObject model, bool uranium)
        {
            if (model == null || Marked(model)) return;
            if (uranium) Tint(model);
            var surface = Surface(model);
            if (surface != null) Plaque(surface, Mathf.Min(.24f, surface.sharedMesh.bounds.size.x * .5f));
        }

        private static GameObject TrimPart(Transform parent, PrimitiveType type, Vector3 position, Vector3 size)
        {
            EnsureTrim();
            var part = Primitive(parent, type, "Reactor heat exchanger", position, size, trim);
            var filter = part.GetComponent<MeshFilter>();
            var mesh = type == PrimitiveType.Cube ? trimCube : trimCylinder;
            if (mesh == null)
            {
                mesh = Object.Instantiate(filter.sharedMesh);
                var uv = mesh.uv;
                // The approved native console ivory swatch, diffuse and normal together.
                for (int i = 0; i < uv.Length; i++)
                    uv[i] = new Vector2((250 + uv[i].x * 100) / 1024, (820 + uv[i].y * 90) / 1024);
                mesh.uv = uv;
                if (type == PrimitiveType.Cube) trimCube = mesh; else trimCylinder = mesh;
            }
            filter.sharedMesh = mesh;
            return part;
        }

        private static void EnsureTrim()
        {
            if (trim == null)
            {
                var console = ComponentTypeList.find<SecurityConsole>().createModel();
                var source = console.GetComponentInChildren<Renderer>().sharedMaterial;
                trim = new Material(source);
                trim.name = "Nuclear native ivory casing";
                Object.Destroy(console);
            }
        }

        internal static void Reactor(GameObject model)
        {
            if (model == null || Marked(model)) return;
            var opaque = model.GetComponentInChildren<Renderer>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.CompareTag("Tank"))
                {
                    // Construction.onBuilt re-enables children. Detach the liquid
                    // insert before destroying it so it cannot become an outline.
                    filter.gameObject.SetActive(false);
                    filter.transform.SetParent(null, false);
                    Object.Destroy(filter.gameObject);
                    continue;
                }
                if (filter.CompareTag("DomeStatic"))
                {
                    opaque = filter.GetComponent<Renderer>();
                    // Retain native footings/supports, shortened below the vessel.
                    filter.transform.localScale = new Vector3(1, .4f, 1);
                }
                if (filter.CompareTag("DomeStaticTranslucent"))
                {
                    // Native tank cap becomes an opaque containment vessel.
                    // Clone geometry/UVs and keep the matching ivory atlas pair.
                    EnsureTrim();
                    if (containment == null)
                    {
                        containment = Object.Instantiate(filter.sharedMesh);
                        containment.name = "Nuclear containment vessel";
                        var vertices = containment.vertices;
                        for (int i = 0; i < vertices.Length; i++) vertices[i].y -= 5.3f;
                        containment.vertices = vertices;
                        var uv = containment.uv;
                        for (int i = 0; i < uv.Length; i++)
                            uv[i] = new Vector2((250 + uv[i].x * 100) / 1024, (820 + uv[i].y * 90) / 1024);
                        containment.uv = uv;
                        containment.RecalculateBounds();
                    }
                    filter.sharedMesh = containment;
                    // Native prefabs cache a second mesh for selection smoothing.
                    // Update the clone's cache too, or selecting the reactor
                    // resurrects the old water-tower silhouette above the vessel.
                    var cachedMesh = filter.GetComponent<MeshComponent>();
                    if (cachedMesh != null) cachedMesh.setMesh(containment, false);
                    filter.GetComponent<Renderer>().sharedMaterial = trim;
                    filter.tag = "DomeStatic";
                }
            }
            if (opaque == null) return;
            Primitive(model.transform, PrimitiveType.Cube, Mark, new Vector3(0, 8.26f, 0),
                new Vector3(1.8f, .035f, 1.8f), Sign(opaque.sharedMaterial));
            // Paired heat exchangers stay inside the native footprint.
            for (int side = -1; side <= 1; side += 2)
            {
                var position = new Vector3(side * 3.4f, 1.7f, 0);
                TrimPart(model.transform, PrimitiveType.Cylinder, position, new Vector3(1, 1.55f, 1));
                TrimPart(model.transform, PrimitiveType.Cube, position + new Vector3(-side * .6f, .7f, 0),
                    new Vector3(1.3f, .24f, .24f));
            }
        }

        private static Texture2D ReadTexture(Texture source)
        {
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, true);
                copy.wrapMode = source.wrapMode;
                copy.filterMode = source.filterMode;
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                copy.Apply();
                return copy;
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); }
        }

        internal static GameObject Hatch()
        {
            var model = new GameObject("Reactor fuel hatch template");
            var group = GameObject.Find(ComponentType.GroupName);
            if (group != null) model.transform.SetParent(group.transform, false);
            var casing = TrimPart(model.transform, PrimitiveType.Cube, new Vector3(0, .3f, 0),
                new Vector3(.7f, .6f, .6f));
            Plaque(casing.GetComponent<MeshFilter>(), .5f);
            var point = new GameObject("ResourcePoint");
            point.transform.SetParent(model.transform, false);
            point.transform.localPosition = new Vector3(0, 0, .8f);
            point.tag = "ResourcePoint";
            model.SetActive(false);
            return model;
        }
    }
}
