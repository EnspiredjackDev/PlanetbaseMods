using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml;
using UnityEngine;
using Module = Planetbase.Module;

namespace PlanetbaseTweaks
{
    internal sealed class ReactorState
    {
        internal double FuelDays;
    }

    internal static class NuclearReactor
    {
        internal const int Power = 100000, Water = 10000;
        internal const double DaysPerRod = 3;
        internal const string SaveKey = "tweaks-nuclear-reactor";
        private static readonly ConditionalWeakTable<Module, ReactorState> States =
            new ConditionalWeakTable<Module, ReactorState>();
        private static readonly FieldInfo Condition = AccessTools.Field(typeof(Construction), "mConditionIndicator");
        private static readonly FieldInfo CurrentWater = AccessTools.Field(typeof(Module), "mCurrentWaterGeneration");

        internal static bool IsReactor(Module module)
        {
            return module != null && module.getModuleType() is ModuleTypeNuclearPowerPlant;
        }
        internal static ReactorState State(Module module) { return States.GetOrCreateValue(module); }

        internal static ConstructionComponent Hatch(Module module)
        {
            foreach (var component in module.getComponents())
                if (component.getComponentType() is ReactorFuelHatch && !component.isDestroyed()) return component;
            return null;
        }

        internal static bool Ready(Module module)
        {
            return FeatureSettings.Nuclear && !module.isDestroyed() && module.isBuilt()
                && module.isEnabled() && !module.isExtremelyDamaged();
        }

        internal static int Demand(Module module)
        {
            // Keep demand during a cooling outage so native allocation can restore
            // supply; dropping demand here causes an infinite on/off oscillation.
            return Ready(module) && State(module).FuelDays > 0 ? -Water : 0;
        }

        internal static int Output(Module module)
        {
            if (!Ready(module) || !module.hasWater() || State(module).FuelDays <= 0) return 0;
            var condition = (Indicator)Condition.GetValue(module);
            return condition.isLow() ? Power / 2 : Power;
        }

        internal static void Update(Module module, float step)
        {
            if (!FeatureSettings.Nuclear || !module.isBuilt() || module.isDestroyed()) return;
            var hatch = Hatch(module);
            if (hatch == null)
            {
                // Run after loading, when native components have been restored.
                // Never synthesize a second hatch from onBuilt during deserialization.
                hatch = ConstructionComponent.create(module, ComponentTypeList.find<ReactorFuelHatch>());
                hatch.setPosition(module.getPosition() + module.getGameObject().transform.forward
                    * (module.getRadius() + .65f));
                module.addComponent(hatch);
                hatch.onUserPlaced();
                hatch.onBuilt();
            }
            var state = State(module);
            if (Ready(module) && step > 0 && state.FuelDays <= 0)
            {
                var rod = hatch.getResourceContainer().remove(ResourceTypeList.find<NuclearFuelRod>());
                if (rod != null)
                {
                    rod.destroy();
                    state.FuelDays = DaysPerRod;
                }
            }
            int output = Output(module);
            if (step > 0 && output > 0)
                state.FuelDays = Math.Max(0, state.FuelDays
                    - (double)step / EnvironmentManager.getInstance().getTime1Day() * output / Power);
            if ((int)CurrentWater.GetValue(module) != Demand(module)) module.updateWaterGeneration();
            module.updatePowerGeneration();
        }

        internal static string Status(Module module)
        {
            if (!FeatureSettings.Nuclear || !module.isEnabled()) return "Disabled";
            if (module.isExtremelyDamaged()) return "Needs Spares";
            if (State(module).FuelDays <= 0) return "Waiting for fuel";
            if (!module.hasWater()) return "No cooling water";
            return Output(module) < Power ? "Reduced output" : "";
        }
    }

    [HarmonyPatch(typeof(Module), "update")]
    internal static class ReactorUpdate
    {
        private static void Prefix(Module __instance, float timeStep)
        {
            if (NuclearReactor.IsReactor(__instance)) NuclearReactor.Update(__instance, timeStep);
        }
    }

    [HarmonyPatch(typeof(Module), "calculateCurrentPowerGeneration")]
    internal static class ReactorPower
    {
        private static bool Prefix(Module __instance, ref int __result)
        {
            if (!NuclearReactor.IsReactor(__instance)) return true;
            __result = NuclearReactor.Output(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(Module), "getPowerGeneration")]
    internal static class ReactorImmediatePower
    {
        private static void Postfix(Module __instance, ref int __result)
        {
            if (NuclearReactor.IsReactor(__instance)) __result = NuclearReactor.Output(__instance);
        }
    }

    [HarmonyPatch(typeof(Module), "updateWaterGeneration")]
    internal static class ReactorCooling
    {
        private static void Postfix(Module __instance, ref int ___mCurrentWaterGeneration)
        {
            if (NuclearReactor.IsReactor(__instance))
                ___mCurrentWaterGeneration = NuclearReactor.Demand(__instance);
        }
    }

    [HarmonyPatch(typeof(Module), "getWaterGeneration")]
    internal static class ReactorImmediateCooling
    {
        private static void Postfix(Module __instance, ref int __result)
        {
            if (NuclearReactor.IsReactor(__instance)) __result = NuclearReactor.Demand(__instance);
        }
    }

    [HarmonyPatch(typeof(ConstructionComponent), "isOperational")]
    internal static class ReactorHatchOperational
    {
        private static void Postfix(ConstructionComponent __instance, ref bool __result)
        {
            if (!(__instance.getComponentType() is ReactorFuelHatch)) return;
            var parent = __instance.getParentConstruction() as Module;
            // Refuelling must work in a blackout, including a cold start.
            __result = NuclearReactor.IsReactor(parent) && NuclearReactor.Ready(parent)
                && __instance.isBuilt() && !__instance.isDestroyed();
        }
    }

    [HarmonyPatch(typeof(ComponentType), "isTransformer")]
    internal static class ReactorHatchTransformer
    {
        private static void Postfix(ComponentType __instance, ref bool __result)
        {
            // Native production expects a real output at index zero. The hatch
            // is only a delivery endpoint; do not register a dummy product.
            if (__instance is ReactorFuelHatch) __result = true;
        }
    }

    [HarmonyPatch(typeof(ConstructionComponent), "getNeededResources")]
    internal static class ReactorHatchDeliveryGate
    {
        private static void Postfix(ConstructionComponent __instance, ref List<ResourceType> __result)
        {
            var type = __instance.getComponentType();
            if ((type is ReactorFuelHatch && !__instance.isOperational())
                || (type is FuelRodProcessor && !FeatureSettings.Nuclear))
                __result = null;
        }
    }

    [HarmonyPatch(typeof(ConstructionComponent), "updateProduction")]
    internal static class ReactorHatchNoProduction
    {
        private static bool Prefix(ConstructionComponent __instance)
        {
            return !(__instance.getComponentType() is ReactorFuelHatch);
        }
    }

    [HarmonyPatch(typeof(Selectable), "isDeleteable")]
    internal static class ReactorHatchIntegral
    {
        private static void Postfix(Selectable __instance, ref bool __result)
        {
            var component = __instance as ConstructionComponent;
            if (component != null && component.getComponentType() is ReactorFuelHatch) __result = false;
        }
    }

    [HarmonyPatch(typeof(Construction), "getDescription")]
    internal static class ReactorDescription
    {
        private static void Postfix(Construction __instance, ref string __result)
        {
            var module = __instance as Module;
            if (!NuclearReactor.IsReactor(module) || !module.isBuilt()) return;
            string status = NuclearReactor.Status(module);
            if (status.Length > 0)
                __result = String.IsNullOrEmpty(__result) ? status : __result.TrimEnd() + "\n" + status;
        }
    }

    [HarmonyPatch(typeof(GuiInfoPanel), "getDescriptionItems")]
    internal static class ReactorFuelDisplay
    {
        private static void Postfix(Selectable ___mSelectable, ref IEnumerable<DescriptionItem> __result)
        {
            var module = ___mSelectable as Module;
            if (NuclearReactor.IsReactor(module) && module.isBuilt())
                __result = WithFuel(module, __result);
        }

        private static IEnumerable<DescriptionItem> WithFuel(Module module, IEnumerable<DescriptionItem> items)
        {
            if (items != null)
                foreach (var item in items) yield return item;
            var rod = ResourceTypeList.find<NuclearFuelRod>();
            var hatch = NuclearReactor.Hatch(module);
            int reserve = hatch == null || hatch.getResourceContainer() == null ? 0
                : hatch.getResourceContainer().getCountOf(rod);
            string days = NuclearReactor.State(module).FuelDays.ToString("0.0", CultureInfo.CurrentCulture);
            yield return new DescriptionItem(days + " d", rod.getIcon(),
                "Fuel remaining at full power (" + reserve + "/1 reserve rods)");
        }
    }

    [HarmonyPatch(typeof(Module), "serialize")]
    internal static class ReactorSave
    {
        private static void Postfix(Module __instance, XmlNode parent)
        {
            if (!NuclearReactor.IsReactor(__instance)) return;
            var node = parent.OwnerDocument.CreateElement(NuclearReactor.SaveKey);
            node.SetAttribute("fuel-days", NuclearReactor.State(__instance).FuelDays
                .ToString("R", CultureInfo.InvariantCulture));
            parent.LastChild.AppendChild(node);
        }
    }

    [HarmonyPatch(typeof(Module), "deserialize")]
    internal static class ReactorLoad
    {
        private static void Postfix(Module __instance, XmlNode node)
        {
            if (!NuclearReactor.IsReactor(__instance)) return;
            var saved = node[NuclearReactor.SaveKey];
            double days;
            NuclearReactor.State(__instance).FuelDays = saved != null
                && Double.TryParse(saved.GetAttribute("fuel-days"), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out days)
                && !Double.IsNaN(days) && !Double.IsInfinity(days) && days >= 0 && days <= NuclearReactor.DaysPerRod
                ? days : 0;
        }
    }
}
