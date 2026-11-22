using System.Globalization;
using System.Xml;

namespace PlanetbaseTweaks
{
    // Colony-wide earnings waiting for the next day boundary. No Unity state.
    internal sealed class MiningPayout
    {
        internal const string SaveKey = "tweaks-mining-payout";
        internal int PendingCoins { get; private set; }
        internal int Day { get; private set; }

        internal MiningPayout()
        {
            Day = -1;
        }

        internal void Add(int coins)
        {
            if (coins > 0)
                PendingCoins = checked(PendingCoins + coins);
        }

        internal int AdvanceToDay(int day)
        {
            if (Day < 0)
            {
                Day = day;
                return 0;
            }
            if (day <= Day)
                return 0;

            Day = day;
            int payout = PendingCoins;
            PendingCoins = 0;
            return payout;
        }

        internal void Write(XmlNode colony)
        {
            var node = colony.OwnerDocument.CreateElement(SaveKey);
            node.SetAttribute("day", Day.ToString(CultureInfo.InvariantCulture));
            node.SetAttribute("coins", PendingCoins.ToString(CultureInfo.InvariantCulture));
            var previous = colony[SaveKey];
            if (previous == null)
                colony.AppendChild(node);
            else
                colony.ReplaceChild(node, previous);
        }

        internal static MiningPayout Read(XmlNode colony)
        {
            var payout = new MiningPayout();
            var node = colony == null ? null : colony[SaveKey];
            int day, coins;
            if (node != null
                && int.TryParse(node.GetAttribute("day"), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out day) && day >= -1
                && int.TryParse(node.GetAttribute("coins"), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out coins) && coins >= 0)
            {
                payout.Day = day;
                payout.PendingCoins = coins;
            }
            return payout;
        }
    }
}
