using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using Module = Planetbase.Module;

namespace PlanetbaseTweaks
{
    internal static class SportsWorld
    {
        private static readonly System.Reflection.FieldInfo Items = AccessTools.Field(typeof(ConstructionComponent), "mComponents");
        private static readonly System.Reflection.FieldInfo People = AccessTools.Field(typeof(Character), "mCharacters");
        internal static List<ConstructionComponent> Components { get { return (List<ConstructionComponent>)Items.GetValue(null); } }
        internal static IEnumerable<Character> Residents { get { return ((List<Character>)People.GetValue(null)).Where(Fitness.Resident); } }
    }

    internal enum Meet { Running, Weightlifting, Climbing, Olympics, None }

    internal sealed class ColonyGames
    {
        internal static ColonyGames Current = new ColonyGames();
        internal static readonly string[] Names = { "Running", "Weightlifting", "Climbing", "Colony Olympics" };
        internal static readonly string[] Requirements = { "2 treadmills", "2 weight benches", "2 climbing walls", "Large dome, one of each" };
        internal const string Key = "tweaks-colony-games";
        internal Meet Event = Meet.None;
        internal bool Automatic = true;
        private bool wasNight;
        private int nextSport;
        private int hostId;
        private ConstructionComponent terminal;
        private readonly Dictionary<int,float> times = new Dictionary<int,float>();
        internal string LastResult = "";
        internal float Remaining, Cooldown;
        internal bool Live { get { return Event != Meet.None && terminal != null && terminal.isOperational(); } }
        internal int Entrants { get { return times.Values.Count(t => t >= 15); } }

        internal static bool Eligible(ConstructionComponent host, Meet meet)
        {
            if (!FeatureSettings.Sports || host == null || host.isDestroyed() || !(host.getComponentType() is SportsTerminal) || !host.isOperational()) return false;
            var dome = host.getParentConstruction() as Module;
            if (dome == null) return false;
            int running = 0, weights = 0, walls = 0;
            foreach (var item in dome.getComponents())
            {
                if (!item.isOperational()) continue;
                var t = item.getComponentType();
                if (t is Treadmill) running++;
                if (t is WeightBench) weights++;
                if (t is ClimbingWall) walls++;
            }
            switch (meet)
            {
                case Meet.Running: return running >= 2;
                case Meet.Weightlifting: return weights >= 2;
                case Meet.Climbing: return walls >= 2;
                case Meet.Olympics: return dome.getSizeIndex() == 2 && running * weights * walls > 0;
                default: return false;
            }
        }

        internal bool Start(ConstructionComponent host, Meet meet)
        {
            if (Event != Meet.None || Cooldown > 0 || !Eligible(host,meet)) return false;
            terminal = host;
            hostId = host.getId();
            Event = meet;
            nextSport = ((int)meet + 1) % Names.Length;
            Remaining = 1;
            times.Clear();
            return true;
        }
        private void Schedule()
        {
            var hosts = SportsWorld.Components.Where(i => i.getComponentType() is SportsTerminal).ToList();
            for (int offset = 0; offset < Names.Length; offset++)
            {
                var meet = (Meet)((nextSport + offset) % Names.Length);
                foreach (var host in hosts)
                    if (Start(host, meet)) return;
            }
        }
        internal bool Wants(Character c)
        {
            float time;
            return Live && (!times.TryGetValue(c.getId(),out time) || time < 15);
        }
        internal bool Accepts(ConstructionComponent item)
        {
            if (!Live || terminal.getParentConstruction() != item.getParentConstruction()) return false;
            var type = item.getComponentType();
            return (type is Treadmill && (Event == Meet.Running || Event == Meet.Olympics))
                || (type is WeightBench && (Event == Meet.Weightlifting || Event == Meet.Olympics))
                || (type is ClimbingWall && (Event == Meet.Climbing || Event == Meet.Olympics));
        }
        internal void Record(Character c, ConstructionComponent item, float seconds)
        {
            if (!Accepts(item)) return;
            float time;
            times.TryGetValue(c.getId(),out time);
            times[c.getId()] = Math.Min(60, time + seconds);
        }
        internal static bool BroadcastHere(ConstructionComponent screen)
        {
            var room = screen.getParentConstruction() as Module;
            return room != null && (room.getModuleType() is ModuleTypeBar || room.getModuleType() is ModuleTypeCanteen);
        }
        internal void Advance(float seconds)
        {
            if (seconds <= 0) return;
            var environment = EnvironmentManager.getInstance();
            bool night = !environment.isDay();
            bool dawn = wasNight && !night;
            wasNight = night;
            float days = seconds / environment.getTime1Day();
            if (Event == Meet.None)
            {
                Cooldown = Math.Max(0, Cooldown - days);
                if (Automatic && dawn && Cooldown == 0) Schedule();
                return;
            }
            if (terminal == null)
                terminal = SportsWorld.Components.Find(i => i.getId() == hostId && i.getComponentType() is SportsTerminal);
            if (terminal == null || terminal.isDestroyed()) { Finish(true); return; }
            if (!Live) return;
            Remaining -= days;
            if (Remaining <= 0) Finish(false);
        }
        private float Score(Character c)
        {
            var f = Fitness.For(c);
            float skill = Event == Meet.Running ? f.Cardio : Event == Meet.Weightlifting ? f.Strength
                : Event == Meet.Climbing ? f.Endurance : (f.Cardio + f.Strength + f.Endurance)/3;
            return .5f * f.Points + .5f * skill + times[c.getId()]/6;
        }
        private void Finish(bool cancelled)
        {
            var people = SportsWorld.Residents.ToList();
            var podium = people.Where(c => times.ContainsKey(c.getId()) && times[c.getId()] >= 15)
                .OrderByDescending(Score).ThenBy(c => c.getId()).ToList();
            string title = Names[(int)Event];
            LastResult = title + (cancelled ? " cancelled. Terminal removed." : " ended with fewer than two entrants.");
            if (!cancelled && podium.Count >= 2)
            {
                Fitness.For(podium[0]).Wins[(int)Event]++;
                LastResult = title + "  /  " + podium.Count + " entrants  /  +10% morale";
                for (int i = 0; i < Math.Min(3,podium.Count); i++)
                    LastResult += "\n" + (i+1) + ".  " + podium[i].getName() + "   " + podium[i].getSubtitle();
                foreach (var person in people) person.restoreStatus(CharacterIndicator.Morale, .1f);
            }
            string notice = !cancelled && podium.Count >= 2 ? title + " winner: " + podium[0].getName()
                + "  (" + podium.Count + " entrants, +10% morale)" : LastResult;
            Event = Meet.None;
            Remaining = 0;
            Cooldown = cancelled ? 0 : 2;
            times.Clear();
            terminal = null;
            MessageLog.getInstance().addMessage(new Message(notice, ComponentTypeList.find<SportsTerminal>().getIcon(), 0));
        }
        internal bool HasProgress
        {
            get { return !Automatic || Event != Meet.None || LastResult != "" || Cooldown > 0; }
        }
        internal void Save(XmlNode parent)
        {
            if (!HasProgress) return;
            var node = parent.OwnerDocument.CreateElement(Key);
            parent.AppendChild(node);
            node.SetAttribute("result",LastResult);
            if (!Automatic) node.SetAttribute("manual","true");
            node.SetAttribute("next",((Meet)nextSport).ToString());
            SportsSave.Put(node,"cooldown",Cooldown);
            if (Event == Meet.None) return;
            node.SetAttribute("event",Event.ToString());
            node.SetAttribute("terminal",hostId.ToString(CultureInfo.InvariantCulture));
            SportsSave.Put(node,"remaining",Remaining);
            foreach (var pair in times)
            {
                var entry = parent.OwnerDocument.CreateElement("entry");
                node.AppendChild(entry);
                entry.SetAttribute("id",pair.Key.ToString(CultureInfo.InvariantCulture));
                SportsSave.Put(entry,"seconds",pair.Value);
            }
        }
        internal static ColonyGames Read(XmlNode parent)
        {
            var games = new ColonyGames();
            var node = parent[Key];
            if (node == null) return games;
            games.LastResult = node.GetAttribute("result");
            games.Automatic = node.GetAttribute("manual") != "true";
            Meet next;
            if (Enum.TryParse(node.GetAttribute("next"),out next) && next >= 0 && next < Meet.None)
                games.nextSport = (int)next;
            games.Cooldown = SportsSave.Number(node,"cooldown",2);
            Meet meet;
            float remaining = SportsSave.Number(node,"remaining",1);
            int host;
            if (remaining <= 0 || games.Cooldown > 0 || !Enum.TryParse(node.GetAttribute("event"),out meet)
                || meet < 0 || meet >= Meet.None || !int.TryParse(node.GetAttribute("terminal"),out host) || host < 0) return games;
            games.hostId = host;
            games.Remaining = remaining;
            games.Event = meet;
            games.nextSport = ((int)meet + 1) % Names.Length;
            foreach (XmlElement entry in node.SelectNodes("entry"))
            {
                int id;
                if (int.TryParse(entry.GetAttribute("id"),out id) && id >= 0)
                    games.times[id] = SportsSave.Number(entry,"seconds",60);
            }
            return games;
        }
    }

    [HarmonyPatch(typeof(Construction), "updateAll")]
    internal static class UpdateGames
    {
        private static void Postfix(float __0)
        {
            if (!FeatureSettings.Sports) return;
            ColonyGames.Current.Advance(__0);
            SportsBroadcast.Update(ColonyGames.Current, __0);
        }
    }
    [HarmonyPatch(typeof(Colony), "serialize")]
    internal static class SaveGames
    {
        private static void Postfix(XmlNode rootNode, string name) { ColonyGames.Current.Save(rootNode[name]); }
    }
    [HarmonyPatch(typeof(Colony), "deserialize")]
    internal static class LoadGames
    {
        private static void Postfix(XmlNode node)
        {
            ColonyGames.Current = ColonyGames.Read(node);
        }
    }
    [HarmonyPatch(typeof(GameStateGame), "destroy")]
    internal static class ClearGames
    {
        private static void Postfix()
        {
            SportsBroadcast.Clear();
            ColonyGames.Current = new ColonyGames();
        }
    }
}
