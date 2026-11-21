using Planetbase;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal static class DatacenterArt
    {
        private static readonly Color32 Steel = new Color32(91, 114, 132, 255);
        private static readonly Color32 Dark = new Color32(30, 42, 54, 255);
        private static readonly Color32 Panel = new Color32(50, 68, 81, 255);
        private static readonly Color32 Light = new Color32(83, 225, 195, 255);
        private static Material steelMaterial, darkMaterial, panelMaterial, lightMaterial;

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

            if (steelMaterial == null)
            {
                var source = ResourceList.getInstance().Materials.CorridorOpaque;
                steelMaterial = MakeMaterial(source, Steel);
                darkMaterial = MakeMaterial(source, Dark);
                panelMaterial = MakeMaterial(source, Panel);
                lightMaterial = MakeMaterial(source, Light);
            }

            Box(rack, "Cabinet", new Vector3(0, .94f, 0), new Vector3(1.18f, 1.82f, .88f), steelMaterial);
            Box(rack, "Front bezel", new Vector3(0, .94f, .449f), new Vector3(1.05f, 1.62f, .10f), darkMaterial);
            for (int i = 0; i < 5; i++)
            {
                float y = .32f + i * .30f;
                Box(rack, "Server tray", new Vector3(0, y, .502f), new Vector3(.94f, .25f, .035f), panelMaterial);
                Box(rack, "Status light", new Vector3(-.36f, y, .524f), new Vector3(.10f, .052f, .018f), lightMaterial);
            }
            return rack;
        }

        private static Material MakeMaterial(Material source, Color32 color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixels32(new[] { color });
            texture.Apply(false, true);
            return new Material(source) { mainTexture = texture };
        }

        private static void Box(GameObject rack, string name, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(rack.transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            // The game handles rack placement and selection on the parent construction.
            UnityEngine.Object.Destroy(part.GetComponent<Collider>());
        }
    }
}
