using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using System.Reflection;
using Module = Planetbase.Module;

namespace PlanetbaseTweaks
{
    internal static class OxygenMaterials
    {
        private static readonly FieldInfo ByType = AccessTools.Field(typeof(Resource), "mTypeResources");

        internal static ResourceAmount[] Cost(Module module, int targetLevel)
        {
            bool small = module.getSizeIndex() == 0;
            int multiplier = 1 << (targetLevel - 1);
            return new[] {
                new ResourceAmount(ResourceTypeList.find<Metal>(), (small ? 3 : 5) * multiplier),
                new ResourceAmount(ResourceTypeList.find<Bioplastic>(), (small ? 2 : 3) * multiplier),
                new ResourceAmount(ResourceTypeList.find<Semiconductors>(), (small ? 1 : 2) * multiplier)
            };
        }

        private static bool Available(Resource crate)
        {
            if (crate.isDestroyed() || crate.isTraded() || crate.isEmbedded()
                || crate.anyTargeters() || crate.anyInteractions()) return false;
            if (crate.getState() == Resource.State.Stored) return true;
            return crate.getState() == Resource.State.Idle && (crate.getLocation() == Location.Interior
                || (crate.getLocation() == Location.Exterior && NavigationGraph.isExteriorLocationReachable(crate.getPosition())));
        }

        // This is an estimate for the window only. The game's hauling rules
        // choose and reserve actual crates as they become available.
        internal static int AvailableCount(ResourceType type)
        {
            var stock = (Dictionary<ResourceType, List<Resource>>)ByType.GetValue(null);
            List<Resource> crates;
            if (!stock.TryGetValue(type, out crates)) return 0;
            int count = 0;
            foreach (var crate in crates)
                if (Available(crate)) count++;
            return count;
        }
    }
}
