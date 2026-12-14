using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using System.Globalization;
using MethodBase = System.Reflection.MethodBase;
using System.Runtime.CompilerServices;
using System.Xml;

namespace PlanetbaseTweaks
{
    internal static class OxygenUpgrades
    {
        internal const int MaxLevel = 4;
        internal const string SaveKey = "tweaks-oxygen-level";
        // Size indices 0 and 1. Column zero is the unmodified generator.
        private static readonly int[,] Capacities = { { 20, 30, 40, 50, 60 }, { 30, 45, 60, 80, 100 } };
        private sealed class Upgrade
        {
            internal int Level;
            internal float Work;
            internal ResourceContainer Delivered;
        }
        internal const string OrderKey = "tweaks-oxygen-deliveries";
        private static readonly System.Reflection.FieldInfo Pending =
            AccessTools.Field(typeof(Buildable), "mPendingConstructionCosts");
        private static readonly ConditionalWeakTable<Module, Upgrade> Upgrades =
            new ConditionalWeakTable<Module, Upgrade>();

        internal static bool IsGenerator(Module module)
        {
            return module != null && module.getModuleType() is ModuleTypeOxygenGenerator
                && (module.getSizeIndex() == 0 || module.getSizeIndex() == 1);
        }

        internal static bool Unlocked()
        {
            if (!FeatureSettings.Oxygen) return false;
            // Challenges skip milestone awards. The same population check still applies.
            var century = MilestoneList.find<MilestoneCentury>();
            return MilestoneManager.getInstance().isCompleted(century) || century.check();
        }

        internal static int Level(Module module)
        {
            Upgrade upgrade;
            return IsGenerator(module) && Upgrades.TryGetValue(module, out upgrade) ? upgrade.Level : 0;
        }

        internal static int Capacity(Module module, int level) { return Capacities[module.getSizeIndex(), level]; }

        internal static ResourceContainer Order(Module module)
        {
            Upgrade upgrade;
            return IsGenerator(module) && Upgrades.TryGetValue(module, out upgrade) ? upgrade.Delivered : null;
        }

        internal static bool Queue(Module module, int targetLevel)
        {
            if (!IsGenerator(module) || module.isDestroyed() || !module.isBuilt() || !Unlocked()
                || targetLevel != Level(module) + 1 || targetLevel > MaxLevel || Order(module) != null) return false;
            StartOrder(module, null);
            return true;
        }

        internal static void StartOrder(Module module, XmlElement saved)
        {
            var state = Upgrades.GetOrCreateValue(module);
            var cost = OxygenMaterials.Cost(module, state.Level + 1);
            var demand = new ResourceAmounts(StringList.get("pending_resources"));
            foreach (var part in cost) demand.add(part);
            var delivered = new ResourceContainer(demand.getTotalAmount(), module);
            if (saved != null)
            {
                delivered.deserialize(saved);
                delivered.setCapacity(demand.getTotalAmount());
                foreach (var crate in delivered.getResources()) demand.remove(crate.getResourceType(), 1);
            }
            float work;
            state.Work = saved != null && demand.isEmpty()
                && float.TryParse(saved.GetAttribute("work"), NumberStyles.Float, CultureInfo.InvariantCulture, out work)
                && work > 0 && work < Duration(state.Level + 1) ? work : 0;
            state.Delivered = delivered;
            // Keep saved crates and work even when the order must not attract workers.
            Pending.SetValue(module, FeatureSettings.Oxygen ? demand : null);
        }

        internal static void Cancel(Module module)
        {
            var delivered = Order(module);
            if (delivered == null) return;
            var state = Upgrades.GetOrCreateValue(module);
            state.Delivered = null;
            state.Work = 0;
            var pending = module.getPendingConstructionCosts();
            if (pending != null) pending.clear();
            Pending.SetValue(module, null);
            // Release the same objects, preserving condition and identity. A
            // carrier still on the way keeps its load for normal reassignment.
            while (!delivered.isEmpty())
            {
                var crate = delivered.getResources()[0];
                delivered.extract(crate);
                crate.setPosition(module.getPosition() + MathUtil.randFlatVector(module.getRadius() * .7f));
                crate.setLocation(Location.Interior);
                crate.drop(Resource.State.Idle);
            }
        }

        internal static bool Deliver(Module module, Character character)
        {
            if (!FeatureSettings.Oxygen) return false;
            var delivered = Order(module);
            var crate = character.getLoadedResource();
            if (delivered == null || crate == null || crate.isDestroyed() || crate.isTraded()
                || character.getLocation() != Location.Interior || !delivered.isSpaceAvailable()) return false;
            var demand = module.getPendingConstructionCosts();
            var type = crate.getResourceType();
            if (demand.getAmount(type) <= 0) return false;
            character.unloadResource(Resource.State.Busy);
            delivered.add(crate);
            demand.remove(type, 1);
            character.setIdle();
            return true;
        }

        internal static int Duration(int targetLevel) { return 10 + 5 * targetLevel; }

        internal static float Work(Module module)
        {
            Upgrade state;
            return Upgrades.TryGetValue(module, out state) ? state.Work : 0;
        }

        internal static bool Ready(Module module)
        {
            return FeatureSettings.Oxygen && Order(module) != null && module.getPendingConstructionCosts().isEmpty();
        }

        internal static bool Accessible(Module module)
        {
            return module.isBuilt() && !module.isDestroyed() && !module.isLocked() && module.anyBuiltInteriorLinks();
        }

        internal static void Advance(Module module, float work)
        {
            if (work <= 0 || !Ready(module)) return;
            var state = Upgrades.GetOrCreateValue(module);
            state.Work += work;
            if (state.Work < Duration(state.Level + 1)) return;
            var delivered = state.Delivered;
            state.Delivered = null;
            state.Work = 0;
            Pending.SetValue(module, null);
            delivered.destroyResources();
            state.Level++;
            module.updatePowerGeneration();
            module.updateWaterGeneration();
            AccessTools.Method(typeof(Construction), "updateOxygenDescription").Invoke(module, null);
            MessageLog.getInstance().addMessage(new Message("Oxygen generator upgraded for "
                + Capacity(module, state.Level) + " people", ResourceList.StaticIcons.OxygenGeneration, module));
        }

        internal static void Restore(Module module, XmlNode node)
        {
            if (!IsGenerator(module)) return;
            Upgrades.Remove(module);
            var saved = node[SaveKey];
            int level;
            if (saved != null && int.TryParse(saved.GetAttribute("value"), NumberStyles.None,
                CultureInfo.InvariantCulture, out level) && level > 0 && level <= MaxLevel)
                Upgrades.GetOrCreateValue(module).Level = level;
        }
    }

    [HarmonyPatch(typeof(Module), "getOxygenGeneration")]
    internal static class GeneratorOutput
    {
        private static void Postfix(Module __instance, ref int __result)
        {
            if (!FeatureSettings.Oxygen || __result <= 0) return;
            int level = OxygenUpgrades.Level(__instance);
            if (level == 0) return;
            __result = __instance.isOperational() && __instance.hasWater()
                ? OxygenUpgrades.Capacity(__instance, level) : 0;
        }
    }

    // Both utilities use 1000 internal units per 20 people. Adjust the rated
    // demand so native grid accounting, disabling and outages still apply.
    [HarmonyPatch]
    internal static class GeneratorDemand
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Module), "getMaxPowerGeneration");
            yield return AccessTools.Method(typeof(Module), "getMaxWaterGeneration");
        }

        private static void Postfix(Module __instance, ref int __result)
        {
            if (!FeatureSettings.Oxygen) return;
            int level = OxygenUpgrades.Level(__instance);
            if (level > 0)
                __result -= 50 * (OxygenUpgrades.Capacity(__instance, level) - OxygenUpgrades.Capacity(__instance, 0));
        }
    }

    [HarmonyPatch(typeof(Module), "serialize")]
    internal static class GeneratorSave
    {
        private static void Postfix(Module __instance, XmlNode parent)
        {
            int level = OxygenUpgrades.Level(__instance);
            if (level > 0) Serialization.serializeInt(parent.LastChild, OxygenUpgrades.SaveKey, level);
            var order = OxygenUpgrades.Order(__instance);
            if (order == null) return;
            order.serialize(parent.LastChild, OxygenUpgrades.OrderKey);
            parent.LastChild[OxygenUpgrades.OrderKey].SetAttribute("work",
                OxygenUpgrades.Work(__instance).ToString("R", CultureInfo.InvariantCulture));
        }
    }

    [HarmonyPatch(typeof(Module), "deserialize")]
    internal static class GeneratorLoad
    {
        private static void Postfix(Module __instance, XmlNode node) { OxygenUpgrades.Restore(__instance, node); }
    }
}
