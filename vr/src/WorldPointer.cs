using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseVR
{
    // Patch call sites in the owning game assembly, never Unity's native
    // Camera.ScreenPointToRay implementation or physics/selection rules.
    [HarmonyPatch]
    internal static class WorldPointerPatch
    {
        private static readonly MethodInfo original = AccessTools.Method(typeof(Camera),
            "ScreenPointToRay", new[] { typeof(Vector3) });
        private static readonly MethodInfo mouse = AccessTools.PropertyGetter(typeof(Input), "mousePosition");
        private static readonly MethodInfo held = AccessTools.Method(typeof(Input), "GetMouseButton");
        private static readonly MethodInfo down = AccessTools.Method(typeof(Input), "GetMouseButtonDown");
        private static readonly MethodInfo up = AccessTools.Method(typeof(Input), "GetMouseButtonUp");
        private static readonly MethodInfo axis = AccessTools.Method(typeof(Input), "GetAxisRaw", new[] { typeof(string) });
        private static IEnumerable<MethodBase> TargetMethods()
        {
            return typeof(GameStateGame).Assembly.GetTypes()
                .Where(t => t.Namespace == "Planetbase" && !t.ContainsGenericParameters)
                .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Static |
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .Where(m => !m.ContainsGenericParameters && m.GetMethodBody() != null)
                .Where(m => PatchProcessor.GetOriginalInstructions(m).Any(i =>
                    i.Calls(original) || i.Calls(mouse) || i.Calls(held) || i.Calls(down) || i.Calls(up)));
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(original))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(WorldPointerPatch), "Ray");
                }
                else if (instruction.Calls(mouse))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(WorldPointerPatch), "MousePosition");
                }
                else if (instruction.Calls(held) || instruction.Calls(down) || instruction.Calls(up))
                {
                    string name = instruction.Calls(held) ? "Held" : instruction.Calls(down) ? "Down" : "Up";
                    if (__originalMethod.DeclaringType == typeof(GameStateGame) && __originalMethod.Name == "updateUi")
                        name = "World" + name;
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(WorldButtons), name);
                }
                else if (instruction.Calls(axis))
                    instruction.operand = AccessTools.Method(typeof(BuildingSize), "Axis");
                yield return instruction;
            }
        }
        public static Ray Ray(Camera camera, Vector3 screen)
        {
            if (VrSession.Active)
            {
                if (VrSession.PointerValid && !UiSurface.FloatingPanel && !VrSession.UiHit && !UiSurface.UiGesture)
                    return VrSession.Pointer;
                // While aiming at the floating UI, blank panel space must not
                // select a building or place a construction behind that panel.
                return new Ray(new Vector3(0f, -100000f, 0f), Vector3.down);
            }
            return camera.ScreenPointToRay(screen);
        }
        public static Vector3 MousePosition()
        {
            return VrSession.Active && !UiSurface.NativeUiInput
                ? new Vector3(-10000f, -10000f, 0f) : Input.mousePosition;
        }
    }

    [HarmonyPatch]
    internal static class VrPlacementRange
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GameStateGame), "tryPlaceModule");
            yield return AccessTools.Method(typeof(GameStateGame), "tryPlaceComponent");
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                if (instruction.opcode == OpCodes.Ldc_R4 &&
                    ((float)instruction.operand == 150f || (float)instruction.operand == 100f))
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(VrPlacementRange), "Distance"));
            }
        }
        public static float Distance(float nativeDistance) { return VrSession.Active ? 20000f : nativeDistance; }
    }
}
