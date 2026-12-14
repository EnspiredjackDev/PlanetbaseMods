using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Module = Planetbase.Module;

namespace PlanetbaseTweaks
{
    internal static partial class TradingFleet
    {
        internal static readonly List<FleetShipState> Ships = new List<FleetShipState>();
        internal const float AssemblyDays = 2f;

        internal static FleetShipState Find(int id)
        {
            return Ships.Find(s => s.Id == id);
        }

        internal static FleetShipState FindNative(int id)
        {
            return Ships.Find(s => s.NativeShipId == id);
        }

        internal static Module Port(int id)
        {
            var port = Construction.find(id) as Module;
            return port != null && !port.isDestroyed() && port.getModuleType() is ModuleTypeTradingPort
                ? port : null;
        }

        internal static IEnumerable<Module> Ports()
        {
            // Native construction IDs remain stable across saves.
            var all = (List<Construction>)AccessTools.Field(typeof(Construction), "mConstructions").GetValue(null);
            return all.OfType<Module>().Where(p => !p.isDestroyed() && p.getModuleType() is ModuleTypeTradingPort);
        }

        internal static bool Operational(Module port)
        {
            return FeatureSettings.Fleet && port != null && !port.isDestroyed()
                && port.getModuleType() is ModuleTypeTradingPort && port.isOperational();
        }

        internal static FleetShipState AtPort(int id)
        {
            return Ships.Find(s => s.PortId == id && s.Phase != FleetPhase.Trading
                && s.Phase != FleetPhase.Waiting);
        }

        internal static bool HasShipbuilding()
        {
            return TechManager.getInstance().isAcquired(TechList.find<TechOrbitalShipbuilding>());
        }

        internal static List<TradeCargo> BuildRecipe()
        {
            return new List<TradeCargo> {
                Line(ResourceTypeList.find<RocketParts>(), 12),
                Line(ResourceTypeList.find<Metal>(), 10),
                Line(ResourceTypeList.find<Bioplastic>(), 6),
                Line(ResourceTypeList.find<Semiconductors>(), 8)
            };
        }

        internal static TradeCargo Line(ResourceType type, int count)
        {
            return new TradeCargo { Type = type.GetType().Name, Subtype = (int)ResourceSubtype.None,
                Count = count, UnitValue = type.getValue() };
        }

        internal static List<TradeCargo> Copy(IEnumerable<TradeCargo> source)
        {
            return source.Select(c => new TradeCargo { Type = c.Type, Subtype = c.Subtype,
                Count = c.Count, UnitValue = c.UnitValue, Durability = c.Durability,
                NativeDurability = c.NativeDurability }).ToList();
        }

        internal static string Name(FleetShipState ship)
        {
            return "Trader " + ship.Id;
        }

        internal static string Status(FleetShipState ship)
        {
            if (!FeatureSettings.Fleet) return "Trading fleet disabled";
            switch (ship.Phase)
            {
                case FleetPhase.LoadingParts: return "Delivering assembly materials";
                case FleetPhase.Building: return "Assembling: " + (ship.Progress * 100f).ToString("0") + "%";
                case FleetPhase.Docked: return "Ready for cargo";
                case FleetPhase.LoadingCargo: return "Loading cargo and fuel";
                case FleetPhase.Departing: return "Departing";
                case FleetPhase.Trading: return "Trading: " + (ship.Remaining /
                    EnvironmentManager.getInstance().getTime1Day()).ToString("0.0") + " days left";
                case FleetPhase.Waiting: return "Waiting in orbit for an available Trading Port";
                case FleetPhase.Landing: return "Returning";
                default: return "Unloading";
            }
        }
    }
}
