using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;

namespace PlanetbaseTweaks
{
    internal enum FleetPhase
    {
        LoadingParts, Building, Docked, LoadingCargo, Departing, Trading, Waiting, Landing, Unloading
    }

    // Persistent colony records outlive the local ship object during a voyage.
    internal sealed class FleetShipState
    {
        internal int Id;
        internal int NativeShipId = -1;
        internal int Style;
        internal int PortId = -1;
        internal FleetPhase Phase;
        internal float Progress;
        internal float Remaining;
        internal int Fuel = 2;
        internal int Commission = 20;
        internal string BuyType = "";
        internal int BuyPercent;
        // Null preserves the terms of already-dispatched pre-barter voyages.
        internal List<string> Preferences;
        // Kept separate from new receipts until takeoff so cancellation only refunds deliveries.
        internal List<TradeCargo> Retained = new List<TradeCargo>();
        internal int Seed;
        internal int Voyages;
        internal int Coins;
        internal string Report = "";
        internal List<TradeCargo> Cargo = new List<TradeCargo>();
        internal List<TradeCargo> Order = new List<TradeCargo>();
        internal int AboardCount
        {
            get
            {
                int count = 0;
                foreach (var line in Cargo) count += line.Count;
                foreach (var line in Retained) count += line.Count;
                return count;
            }
        }
        // Transient retry cadence; zero after load requests immediate reconciliation.
        internal float ReservationDelay;
    }

    // Kept independent of Unity so actual save-state round trips can be tested.
    internal static class TradingFleetSave
    {
        internal const string Key = "tweaks-trading-fleet";
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

        internal static void Write(XmlNode parent, IList<FleetShipState> ships)
        {
            // Stage a complete validated replacement before touching existing XML.
            var root = parent.OwnerDocument.CreateElement(Key);
            Set(root, "version", 1);
            var ids = new HashSet<int>();
            var nativeIds = new HashSet<int>();
            foreach (var ship in ships)
            {
                Validate(ship);
                if (!ids.Add(ship.Id) || (ship.NativeShipId >= 0 && !nativeIds.Add(ship.NativeShipId)))
                    throw new FormatException("Duplicate Trading Fleet ship identity.");
                var node = Node(root, "vessel");
                Set(node, "id", ship.Id);
                Set(node, "native-id", ship.NativeShipId);
                Set(node, "style", ship.Style);
                Set(node, "port", ship.PortId);
                Set(node, "phase", (int)ship.Phase);
                Set(node, "progress", ship.Progress);
                Set(node, "remaining", ship.Remaining);
                Set(node, "fuel", ship.Fuel);
                Set(node, "commission", ship.Commission);
                Set(node, "buy-type", ship.BuyType);
                Set(node, "buy-percent", ship.BuyPercent);
                if (ship.Preferences != null)
                    Set(node, "preferences", String.Join(",", ship.Preferences.ToArray()));
                if (ship.Retained.Count != 0)
                    WriteCargo(Node(node, "retained"), ship.Retained);
                Set(node, "seed", ship.Seed);
                Set(node, "voyages", ship.Voyages);
                Set(node, "coins", ship.Coins);
                Set(node, "report", ship.Report);
                WriteCargo(Node(node, "cargo"), ship.Cargo);
                WriteCargo(Node(node, "order"), ship.Order);
            }
            var previous = parent[Key];
            if (previous == null) parent.AppendChild(root);
            else parent.ReplaceChild(root, previous);
        }

        internal static List<FleetShipState> Read(XmlNode parent)
        {
            var result = new List<FleetShipState>();
            var root = parent == null ? null : parent[Key];
            if (root == null) return result; // Old saves contain no fleet.
            if (Int(root, "version") != 1)
                throw new FormatException("Unsupported Trading Fleet save version.");
            var ids = new HashSet<int>();
            var nativeIds = new HashSet<int>();
            foreach (XmlNode child in root.ChildNodes)
            {
                var node = child as XmlElement;
                if (node == null || node.Name != "vessel") continue;
                var ship = new FleetShipState {
                    Id = Int(node, "id"), NativeShipId = Int(node, "native-id"),
                    Style = Int(node, "style"), PortId = Int(node, "port"),
                    Phase = (FleetPhase)Int(node, "phase"),
                    Progress = Float(node, "progress"), Remaining = Float(node, "remaining"),
                    Fuel = Int(node, "fuel"), Commission = Int(node, "commission"),
                    BuyType = node.GetAttribute("buy-type"), BuyPercent = Int(node, "buy-percent"),
                    Seed = Int(node, "seed"), Voyages = Int(node, "voyages"),
                    Coins = Int(node, "coins"), Report = node.GetAttribute("report"),
                    Cargo = ReadCargo(node["cargo"]), Order = ReadCargo(node["order"])
                };
                if (node.HasAttribute("preferences"))
                    ship.Preferences = new List<string>(node.GetAttribute("preferences")
                        .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                if (node["retained"] != null) ship.Retained = ReadCargo(node["retained"]);
                Validate(ship);
                if (!ids.Add(ship.Id) || (ship.NativeShipId >= 0 && !nativeIds.Add(ship.NativeShipId)))
                    throw new FormatException("Duplicate Trading Fleet ship identity.");
                result.Add(ship);
            }
            return result;
        }

        private static void Validate(FleetShipState ship)
        {
            if (ship.Id < 0 || ship.NativeShipId < -1 || ship.PortId < -1
                || ship.Style < 0 || ship.Style > 5
                || !Enum.IsDefined(typeof(FleetPhase), ship.Phase)
                || !Finite(ship.Progress) || ship.Progress < 0 || ship.Progress > 1
                || !Finite(ship.Remaining) || ship.Remaining < 0
                || ship.Fuel < 1 || ship.Fuel > 6
                || ship.Commission < 0 || ship.Commission > 50
                || ship.BuyPercent < 0 || ship.BuyPercent > 100
                || ship.Voyages < 0 || ship.Coins < 0)
                throw new FormatException("Invalid Trading Fleet state; refusing to discard ship or cargo.");
            ValidateCargo(ship.Cargo);
            ValidateCargo(ship.Order);
            ValidateCargo(ship.Retained);
            if (ship.Retained.Count > 0)
            {
                int count = 0;
                foreach (var line in ship.Retained) count += line.Count;
                foreach (var line in ship.Order) count += line.Count;
                if (ship.Phase != FleetPhase.LoadingCargo || count > TradingMarket.Capacity + ship.Fuel)
                    throw new FormatException("Invalid retained Trading Fleet cargo.");
            }
        }

        private static void ValidateCargo(List<TradeCargo> cargo)
        {
            int count = 0;
            foreach (var line in cargo)
            {
                if (String.IsNullOrEmpty(line.Type) || line.Type.Length > 160
                    || line.Count < 1 || line.Count > 100 || line.UnitValue < 1
                    || !Finite(line.Durability) || line.Durability < 0 || line.Durability > 1
                    || line.NativeDurability < 0 || line.NativeDurability > 1)
                    throw new FormatException("Invalid Trading Fleet cargo.");
                count += line.Count;
                if (count > 100) throw new FormatException("Trading Fleet cargo exceeds safety limit.");
            }
        }

        private static void WriteCargo(XmlElement parent, List<TradeCargo> cargo)
        {
            foreach (var item in cargo)
            {
                var node = Node(parent, "item");
                Set(node, "type", item.Type);
                Set(node, "subtype", item.Subtype);
                Set(node, "count", item.Count);
                Set(node, "value", item.UnitValue);
                Set(node, "durability", item.Durability);
                Set(node, "native-durability", item.NativeDurability);
            }
        }

        private static List<TradeCargo> ReadCargo(XmlElement parent)
        {
            if (parent == null) throw new FormatException("Missing Trading Fleet manifest.");
            var result = new List<TradeCargo>();
            foreach (XmlNode child in parent.ChildNodes)
            {
                var node = child as XmlElement;
                if (node == null || node.Name != "item") continue;
                result.Add(new TradeCargo { Type = node.GetAttribute("type"),
                    Subtype = Int(node, "subtype"), Count = Int(node, "count"),
                    UnitValue = Int(node, "value"), Durability = Float(node, "durability"),
                    NativeDurability = node.HasAttribute("native-durability") ? Int(node, "native-durability") : 0 });
            }
            return result;
        }

        private static XmlElement Node(XmlNode parent, string name)
        {
            var node = parent.OwnerDocument.CreateElement(name);
            parent.AppendChild(node);
            return node;
        }

        private static void Set(XmlElement node, string name, object value)
        {
            var single = value is float;
            node.SetAttribute(name, single ? ((float)value).ToString("R", Culture)
                : Convert.ToString(value, Culture));
        }

        private static int Int(XmlElement node, string name)
        {
            return Int32.Parse(node.GetAttribute(name), NumberStyles.Integer, Culture);
        }

        private static float Float(XmlElement node, string name)
        {
            return Single.Parse(node.GetAttribute(name), NumberStyles.Float, Culture);
        }

        private static bool Finite(float value)
        {
            return !Single.IsNaN(value) && !Single.IsInfinity(value);
        }
    }
}
