using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using System.Xml;

namespace PlanetbaseTweaks
{
    // Keep requests behind all the work and survival rules. goTarget sets the
    // normal walking target, so native pathfinding and user counts still apply.
    [HarmonyPatch(typeof(AiRuleWanderInterior), "update")]
    internal sealed class SpareTimeWorkout : AiRule
    {
        private static readonly SpareTimeWorkout Rule = new SpareTimeWorkout();
        private static bool Prefix(Character character, ref bool __result)
        {
            if (!Rule.update(character)) return true;
            __result = true;
            return false;
        }
        public override bool update(Character c)
        {
            if (!Fitness.Resident(c) || c.getLocation() != Location.Interior || !c.isFree() || c.isLoaded()) return false;
            var f = Fitness.For(c);
            if (f.NextCheck > 0) return false;
            f.NextCheck = 20;
            if (!Ready(c)) return false;
            var games = ColonyGames.Current;
            bool competing = games.Wants(c);
            bool recovering = f.Rest > 0 && f.Minutes > 0 && c.isStatusSuboptimal(CharacterIndicator.Sleep);
            if (!competing && f.Rest > 0 && !recovering) return false;
            ConstructionComponent best = null;
            float distance = float.MaxValue;
            foreach (var item in SportsWorld.Components)
            {
                var type = item.getComponentType();
                if (!Fitness.Workout(type)) continue;
                bool entry = competing && games.Accepts(item);
                if (!entry && (type is RecoveryPod ? !recovering : f.Rest > 0 || f.Points >= 95)) continue;
                if (!item.isOperational() || !item.getParentConstruction().isSurvivable(c)
                    || c.getUsageCooldown(type) > 0 || item.getPotentialUserCount(c) >= item.getMaxUsers()) continue;
                float score = (item.getPosition() - c.getPosition()).sqrMagnitude;
                if (entry) score -= 1000000;
                else if (type is GravityChamber) score -= 64;
                if (score < distance) { best = item; distance = score; }
            }
            return best != null && goTarget(c, best);
        }
        internal static bool Ready(Character c)
        {
            return c.isFitForWork() && !c.isIndicatorLow(CharacterIndicator.Sleep)
                && !c.isIndicatorLow(CharacterIndicator.Nutrition) && !c.isIndicatorLow(CharacterIndicator.Hydration)
                && !c.isIndicatorLow(CharacterIndicator.Oxygen) && !c.isIndicatorLow(CharacterIndicator.Health)
                && SecurityManager.getInstance().getAlertState() == AlertState.NoAlert;
        }
    }

    [HarmonyPatch(typeof(AiRuleRelax), "update")]
    internal static class StartWorkout
    {
        // Vanilla won't start a restore when morale is full. Only admit a free
        // training target, including on arrival after a saved walk.
        private static void Postfix(Character character, ref bool __result)
        {
            if (__result || !Fitness.Resident(character)) return;
            var item = character.getTargetComponent();
            if (item == null || !Fitness.Workout(item.getComponentType()) || !item.isOperational()
                || item.anyInteractions() || !SpareTimeWorkout.Ready(character)) return;
            Interaction.create<InteractionComponentRestore>(character, item);
            __result = true;
        }
    }

    [HarmonyPatch(typeof(InteractionComponentRestore), "update")]
    internal static class RunWorkout
    {
        private static void Postfix(InteractionComponentRestore __instance, float __0, float ___mTime, ref bool __result)
        {
            var item = __instance.getSelectable() as ConstructionComponent;
            if (item == null) return;
            var type = item.getComponentType();
            var c = __instance.getCharacter();
            if (!Fitness.Resident(c) || !item.isOperational()) return;
            if (type is VideoScreen)
            {
                if (__0 > 0 && ColonyGames.Current.Live && ColonyGames.BroadcastHere(item))
                    c.restoreStatus(CharacterIndicator.Morale, __0 / 360f);
                return;
            }
            if (!Fitness.Workout(type) || ___mTime > type.getMaxUsageTime()) return;
            // Base update already checked the objects, power and duration. The
            // remaining early completion is the primary indicator reaching 100%.
            if (__result && !SpareTimeWorkout.Ready(c)) return;
            __result = false;
            if (__0 > 0)
            {
                Fitness.For(c).Train(type, __0);
                ColonyGames.Current.Record(c, item, __0);
            }
            if (type is SportsEquipment && !(type is GravityChamber)) WorkoutPose.Sample(c, item, ___mTime);
        }
    }

    // InteractionComponent saves its anchor, but the native base omits elapsed time.
    [HarmonyPatch(typeof(InteractionComponent), "serialize")]
    internal static class SaveWorkout
    {
        private static void Postfix(InteractionComponent __instance, XmlNode parent, float ___mTime)
        {
            var item = __instance.getSelectable() as ConstructionComponent;
            if (__instance is InteractionComponentRestore && item != null && Fitness.Workout(item.getComponentType()))
                SportsSave.Put((XmlElement)parent.LastChild,"tweaks-workout",___mTime);
        }
    }
    [HarmonyPatch(typeof(InteractionComponent), "deserialize")]
    internal static class LoadWorkout
    {
        private static void Postfix(InteractionComponent __instance, XmlNode node, ref float ___mTime)
        {
            var item = __instance.getSelectable() as ConstructionComponent;
            if (__instance is InteractionComponentRestore && item != null && Fitness.Workout(item.getComponentType()))
                ___mTime = SportsSave.Number(node as XmlElement,"tweaks-workout",item.getComponentType().getMaxUsageTime());
        }
    }
}
