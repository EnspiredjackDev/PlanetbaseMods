using System.Runtime.CompilerServices;
using Planetbase;

namespace PlanetbaseTweaks
{
    internal static class ReinforcedRobots
    {
        internal const string SaveKey = "tweaks-reinforced-robot";
        private sealed class Marker { }
        private static readonly ConditionalWeakTable<Bot, Marker> Reinforced = new ConditionalWeakTable<Bot, Marker>();

        internal static bool IsReinforced(Bot bot)
        {
            Marker marker;
            return bot != null && Reinforced.TryGetValue(bot, out marker);
        }

        internal static void Set(Bot bot, bool reinforced)
        {
            Reinforced.Remove(bot);
            if (reinforced)
                Reinforced.Add(bot, new Marker());
        }

        internal static void Mark(Bot bot)
        {
            Set(bot, true);
            ReinforcedArt.Armour(bot);
        }
    }
}
