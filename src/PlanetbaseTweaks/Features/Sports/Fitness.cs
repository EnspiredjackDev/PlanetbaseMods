using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml;

namespace PlanetbaseTweaks
{
    internal sealed class Fitness
    {
        internal float Points, Cardio, Strength, Endurance, Minutes, Rest, NextCheck;
        internal readonly int[] Wins = new int[4];
        internal int Tier { get { return Points >= 75 ? 3 : Points >= 50 ? 2 : Points >= 20 ? 1 : 0; } }
        internal string Rank { get { return Ranks[Tier]; } }
        internal int Titles { get { return Wins[0] + Wins[1] + Wins[2] + Wins[3]; } }
        private static readonly string[] Ranks = { "Untrained", "Active", "Fit", "Athletic" };
        private static readonly ConditionalWeakTable<Character, Fitness> Records = new ConditionalWeakTable<Character, Fitness>();
        internal static Fitness For(Character c) { return Records.GetOrCreateValue(c); }
        internal static int Level(Character c)
        {
            Fitness f;
            return FeatureSettings.Sports && c is Human && Records.TryGetValue(c, out f) ? f.Tier : 0;
        }
        internal static bool Resident(Character c)
        {
            return c is Colonist && !c.isDestroyed() && !c.isDead();
        }
        internal static bool Workout(ComponentType type)
        {
            return type is Treadmill || type is ExerciseBar || (type is SportsEquipment && type.hasFlag(ComponentType.FlagRelaxing));
        }
        internal void Tick(float seconds)
        {
            NextCheck = Math.Max(0, NextCheck - seconds);
            Rest = Math.Max(0, Rest - seconds);
            if (Points <= 0 && Cardio <= 0 && Strength <= 0 && Endurance <= 0) return;
            float loss = 5 * seconds / EnvironmentManager.getInstance().getTime1Day();
            Points = Math.Max(0, Points - loss);
            Cardio = Math.Max(0, Cardio - loss);
            Strength = Math.Max(0, Strength - loss);
            Endurance = Math.Max(0, Endurance - loss);
        }
        internal void Train(ComponentType type, float seconds)
        {
            Rest = 240;
            Minutes += seconds / 60f;
            float gain = seconds / type.getMaxUsageTime() * (type is GravityChamber ? 30 : type is WeightBench ? 20 : 15);
            Points = Math.Min(100, Points + gain);
            bool all = type is GravityChamber || type is ClimbingWall;
            if (all || type is Treadmill || type is ExerciseBike) Cardio = Math.Min(100, Cardio + gain);
            if (all || type is WeightBench || type is ExerciseBar || type is PunchingBag) Strength = Math.Min(100, Strength + gain);
            if (all || type is ExerciseBike || type is YogaMat) Endurance = Math.Min(100, Endurance + gain);
        }

        internal const string Key = "tweaks-fitness";
        private bool HasProgress
        {
            get { return Minutes > 0 || Titles > 0 || Rest > 0 || Points > 0 || Cardio > 0 || Strength > 0 || Endurance > 0; }
        }
        internal void Save(XmlNode parent)
        {
            if (!HasProgress) return;
            var node = parent.OwnerDocument.CreateElement(Key);
            parent.AppendChild(node);
            SportsSave.Put(node,"points",Points);
            SportsSave.Put(node,"cardio",Cardio);
            SportsSave.Put(node,"strength",Strength);
            SportsSave.Put(node,"endurance",Endurance);
            SportsSave.Put(node,"minutes",Minutes);
            SportsSave.Put(node,"rest",Rest);
            for (int i = 0; i < Wins.Length; i++) SportsSave.Put(node,"wins" + i,Wins[i]);
        }
        internal static void Load(Character c, XmlElement node)
        {
            Records.Remove(c);
            if (node == null) return;
            var f = For(c);
            f.Points = SportsSave.Number(node,"points",100);
            f.Cardio = SportsSave.Number(node,"cardio",100);
            f.Strength = SportsSave.Number(node,"strength",100);
            f.Endurance = SportsSave.Number(node,"endurance",100);
            f.Minutes = SportsSave.Number(node,"minutes");
            f.Rest = SportsSave.Number(node,"rest",240);
            for (int i = 0; i < f.Wins.Length; i++) f.Wins[i] = SportsSave.Integer(node,"wins" + i,1000000);
        }
    }

    internal static class SportsSave
    {
        internal static void Put(XmlElement node, string name, float value)
        { node.SetAttribute(name, value.ToString("R", CultureInfo.InvariantCulture)); }
        internal static float Number(XmlElement node, string name, float max = 100000000f)
        {
            float value;
            return node != null && float.TryParse(node.GetAttribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && value >= 0 && value <= max ? value : 0;
        }
        internal static int Integer(XmlElement node, string name, int max = Int32.MaxValue)
        {
            int value;
            return node != null && int.TryParse(node.GetAttribute(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                && value >= 0 && value <= max ? value : 0;
        }
    }

    [HarmonyPatch(typeof(Human), "serialize")]
    internal static class SaveFitness
    {
        private static void Postfix(Human __instance, XmlNode parent)
        {
            if (Fitness.Resident(__instance)) Fitness.For(__instance).Save(parent.LastChild);
        }
    }
    [HarmonyPatch(typeof(Human), "deserialize")]
    internal static class LoadFitness
    {
        private static void Postfix(Human __instance, XmlNode node) { Fitness.Load(__instance, node[Fitness.Key]); }
    }
    [HarmonyPatch(typeof(Human), "tick")]
    internal static class FitnessDecay
    {
        private static void Postfix(Human __instance, float __0)
        {
            if (FeatureSettings.Sports && __0 > 0 && Fitness.Resident(__instance)) Fitness.For(__instance).Tick(__0);
        }
    }
    [HarmonyPatch(typeof(Human), "getMaxSpeed")]
    internal static class FitWalking
    {
        private static void Postfix(Human __instance, ref float __result) { __result *= 1 + .05f * Fitness.Level(__instance); }
    }
    [HarmonyPatch(typeof(Character), "getWorkSpeed")]
    internal static class FitWorking
    {
        private static void Postfix(Character __instance, ref float __result) { __result *= 1 + .05f * Fitness.Level(__instance); }
    }
    // Human.tick drains sleep via Selectable.updateIndicator, bypassing decayIndicator.
    [HarmonyPatch(typeof(Selectable), "updateIndicator")]
    internal static class AthleticSleep
    {
        private static void Prefix(Selectable __instance, ref float __1, SignType __2)
        {
            if (__2 == SignType.Sleep && __1 > 0 && __1 < 1 && Fitness.Level(__instance as Human) == 3) __1 *= .85f;
        }
    }
    [HarmonyPatch(typeof(Human), "getSubtitle")]
    internal static class FitnessSubtitle
    {
        private static void Postfix(Human __instance, ref string __result)
        {
            if (!FeatureSettings.Sports || !Fitness.Resident(__instance)) return;
            var f = Fitness.For(__instance);
            if (f.Tier > 0) __result += " - " + f.Rank;
            if (f.Titles > 0) __result += " (" + f.Titles + "x champion)";
        }
    }
}
