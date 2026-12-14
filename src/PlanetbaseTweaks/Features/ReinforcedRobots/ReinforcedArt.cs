using System.Collections.Generic;
using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class ReinforcedArt
    {
        private static Material armour, chipMaterial;
        private static Mesh armourMesh;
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
            if (armourMesh == null)
                armourMesh = new ShoulderGuards().Build();
            root.AddComponent<MeshFilter>().sharedMesh = armourMesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = armour;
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

        private sealed class ShoulderGuards
        {
            private static readonly Rect Ivory = new Rect(250, 820, 100, 90);
            private static readonly Rect Dark = new Rect(586, 302, 50, 38);
            private static readonly Rect Yellow = new Rect(188, 678, 134, 32);
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int> triangles = new List<int>();

            internal Mesh Build()
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * .212f;
                    Section(x, -.32f, .36f, -.215f, .49f, Ivory);
                    Section(x, -.215f, .49f, -.06f, .49f, Ivory);
                    Section(x, -.06f, .49f, -.025f, .49f, Dark);
                    Section(x, -.025f, .49f, .065f, .49f, Yellow);
                    Section(x, .065f, .49f, .10f, .49f, Dark);
                    Section(x, .10f, .49f, .18f, .49f, Ivory);
                    Section(x, .18f, .49f, .265f, .365f, Ivory);
                    Cap(x, -.32f, .36f, -1);
                    Cap(x, .265f, .365f, 1);
                }
                var mesh = new Mesh { name = "Reinforced shoulder guards" };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                return mesh;
            }

            // Sweep a chamfered cross-section along the torso, above the arm pivots.
            private static Vector3[] Profile(float x, float z, float top)
            {
                return new[] {
                    new Vector3(x - .088f, .235f, z), new Vector3(x - .088f, top - .035f, z),
                    new Vector3(x - .053f, top, z), new Vector3(x + .053f, top, z),
                    new Vector3(x + .088f, top - .035f, z), new Vector3(x + .088f, .235f, z)
                };
            }

            private void Section(float x, float z0, float h0, float z1, float h1, Rect paint)
            {
                var a = Profile(x, z0, h0);
                var b = Profile(x, z1, h1);
                for (int i = 0; i < a.Length; i++)
                {
                    int j = (i + 1) % a.Length;
                    Quad(a[i], b[i], b[j], a[j], j == 0 ? Dark : paint);
                }
            }

            private void Cap(float x, float z, float top, int direction)
            {
                var p = Profile(x, z, top);
                if (direction > 0)
                    System.Array.Reverse(p);
                Quad(p[0], p[1], p[4], p[5], Dark);
                Quad(p[1], p[2], p[3], p[4], Ivory);
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect paint)
            {
                int n = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                uv.Add(new Vector2(paint.xMin, paint.yMin) / 1024f);
                uv.Add(new Vector2(paint.xMax, paint.yMin) / 1024f);
                uv.Add(new Vector2(paint.xMax, paint.yMax) / 1024f);
                uv.Add(new Vector2(paint.xMin, paint.yMax) / 1024f);
                triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
        }
    }
}
