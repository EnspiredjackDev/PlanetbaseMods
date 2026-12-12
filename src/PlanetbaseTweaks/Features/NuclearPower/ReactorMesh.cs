using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // One mesh on the original tank cap keeps construction and selection together.
    internal sealed class ReactorMesh
    {
        // Pixel regions of the Security Console's paired diffuse and normal maps.
        private static readonly Rect Ivory = new Rect(250, 820, 100, 90);
        private static readonly Rect Steel = new Rect(194, 588, 155, 62);
        private static readonly Rect Dark = new Rect(586, 302, 50, 38);
        private static readonly Rect Yellow = new Rect(188, 678, 134, 32);
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();

        internal Mesh Build()
        {
            // Sweep from the underside up to the stepped shoulder and access collar.
            var body = new Profile(this, Vector3.zero, 48, 0, 3.25f);
            body.To(2.65f, 3.25f, Steel);
            body.To(3.12f, 3.66f, Dark);
            body.To(3.12f, 3.88f, Steel);
            body.To(2.96f, 3.94f, Dark);
            body.To(2.96f, 5.9f, Ivory);
            body.To(3.09f, 5.96f, Steel);
            body.To(3.09f, 6.18f, Dark);
            body.To(3.09f, 6.29f, Yellow);
            body.To(3.09f, 6.44f, Steel);
            body.To(2.92f, 6.51f, Dark);
            body.To(2.63f, 7.03f, Ivory);
            body.To(2.1f, 7.48f, Ivory);
            body.To(1.58f, 7.67f, Ivory);
            body.To(1.58f, 7.86f, Dark);
            body.To(1.45f, 7.98f, Steel);
            body.To(1.15f, 7.98f, Steel);
            body.To(1.09f, 7.9f, Dark);
            body.To(.28f, 7.9f, Yellow);
            body.To(.18f, 7.9f, Yellow);
            body.To(0, 7.9f, Dark);

            // Three inset blades on the circular lid, not a separate square sign.
            for (int i = 0; i < 3; i++)
                Band(Vector3.zero, 8, .92f, 7.91f, .28f, 7.91f, Dark, 120 * i - 30, 60);

            for (int i = 0; i < 12; i++)
            {
                float angle = 30 * i;
                var bolt = new Profile(this, Radial(angle) * 1.31f, 6, .065f, 7.97f);
                bolt.To(.065f, 8.04f, Dark);
                bolt.To(0, 8.04f, Ivory);
                Band(Vector3.zero, 1, 2.97f, 3.94f, 2.97f, 5.9f, Steel, angle - 1, 2);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                var stack = new Profile(this, Vector3.right * (side * 3.52f), 24, .84f, .1f);
                stack.To(.84f, .45f, Steel);
                stack.To(.71f, .58f, Dark);
                stack.To(.71f, 3.12f, Ivory);
                stack.To(.83f, 3.25f, Steel);
                stack.To(.83f, 3.44f, Yellow);
                stack.To(.71f, 3.5f, Dark);
                for (int fin = 0; fin < 5; fin++)
                {
                    float y = 3.5f + fin * .35f;
                    stack.To(.71f, y + .21f, Dark);
                    stack.To(.88f, y + .21f, Steel);
                    stack.To(.88f, y + .31f, Ivory);
                    stack.To(.71f, y + .35f, Steel);
                }
                stack.To(.77f, 5.39f, Steel);
                stack.To(.53f, 5.39f, Ivory);
                stack.To(.5f, 5.14f, Dark);
                stack.To(0, 5.14f, Dark);
            }

            var mesh = new Mesh { name = "Nuclear containment and heat exchangers" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            return mesh;
        }

        private sealed class Profile
        {
            private readonly ReactorMesh mesh;
            private readonly Vector3 center;
            private readonly int segments;
            private float radius, height;

            internal Profile(ReactorMesh mesh, Vector3 center, int segments, float radius, float height)
            {
                this.mesh = mesh;
                this.center = center;
                this.segments = segments;
                this.radius = radius;
                this.height = height;
            }

            internal void To(float nextRadius, float nextHeight, Rect paint)
            {
                mesh.Band(center, segments, radius, height, nextRadius, nextHeight, paint, 0, 360);
                radius = nextRadius;
                height = nextHeight;
            }
        }

        private static Vector3 Radial(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
        }

        private void Band(Vector3 center, int segments, float r0, float y0, float r1, float y1,
            Rect paint, float start, float sweep)
        {
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                var radial = Radial(start + sweep * t);
                var normal = (radial * (y1 - y0) + Vector3.up * (r0 - r1)).normalized;
                int n = vertices.Count;
                vertices.Add(center + radial * r0 + Vector3.up * y0);
                vertices.Add(center + radial * r1 + Vector3.up * y1);
                normals.Add(normal);
                normals.Add(normal);
                float u = Mathf.Lerp(paint.xMin, paint.xMax, t);
                uv.Add(new Vector2(u, paint.yMin) / 1024);
                uv.Add(new Vector2(u, paint.yMax) / 1024);
                if (i == 0) continue;
                if (r0 > 0) triangles.AddRange(new[] { n - 2, n, n - 1 });
                if (r1 > 0) triangles.AddRange(new[] { n - 1, n, n + 1 });
            }
        }
    }
}
