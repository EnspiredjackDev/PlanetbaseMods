using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    internal sealed class TechSportsScience : Tech, Localizable
    {
        internal TechSportsScience(Tech reference)
        {
            mValue = 750;
            mMerchantCategory = reference.getMerchantCategory();
            mIcon = ItemIcons.Sport(SportIcon.Science);
            mName = "Advanced Sports Science";
            mDescription = "Unlocks the Gravity Training Chamber, Recovery Pod and Fitness Scanner in the Multi-Dome.";
        }
        void Localizable.initStrings() { }
    }

    // Each concrete name is a save ID. Equipment uses the native restore interaction,
    // including tracksuits, reservations, animation anchors and cooldowns.
    internal abstract class SportsEquipment : ComponentType, Localizable
    {
        protected SportsEquipment(string name, SportIcon icon, string tooltip, float radius,
            int metal, int plastic, int chips, int kw, bool advanced = false)
        {
            mName = name;
            mTooltip = tooltip;
            mIcon = ItemIcons.Sport(icon);
            mRadius = radius;
            mFlags = FlagQuadrantAutoRotation | FlagCanBeDisabled;
            mConstructionCosts = new ResourceAmounts();
            if (metal > 0) mConstructionCosts.add(ResourceTypeList.find<Metal>(), metal);
            if (plastic > 0) mConstructionCosts.add(ResourceTypeList.find<Bioplastic>(), plastic);
            if (chips > 0) mConstructionCosts.add(ResourceTypeList.find<Semiconductors>(), chips);
            mPowerGeneration = -1000 * kw;
            if (advanced) mRequiredTech = TechList.find<TechSportsScience>();
        }

        protected void Exercise(CharacterAnimationType pose, float moralePeriod = 360f)
        {
            mFlags |= FlagRelaxing | FlagRequiresTracksuit;
            mPrimaryStatusRecovery = CharacterIndicator.Morale;
            mStatusRecoveryTimes = new float[(int)CharacterIndicator.Count];
            mStatusRecoveryTimes[(int)CharacterIndicator.Morale] = moralePeriod;
            mMaxUsageTime = 45f;
            mUsageCooldown = 240f;
            addUsageAnimation(pose);
        }
        void Localizable.initStrings() { }
    }

    internal sealed class YogaMat : SportsEquipment
    {
        internal YogaMat() : base("Yoga Mat", SportIcon.Yoga, "Stretch to recover morale and build endurance.",
            .88f, 0, 1, 0, 0) { Exercise(CharacterAnimationType.Idle, 210f); mHeight = .08f; }
    }
    internal sealed class PunchingBag : SportsEquipment
    {
        internal PunchingBag() : base("Punching Bag", SportIcon.Bag, "Boxing practice builds strength and rapidly restores morale.",
            .85f, 1, 1, 0, 0) { Exercise(CharacterAnimationType.Idle, 120f); }
    }
    internal sealed class WeightBench : SportsEquipment
    {
        internal WeightBench() : base("Weight Bench", SportIcon.Weights, "Seated presses build strength quickly. Used for weightlifting meets.",
            1f, 2, 1, 0, 0) { Exercise(CharacterAnimationType.Idle); }
    }
    internal sealed class ExerciseBike : SportsEquipment
    {
        internal ExerciseBike() : base("Exercise Bike", SportIcon.Bike, "Pedal to improve endurance and cardio fitness.",
            .90f, 1, 2, 0, 0) { Exercise(CharacterAnimationType.Idle); }
    }
    internal sealed class ClimbingWall : SportsEquipment
    {
        internal ClimbingWall() : base("Climbing Wall", SportIcon.Climb, "Train all three skills on a moving wall. Used for climbing meets.",
            1.12f, 3, 2, 1, 1) { Exercise(CharacterAnimationType.Idle); mHeight = 2.75f; }
    }
    internal sealed class SportsTerminal : SportsEquipment
    {
        internal SportsTerminal() : base("Sports Terminal", SportIcon.Cup, "Select to organize colony games and see results.",
            .75f, 1, 1, 1, 1) { }
    }
    internal sealed class GravityChamber : SportsEquipment
    {
        internal GravityChamber() : base("Gravity Training Chamber", SportIcon.Gravity, "High-gravity running trains all three skills at double speed.",
            1.28f, 4, 3, 2, 5, true) { Exercise(CharacterAnimationType.Run); mHeight = 2.6f; }
    }
    internal sealed class RecoveryPod : SportsEquipment
    {
        internal RecoveryPod() : base("Recovery Pod", SportIcon.Recovery, "Rest after training to recover sleep and morale. Does not replace a bed.",
            1.1f, 2, 3, 1, 2, true)
        {
            Exercise(CharacterAnimationType.Idle, 240f);
            mStatusRecoveryTimes[(int)CharacterIndicator.Sleep] = 225f;
        }
    }
    internal sealed class FitnessScanner : SportsEquipment
    {
        internal FitnessScanner() : base("Fitness Scanner", SportIcon.Scan, "Select to review fitness, workout history and champions across the colony.",
            .78f, 2, 1, 2, 1, true) { }
    }

    [HarmonyPatch(typeof(TechList), MethodType.Constructor)]
    internal static class RegisterSportsScience
    {
        private static void Postfix(TechList __instance, List<Tech> ___mTypeList)
        {
            ReinforcedRegistration.Add<Tech, TechList>(__instance,
                new TechSportsScience(___mTypeList.Find(t => t is TechConstructorBot)));
        }
    }

    [HarmonyPatch(typeof(ComponentTypeList), MethodType.Constructor)]
    internal static class RegisterSportsEquipment
    {
        private static void Postfix(ComponentTypeList __instance)
        {
            foreach (var type in new SportsEquipment[] { new YogaMat(), new PunchingBag(), new WeightBench(),
                new ExerciseBike(), new ClimbingWall(), new SportsTerminal(), new GravityChamber(),
                new RecoveryPod(), new FitnessScanner() })
                ReinforcedRegistration.Add<ComponentType, ComponentTypeList>(__instance, type);
        }
    }

    [HarmonyPatch(typeof(ModuleTypeMultiDome), MethodType.Constructor)]
    internal static class MultiDomeMenu
    {
        private static void Postfix(ComponentType[][] ___mComponentTypesSizes)
        {
            for (int size = 0; size < ___mComponentTypesSizes.Length; size++)
            {
                var items = new List<ComponentType>(___mComponentTypesSizes[size]);
                items.Add(ComponentTypeList.find<YogaMat>());
                items.Add(ComponentTypeList.find<PunchingBag>());
                if (size > 0)
                {
                    items.Add(ComponentTypeList.find<WeightBench>());
                    items.Add(ComponentTypeList.find<ExerciseBike>());
                    items.Add(ComponentTypeList.find<ClimbingWall>());
                    items.Add(ComponentTypeList.find<SportsTerminal>());
                    items.Add(ComponentTypeList.find<GravityChamber>());
                    items.Add(ComponentTypeList.find<RecoveryPod>());
                    items.Add(ComponentTypeList.find<FitnessScanner>());
                }
                ___mComponentTypesSizes[size] = items.ToArray();
            }
        }
    }
}
