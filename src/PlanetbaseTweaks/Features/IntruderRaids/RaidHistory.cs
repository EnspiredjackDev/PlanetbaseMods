using System;
using System.Xml;

namespace PlanetbaseTweaks
{
    // One colony, one encounter. A second ship shares the same headcount and outcome.
    internal sealed class RaidHistory
    {
        internal const string Key = "tweaks-intruder-raids";
        internal const int Major = 15, Assault = 19;
        internal int Defences, Recovery, Losses, Population;
        internal double SafeUntil, WatchUntil;
        internal int Primary, Escort, Total;
        internal bool Active { get { return Population > 0; } }
        internal bool Inbound { get { return Primary > 0 || Escort > 0; } }

        internal int Limit(int people, float prestige, int armed, double now)
        {
            if (Defences < 2 || Recovery > 0 || now < SafeUntil || Active || Inbound) return 0;
            int ceiling = people >= 400 && prestige >= 950 ? 25
                        : people >= 300 && prestige >= 850 ? 20
                        : people >= 250 && prestige >= 750 ? 18
                        : people >= 175 && prestige >= 600 ? 15
                        : people >= 100 && prestige >= 450 ? 12 : 0;
            return Math.Min(ceiling, Math.Min(armed / 3, 10 + 2 * (Defences - 1)));
        }

        // Zero keeps the game's own roll, including any planet or challenge modifiers.
        internal static int Roll(int limit, int percentile, Func<int,int,int> range)
        {
            if (limit < 11 || percentile < 55) return 0;
            if (percentile >= 97 && limit >= Assault) return range(Assault, limit + 1);
            if (percentile >= 85 && limit >= Major) return range(Major, Math.Min(19, limit + 1));
            return range(11, Math.Min(15, limit + 1));
        }

        internal int Land(int id, int vanilla, int people, bool enhance)
        {
            bool escort = id == Escort && Escort > 0;
            bool primary = id == Primary && Primary > 0;
            bool split = Escort > 0 || Active;
            if (primary) Primary = 0;
            if (escort) Escort = 0;
            // If one half has already landed, cancelling the rest must never
            // produce another vanilla wave or forfeit the recovery period.
            if (!enhance && (primary || escort) && Active) return 0;
            if (!enhance) { Total = 0; WatchUntil = 0; }

            int count = vanilla;
            if (escort) count = Total / 2;
            if (primary && Total > 0)
                count = split ? Total - Total / 2 : Math.Max(vanilla, Total);
            if (count > 0 && !Active) Population = people;
            return count;
        }

        internal void Finish()
        {
            if (!Active || Inbound) return;
            if (Losses >= 3 && Losses * 50L >= Population)
            {
                Recovery = 2;
                Defences = Math.Max(0, Defences - 2);
            }
            else
            {
                Defences = Math.Min(9, Defences + 1);
                Recovery = Total >= Major ? 1 : Math.Max(0, Recovery - 1);
            }
            Population = Losses = Total = 0;
            WatchUntil = 0;
        }

        internal void Write(XmlNode colony)
        {
            var node = colony.OwnerDocument.CreateElement(Key);
            node.SetAttribute("defences", XmlConvert.ToString(Defences));
            node.SetAttribute("recovery", XmlConvert.ToString(Recovery));
            node.SetAttribute("safe-until", XmlConvert.ToString(SafeUntil));
            if (WatchUntil > 0) node.SetAttribute("watch-until", XmlConvert.ToString(WatchUntil));
            node.SetAttribute("population", XmlConvert.ToString(Population));
            node.SetAttribute("losses", XmlConvert.ToString(Losses));
            node.SetAttribute("primary", XmlConvert.ToString(Primary));
            node.SetAttribute("escort", XmlConvert.ToString(Escort));
            node.SetAttribute("total", XmlConvert.ToString(Total));
            colony.AppendChild(node);
        }

        internal static RaidHistory Read(XmlNode colony)
        {
            var state = new RaidHistory();
            var node = colony == null ? null : colony[Key];
            if (node == null) return state;
            state.Defences = Number(node, "defences", 9);
            state.Recovery = Number(node, "recovery", 2);
            state.Population = Number(node, "population");
            state.Losses = Number(node, "losses");
            state.Primary = Number(node, "primary");
            state.Escort = Number(node, "escort");
            state.Total = Number(node, "total", 25);
            state.SafeUntil = Time(node, "safe-until");
            if (state.Total >= Major && (state.Inbound || state.Active))
                state.WatchUntil = Time(node, "watch-until");
            return state;
        }

        private static double Time(XmlElement node, string key)
        {
            double until;
            return double.TryParse(node.GetAttribute(key), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out until) && until > 0 && !double.IsInfinity(until)
                ? until : 0;
        }

        private static int Number(XmlElement node, string key, int max = int.MaxValue)
        {
            int value;
            return int.TryParse(node.GetAttribute(key), out value) && value >= 0 && value <= max ? value : 0;
        }
    }
}
