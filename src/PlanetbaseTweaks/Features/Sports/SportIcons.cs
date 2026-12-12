using Planetbase;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal enum SportIcon { Cup, Weights, Bike, Bag, Yoga, Climb, Gravity, Scan, Recovery, Science }

    internal static partial class ItemIcons
    {
        // Coordinates run upwards, as in the game's readable 64px icon masks.
        // Rasterize only the bounds of each stroke at 4x for smooth small buttons.
        private sealed class SportMask
        {
            private readonly bool[] ink = new bool[256 * 256];
            internal void Stroke(float width, params float[] points)
            {
                for (int i = 2; i < points.Length; i += 2)
                {
                    var a = new Vector2(points[i-2], points[i-1]);
                    var b = new Vector2(points[i], points[i+1]);
                    var d = b - a;
                    float r = width * .5f;
                    var lo = (Vector2.Min(a,b) - Vector2.one * r) * 4;
                    var hi = (Vector2.Max(a,b) + Vector2.one * r) * 4;
                    for (int y = Mathf.Max(0,(int)lo.y); y < 256 && y < hi.y; y++)
                        for (int x = Mathf.Max(0,(int)lo.x); x < 256 && x < hi.x; x++)
                        {
                            var p = new Vector2((x+.5f)/4, (y+.5f)/4) - a;
                            float t = Mathf.Clamp01(Vector2.Dot(p,d) / Mathf.Max(.001f,d.sqrMagnitude));
                            if ((p-d*t).sqrMagnitude <= r*r) ink[y*256+x] = true;
                        }
                }
            }
            internal void Ring(float x, float y, float radius, float width)
            {
                var p = new float[66];
                for (int i = 0; i <= 32; i++)
                {
                    p[2*i] = x + radius*Mathf.Cos(i*Mathf.PI/16);
                    p[2*i+1] = y + radius*Mathf.Sin(i*Mathf.PI/16);
                }
                Stroke(width,p);
            }
            internal Texture2D Finish(SportIcon id)
            {
                var pixels = new Color32[4096];
                for (int i = 0; i < pixels.Length; i++)
                {
                    int count = 0, start = (i/64)*1024 + (i%64)*4;
                    for (int j = 0; j < 16; j++) if (ink[start+j/4*256+j%4]) count++;
                    byte v = (byte)(195 + 60*(i/64)/63);
                    pixels[i] = new Color32(v,v,v,(byte)(count*255/16));
                }
                var mask = new Texture2D(64,64,TextureFormat.RGBA32,false);
                mask.SetPixels32(pixels);
                mask.Apply();
                var result = id == SportIcon.Science ? Util.applyColor(mask, Color.cyan) : Util.applyColor(mask);
                result.name = id.ToString();
                result.wrapMode = TextureWrapMode.Clamp;
                Object.Destroy(mask);
                return result;
            }
        }

        internal static Texture2D Sport(SportIcon id)
        {
            var m = new SportMask();
            switch (id)
            {
                case SportIcon.Weights:
                    m.Stroke(4, 8,32, 56,32);
                    foreach (int x in new[] { 19, 45 }) m.Stroke(6, x,18, x,46);
                    foreach (int x in new[] { 12, 52 }) m.Stroke(4, x,23, x,41);
                    break;
                case SportIcon.Cup:
                    m.Stroke(4, 19,51, 45,51, 43,34, 38,28, 32,25, 26,28, 21,34, 19,51);
                    m.Stroke(3, 19,47, 10,47, 12,38, 16,34, 21,33);
                    m.Stroke(3, 45,47, 54,47, 52,38, 48,34, 43,33);
                    m.Stroke(5, 32,25, 32,14); m.Stroke(5, 21,12, 43,12);
                    break;
                case SportIcon.Bag:
                    m.Stroke(3, 21,42, 32,55, 43,42);
                    m.Stroke(3, 23,42, 41,42, 41,13, 23,13, 23,42);
                    m.Stroke(13, 32,22, 32,33);
                    break;
                case SportIcon.Bike:
                    m.Ring(16,23,10,3.5f); m.Ring(48,23,10,3.5f);
                    m.Stroke(3.5f, 16,23, 25,38, 43,38, 32,23, 16,23);
                    m.Stroke(3.5f, 32,23, 22,45);
                    m.Stroke(5, 17,45, 27,45);
                    m.Stroke(4, 48,23, 40,48, 49,48);
                    break;
                case SportIcon.Yoga:
                    m.Stroke(10, 32,42, 32,42); m.Stroke(6, 32,33, 32,22);
                    m.Stroke(4, 24,33, 18,42, 31,55, 45,42, 40,33);
                    m.Stroke(5, 17,15, 47,15, 42,21, 22,15); m.Stroke(5, 17,15, 22,21, 42,15);
                    break;
                case SportIcon.Climb:
                    m.Stroke(3, 46,10, 53,54); m.Stroke(9, 25,44, 25,44);
                    m.Stroke(4, 14,33, 23,36, 31,35, 39,51); m.Stroke(6, 26,35, 29,24);
                    m.Stroke(5, 16,11, 29,24, 39,28, 39,18);
                    break;
                case SportIcon.Gravity:
                    m.Stroke(4, 12,14, 52,14); m.Stroke(3, 17,9, 47,9);
                    foreach (int x in new[] { 20, 44 })
                    {
                        m.Stroke(4, x,51, x,25); m.Stroke(4, x-8,34, x,25, x+8,34);
                    }
                    break;
                case SportIcon.Recovery:
                    m.Stroke(4, 10,35, 10,16, 54,16, 54,26, 10,26);
                    m.Stroke(5, 33,35, 33,51); m.Stroke(5, 25,43, 41,43);
                    break;
                case SportIcon.Scan:
                case SportIcon.Science:
                    if (id == SportIcon.Science) m.Ring(32,32,23,3);
                    else foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 })
                        m.Stroke(3, 32+12*x,32+21*y, 32+21*x,32+21*y, 32+21*x,32+12*y);
                    m.Stroke(3, 13,32, 23,32, 28,43, 35,20, 40,32, 51,32);
                    break;
            }
            return m.Finish(id);
        }
    }
}
