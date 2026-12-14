using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Xml;
using UnityEngine;
using Module = Planetbase.Module;

namespace PlanetbaseTweaks
{
    internal static class TwinAirlock
    {
        internal sealed class Booking { internal int Lane = -1; internal bool Restoring; }
        private static readonly ConditionalWeakTable<InteractionAirlock, Booking> Bookings =
            new ConditionalWeakTable<InteractionAirlock, Booking>();
        private static readonly ConditionalWeakTable<Construction, float[]> Closing =
            new ConditionalWeakTable<Construction, float[]>();
        private static readonly FieldInfo Model = AccessTools.Field(typeof(Construction), "mModel");
        private const float DoorSpeed = 3f;
        private static readonly FieldInfo Interactions = AccessTools.Field(typeof(Selectable), "mInteractions");
        private static readonly FieldInfo Stage = AccessTools.Field(typeof(InteractionAirlock), "mStage");
        private static readonly FieldInfo Progress = AccessTools.Field(typeof(InteractionAirlock), "mStageProgress");
        private static readonly string[] Points = { "mEntryPoint", "mChangePoint", "mDecompressionPoint", "mExitPoint" };
        private static readonly string[] Names = { "entry_point", "change_point", "decompression_point", "exit_point" };
        internal static bool IsTwin(Construction construction)
        {
            var module = construction as Module;
            return module != null && module.getModuleType() is ModuleTypeTwinAirlock;
        }
        internal static Booking Get(InteractionAirlock interaction) { return Bookings.GetOrCreateValue(interaction); }
        internal static List<Interaction> Queue(Construction construction)
        {
            return (List<Interaction>)Interactions.GetValue(construction);
        }
        internal static void Assign(InteractionAirlock interaction)
        {
            var airlock = interaction.getAirlock();
            if (!IsTwin(airlock)) return;
            var booking = Get(interaction);
            if (booking.Lane >= 0 || booking.Restoring) return;
            var occupied = new bool[2];
            var queue = Queue(airlock);
            // Earlier waiting customers get first choice, while current owners
            // keep their lane until completion even if the queue order changes.
            if (queue != null)
            {
                bool beforeSelf = true;
                foreach (var item in queue)
                {
                    if (item == interaction) { beforeSelf = false; continue; }
                    var other = item as InteractionAirlock;
                    if (other == null) continue;
                    int lane = Get(other).Lane;
                    if (lane >= 0) occupied[lane] = true;
                    else if (beforeSelf) return;
                }
            }
            if (!occupied[0]) booking.Lane = 0;
            else if (!occupied[1]) booking.Lane = 1;
        }
        internal static void SetPoints(InteractionAirlock interaction)
        {
            if (!IsTwin(interaction.getAirlock())) return;
            Assign(interaction);
            int lane = Math.Max(0, Get(interaction).Lane);
            var model = (GameObject)Model.GetValue(interaction.getAirlock());
            var chamber = model.transform.Find("Chamber" + lane);
            for (int i = 0; i < Points.Length; i++)
                AccessTools.Field(typeof(InteractionAirlock), Points[i]).SetValue(interaction,
                    chamber.Find(Names[i]).position);
        }
        internal static Interaction First(Selectable selectable, InteractionAirlock interaction)
        {
            if (!IsTwin(interaction.getAirlock())) return selectable.getFirstInteraction();
            int previous = Get(interaction).Lane;
            Assign(interaction);
            if (previous < 0 && Get(interaction).Lane >= 0) SetPoints(interaction);
            return Get(interaction).Lane >= 0 ? interaction : null;
        }
        internal static void Animate(Construction construction, string name, WrapMode wrap, float speed,
            InteractionAirlock interaction)
        {
            if (!IsTwin(construction)) construction.playAnimation(name, wrap, speed);
            // The last exit stage ends on the very tick that starts the close clip.
            else if (interaction is InteractionAirlockExit && name == "airlock_close_exterior")
                Closing.GetValue(construction, key => new[] { -1f, -1f })[Get(interaction).Lane] = 0f;
        }
        internal static void UpdateClosing(Module module, float timeStep)
        {
            float[] elapsed;
            if (!Closing.TryGetValue(module, out elapsed)) return;
            var model = (GameObject)Model.GetValue(module);
            if (model == null) return;
            var animation = model.GetComponent<Animation>();
            float duration = animation["airlock_close_exterior"].length / DoorSpeed;
            for (int lane = 0; lane < elapsed.Length; lane++)
            {
                if (elapsed[lane] < 0) continue;
                elapsed[lane] += timeStep;
                SetOuter(animation, model.transform.Find("Chamber" + lane), lane,
                    "airlock_close_exterior", elapsed[lane]);
                if (elapsed[lane] >= duration) elapsed[lane] = -1f;
            }
            if (elapsed[0] < 0 && elapsed[1] < 0) Closing.Remove(module);
        }
        internal static void Pose(InteractionAirlock interaction)
        {
            if (!IsTwin(interaction.getAirlock()) || interaction.getAirlock().isDestroyed()
                || Get(interaction).Lane < 0) return;
            int stage = Convert.ToInt32(Stage.GetValue(interaction));
            float progress = (float)Progress.GetValue(interaction);
            bool entering = interaction is InteractionAirlockEnter;
            string inner = "airlock_close_interior", outer = "airlock_close_exterior";
            float innerTime = 10, outerTime = 10;
            if (entering)
            {
                if (stage == 4) { outer = "airlock_open_exterior"; outerTime = progress; }
                if (stage == 5) outerTime = progress;
                if (stage == 2) { inner = "airlock_open_interior"; innerTime = progress; }
                if (stage == 3) innerTime = progress;
            }
            else
            {
                if (stage == 4) { inner = "airlock_open_interior"; innerTime = progress; }
                if (stage == 5) innerTime = progress;
                if (stage == 6) { outer = "airlock_open_exterior"; outerTime = progress; }
            }
            int lane = Get(interaction).Lane;
            float[] elapsed;
            if (Closing.TryGetValue(interaction.getAirlock(), out elapsed) && elapsed[lane] >= 0)
            {
                if (entering && stage >= 4) elapsed[lane] = -1f;
                else { outer = "airlock_close_exterior"; outerTime = elapsed[lane]; }
            }
            var model = (GameObject)Model.GetValue(interaction.getAirlock());
            SetDoors(model, lane, inner, innerTime, outer, outerTime);
        }
        private static void SetDoors(GameObject model, int lane, string inner, float innerTime,
            string outer, float outerTime)
        {
            // The model root is the native shell, which owns the door clips.
            var animation = model.GetComponent<Animation>();
            if (animation == null) return;
            // Native clips also key the other doors' closed pose. Capture each
            // source door independently, then map the sampled motion onto the
            // lane's half-width visual doors.
            var inside = Sample(animation, inner, innerTime, new[] { "inner_door01" });
            var chamber = model.transform.Find("Chamber" + lane);
            if (chamber == null) return;
            float travel = Mathf.Clamp((TwinAirlockArt.InnerSourceClosedX - inside[0].Position.x)
                * TwinAirlockArt.InnerDoorScale, 0f, TwinAirlockArt.InnerLeafWidth);
            for (int i = 0; i < 2; i++)
            {
                var leaf = chamber.Find(i == 0 ? "inner_door01" : "inner_door02");
                if (leaf == null) continue;
                var position = leaf.localPosition;
                float direction = i == 0 ? -1f : 1f;
                position.x = TwinAirlockArt.InnerClosedX[lane, i] + direction * travel;
                // The shared jamb has no pocket behind it. Retract the centre
                // leaf into the jamb instead of sliding across the other lane.
                if (i != lane)
                {
                    var bounds = leaf.GetComponent<MeshFilter>().sharedMesh.bounds;
                    float edge = i == 0 ? bounds.max.x : bounds.min.x;
                    float leadingX = position.x + edge * TwinAirlockArt.InnerDoorScale;
                    float width = Mathf.Max(0f, -direction * leadingX);
                    float scale = Mathf.Min(TwinAirlockArt.InnerDoorScale, width / bounds.size.x);
                    leaf.localScale = new Vector3(scale, 1f, 1f);
                    position.x = leadingX - edge * scale;
                }
                leaf.localPosition = position;
            }
            SetOuter(animation, chamber, lane, outer, outerTime);
        }
        private static void SetOuter(Animation animation, Transform chamber, int lane, string outer, float outerTime)
        {
            var outside = Sample(animation, outer, outerTime, new[] { "outer_door" });
            var outerDoor = chamber.Find("outer_door");
            if (outerDoor != null)
            {
                outerDoor.localPosition = new Vector3(TwinAirlockArt.OuterLaneX[lane],
                    outside[0].Position.y, outside[0].Position.z);
                outerDoor.localRotation = outside[0].Rotation;
                outerDoor.localScale = new Vector3(TwinAirlockArt.OuterDoorScale, 1, 1);
            }
        }
        private sealed class DoorPose
        {
            internal Transform Transform;
            internal Vector3 Position, Scale;
            internal Quaternion Rotation;
        }
        private static DoorPose[] Sample(Animation animation, string name, float elapsed, string[] doors)
        {
            animation.enabled = true;
            var state = animation[name];
            animation.Play(name);
            state.time = Mathf.Min(state.length, elapsed * DoorSpeed);
            animation.Sample();
            var poses = new DoorPose[doors.Length];
            for (int i = 0; i < doors.Length; i++)
            {
                var transform = animation.transform.Find(doors[i]);
                poses[i] = new DoorPose { Transform = transform, Position = transform.localPosition,
                    Rotation = transform.localRotation, Scale = transform.localScale };
            }
            animation.Stop();
            animation.enabled = false;
            return poses;
        }
        internal static void Release(InteractionAirlock interaction)
        {
            if (!IsTwin(interaction.getAirlock()) || Get(interaction).Lane < 0) return;
            var model = (GameObject)Model.GetValue(interaction.getAirlock());
            int lane = Get(interaction).Lane;
            float[] elapsed;
            float outerTime = Closing.TryGetValue(interaction.getAirlock(), out elapsed) && elapsed[lane] >= 0
                ? elapsed[lane] : 10f;
            if (model != null)
                SetDoors(model, lane, "airlock_close_interior", 10, "airlock_close_exterior", outerTime);
            Bookings.Remove(interaction);
        }
    }

    [HarmonyPatch(typeof(Module), "update")]
    internal static class TwinAirlockClosing
    {
        private static void Postfix(Module __instance, float timeStep)
        {
            if (TwinAirlock.IsTwin(__instance)) TwinAirlock.UpdateClosing(__instance, timeStep);
        }
    }

    [HarmonyPatch(typeof(InteractionAirlock), "initPoints")]
    internal static class TwinAirlockPoints
    {
        private static void Postfix(InteractionAirlock __instance) { TwinAirlock.SetPoints(__instance); }
    }

    [HarmonyPatch(typeof(NavigationGraph), "expandAirlockDistance")]
    internal static class TwinAirlockRoutes
    {
        private static bool Prefix(Module airlock)
        {
            // Don't crowd usable airlocks out of the nearest-airlock cache.
            return FeatureSettings.Airlock || !TwinAirlock.IsTwin(airlock);
        }
    }

    [HarmonyPatch(typeof(InteractionAirlock), "update")]
    internal static class TwinAirlockUpdate
    {
        private static bool Prefix(InteractionAirlock __instance, Vector3 ___mEntryPoint,
            Vector3 ___mExitPoint, ref bool __result)
        {
            if (FeatureSettings.Airlock || !TwinAirlock.IsTwin(__instance.getAirlock())) return true;

            // A restored journey can be mid-chamber, even after the native side
            // switch. Release it on its current side so the AI can re-route.
            var character = __instance.getCharacter();
            if (!__instance.isWaiting() && !character.isDestroyed())
                character.setPosition(character.getLocation() == Location.Interior ? ___mEntryPoint : ___mExitPoint);
            __result = true;
            return false;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var first = AccessTools.Method(typeof(Selectable), "getFirstInteraction");
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(first))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(TwinAirlock), "First"));
                }
                else yield return instruction;
            }
        }
        private static void Postfix(InteractionAirlock __instance) { TwinAirlock.Pose(__instance); }
    }

    [HarmonyPatch]
    internal static class TwinAirlockAnimations
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(InteractionAirlockEnter), "onStageDone");
            yield return AccessTools.DeclaredMethod(typeof(InteractionAirlockExit), "onStageDone");
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var play = AccessTools.Method(typeof(Construction), "playAnimation");
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(play))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(TwinAirlock), "Animate"));
                }
                else yield return instruction;
            }
        }
    }

    [HarmonyPatch(typeof(InteractionAirlock), "serialize")]
    internal static class TwinAirlockSave
    {
        private static void Postfix(InteractionAirlock __instance, XmlNode parent)
        {
            if (TwinAirlock.IsTwin(__instance.getAirlock()))
                Serialization.serializeInt(parent.LastChild, "tweaks-airlock-lane", TwinAirlock.Get(__instance).Lane);
        }
    }
    [HarmonyPatch(typeof(InteractionAirlock), "deserialize")]
    internal static class TwinAirlockLoad
    {
        private static void Prefix(InteractionAirlock __instance, XmlNode node)
        {
            TwinAirlock.Get(__instance).Restoring = true;
            var child = node["tweaks-airlock-lane"];
            int lane;
            if (child != null && Int32.TryParse(child.GetAttribute("value"), out lane) && lane >= 0 && lane < 2)
                TwinAirlock.Get(__instance).Lane = lane;
        }
        private static void Postfix(InteractionAirlock __instance)
        {
            TwinAirlock.Get(__instance).Restoring = false;
            TwinAirlock.Pose(__instance);
        }
    }
    [HarmonyPatch(typeof(InteractionAirlock), "destroy")]
    internal static class TwinAirlockRelease
    {
        private static void Prefix(InteractionAirlock __instance) { TwinAirlock.Release(__instance); }
    }
}
