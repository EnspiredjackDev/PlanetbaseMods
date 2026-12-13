using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class TradingArt
    {
        private const string MarkName = "Tweaks trading identification";
        private static readonly Material[] crateMaterials = new Material[2];
        private static readonly Dictionary<Material, Material> trimMaterials = new Dictionary<Material, Material>();
        private static Texture consoleDiffuse, consoleNormal;
        private static Mesh ivoryMesh, yellowMesh;
        private static Texture2D next;

        internal static Texture2D Next()
        {
            if (next != null) return next;
            next = ReadTexture(ResourceList.StaticIcons.Back);
            var pixels = next.GetPixels32();
            for (int y = 0; y < next.height; y++)
                System.Array.Reverse(pixels, y * next.width, next.width);
            next.SetPixels32(pixels);
            next.Apply();
            return next;
        }

        internal static Texture2D NativeIcon(string path, Color colour, bool trade)
        {
            var original = ResourceUtil.loadIconColor(path, colour);
            var icon = Icon(original, colour, trade);
            Object.Destroy(original);
            return icon;
        }

        internal static Texture2D Icon(Texture2D original, Color colour, bool trade)
        {
            // Keep the native symbol and colour pass, with a small transparent
            // rocket/trade modifier. Sample the silhouette at 4x for smooth edges.
            const int size = 64;
            var pixels = new Color[size * size];
            for (int y = 0; y < 54; y++)
                for (int x = 0; x < 54; x++)
                    pixels[(y + 8) * size + x] =
                        original.GetPixelBilinear((x + .5f) / 54, (y + .5f) / 54);
            for (int y = 2; y < 30; y++)
                for (int x = 40; x < size; x++)
                    pixels[y * size + x] = Color.clear;
            var badge = Badge(colour, trade);
            for (int y = 0; y < 28; y++)
                for (int x = 0; x < 24; x++)
                    pixels[(y + 2) * size + x + 40] =
                        badge.GetPixelBilinear((x + .5f) / 24, (y + .5f) / 28);
            Object.Destroy(badge);
            var icon = new Texture2D(size, size, TextureFormat.RGBA32, false);
            icon.name = "Trading " + original.name;
            icon.filterMode = FilterMode.Trilinear;
            icon.wrapMode = TextureWrapMode.Clamp;
            icon.SetPixels(pixels);
            icon.Apply(false, true);
            return icon;
        }

        private static Texture2D Badge(Color colour, bool trade)
        {
            const int size = 64, samples = 4;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int coverage = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                        {
                            float px = (x + (sx + .5f) / samples) / size;
                            float py = (y + (sy + .5f) / samples) / size;
                            if (trade ? Arrow(px, py) || Arrow(1 - px, 1 - py) : Rocket(px, py))
                                coverage++;
                        }
                    float shade = Mathf.Lerp(.8f, 1f, y / 63f);
                    pixels[y * size + x] = new Color(shade, shade, shade,
                        coverage / (float)(samples * samples));
                }
            var mask = new Texture2D(size, size, TextureFormat.RGBA32, false);
            mask.SetPixels(pixels);
            mask.Apply();
            var badge = Util.applyColor(mask, (Color32)colour);
            Object.Destroy(mask);
            return badge;
        }

        private static bool Rocket(float x, float y)
        {
            float distance = Mathf.Abs(x - .5f);
            bool body = y >= .28f && y <= .78f && distance <= .13f;
            bool nose = y > .78f && y < .97f && distance <= (.97f - y) * .685f;
            bool fins = y >= .21f && y < .48f && distance > .13f
                && distance < .13f + (.48f - y) * .7f;
            bool flame = y > .035f && y < .22f && distance < (y - .035f) * .55f;
            bool window = (x - .5f) * (x - .5f) + (y - .66f) * (y - .66f) < .0036f;
            return (body && !window) || nose || fins || flame;
        }

        private static bool Arrow(float x, float y)
        {
            return (x > .1f && x < .72f && y > .63f && y < .74f)
                || (x >= .62f && x < .93f && Mathf.Abs(y - .685f) < (.93f - x) * .65f);
        }

        internal static void Crate(GameObject model, bool fuel, Color colour)
        {
            if (model == null)
                return;
            int index = fuel ? 1 : 0;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (source == null || source.mainTexture == null
                        || source.mainTexture.name != "resources_df")
                        continue;
                    if (crateMaterials[index] == null)
                    {
                        var atlas = ReadTexture(source.mainTexture);
                        var badge = Badge(colour, false);
                        // Spares and Bioplastic tiles in the inspected 1.4.2
                        // resources_df atlas (1024x512). Keep native glyphs intact.
                        int left = Mathf.RoundToInt(atlas.width * (fuel ? 300f : 112f) / 1024f);
                        int bottom = Mathf.RoundToInt(atlas.height * (fuel ? 350f : 386f) / 512f);
                        int width = Mathf.Max(1, Mathf.RoundToInt(atlas.width * 20f / 1024f));
                        int height = Mathf.Max(1, Mathf.RoundToInt(atlas.height * 28f / 512f));
                        for (int y = 0; y < height; y++)
                            for (int x = 0; x < width; x++)
                            {
                                var ink = badge.GetPixelBilinear((x + .5f) / width, (y + .5f) / height);
                                atlas.SetPixel(left + x, bottom + y,
                                    Color.Lerp(atlas.GetPixel(left + x, bottom + y), ink, ink.a));
                            }
                        atlas.Apply(false, true);
                        Object.Destroy(badge);
                        // Painted identification does not alter surface relief.
                        // The cloned native material retains its matching normal atlas.
                        crateMaterials[index] = new Material(source);
                        crateMaterials[index].name = fuel ? "Solid rocket fuel crate" : "Rocket parts crate";
                        crateMaterials[index].mainTexture = atlas;
                    }
                    materials[i] = crateMaterials[index];
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        internal static void Machine(GameObject model, bool fuel)
        {
            if (model == null || HasMark(model))
                return;
            var surface = LargestSurface(model);
            if (surface == null)
                return;
            // Attach to the native mesh, retaining its transforms/animation. A
            // narrow tag leaves the machine's silhouette and role colour intact.
            var bounds = surface.sharedMesh.bounds;
            var root = MarkerRoot(model, surface.gameObject.layer);
            root.transform.SetParent(surface.transform, false);
            root.transform.localPosition = new Vector3(bounds.center.x,
                bounds.min.y + bounds.size.y * .6f, bounds.max.z + .012f);
            var material = Trim(surface.GetComponent<Renderer>().sharedMaterial);
            Box(root.transform, "Ivory identification", Vector3.zero,
                new Vector3(.24f, .075f, .018f), material, false);
            Box(root.transform, "Safety stripe", new Vector3(fuel ? -.07f : .07f, 0, .012f),
                new Vector3(.035f, .075f, .012f), material, true);
        }

        internal static void Port(GameObject model)
        {
            if (model == null || HasMark(model))
                return;
            var surface = LargestSurface(model);
            if (surface == null)
                return;
            var bounds = surface.sharedMesh.bounds;
            var root = MarkerRoot(model, surface.gameObject.layer);
            root.transform.SetParent(surface.transform, false);
            var material = Trim(surface.GetComponent<Renderer>().sharedMaterial);
            // Two low, opposite direction chevrons on the native pad. The
            // exterior shader is retained while diffuse/normal swatches are paired.
            for (int side = -1; side <= 1; side += 2)
            {
                var centre = new Vector3(bounds.center.x + side * bounds.extents.x * .62f,
                    bounds.max.y + .025f, bounds.center.z);
                for (int arm = -1; arm <= 1; arm += 2)
                {
                    var piece = Box(root.transform, "Trade direction", centre + new Vector3(0, 0, arm * .13f),
                        new Vector3(.5f, .025f, .09f), material, side > 0);
                    piece.transform.localRotation = Quaternion.Euler(0, side * arm * 32f, 0);
                }
            }
        }

        private static GameObject MarkerRoot(GameObject model, int layer)
        {
            var root = new GameObject(MarkName);
            root.layer = layer;
            root.transform.SetParent(model.transform, false);
            return root;
        }

        private static bool HasMark(GameObject model)
        {
            foreach (var child in model.GetComponentsInChildren<Transform>(true))
                if (child.name == MarkName) return true;
            return false;
        }

        private static MeshFilter LargestSurface(GameObject model)
        {
            MeshFilter largest = null;
            float area = 0;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<Renderer>();
                if (filter.sharedMesh == null || renderer == null || renderer.sharedMaterial == null)
                    continue;
                var size = filter.sharedMesh.bounds.size;
                float candidate = size.x * size.z;
                if (candidate > area)
                {
                    largest = filter;
                    area = candidate;
                }
            }
            return largest;
        }

        private static Material Trim(Material source)
        {
            Material material;
            if (trimMaterials.TryGetValue(source, out material) && material != null)
                return material;
            if (consoleDiffuse == null)
            {
                var console = ComponentTypeList.find<SecurityConsole>().createModel();
                var native = console.GetComponentInChildren<Renderer>().sharedMaterial;
                consoleDiffuse = native.mainTexture;
                consoleNormal = native.GetTexture("_BumpMap");
                Object.Destroy(console);
            }
            material = new Material(source);
            material.name = "Trading identification trim";
            material.mainTexture = consoleDiffuse;
            material.mainTextureScale = Vector2.one;
            material.mainTextureOffset = Vector2.zero;
            if (material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", consoleNormal);
                material.SetTextureScale("_BumpMap", Vector2.one);
                material.SetTextureOffset("_BumpMap", Vector2.zero);
            }
            trimMaterials[source] = material;
            return material;
        }

        private static GameObject Box(Transform parent, string name, Vector3 position,
            Vector3 scale, Material material, bool yellow)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.layer = parent.gameObject.layer;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            part.GetComponent<Renderer>().sharedMaterial = material;
            var filter = part.GetComponent<MeshFilter>();
            var mesh = yellow ? yellowMesh : ivoryMesh;
            if (mesh == null)
            {
                mesh = Object.Instantiate(filter.sharedMesh);
                mesh.name = yellow ? "Trading yellow trim" : "Trading ivory trim";
                var uv = mesh.uv;
                // Same inspected native console swatches as the approved robot
                // trim; both textures use these exact coordinates.
                var region = yellow ? new Rect(180f / 1024f, 678f / 1024f, 140f / 1024f, 32f / 1024f)
                    : new Rect(250f / 1024f, 820f / 1024f, 100f / 1024f, 90f / 1024f);
                for (int i = 0; i < uv.Length; i++)
                    uv[i] = new Vector2(region.x + uv[i].x * region.width, region.y + uv[i].y * region.height);
                mesh.uv = uv;
                if (yellow) yellowMesh = mesh;
                else ivoryMesh = mesh;
            }
            filter.sharedMesh = mesh;
            return part;
        }

        private static Texture2D ReadTexture(Texture source)
        {
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                copy.name = "Trading " + source.name;
                copy.wrapMode = source.wrapMode;
                copy.filterMode = source.filterMode;
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                copy.Apply();
                return copy;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
