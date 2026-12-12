using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // The ordinary screens use a scrolling texture on a separate face. Override
    // only those renderers during the meet and restore their original blocks.
    internal static class SportsBroadcast
    {
        private static readonly Dictionary<Renderer,MaterialPropertyBlock> Screens =
            new Dictionary<Renderer,MaterialPropertyBlock>();
        private static Texture2D graphic;
        private static float delay;
        private static int lastStep = -1;
        internal static void Update(ColonyGames games, float seconds)
        {
            if (!games.Live)
            {
                if (graphic != null || Screens.Count > 0) Clear();
                return;
            }
            delay -= seconds;
            if (delay > 0) return;
            delay = 3;
            foreach (var item in SportsWorld.Components)
            {
                if (!(item.getComponentType() is VideoScreen) || !item.isOperational() || !ColonyGames.BroadcastHere(item)) continue;
                var face = item.getSelectionModel().transform.Find("Object/screen");
                var renderer = face == null ? null : face.GetComponent<Renderer>();
                if (renderer == null || Screens.ContainsKey(renderer)) continue;
                if (graphic == null)
                {
                    graphic = new Texture2D(256,80,TextureFormat.RGBA32,false);
                    graphic.name = "Colony games broadcast";
                    graphic.wrapMode = TextureWrapMode.Clamp;
                }
                var original = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(original);
                Screens.Add(renderer,original);
                var live = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(live);
                live.SetTexture("_MainTex",graphic);
                live.SetTexture("_ScrollTex",Texture2D.blackTexture);
                renderer.SetPropertyBlock(live);
            }
            if (graphic == null) return;
            int step = Mathf.Clamp((int)((1-games.Remaining)*112),0,112);
            if (lastStep == step) return;
            lastStep = step;
            Texture2D sport = games.Event == Meet.Running ? ComponentTypeList.find<Treadmill>().getIcon()
                : games.Event == Meet.Climbing ? ComponentTypeList.find<ClimbingWall>().getIcon()
                : games.Event == Meet.Weightlifting ? ComponentTypeList.find<WeightBench>().getIcon()
                : ComponentTypeList.find<ExerciseBar>().getIcon();
            var cup = ComponentTypeList.find<SportsTerminal>().getIcon();
            // The native news shader switches between the two halves of its atlas.
            var pixels = new Color32[256*80];
            for (int y = 0; y < 80; y++)
                for (int x = 0; x < 128; x++)
                {
                    var c = new Color32(13,35,42,255);
                    if (y >= 12 && y < 76)
                    {
                        var ink = (x < 64 ? sport : cup).GetPixel(x%64,y-12);
                        c = Color.Lerp(c,ink,ink.a);
                    }
                    if (y >= 6 && y < 10 && x >= 8 && x < 120)
                        c = x-8 < step ? GuiStyles.UiColorMain : new Color32(44,81,85,255);
                    pixels[y*256+x] = pixels[y*256+x+128] = c;
                }
            graphic.SetPixels32(pixels);
            graphic.Apply();
        }
        internal static void Clear()
        {
            foreach (var pair in Screens)
                if (pair.Key != null) pair.Key.SetPropertyBlock(pair.Value.isEmpty ? null : pair.Value);
            Screens.Clear();
            if (graphic != null) Object.Destroy(graphic);
            graphic = null;
            lastStep = -1;
            delay = 0;
        }
    }
}
