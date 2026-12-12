using System;
using System.Reflection;
using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseVR
{
    internal static class BuildingSize
    {
        private static readonly FieldInfo mode = AccessTools.Field(typeof(GameStateGame), "mMode");
        private static readonly FieldInfo type = AccessTools.Field(typeof(GameStateGame), "mPlacedModuleType");
        private static readonly FieldInfo size = AccessTools.Field(typeof(GameStateGame), "mCurrentModuleSize");
        private static int queued, stickDirection;
        private static float nextRepeat;
        private static GameStateGame owner;
        private static ModuleType ownerType;

        internal static ModuleType CurrentType
        {
            get
            {
                var game = GameManager.getInstance().getGameState() as GameStateGame;
                if (game == null || Convert.ToInt32(mode.GetValue(game)) != 1 || WristHud.HasDialog(game))
                    return null;
                return type.GetValue(game) as ModuleType;
            }
        }
        internal static bool Placing { get { return CurrentType != null; } }
        internal static int Current
        {
            get
            {
                var game = GameManager.getInstance().getGameState() as GameStateGame;
                return game == null ? 0 : (int)size.GetValue(game);
            }
        }
        internal static void Queue(int direction)
        {
            ModuleType current = CurrentType;
            var game = GameManager.getInstance().getGameState() as GameStateGame;
            if (current == null) { Clear(); return; }
            if (owner != game || ownerType != current) queued = 0;
            owner = game; ownerType = current;
            queued = Mathf.Clamp(queued + Math.Sign(direction), -4, 4);
        }
        internal static void Stick(float value, float now)
        {
            if (!Placing) { Clear(); return; }
            int direction = Mathf.Abs(value) >= 0.65f ? (value > 0f ? 1 : -1) : 0;
            if (direction == 0) { stickDirection = 0; return; }
            if (direction != stickDirection)
            {
                Queue(direction);
                stickDirection = direction;
                nextRepeat = now + 0.4f;
            }
            else if (now >= nextRepeat) { Queue(direction); nextRepeat = now + 0.22f; }
        }
        public static float Axis(string name)
        {
            float native = Input.GetAxisRaw(name);
            if (!VrSession.Active || name != "Zoom") return native;
            if (!Placing || GameManager.getInstance().getGameState() != owner || CurrentType != ownerType)
            { queued = 0; return native; }
            int step = Math.Sign(queued);
            queued -= step;
            // Positive native Zoom increases the module size. Use that path so
            // its normal min/max, cost and preview updates remain.
            return step == 0 ? native : step;
        }
        internal static void Clear()
        {
            queued = 0; stickDirection = 0; nextRepeat = 0f; owner = null; ownerType = null;
        }

        internal static void RefreshPreview(GameStateGame game)
        {
            if (!VrSession.Active || CurrentType == null) return;
            var module = AccessTools.Field(typeof(GameStateGame), "mActiveModule").GetValue(game) as Planetbase.Module;
            if (module == null || module.getSizeIndex() == Current) return;
            // Native resize lives inside the ground-raycast branch. A wrist
            // click deliberately blocks that ray, so refresh the changed model
            // and costs now; valid ground must be aimed at again before placement.
            module.changeSize(Current);
            AccessTools.Field(typeof(GameStateGame), "mCost").SetValue(game, module.calculateCost());
            module.setValidPosition(false);
        }
    }

    [HarmonyPatch(typeof(GameStateGame), "updateUi")]
    internal static class BuildingPreviewPatch
    {
        private static void Postfix(GameStateGame __instance) { BuildingSize.RefreshPreview(__instance); }
    }
}
