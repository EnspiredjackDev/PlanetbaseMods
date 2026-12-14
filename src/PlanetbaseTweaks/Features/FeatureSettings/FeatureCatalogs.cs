using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace PlanetbaseTweaks
{
    // Only filter the lists consumed by menus and merchants. The registries and
    // resource indices must remain identical for serialization and existing saves.
    [HarmonyPatch]
    internal static class FeatureCatalogs
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GuiMenuSystem), "init");
            yield return AccessTools.Method(typeof(GuiMenuSystem), "setEditMenu");
            yield return AccessTools.Constructor(typeof(GuiTechsWindow));
            yield return AccessTools.Constructor(typeof(GuiManufactureLimitsWindow));
            yield return AccessTools.Method(typeof(GuiChartsWindow), "updateUI");
            yield return AccessTools.Method(typeof(MerchantShip), "addResourceProducts");
            yield return AccessTools.Method(typeof(MerchantShip), "addTechProducts");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            MethodBase __originalMethod)
        {
            var modules = AccessTools.Method(typeof(ModuleTypeList), "get", Type.EmptyTypes);
            var components = AccessTools.Method(typeof(ModuleType), "getComponentTypes");
            var patents = AccessTools.Method(typeof(TechList), "get", Type.EmptyTypes);
            var resources = AccessTools.Method(typeof(ResourceTypeList), "get", Type.EmptyTypes);
            int matches = 0;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                string filter = instruction.Calls(modules) ? "Modules" : instruction.Calls(components) ? "Components"
                    : instruction.Calls(patents) ? "Patents" : instruction.Calls(resources) ? "Resources" : null;
                if (filter == null) continue;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(FeatureCatalogs), filter));
                matches++;
            }
            if (matches == 0) throw new InvalidOperationException("Missing feature catalog in " + __originalMethod);
        }

        private static List<ModuleType> Modules(List<ModuleType> types)
        {
            return types.FindAll(type => !FeatureSettings.Disabled(type));
        }

        private static ComponentType[] Components(ComponentType[] types)
        {
            return types == null ? null : Array.FindAll(types, type => !FeatureSettings.Disabled(type));
        }

        private static List<Tech> Patents(List<Tech> types)
        {
            return types.FindAll(type => !FeatureSettings.Disabled(type));
        }

        private static List<ResourceType> Resources(List<ResourceType> types)
        {
            return types.FindAll(type => !FeatureSettings.Disabled(type));
        }
    }

    // A visiting ship can already have stock saved before a switch changed.
    [HarmonyPatch(typeof(GuiMerchantWindow), "updateUi")]
    internal static class FilterSavedStock
    {
        private static readonly FieldInfo Patent = AccessTools.Field(typeof(ProductTech), "mTech");

        private static void Prefix(ProductAmounts ___mMerchantStockAmounts, ProductAmounts ___mBaseStockAmounts)
        {
            if (FeatureSettings.AllEnabled) return;
            Filter(___mMerchantStockAmounts);
            Filter(___mBaseStockAmounts);
        }

        private static void Filter(ProductAmounts stock)
        {
            var remove = new List<ProductAmount>();
            foreach (var amount in stock)
            {
                var product = amount.getProduct();
                var crate = product as ProductResource;
                if ((crate != null && FeatureSettings.Disabled(crate.getResourceType())) ||
                    (product is ProductTech && FeatureSettings.Disabled(Patent.GetValue(product))))
                    remove.Add(amount);
            }
            foreach (var amount in remove) stock.remove(amount.getProduct(), amount.getAmount());
        }
    }
}
