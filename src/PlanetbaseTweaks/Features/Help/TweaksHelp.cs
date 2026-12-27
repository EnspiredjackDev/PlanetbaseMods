using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(HelpManager), "load")]
    internal static class TweaksHelp
    {
        internal const string Index = "tweaks-guide";
        internal const string Landing = "tweaks-landing", Airlock = "tweaks-airlock", Oxygen = "tweaks-oxygen";
        internal const string Warnings = "tweaks-warnings", Datacenter = "tweaks-datacenter", Robotics = "tweaks-robots";
        internal const string Nuclear = "tweaks-nuclear", Fleet = "tweaks-fleet", Voyages = "tweaks-voyages";
        internal const string Fitness = "tweaks-fitness", Games = "tweaks-games", Shadows = "tweaks-shadows";
        internal const string Raids = "tweaks-intruder-raids";

        private static readonly System.Reflection.FieldInfo Icon = AccessTools.Field(typeof(HelpItem), "mIcon");

        private static void Postfix(Dictionary<string, HelpItem> ___mItems)
        {
            var items = ___mItems;
            HelpItem home;
            if (!items.TryGetValue("help", out home) || items.ContainsKey(Index)) return;

            Add(items, Index, "Planetbase Tweaks", ResourceList.StaticIcons.Help, null,
                Landing, Airlock, Oxygen, Warnings, Raids, Datacenter, Robotics, Nuclear, Fleet, Voyages, Fitness, Games, Shadows);

            Add(items, Landing, "Landing Skip", ResourceList.StaticIcons.More,
                "Press Esc during the opening colony ship landing to finish the sequence. The ship lands and the starting crew and supplies are deployed as usual.",
                "colony_ship");
            Add(items, Airlock, "Twin Airlock", ModuleTypeList.find<ModuleTypeTwinAirlock>().getIcon(),
                "An interior structure with two separate pressure chambers. Two people can pass at once, including in opposite directions. Anyone else queues for a chamber.\n\n"
                + "Choose Twin Airlock in Build Interior. It costs 3 Metal and 3 Bioplastic and uses the same power and cycle time as an Airlock.",
                "Airlock");
            Add(items, Oxygen, "Oxygen Upgrades", ResourceList.StaticIcons.OxygenGeneration,
                "Reach 100 colonists to unlock upgrades. Select a finished Oxygen Generator and use its oxygen action to see the next level, its capacity, utility use and material requirements.\n\n"
                + "Colonists and Carrier Bots deliver materials when they become available. Then an Engineer or Constructor Bot installs the upgrade. The generator keeps running at its current level until installation finishes. Cancel an upgrade to release any delivered crates.\n\n"
                + "There are four upgrade levels. Installation takes 15, 20, 25 and 30 seconds of work. At maximum level a small generator supports 60 people and a large one supports 100. Allow 1 kW and 1 unit of water per 20 people of rated capacity.",
                "OxygenGenerator", "oxygen_flow");
            Add(items, Warnings, "Telescope Warnings", ModuleTypeList.find<ModuleTypeTelescope>().getIcon(),
                "When a Telescope detects a Sandstorm, Blizzard or Solar Flare, a countdown appears below the colony controls. The warning stays visible until the hazard starts, even after the original message disappears.\n\n"
                + "The countdown uses the current game speed. While paused it shows the remaining time at normal speed. A Solar Flare displays its earliest arrival and can wait for morning or for another hazard to end.",
                "Telescope", "sandstorm", "blizzard", "solar_flare");
            Add(items, Raids, FeatureSettings.RaidsName, ResourceList.StaticIcons.Intruder,
                "As your colony grows in size and Prestige, word of its success spreads. Most people who come here are looking for a new home or a short stay. Some have other plans.\n\n"
                + "Intruders can pass themselves off as Colonists or Visitors. If you have more than one landing site, they may even arrive on two ships at once.\n\n"
                + "Keep a Guard at the Security Console. A suspicious transmission can give your armed Guards time to reach the Airlocks before the passengers do. They'll still have to identify the intruders before opening fire.",
                "Guard", "Airlock", "security_controls");
            Add(items, Datacenter, "Datacenter", ModuleTypeList.find<ModuleTypeDatacenter>().getIcon(),
                "Build a Factory to unlock the Datacenter. In its Edit menu, place up to four Server Racks around the central aisle.\n\n"
                + "Each Server Rack earns 18–22 Coins per full colony day of powered operation. Completed cycles from all racks are paid together at the end of the colony day. Disabling a rack or losing power pauses its progress.\n\n"
                + "Allow 3 kW for the Datacenter and 8 kW for each active rack (35 kW with all four running).",
                "Factory", "Coins");
            var robotics = Add(items, Robotics, "Reinforced Bots", null,
                "Buy the Reinforced Robotics patent from a trader. In a Factory, build a Reinforcement Foundry. An Engineer combines one Semiconductor and one Metal to make a Reinforced Semiconductor.\n\n"
                + "In a Robotics Facility, build a Reinforced Bot Workshop. Each bot takes one Metal, one Bioplastic, one Semiconductor and one Reinforced Semiconductor. Constructor Bots and Driller Bots still require their usual patents.\n\n"
                + "Reinforced bots take 50% longer to assemble. They do the same jobs as ordinary bots and lose condition and integrity at half the usual rate. They still need repairs.\n\n"
                + "Once you have the patent or a reinforced bot, F2 shows normal / reinforced counts for each bot role.",
                "Factory", "RoboticsFacility", "bots");
            if (robotics != null) Icon.SetValue(robotics, TechReinforcedRobotics.CreateIcon(GuiStyles.UiColorMain));
            Add(items, Nuclear, "Nuclear Power", ModuleTypeList.find<ModuleTypeNuclearPowerPlant>().getIcon(),
                "Buy the Nuclear Fission patent. Build a Uranium Mine against a mountain after you have a Robotics Facility. Only Driller Bots can work the mine, which draws 6 kW and takes 600 seconds of work per unit.\n\n"
                + "In a Processing Plant, add a Fuel Rod Processor. An Engineer uses one Uranium and one Metal to make a Nuclear Fuel Rod. The processor draws 4 kW and takes 360 seconds of work per rod.\n\n"
                + "Once you have a Factory, connect a Nuclear Power Plant to the grid. A healthy reactor supplies 100 kW and uses 10 units of cooling water. Each rod lasts three full-power colony days. Carriers supply the fuel hatch automatically, and it holds one reserve rod.\n\n"
                + "Maintain the plant with Spares. Low condition halves output and fuel use. The reactor stops if fuel or cooling runs out, if its condition is critical, or if it is disabled. Keep backup power and water available for recovery.",
                "ProcessingPlant", "BotDriller", "Spares", "power_grid", "water_grid");
            HelpItem trade;
            var tradeIcon = items.TryGetValue("trading", out trade) ? trade.getIcon() : null;
            if (tradeIcon == null) tradeIcon = ResourceList.StaticIcons.Trade;
            Add(items, Fleet, "Trading Fleet", tradeIcon,
                "Build a Starport to unlock the Trading Port. Buy Orbital Shipbuilding and Solid Propellant from traders. Build a Rocket Parts Workshop and a Solid Fuel Press in a Factory. Engineers make rocket parts from two Metal, one Semiconductor and one Bioplastic. Fuel takes one Metal, one Bioplastic and one Medicinal Plant.\n\n"
                + "Select the Trading Port and choose Manage fleet, then Shipbuilding. A ship needs 12 Rocket Parts, 10 Metal, 6 Bioplastic and 8 Semiconductors. Assembly takes two powered colony days after delivery.\n\n"
                + "Your ships launch from Trading Ports and may return to any operational port with room. They wait in orbit if none is available. Visiting traders still use Landing Pads and Starports.",
                Voyages, "Starport", "Factory", "trading");
            Add(items, Voyages, "Trade Voyages", tradeIcon,
                "Select a docked ship in Manage fleet. Choose up to 30 units to export and 1–6 units of fuel. Each fuel unit buys one colony day of trading. Longer voyages improve the chance of a sale. Raising the selling commission pays more per sale and reduces the chance of selling.\n\n"
                + "Other colonies pay in Coins, goods or both. Under Preferred returns, choose which goods your trader should seek out. What they bring home depends on what other colonies have to offer. Dispatch starts loading; cancelling returns new deliveries.\n\n"
                + "Coins are credited on landing. Traded and unsold goods stay aboard. Open Manifest to unload individual stacks or everything. Dispatch again to sell whatever remains aboard with no extra hauling.",
                Fleet, "trading");
            Add(items, Fitness, "Fitness", ComponentTypeList.find<Treadmill>().getIcon(),
                "Use the Multi-Dome Edit menu to set up a gym. Treadmills and Exercise Bars train colonists, as do the Yoga Mat, Punching Bag, Weight Bench, Exercise Bike and Climbing Wall. The first two new pieces also fit in a small dome.\n\n"
                + "Select a colonist and use the treadmill action to see fitness, skills and titles. At 20, 50 and 75 fitness, colonists walk and work 5%, 10% and 15% faster. Athletic colonists also lose sleep 15% more slowly. Fitness and skills fade by 5 points per colony day.\n\n"
                + "Advanced Sports Science unlocks the Gravity Training Chamber for faster training.",
                Games, "MultiDome", "sleep", "morale");
            Add(items, Games, "Colony Games", ComponentTypeList.find<SportsTerminal>().getIcon(),
                "Colonists rotate through eligible one-day events at dawn. Select a Sports Terminal to start one yourself or turn off automatic scheduling colony-wide. In its dome, build two Treadmills for Running, two Weight Benches for Weightlifting or two Climbing Walls for Climbing. The Colony Olympics require a large dome with one of each.\n\n"
                + "Colonists enter by training on the event equipment for at least 15 seconds. Fitness, the relevant skill and up to 60 seconds of training determine the result. With two or more entrants, the winner gains a permanent title and all colonists gain 10 percentage points of morale.\n\n"
                + "Bar and Canteen screens show live events and help spectators recover morale faster. Disabling the terminal pauses its event. Allow two colony days between competitions.",
                Fitness, "MultiDome", "morale");
            Add(items, Shadows, "Distant Shadows", ResourceList.StaticIcons.Stats,
                "Large colonies may run more smoothly when zoomed out. Shadows from distant dome lights, equipment, crates and indoor characters fade with distance and return when you zoom in. Lighting, simulation and saved colonies are unchanged.\n\n"
                + "On Ultra, drag Shadow Distance in Settings left for performance or right for more detail. The default is 90. Move it all the way right to restore original shadows. Lower quality levels gray out the slider.");

            home.addLink(Index);
            Link(items, "OxygenGenerator", Oxygen);
            Link(items, "MultiDome", Fitness);
            Link(items, "Telescope", Warnings);
            Link(items, "security_controls", Raids);
            Link(items, "Airlock", Airlock);
            Link(items, "trading", Fleet);
            Link(items, "bots", Robotics);

            // Match the base guide's green emphasis for related topics.
            foreach (string id in items[Index].getLinks())
            {
                var page = items[id];
                var related = new List<HelpItem>();
                if (page.getLinks() != null)
                    foreach (string link in page.getLinks())
                    {
                        HelpItem item;
                        if (items.TryGetValue(link, out item)) related.Add(item);
                    }
                related.Sort((a, b) => b.getTitle().Length.CompareTo(a.getTitle().Length));
                page.highlight(related);
            }
        }

        internal static bool Visible(string id)
        {
            switch (id)
            {
                case Airlock: return FeatureSettings.Airlock;
                case Oxygen: return FeatureSettings.Oxygen;
                case Warnings: return FeatureSettings.Countdowns;
                case Raids: return FeatureSettings.Raids;
                case Datacenter: return FeatureSettings.Datacenter;
                case Robotics: return FeatureSettings.Robots;
                case Nuclear: return FeatureSettings.Nuclear;
                case Fleet: case Voyages: return FeatureSettings.Fleet;
                case Fitness: case Games: return FeatureSettings.Sports;
                default: return true;
            }
        }

        private static HelpItem Add(Dictionary<string, HelpItem> items, string id, string title, Texture2D icon,
            string text, params string[] links)
        {
            if (!Visible(id)) return null;
            var topic = new HelpItem(id, title, text);
            // HelpManager destroys the icons it owns on leaving the colony.
            if (icon != null) Icon.SetValue(topic, UnityEngine.Object.Instantiate(icon));
            if (links.Length > 0) topic.setLinksTitle(StringList.get("topics"));
            foreach (string link in links) if (Visible(link)) topic.addLink(link);
            items.Add(id, topic);
            return topic;
        }

        private static void Link(Dictionary<string, HelpItem> items, string from, string to)
        {
            HelpItem item;
            if (items.ContainsKey(to) && items.TryGetValue(from, out item)) item.addLink(to);
        }
    }

    [HarmonyPatch(typeof(GuiInfoPanel), MethodType.Constructor, new[] { typeof(Selectable) })]
    internal static class TweaksSelectionHelp
    {
        private static void Postfix(Selectable __0, ref HelpItem ___mHelpItem)
        {
            string topic = TopicFor(__0);
            if (topic == null || !TweaksHelp.Visible(topic)) return;
            var item = HelpManager.getInstance().findItem(topic);
            if (item != null) ___mHelpItem = item;
        }

        private static string TopicFor(Selectable selected)
        {
            var module = selected as Module;
            if (module != null)
            {
                var type = module.getModuleType();
                if (type is ModuleTypeTwinAirlock) return TweaksHelp.Airlock;
                if (type is ModuleTypeDatacenter) return TweaksHelp.Datacenter;
                if (type is ModuleTypeNuclearPowerPlant || type is ModuleTypeUraniumMine) return TweaksHelp.Nuclear;
                if (type is ModuleTypeTradingPort) return TweaksHelp.Fleet;
            }
            var component = selected as ConstructionComponent;
            if (component != null)
            {
                var type = component.getComponentType();
                if (type is ServerRack) return TweaksHelp.Datacenter;
                if (type is FuelRodProcessor || type is ReactorFuelHatch) return TweaksHelp.Nuclear;
                if (type is ReinforcementFoundry || type is ReinforcedBotWorkshop) return TweaksHelp.Robotics;
                if (type is RocketPartsWorkshop || type is SolidFuelPress) return TweaksHelp.Fleet;
                if (type is SportsTerminal) return TweaksHelp.Games;
                if (type is SportsEquipment) return TweaksHelp.Fitness;
            }
            var crate = selected as Resource;
            if (crate != null)
            {
                var type = crate.getResourceType();
                if (type is Uranium || type is NuclearFuelRod) return TweaksHelp.Nuclear;
                if (type is ReinforcedSemiconductors) return TweaksHelp.Robotics;
                if (type is RocketParts || type is SolidRocketFuel) return TweaksHelp.Fleet;
            }
            var bot = selected as Bot;
            if (bot != null && ReinforcedRobots.IsReinforced(bot)) return TweaksHelp.Robotics;
            if (selected is OwnedTradingShip) return TweaksHelp.Voyages;
            return null;
        }
    }
}
