using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal sealed class DatacenterArt
    {
        private const int Dark = 0, Panel = 1, Steel = 2, Trim = 3, Light = 4, Amber = 5;
        private static Material material;
        private static Mesh mesh;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> indices = new List<int>();

        internal static Texture2D CreateIcon(bool datacenter)
        {
            return ItemIcons.Servers(datacenter);
        }

        internal static GameObject CreateRackTemplate()
        {
            var group = GameObject.Find(ComponentType.GroupName) ?? new GameObject(ComponentType.GroupName);
            var rack = new GameObject("Server Rack Template");
            rack.transform.SetParent(group.transform, false);
            rack.SetActive(false);

            if (material == null) material = MakeMaterial();
            if (mesh == null) mesh = new DatacenterArt().Build();
            rack.AddComponent<MeshFilter>().sharedMesh = mesh;
            rack.AddComponent<MeshRenderer>().sharedMaterial = material;
            return rack;
        }

        private static Material MakeMaterial()
        {
            var colors = new[] {
                new Color32(26, 37, 48, 255), new Color32(60, 79, 94, 255),
                new Color32(112, 139, 156, 255), new Color32(202, 211, 208, 255),
                new Color32(83, 225, 195, 255), new Color32(248, 179, 57, 255)
            };
            var texture = new Texture2D(8, 1, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            for (int i = 0; i < colors.Length; i++) texture.SetPixel(i, 0, colors[i]);
            texture.Apply(false, true);
            var result = new Material(ResourceList.getInstance().Materials.CorridorOpaque);
            result.mainTexture = texture;
            result.mainTextureScale = Vector2.one;
            result.mainTextureOffset = Vector2.zero;
            if (result.HasProperty("_BumpMap")) result.SetTexture("_BumpMap", null);
            return result;
        }

        private Mesh Build()
        {
            Box(Dark, 0, .91f, .03f, 1.08f, 1.76f, .88f);
            Box(Steel, 0, .14f, .03f, 1.18f, .10f, .94f);
            Box(Steel, 0, 1.74f, .03f, 1.18f, .12f, .94f);
            foreach (int side in new[] { -1, 1 })
            {
                Box(Trim, side*.54f, .935f, .435f, .10f, 1.49f, .13f);
                Box(Steel, side*.54f, .935f, -.37f, .10f, 1.49f, .14f);
                Box(Steel, side*.55f, .935f, .035f, .04f, 1.39f, .61f);
                Box(Amber, side*.572f, 1.46f, .035f, .006f, .055f, .61f);
                for (int i = 0; i < 4; i++)
                    Box(Dark, side*.572f, .39f+i*.07f, .035f, .006f, .036f, .43f);
                Fan(side*.265f);
            }
            Box(Trim, 0, 1.82f, .415f, 1.10f, .04f, .10f);
            Box(Light, 0, 1.744f, .505f, .34f, .042f, .014f);
            for (int i = 0; i < 5; i++)
            {
                float y = .34f + i*.295f;
                Box(Panel, 0, y, .49f, .92f, .25f, .05f);
                Box(Light, -.365f, y, .524f, .095f, .052f, .018f);
                Box(i == 2 ? Amber : Steel, -.26f, y, .524f, .04f, .052f, .018f);
                Box(Steel, .39f, y, .524f, .055f, .16f, .018f);
                for (int j = -1; j <= 1; j++)
                {
                    Box(Dark, .065f, y+j*.052f, .518f, .48f, .028f, .01f);
                    Box(Panel, 0, y+j*.075f, -.42f, .82f, .04f, .02f);
                }
            }
            var result = new Mesh { name = "Server Rack" };
            result.SetVertices(vertices);
            result.SetUVs(0, uv);
            result.SetTriangles(indices, 0);
            result.RecalculateNormals();
            result.RecalculateTangents();
            return result;
        }

        private void Fan(float x)
        {
            var center = new Vector3(x, 1.806f, -.035f);
            for (int i = 0; i < 24; i++)
            {
                var a = Quaternion.AngleAxis(15*i, Vector3.up) * Vector3.right;
                var b = Quaternion.AngleAxis(15*(i+1), Vector3.up) * Vector3.right;
                Face(Trim, center+a*.235f, center+b*.235f, center+b*.207f, center+a*.207f);
                Face(Dark, center+a*.207f, center+b*.207f, center+b*.048f, center+a*.048f);
            }
            for (int i = -3; i <= 3; i++)
            {
                float z = i*.055f;
                Box(Panel, x, 1.818f, center.z+z, 2*Mathf.Sqrt(.21f*.21f-z*z), .024f, .021f);
            }
        }

        private void Box(int color, float x, float y, float z, float w, float h, float d)
        {
            var p = new Vector3(x, y, z);
            var a = Vector3.right * (w*.5f);
            var b = Vector3.up * (h*.5f);
            var c = Vector3.forward * (d*.5f);
            Face(color, p-a-b+c, p+a-b+c, p+a+b+c, p-a+b+c);
            Face(color, p+a-b-c, p-a-b-c, p-a+b-c, p+a+b-c);
            Face(color, p+a-b+c, p+a-b-c, p+a+b-c, p+a+b+c);
            Face(color, p-a-b-c, p-a-b+c, p-a+b+c, p-a+b-c);
            Face(color, p-a+b+c, p+a+b+c, p+a+b-c, p-a+b-c);
            Face(color, p-a-b-c, p+a-b-c, p+a-b+c, p-a-b+c);
        }

        private void Face(int color, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            float u = (color+.5f)/8f;
            uv.Add(new Vector2(u-.03f, .25f)); uv.Add(new Vector2(u+.03f, .25f));
            uv.Add(new Vector2(u+.03f, .75f)); uv.Add(new Vector2(u-.03f, .75f));
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }
    }
}
