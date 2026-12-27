using BepInEx.Configuration;
using System.Collections.Generic;

namespace PlanetbaseTweaks
{
    internal static class FeatureSettings
    {
        internal const string AirlockName = "Twin Airlock", OxygenName = "Oxygen Upgrades",
            SportsName = "Fitness and Colony Games", DatacenterName = "Datacenter",
            RobotsName = "Reinforced Robots", FleetName = "Trading Fleet",
            NuclearName = "Nuclear Power", CountdownName = "Telescope Countdowns",
            RaidsName = "Dynamic Intruder Raids";

        internal static readonly string[] Names = {
            AirlockName, OxygenName, SportsName, DatacenterName, RobotsName, FleetName, NuclearName, CountdownName, RaidsName
        };
        private static readonly Dictionary<string, ConfigEntry<bool>> Settings =
            new Dictionary<string, ConfigEntry<bool>>();
        private static readonly Dictionary<System.Type, string> Features = new Dictionary<System.Type, string>();
        private static readonly Dictionary<string, string> SavedTypes = new Dictionary<string, string>();
        internal static bool AllEnabled { get; private set; }

        internal static void Configure(ConfigFile config)
        {
            Register(AirlockName, typeof(ModuleTypeTwinAirlock));
            Register(DatacenterName, typeof(ModuleTypeDatacenter), typeof(ServerRack));
            Register(SportsName, typeof(TechSportsScience), typeof(YogaMat), typeof(PunchingBag),
                typeof(WeightBench), typeof(ExerciseBike), typeof(ClimbingWall), typeof(SportsTerminal), typeof(GravityChamber));
            Register(NuclearName, typeof(ModuleTypeUraniumMine), typeof(ModuleTypeNuclearPowerPlant),
                typeof(FuelRodProcessor), typeof(ReactorFuelHatch), typeof(Uranium), typeof(NuclearFuelRod), typeof(TechNuclearFission));
            Register(RobotsName, typeof(ReinforcedSemiconductors), typeof(ReinforcementFoundry),
                typeof(ReinforcedBotWorkshop), typeof(TechReinforcedRobotics));
            Register(FleetName, typeof(ModuleTypeTradingPort), typeof(RocketPartsWorkshop), typeof(SolidFuelPress),
                typeof(RocketParts), typeof(SolidRocketFuel), typeof(TechOrbitalShipbuilding), typeof(TechSolidPropellant));
            foreach (string name in Names)
                Settings.Add(name, config.Bind("Features", name, true, "Enable " + name + " in all colonies."));
            AllEnabled = System.Array.TrueForAll(Names, Enabled);
        }

        internal static bool Enabled(string name) { return Settings[name].Value; }
        internal static void Toggle(string name)
        {
            Settings[name].Value = !Enabled(name);
            AllEnabled = System.Array.TrueForAll(Names, Enabled);
        }
        internal static bool Airlock { get { return Enabled(AirlockName); } }
        internal static bool Oxygen { get { return Enabled(OxygenName); } }
        internal static bool Sports { get { return Enabled(SportsName); } }
        internal static bool Datacenter { get { return Enabled(DatacenterName); } }
        internal static bool Robots { get { return Enabled(RobotsName); } }
        internal static bool Fleet { get { return Enabled(FleetName); } }
        internal static bool Nuclear { get { return Enabled(NuclearName); } }
        internal static bool Countdowns { get { return Enabled(CountdownName); } }
        internal static bool Raids { get { return Enabled(RaidsName); } }

        private static void Register(string name, params System.Type[] types)
        {
            foreach (var type in types)
            {
                Features.Add(type, name);
                SavedTypes.Add(type.Name, name);
            }
        }

        internal static string SavedFeature(string type)
        {
            string name;
            return type != null && SavedTypes.TryGetValue(type, out name) ? name : null;
        }

        internal static bool Disabled(object type)
        {
            string name;
            return !AllEnabled && type != null && Features.TryGetValue(type.GetType(), out name) && !Enabled(name);
        }
    }
}
