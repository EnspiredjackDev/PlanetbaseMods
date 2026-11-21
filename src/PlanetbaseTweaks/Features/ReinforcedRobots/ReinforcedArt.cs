using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class ReinforcedArt
    {
        private static Material armour, chipMaterial;
        private static Mesh plateMesh, stripeMesh;
        private const string ArmourName = "Tweaks reinforced armour";

        internal static void Armour(Bot bot)
        {
            var body = (GameObject)AccessTools.Field(typeof(Character), "mBody").GetValue(bot);
            if (body == null)
                return;
            var skin = body.GetComponent<SkinnedMeshRenderer>();
            if (skin == null)
                return;
            Transform parent = null;
            foreach (var bone in skin.bones)
                if (bone.name == "torso")
                    parent = bone;
            if (parent == null || parent.Find(ArmourName) != null)
                return;

            // Preserve the animated torso attachment shared by all three bot rigs.
            var root = new GameObject(ArmourName);
            root.layer = body.layer;
            root.transform.SetParent(parent, false);
            Materials();
            Box(root.transform, "Left shoulder plate", new Vector3(-.24f, .12f, 0),
                new Vector3(.055f, .20f, .28f), false);
            Box(root.transform, "Right shoulder plate", new Vector3(.24f, .12f, 0),
                new Vector3(.055f, .20f, .28f), false);
            Box(root.transform, "Identification band", new Vector3(0, .12f, -.20f),
                new Vector3(.38f, .035f, .018f), true);
        }

        internal static void Chip(GameObject model)
        {
            // Retain the vanilla crate, teal frame and normal map. Stamp a small
            // shield beside its chip glyph on a private copy of the resource atlas.
            var renderer = model.GetComponentInChildren<Renderer>();
            if (renderer == null)
                return;
            if (chipMaterial == null)
            {
                var source = renderer.sharedMaterial;
                var atlas = ReadTexture(source.mainTexture);
                var shield = ResourceUtil.loadIconColor("Modules/icon_control_center",
                    new Color32(96, 172, 178, 255));
                // Semiconductor tile in the installed game's 1024x512 resources_df.
                int left = Mathf.RoundToInt(atlas.width * 538f / 1024f);
                int bottom = Mathf.RoundToInt(atlas.height * 16f / 512f);
                int width = Mathf.RoundToInt(atlas.width * 26f / 1024f);
                int height = Mathf.RoundToInt(atlas.height * 30f / 512f);
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        Color ink = shield.GetPixelBilinear((x + .5f) / width, (y + .5f) / height);
                        atlas.SetPixel(left + x, bottom + y,
                            Color.Lerp(atlas.GetPixel(left + x, bottom + y), ink, ink.a));
                    }
                atlas.Apply(false, true);
                Object.Destroy(shield);
                chipMaterial = new Material(source) { name = "Reinforced semiconductor crate", mainTexture = atlas };
            }
            renderer.sharedMaterial = chipMaterial;
        }

        private static void Materials()
        {
            if (armour != null)
                return;
            // Borrow native painted-metal and safety-yellow surfaces with their
            // matching normal map, rather than stretching a corridor onto a cube.
            var console = ComponentTypeList.find<SecurityConsole>().createModel();
            armour = console.GetComponentInChildren<Renderer>().sharedMaterial;
            Object.Destroy(console);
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
                copy.name = "Reinforced " + source.name;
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

        private static void Box(Transform parent, string name, Vector3 position, Vector3 scale, bool yellow)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.layer = parent.gameObject.layer;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = armour;
            var filter = part.GetComponent<MeshFilter>();
            var mesh = yellow ? stripeMesh : plateMesh;
            if (mesh == null)
            {
                mesh = Object.Instantiate(filter.sharedMesh);
                var uv = mesh.uv;
                // UVs select the console's yellow trim or its ivory painted panel.
                var region = yellow ? new Rect(180f / 1024f, 678f / 1024f, 140f / 1024f, 32f / 1024f)
                    : new Rect(250f / 1024f, 820f / 1024f, 100f / 1024f, 90f / 1024f);
                for (int i = 0; i < uv.Length; i++)
                    uv[i] = new Vector2(region.x + uv[i].x * region.width, region.y + uv[i].y * region.height);
                mesh.uv = uv;
                if (yellow) stripeMesh = mesh;
                else plateMesh = mesh;
            }
            filter.sharedMesh = mesh;
            Object.Destroy(part.GetComponent<Collider>());
        }
    }
}
