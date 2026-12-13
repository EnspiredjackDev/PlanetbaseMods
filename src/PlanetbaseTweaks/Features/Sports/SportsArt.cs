using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(ComponentType), "createModel")]
    internal static class SportsModel
    {
        private static void Prefix(ComponentType __instance, ref GameObject ___mModel)
        {
            if (__instance is SportsEquipment && ___mModel == null)
                ___mModel = new SportsArt().Build(__instance);
        }
    }

    // One mesh per rigid assembly. The component selection ray uses the first
    // mesh, so keep the stationary chassis in model space on the root.
    internal sealed class SportsArt
    {
        private static Material material;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> indices = new List<int>();
        private GameObject root;
        private static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        // Native Multi-Dome diffuse and normal maps. Top-left atlas coordinates
        // expressed on the 768 x 384 inspection image of the 2:1 texture.
        private static readonly Rect White = new Rect(35,24,160,43), Gold = new Rect(345,80,111,14),
            Steel = new Rect(139,114,150,38), Rubber = new Rect(100,324,140,26),
            Panel = new Rect(242,18,191,57), Trim = new Rect(581,181,88,82);
        private void Add(Vector3 v, Rect surface, float u, float vcoord)
        {
            vertices.Add(v);
            uv.Add(new Vector2((surface.x+u*surface.width)/768f,1-(surface.y+vcoord*surface.height)/384f));
        }
        private void Face(Rect s, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = vertices.Count;
            Add(a,s,0,1); Add(b,s,1,1); Add(c,s,1,0); Add(d,s,0,0);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }
        private void Solid(Rect s, Vector3 a, Vector3 b, float width, float depth, bool round)
        {
            var axis = (b-a).normalized;
            var right = Mathf.Abs(axis.x) > .99f ? Z : Vector3.Cross(axis,Z).normalized;
            if (right.sqrMagnitude < .01f) right = X;
            var back = Vector3.Cross(right,axis);
            float x = width*.5f, z = depth*.5f, r = Mathf.Min(.065f,Mathf.Min(x,z)*.35f);
            var profile = new Vector2[] { new Vector2(x,z-r), new Vector2(x-r,z), new Vector2(-x+r,z),
                new Vector2(-x,z-r),new Vector2(-x,-z+r),new Vector2(-x+r,-z),new Vector2(x-r,-z),new Vector2(x,-z+r) };
            if (round)
            {
                profile = new Vector2[20];
                for (int i = 0; i < profile.Length; i++)
                    profile[i] = new Vector2(x*Mathf.Cos(i*Mathf.PI/10),z*Mathf.Sin(i*Mathf.PI/10));
            }
            var rim = new Vector3[profile.Length];
            for (int i = 0; i < rim.Length; i++) rim[i] = profile[i].x*right + profile[i].y*back;
            for (int i = 0; i < rim.Length; i++)
            {
                var p = rim[i]; var q = rim[(i+1)%rim.Length];
                Face(s,a+p,b+p,b+q,a+q);
                int k = vertices.Count;
                Add(a,s,.5f,.5f); Add(a+p,s,0,0); Add(a+q,s,1,0);
                Add(b,s,.5f,.5f); Add(b+q,s,0,0); Add(b+p,s,1,0);
                for (int j = 0; j < 6; j++) indices.Add(k+j);
            }
        }
        private void Box(Rect s, float x, float y, float z, float w, float h, float d)
        {
            var center = new Vector3(x,y,z);
            Solid(s,center-Y*h*.5f,center+Y*h*.5f,w,d,false);
        }
        private void Rod(Rect s, Vector3 a, Vector3 b, float d) { Solid(s,a,b,d,d,true); }
        private void Disc(Rect s, float y, float z, float size, float h)
        { Rod(s,new Vector3(0,y-h*.5f,z),new Vector3(0,y+h*.5f,z),size); }
        private void Flush(GameObject obj)
        {
            var mesh = new Mesh { name = obj.name };
            mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            vertices.Clear(); uv.Clear(); indices.Clear();
        }
        private GameObject Child(string name, Vector3 p)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(root.transform,false);
            obj.transform.localPosition = p;
            return obj;
        }
        internal GameObject Build(ComponentType type)
        {
            if (material == null)
            {
                var bar = ComponentTypeList.find<ExerciseBar>().createModel();
                material = bar.GetComponentInChildren<Renderer>().sharedMaterial;
                Object.Destroy(bar);
            }
            root = new GameObject(type.getName());
            root.SetActive(false);
            var group = GameObject.Find(ComponentType.GroupName) ?? new GameObject(ComponentType.GroupName);
            root.transform.SetParent(group.transform,false);
            if (Fitness.Workout(type)) Child("AnchorPoint", Vector3.zero).tag = "AnchorPoint";
            if (type is WeightBench) Press();
            else if (type is ExerciseBike) Bike();
            else if (type is PunchingBag) Bag();
            else if (type is ClimbingWall) Wall();
            else if (type is GravityChamber) Gravity();
            else if (type is RecoveryPod) Pod();
            else if (type is YogaMat) Mat();
            else Kiosk(type is FitnessScanner);
            return root;
        }
        private void Mat()
        {
            Box(Rubber,0,.018f,0,.98f,.036f,1.52f);
            Box(Steel,0,.039f,0,.92f,.016f,1.45f);
            foreach (int side in new[] {-1,1})
            {
                Box(Gold,0,.05f,side*.63f,.91f,.015f,.09f);
                Box(White,0,.05f,side*.53f,.6f,.012f,.03f);
            }
            Flush(root);
        }
        private void Press()
        {
            Box(Steel,0,.07f,0,.32f,.13f,1.15f);
            Box(White,0,.25f,0,.22f,.36f,.29f);
            Box(Gold,0,.41f,0,.52f,.09f,.55f);
            Box(Rubber,0,.49f,0,.5f,.11f,.52f);
            Box(Rubber,0,.79f,-.25f,.47f,.67f,.14f);
            Box(Panel,0,.8f,-.34f,.41f,.58f,.06f);
            foreach (int side in new[] {-1,1})
            {
                Box(Rubber,0,.05f,.46f*side,1.1f,.1f,.16f);
                Box(Gold,.48f*side,.13f,0,.15f,.15f,1.11f);
                Box(White,.48f*side,.63f,.29f,.12f,1f,.13f);
                Box(Gold,.48f*side,1.13f,.29f,.16f,.1f,.16f);
                Box(Steel,.48f*side,1.52f,.29f,.055f,.79f,.055f);
            }
            Flush(root);
            Rod(Steel,-X*.88f,X*.88f,.06f);
            foreach (int side in new[] {-1,1})
            {
                Rod(Rubber,X*(side*.15f),X*(side*.39f),.072f);
                Rod(Rubber,X*(side*.59f),X*(side*.73f),.39f);
                Rod(Gold,X*(side*.73f),X*(side*.78f),.32f);
                Rod(Steel,X*(side*.78f),X*(side*.8f),.18f);
            }
            Flush(Child("Weights",new Vector3(0,1.23f,.29f)));
        }
        private void Bike()
        {
            Box(White,0,.12f,0,.21f,.12f,1.26f);
            foreach (int side in new[] {-1,1})
            {
                Box(Rubber,0,.055f,side*.5f,.72f,.11f,.15f);
                Rod(Gold,new Vector3(0,.12f,side*.5f),new Vector3(0,.4f,.14f),.15f);
            }
            Rod(White,new Vector3(0,.38f,.13f),new Vector3(0,.79f,-.07f),.12f);
            Box(Rubber,0,.82f,-.055f,.31f,.095f,.32f);
            Rod(White,new Vector3(0,.15f,.54f),new Vector3(0,1.19f,.46f),.12f);
            Box(Rubber,0,1.2f,.45f,.67f,.08f,.1f);
            Box(Trim,0,1.27f,.5f,.23f,.16f,.09f);
            var hub = new Vector3(0,.38f,.18f);
            Rod(Gold,hub-X*.095f,hub+X*.095f,.52f);
            Rod(Steel,hub-X*.105f,hub+X*.105f,.39f);
            Rod(Rubber,hub-X*.12f,hub+X*.12f,.17f);
            Flush(root);
            foreach (int side in new[] {-1,1})
            {
                Rod(Steel,X*(side*.13f),(X*.13f+Y*.145f)*side,.05f);
                Rod(Rubber,(X*.13f+Y*.145f)*side,(X*.27f+Y*.145f)*side,.075f);
            }
            Flush(Child("Crank",hub));
        }
        private void Bag()
        {
            Disc(Rubber,.07f,.44f,.74f,.14f);
            Disc(Gold,.16f,.44f,.59f,.1f);
            Disc(Steel,.35f,.44f,.16f,.4f);
            Flush(root);
            Disc(Rubber,.65f,0,.49f,1.22f);
            Disc(Gold,.6f,0,.51f,.89f);
            Disc(White,.95f,0,.52f,.085f);
            Disc(Steel,1.255f,0,.43f,.04f);
            Flush(Child("Pad",new Vector3(0,.52f,.44f)));
        }
        private void Wall()
        {
            Box(Steel,0,.09f,.02f,1.67f,.18f,1.33f);
            Box(Rubber,0,1.42f,.49f,1.48f,2.57f,.23f);
            foreach (int side in new[] {-1,1})
            {
                Box(Panel,side*.76f,1.42f,.49f,.17f,2.64f,.38f);
                Box(Gold,side*.76f,1.41f,.29f,.11f,2.21f,.055f);
                Rod(Steel,new Vector3(side*.75f,.12f,-.59f),new Vector3(side*.75f,1,.45f),.11f);
            }
            Box(Gold,0,2.69f,.45f,1.72f,.18f,.44f);
            Box(Panel,0,1.46f,.611f,1.24f,2.12f,.04f);
            for (int j = 0; j < 4; j++) Box(Steel,0,2.05f+j*.095f,.64f,.85f,.048f,.04f);
            Box(Gold,0,.58f,.64f,1.24f,.11f,.04f);
            Box(White,0,.24f,.45f,1.72f,.17f,.44f);
            Flush(root);
            for (int row = 0; row < 8; row++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side*((row+side+1)%3 == 0 ? .39f : .23f);
                    Hold((row+side+2)%3 == 0 ? White : Gold,x,side*((row%3)-1));
                }
                Flush(Child("Rung"+row,Y*(.35f+.28f*row)));
            }
        }
        private void Hold(Rect surface, float x, int lean)
        {
            // Broad toe shelf, asymmetric shoulders and a tapered underside.
            var outline = new Vector2[] {
                new Vector2(-.038f,.032f), new Vector2(.038f,.032f),
                new Vector2(.063f,.023f), new Vector2(.072f,.006f),
                new Vector2(.061f,-.015f), new Vector2(.034f,-.038f),
                new Vector2(.005f,-.047f), new Vector2(-.027f,-.042f),
                new Vector2(-.061f,-.021f), new Vector2(-.075f,.003f),
                new Vector2(-.065f,.021f)
            };
            var rim = new Vector3[outline.Length];
            for (int i = 0; i < rim.Length; i++)
            {
                outline[i].y -= .032f;
                outline[i].x -= lean*outline[i].y*.28f;
                rim[i] = new Vector3(x,.032f,.378f) + (Vector3)outline[i];
            }
            var front = new Vector3(x+lean*.004f,.016f,.278f);
            foreach (var ring in new[] { new Vector2(.91f,.306f), new Vector2(.73f,.285f), new Vector2(.44f,front.z) })
            {
                var next = new Vector3[rim.Length];
                for (int i = 0; i < rim.Length; i++)
                    next[i] = new Vector3(x,.032f,ring.y) + (Vector3)outline[i]*ring.x;
                for (int i = 0; i < rim.Length; i++)
                {
                    int j = (i+1)%rim.Length;
                    Face(surface,rim[i],rim[j],next[j],next[i]);
                }
                rim = next;
            }
            for (int i = 0; i < rim.Length; i++)
            {
                int k = vertices.Count;
                Add(front,surface,.5f,.5f);
                Add(rim[i],surface,0,0);
                Add(rim[(i+1)%rim.Length],surface,1,0);
                indices.Add(k); indices.Add(k+1); indices.Add(k+2);
            }
            Rod(Steel,front+Z*.001f,front-Z*.002f,.018f);
            Rod(Rubber,front-Z*.002f,front-Z*.003f,.009f);
        }
        private void Gravity()
        {
            Disc(Steel,.09f,0,2.26f,.18f); Disc(Gold,.19f,0,2.2f,.075f);
            Disc(Rubber,.238f,0,1.95f,.04f);
            foreach (int side in new[] {-1,1})
            {
                Box(Panel,side*.94f,1.27f,0,.25f,2.28f,.75f);
                Box(Rubber,side*.94f,1.27f,-.39f,.17f,1.8f,.04f);
                for (int j = 0; j < 5; j++) Box(Gold,side*.94f,.67f+j*.24f,-.42f,.15f,.12f,.04f);
                Box(Gold,side*.94f,2.39f,0,.34f,.22f,.87f);
                Box(Gold,side*.94f,.35f,0,.32f,.19f,.82f);
                Box(Steel,side*1.072f,1.34f,0,.028f,1.36f,.51f);
                for (int j = 0; j < 4; j++) Box(Rubber,side*1.095f,1.62f+j*.081f,0,.023f,.038f,.36f);
                Box(White,side*.75f,2.52f,0,.7f,.16f,.68f);
            }
            Box(Steel,0,2.53f,0,1.32f,.12f,.47f);
            Flush(root);
            root.transform.Find("AnchorPoint").localPosition = Y*.26f;
        }
        private void Pod()
        {
            Disc(Steel,.1f,0,1.67f,.2f); Disc(Gold,.2f,0,1.59f,.08f);
            Box(White,0,.37f,0,.8f,.26f,.9f);
            Box(Rubber,0,.54f,0,.68f,.13f,.76f);
            Box(Rubber,0,1.01f,-.29f,.74f,1.05f,.21f);
            Box(Panel,0,1.04f,-.48f,.88f,1.24f,.21f);
            foreach (int side in new[] {-1,1})
            {
                Box(White,side*.48f,.63f,0,.21f,.74f,1.24f);
                Box(Gold,side*.48f,.89f,0,.24f,.09f,1.26f);
                Box(Steel,side*.49f,1.28f,-.4f,.18f,.83f,.42f);
            }
            Box(White,0,1.76f,-.21f,1.23f,.21f,.86f);
            Box(Gold,0,1.67f,.22f,1.15f,.07f,.08f);
            Flush(root);
        }
        private void Kiosk(bool scanner)
        {
            Disc(Steel,.055f,0,1.06f,.11f); Disc(Gold,.14f,0,.85f,.08f);
            Box(Panel,0,.46f,0,.46f,.6f,.34f);
            Box(Gold,0,1.16f,0,1.23f,.82f,.22f);
            Box(Rubber,0,1.16f,0,1.12f,.72f,.25f);
            Box(Trim,0,.78f,-.19f,.95f,.09f,.33f);
            foreach (int side in new[] {-1,1})
            {
                float z = side*.132f;
                if (scanner)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        var a = new Vector3(-.44f+i*.15f,1.16f,z);
                        var b = a+X*.15f;
                        if (i == 2) b.y += .21f;
                        if (i == 3) { a.y += .21f; b.y -= .18f; }
                        if (i == 4) a.y -= .18f;
                        Rod(White,a,b,.045f);
                    }
                }
                else
                {
                    Box(White,0,1.15f,z,.23f,.43f,.03f);
                    Box(Steel,-.28f,1.06f,z,.22f,.25f,.03f);
                    Box(Gold,.28f,1.01f,z,.22f,.15f,.03f);
                }
            }
            Flush(root);
        }
    }
}
