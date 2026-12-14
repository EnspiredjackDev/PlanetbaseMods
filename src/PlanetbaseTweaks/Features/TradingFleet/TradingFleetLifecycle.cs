using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using UnityEngine;
using Module = Planetbase.Module;

namespace PlanetbaseTweaks
{
    internal static partial class TradingFleet
    {
        internal static OwnedTradingShip Native(FleetShipState ship)
        {
            return ship.NativeShipId < 0 ? null : Ship.find(ship.NativeShipId) as OwnedTradingShip;
        }

        internal static bool Tradeable(ResourceType type)
        {
            return type != null && !FeatureSettings.Disabled(type)
                && !type.isInmaterial() && type.getValue() > 0;
        }

        internal static string Build(Module port)
        {
            if (!HasShipbuilding()) return "Acquire the Orbital Shipbuilding patent first.";
            if (!Operational(port)) return "The Trading Port must be built, enabled and powered.";
            if (AtPort(port.getId()) != null || port.getTargeterCount() > 0)
                return "This Trading Port is occupied.";
            var ship = new FleetShipState {
                Id = IdGenerator.getInstance().generate(),
                Style = UnityEngine.Random.Range(0, OwnedTradingShip.StyleCount),
                Seed = UnityEngine.Random.Range(1, Int32.MaxValue),
                PortId = port.getId(), Phase = FleetPhase.LoadingParts, Order = BuildRecipe()
            };
            Ships.Add(ship);
            OwnedTradingShip.CreateDocked(ship, port);
            TradingCargo.Begin(ship);
            return null;
        }

        internal static bool TradeGood(ResourceType type)
        {
            return Tradeable(type) && !(type is SolidRocketFuel);
        }

        internal static string Dispatch(FleetShipState ship, List<TradeCargo> exports,
            int fuel, int commission, List<string> preferences)
        {
            if (ship == null || !Ships.Contains(ship) || ship.Phase != FleetPhase.Docked)
                return "Select a docked ship that is ready for cargo.";
            if (!Operational(Port(ship.PortId)) || Native(ship) == null)
                return "The ship needs an operational Trading Port.";
            if (fuel < TradingMarket.MinFuel || fuel > TradingMarket.MaxFuel
                || commission < 0 || commission > 50 || commission % 5 != 0)
                return "Choose 1–6 fuel and 0–50% commission.";
            if (preferences == null || preferences.Any(p => !TradeGood(ResourceTypeList.find(p))))
                return "Review your preferred goods.";
            if (exports == null || exports.Count > TradingMarket.Capacity)
                return "Choose export cargo first.";
            var order = new List<TradeCargo>();
            int count = ship.Cargo.Sum(c => c.Count);
            if (count > TradingMarket.Capacity || ship.Cargo.Any(c => !TradeGood(ResourceTypeList.find(c.Type))))
                return "Unload invalid cargo or spare fuel before dispatch.";
            foreach (var item in exports)
            {
                if (item == null || item.Count < 0 || item.Count > TradingMarket.Capacity)
                    return "Invalid cargo quantity.";
                if (item.Count == 0) continue;
                var type = ResourceTypeList.find(item.Type);
                if (!TradeGood(type))
                    return "Choose physical export goods; reserve rocket fuel in the fuel selector.";
                count += item.Count;
                if (count > TradingMarket.Capacity) return "The hold takes at most 30 units.";
                // Use native prices and actual delivered subtypes, never UI-supplied values.
                var existing = order.Find(c => c.Type == item.Type);
                if (existing == null) order.Add(Line(type, item.Count));
                else existing.Count += item.Count;
            }
            if (count == 0) return "Choose at least one unit of export cargo.";
            order.Add(Line(ResourceTypeList.find<SolidRocketFuel>(), fuel));
            // Dispatch reserves only currently available goods; assembly can wait
            // for manufacturing. Once reserved, carriers handle the physical move.
            var stock = Resource.calculateTradeableCounts();
            foreach (var item in order)
                if (stock.getAmount(ResourceTypeList.find(item.Type)) < item.Count)
                    return "Not enough available " + ResourceTypeList.find(item.Type).getNamePlural() + ".";
            ship.Fuel = fuel;
            ship.Commission = commission;
            ship.Preferences = new List<string>(preferences);
            ship.BuyType = "";
            ship.BuyPercent = 0;
            ship.Retained = ship.Cargo;
            ship.Cargo = new List<TradeCargo>();
            ship.Order = order;
            ship.Phase = FleetPhase.LoadingCargo;
            TradingCargo.Begin(ship);
            return null;
        }

        internal static string Cancel(FleetShipState ship)
        {
            if (!FeatureSettings.Fleet) return "Trading fleet disabled.";
            if (ship == null || !Ships.Contains(ship)
                || (ship.Phase != FleetPhase.LoadingCargo && ship.Phase != FleetPhase.LoadingParts))
                return "Only a loading order can be cancelled.";
            var port = Port(ship.PortId);
            if (port == null || Native(ship) == null)
                return "Wait until a Trading Port is available to return the loaded materials.";
            bool assembly = ship.Phase == FleetPhase.LoadingParts;
            TradingCargo.Cancel(ship);
            ReturnGoods(ship, 100);
            if (ship.Cargo.Count > 0)
                return "Some cargo could not be returned; the ship retains it for recovery.";
            ship.Order.Clear();
            if (assembly)
            {
                var native = Native(ship);
                Ships.Remove(ship); // Destruction callback cannot resurrect a cancelled frame.
                if (native != null) native.destroy();
            }
            else
            {
                ship.Cargo = ship.Retained;
                ship.Retained = new List<TradeCargo>();
                ship.Phase = FleetPhase.Docked;
                ship.Report = "Loading cancelled; delivered goods returned at the port.";
            }
            return null;
        }

        internal static void Tick(float timeStep)
        {
            if (!FeatureSettings.Fleet || timeStep <= 0 || Single.IsNaN(timeStep)
                || Single.IsInfinity(timeStep)) return;
            foreach (var ship in Ships.ToArray())
            {
                if (ship.Phase == FleetPhase.Trading)
                {
                    ship.Remaining = Mathf.Max(0f, ship.Remaining - timeStep);
                    if (ship.Remaining <= 0) CompleteVoyage(ship);
                    continue;
                }
                if (ship.Phase == FleetPhase.Waiting)
                {
                    var arrival = FreePort();
                    if (arrival != null && !DisasterManager.getInstance().anyInProgress())
                    {
                        ship.Phase = FleetPhase.Landing;
                        OwnedTradingShip.CreateLanding(ship, arrival);
                    }
                    continue;
                }
                var port = Port(ship.PortId);
                if (Native(ship) == null)
                {
                    // An unbuilt frame or grounded vessel retains its delivered
                    // materials/progress if its former port was destroyed.
                    var replacement = FreePort();
                    if (replacement == null) continue;
                    OwnedTradingShip.CreateDocked(ship, replacement);
                    port = replacement;
                    if (ship.Phase == FleetPhase.LoadingParts || ship.Phase == FleetPhase.LoadingCargo)
                        TradingCargo.Begin(ship);
                }
                if (!Operational(port))
                {
                    if ((ship.Phase == FleetPhase.LoadingParts || ship.Phase == FleetPhase.LoadingCargo)
                        && Native(ship).getNeededProducts() != null)
                        TradingCargo.Cancel(ship);
                    continue;
                }
                switch (ship.Phase)
                {
                    case FleetPhase.LoadingParts:
                    case FleetPhase.LoadingCargo:
                        ship.ReservationDelay -= timeStep;
                        if (ship.ReservationDelay <= 0f)
                        {
                            TradingCargo.Reconcile(ship);
                            ship.ReservationDelay = 1f;
                        }
                        if (TradingCargo.IsComplete(ship))
                        {
                            TradingCargo.Cancel(ship);
                            if (ship.Phase == FleetPhase.LoadingParts)
                            {
                                ship.Cargo.Clear();
                                ship.Order.Clear();
                                ship.Phase = FleetPhase.Building;
                                ship.Progress = 0f;
                            }
                            else StartVoyage(ship);
                        }
                        break;
                    case FleetPhase.Building:
                        ship.Progress = Mathf.Min(1f, ship.Progress + timeStep /
                            (AssemblyDays * EnvironmentManager.getInstance().getTime1Day()));
                        if (ship.Progress >= 1f)
                        {
                            ship.Phase = FleetPhase.Docked;
                            ship.Report = "Assembly complete. Choose cargo and fuel for the first voyage.";
                        }
                        break;
                    case FleetPhase.Unloading:
                        if (!Native(ship).isLanded()) break;
                        if (ship.Coins > 0)
                        {
                            Resource.addInmaterialResource(new ResourceAmount(
                                ResourceTypeList.find<Coins>(), ship.Coins));
                            ship.Coins = 0;
                        }
                        ship.Phase = FleetPhase.Docked;
                        break;
                }
            }
        }

        private static Module FreePort()
        {
            return Ports().FirstOrDefault(p => Operational(p) && p.getTargeterCount() == 0
                && AtPort(p.getId()) == null);
        }

        internal static string Unload(FleetShipState ship, TradeCargo selected)
        {
            if (!Ships.Contains(ship) || ship.Phase != FleetPhase.Docked
                || !Operational(Port(ship.PortId)) || Native(ship) == null || !Native(ship).isLanded())
                return "Unloading requires a docked ship at an operational Trading Port.";
            int index = selected == null ? 0 : ship.Cargo.IndexOf(selected);
            if (index < 0 || ship.Cargo.Count == 0) return "That cargo is no longer aboard.";
            int units = selected == null ? ship.Cargo.Sum(c => c.Count) : selected.Count;
            if (index > 0)
            {
                ship.Cargo.RemoveAt(index);
                ship.Cargo.Insert(0, selected);
            }
            ReturnGoods(ship, units);
            return (selected == null ? ship.Cargo.Count == 0 : selected.Count == 0)
                ? null : "Unloading stopped. Remaining goods are still aboard.";
        }

        private static void ReturnGoods(FleetShipState ship, int maximum)
        {
            var native = Native(ship);
            if (native == null) return;
            // Lay crates outside the native ship's navigation blocker, where
            // carriers can collect them even while the vessel stays docked.
            for (int unit = 0; unit < maximum && ship.Cargo.Count > 0; unit++)
            {
                int index = ship.Cargo.Sum(c => c.Count);
                float angle = index * 2.39996323f;
                float radius = native.getRadius() + 1.8f + (index % 3) * .7f;
                var position = native.getPosition() + new Vector3(
                    Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                position.y = TerrainGenerator.getInstance().getFloorHeight();
                if (TradingCargo.ReturnCargo(ship, position, 1) == 0) break;
            }
        }

        private static void StartVoyage(FleetShipState ship)
        {
            int fuel = ship.Cargo.Where(c => c.Type == typeof(SolidRocketFuel).Name).Sum(c => c.Count);
            if (fuel != ship.Fuel) throw new InvalidOperationException("Trading Fleet fuel manifest mismatch.");
            ship.Cargo.RemoveAll(c => c.Type == typeof(SolidRocketFuel).Name);
            ship.Cargo.AddRange(ship.Retained);
            ship.Retained.Clear();
            ship.Order.Clear();
            ship.Remaining = ship.Fuel * EnvironmentManager.getInstance().getTime1Day();
            ship.Phase = FleetPhase.Departing;
            Native(ship).BeginDeparture();
        }

        internal static TradeQuote Quote(FleetShipState ship, int seed)
        {
            Predicate<string> canSell = name => !FeatureSettings.Disabled(ResourceTypeList.find(name));
            if (ship.Preferences != null)
            {
                var offers = new List<TradeCargo>();
                foreach (var type in ResourceTypeList.get().Where(TradeGood))
                {
                    var offer = Line(type, 1);
                    // Match Resource.create's food defaults even when resold without unloading.
                    if (type is Vegetables) offer.Subtype = (int)ResourceSubtype.Tomatoes;
                    if (type is Meal) offer.Subtype = (int)ResourceSubtype.Basic;
                    if (type is Vitromeat) offer.Subtype = (int)ResourceSubtype.Chicken;
                    offers.Add(offer);
                }
                return TradingMarket.Barter(ship.Cargo, ship.Fuel, ship.Commission, seed,
                    offers, ship.Preferences, canSell);
            }
            var target = String.IsNullOrEmpty(ship.BuyType) ? null : ResourceTypeList.find(ship.BuyType);
            return TradingMarket.Resolve(ship.Cargo, ship.Fuel, ship.Commission, seed, ship.BuyType,
                Tradeable(target) ? target.getValue() : 0, ship.BuyPercent, canSell);
        }

        private static void CompleteVoyage(FleetShipState ship)
        {
            var quote = Quote(ship, unchecked(ship.Seed + ship.Voyages * 104729));
            // Resolve once, store the result before requesting a landing. Reloads
            // during waiting/landing/unloading do not run the market again.
            ship.Cargo = quote.Cargo;
            ship.Coins = quote.Coins;
            ship.Voyages++;
            ship.Remaining = 0;
            ship.Phase = FleetPhase.Waiting;
            ship.Report = "Voyage " + ship.Voyages + ": sold " + quote.Sold + " units worth "
                + quote.Gross + " coins. Return: " + quote.Coins + " coins and "
                + ship.Cargo.Sum(c => c.Count) + " units of traded and unsold goods.";
        }

        internal static void OnLanded(FleetShipState ship)
        {
            if (ship.Phase == FleetPhase.Landing)
                ship.Phase = FleetPhase.Unloading;
        }

        internal static void OnDeparted(FleetShipState ship)
        {
            ship.NativeShipId = -1;
            ship.PortId = -1;
            if (ship.Phase == FleetPhase.Departing)
                ship.Phase = FleetPhase.Trading;
        }

        internal static void OnPortLost(FleetShipState ship)
        {
            TradingCargo.Cancel(ship);
            ship.NativeShipId = -1;
            ship.PortId = -1;
            if (ship.Phase == FleetPhase.Departing) ship.Phase = FleetPhase.Trading;
            else if (ship.Phase == FleetPhase.Landing || ship.Phase == FleetPhase.Unloading)
                ship.Phase = FleetPhase.Waiting;
        }
    }

    [HarmonyPatch(typeof(Ship), "updateAll")]
    internal static class TradingFleetUpdate
    {
        // Native ship callbacks must settle before another port is assigned.
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(float timeStep)
        {
            TradingFleet.Tick(timeStep);
        }
    }

    [HarmonyPatch(typeof(Colony), "serialize")]
    internal static class TradingFleetSerialize
    {
        private static void Postfix(XmlNode rootNode, string name)
        {
            TradingFleetSave.Write(rootNode[name], TradingFleet.Ships);
        }
    }

    [HarmonyPatch(typeof(Colony), "deserialize")]
    internal static class TradingFleetDeserialize
    {
        private static void Postfix(XmlNode node)
        {
            var ships = TradingFleetSave.Read(node);
            TradingFleet.Ships.Clear();
            TradingFleet.Ships.AddRange(ships);
        }
    }

    [HarmonyPatch(typeof(GameStateGame), "destroy")]
    internal static class TradingFleetReset
    {
        private static void Postfix()
        {
            TradingFleet.Ships.Clear();
        }
    }
}
