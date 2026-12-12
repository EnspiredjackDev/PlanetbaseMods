using Planetbase;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static partial class ItemIcons
    {
        internal static Texture2D TwinAirlock(Texture2D original)
        {
            var pixels = new Color32[64 * 64];
            Blit(original, pixels, 0, 16, 32, 32);
            Blit(original, pixels, 32, 16, 32, 32);
            var icon = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            icon.name = "Twin Airlock";
            icon.wrapMode = TextureWrapMode.Clamp;
            icon.SetPixels32(pixels);
            icon.Apply();
            return icon;
        }

        // Match vanilla's 64px transparent symbols and its own colour/brightness pass.
        internal static Texture2D Servers(bool datacenter)
        {
            const int size = 64, samples = 4;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int covered = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                        {
                            float px = x + (sx + .5f) / samples;
                            float py = y + (sy + .5f) / samples;
                            bool ink = datacenter
                                ? Rack(px, py, 8, 22, 21, 34) || Rack(px, py, 35, 22, 21, 34)
                                    || Rect(px, py, 17, 13, 30, 3)
                                    || Rect(px, py, 17, 13, 3, 9) || Rect(px, py, 44, 13, 3, 9)
                                    || Rect(px, py, 29, 8, 6, 9)
                                : Rack(px, py, 10, 8, 44, 48);
                            if (ink) covered++;
                        }
                    // Vanilla's source masks have a gentle darker edge; keep the same
                    // small amount of shading without painting an opaque background.
                    byte brightness = (byte)Mathf.Lerp(195, 255, y / 63f);
                    pixels[y * size + x] = new Color32(brightness, brightness, brightness,
                        (byte)(255 * covered / (samples * samples)));
                }
            var mask = new Texture2D(size, size, TextureFormat.RGBA32, false);
            mask.name = datacenter ? "Datacenter symbol" : "Server rack symbol";
            mask.SetPixels32(pixels);
            mask.Apply();
            var icon = Util.applyColor(mask);
            icon.wrapMode = TextureWrapMode.Clamp;
            Object.Destroy(mask);
            return icon;
        }

        internal static Texture2D Reinforced(Texture2D original, Color32 colour)
        {
            // Use the actual vanilla item symbol, with the Control Center's small
            // shield as a consistent reinforcement mark. Never edit the source.
            const int size = 64;
            var pixels = new Color32[size * size];
            Blit(original, pixels, 0, 8, 54, 54);
            var shield = ResourceUtil.loadIconColor("Modules/icon_control_center", colour);
            // A transparent gutter keeps the shield readable over chip pins/tools.
            for (int y = 3; y < 29; y++)
                for (int x = 40; x < 63; x++)
                    pixels[y * size + x] = new Color32(0, 0, 0, 0);
            Blit(shield, pixels, 40, 2, 24, 28);
            Object.Destroy(shield);
            var icon = new Texture2D(size, size, TextureFormat.RGBA32, false);
            icon.name = "Reinforced " + original.name;
            icon.filterMode = FilterMode.Trilinear;
            icon.wrapMode = TextureWrapMode.Clamp;
            icon.SetPixels32(pixels);
            icon.Apply(false, true);
            return icon;
        }

        private static void Blit(Texture2D source, Color32[] pixels, int left, int bottom, int width, int height)
        {
            // Vanilla's colour pass leaves its generated icons readable.
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var colour = source.GetPixelBilinear((x + .5f) / width, (y + .5f) / height);
                    if (colour.a > 0)
                        pixels[(bottom + y) * 64 + left + x] = colour;
                }
        }

        private static bool Rack(float x, float y, float left, float bottom, float width, float height)
        {
            float rowHeight = height / 3f;
            for (int row = 0; row < 3; row++)
            {
                float b = bottom + row * rowHeight;
                bool outside = RoundedRect(x, y, left, b, width, rowHeight - 2, 2);
                bool inside = RoundedRect(x, y, left + 2.5f, b + 2.5f,
                    width - 5, rowHeight - 7, .8f);
                if (outside && !inside) return true;
                if (Rect(x, y, left + 5, b + rowHeight * .5f - 2, 3, 3)) return true;
            }
            return false;
        }

        private static bool Rect(float x, float y, float left, float bottom, float width, float height)
        {
            return x >= left && x <= left + width && y >= bottom && y <= bottom + height;
        }

        private static bool RoundedRect(float x, float y, float left, float bottom,
            float width, float height, float radius)
        {
            float dx = Mathf.Max(Mathf.Abs(x - left - width * .5f) - width * .5f + radius, 0);
            float dy = Mathf.Max(Mathf.Abs(y - bottom - height * .5f) - height * .5f + radius, 0);
            return Rect(x, y, left, bottom, width, height) && dx * dx + dy * dy <= radius * radius;
        }
    }
}
