using HarmonyLib;
using Planetbase;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // A warning orders a short watch inside the base. The normal guard AI still
    // owns identification and combat. Only the watch deadline survives a load.
    [HarmonyPatch]
    internal static class GuardResponse
    {
        private const int TeamSize = 6, MaxResponders = 16;
        private static readonly System.Reflection.FieldInfo Pad = AccessTools.Field(typeof(LandingShip), "mTargetModule");
        private static readonly Dictionary<Character, Target> Orders = new Dictionary<Character, Target>();

        internal static void Reset() { Orders.Clear(); }

        private static bool Available(Character guard)
        {
            return !guard.isDestroyed() && !guard.isDead() && !guard.isKo()
                && guard.getLocation() == Location.Interior && guard.hasStatusFlag(Character.StatusFlagArmed)
                && !guard.anyInteractions() && !guard.isLoaded() && guard.isFitForWork();
        }

        private static bool Running(Character guard)
        {
            Target order;
            return Orders.Count > 0 && Orders.TryGetValue(guard, out order) && guard.getTarget() == order;
        }

        // Match the native pursuit animation and 1.5x pace. A new target, even
        // another trip to the same room, immediately ends both effects.
        [HarmonyPostfix, HarmonyPatch(typeof(Character), "getWalkAnimationType")]
        private static void Run(Character __instance, ref CharacterAnimationType __result)
        {
            if (Running(__instance)) __result = CharacterAnimationType.Run;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Character), "updateWalkingSpeed")]
        private static void Speed(Character __instance, ref float ___mCurrentSpeed)
        {
            if (Running(__instance)) ___mCurrentSpeed *= 1.5f;
        }

        // Keep the second entrance covered if the first one comes under fire.
        // Local contact or the player's red alert takes precedence.
        private static bool Contact(Character guard)
        {
            return Human.findNearestDetectedIntruder(guard, int.MaxValue,
                SecurityManager.getInstance().getAlertState() == AlertState.RedAlert ? 600f : 25f) != null;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(AiRuleGoAttackIntruder), "update")]
        private static bool Hold(Character character, ref bool __result)
        {
            Target order;
            if (Orders.Count == 0 || !Orders.TryGetValue(character, out order)
                || character.getCurrentConstruction() != order.getSelectable()
                || !Available(character) || Contact(character)) return true;
            __result = true;
            return false;
        }

        private static bool Passable(Construction room)
        {
            return room != null && !room.isDestroyed() && room.isBuilt() && !room.isLocked()
                && room.getLocation() == Location.Interior && room.isBreathable() && !room.isExtremelyDamaged();
        }

        private static void AddEntrance(HashSet<Module> rooms, Module airlock)
        {
            if (!Passable(airlock) || !airlock.hasFlag(ModuleType.FlagAirlock) || !airlock.isOperational()) return;
            for (int i = 0; i < airlock.getLinkCount(); i++)
            {
                if (!Passable(airlock.getLink(i))) continue;
                var room = airlock.getLinkedModule(i);
                if (Passable(room) && !room.hasFlag(ModuleType.FlagAirlock)) rooms.Add(room);
            }
        }

        private static void Predict(HashSet<Module> rooms, int id, Character guard)
        {
            var ship = id > 0 ? Ship.find(id) as LandingShip : null;
            var pad = ship == null ? null : Pad.GetValue(ship) as Module;
            if (pad != null && !pad.isDestroyed())
                AddEntrance(rooms, Module.findClosestAirlock(guard, pad.getPosition()));
        }

        private static HashSet<Module> Entrances(RaidHistory raid, double now, List<Character> guards)
        {
            var rooms = new HashSet<Module>();
            if (!FeatureSettings.Raids || now >= raid.WatchUntil || now < raid.SafeUntil
                || guards == null || guards.Count == 0)
            {
                raid.WatchUntil = 0;
                return rooms;
            }
            Predict(rooms, raid.Primary, guards[0]);
            Predict(rooms, raid.Escort, guards[0]);

            // Queues can divert passengers to other entrances after landing.
            // Follow only exterior approaches, never a disguised guest indoors.
            bool outside = false;
            var arrivals = Character.getSpecializationCharacters(SpecializationList.IntruderInstance);
            if (raid.Active && arrivals != null)
                foreach (var guest in arrivals)
                {
                    if (guest.isDead() || guest.getLocation() != Location.Exterior) continue;
                    outside = true;
                    var cycle = guest.getFirstInteraction() as InteractionAirlock;
                    var door = cycle == null ? guest.getTargetConstruction() : cycle.getAirlock();
                    AddEntrance(rooms, door as Module ?? Module.findClosestAirlock(guest, guest.getPosition()));
                }
            if (!raid.Inbound && !outside) raid.WatchUntil = 0;
            return rooms;
        }

        internal static void Update(RaidHistory raid, double now)
        {
            if (raid.WatchUntil == 0 && Orders.Count == 0) return;
            var guards = Character.getSpecializationCharacters(SpecializationList.find<Guard>());
            var rooms = Entrances(raid, now, guards);
            foreach (var guard in new List<Character>(Orders.Keys))
            {
                var room = Orders[guard].getSelectable() as Module;
                if (rooms.Contains(room) && Available(guard) && !Contact(guard)
                    && (Running(guard) || (guard.isFree() && guard.getCurrentConstruction() == room))) continue;
                if (!guard.isDestroyed() && Running(guard) && guard.getState() == Character.State.Walking && !guard.anyInteractions())
                    guard.setIdle();
                Orders.Remove(guard);
            }
            if (rooms.Count == 0) return;

            var ready = guards.FindAll(g => !Orders.ContainsKey(g) && Available(g)
                && (g.isFree() || (g.getState() == Character.State.Walking && g.getCurrentAiRule() is AiRuleWanderInterior))
                && Human.findNearestDetectedIntruder(g) == null);
            if (ready.Count > 0 && Orders.Count < MaxResponders) Dispatch(ready, rooms);
        }

        // Search outwards from all posts together. Give each entrance first
        // pick of guards in its own part of the colony, even if teams are small.
        private static void Dispatch(List<Character> ready, HashSet<Module> rooms)
        {
            var needed = new Dictionary<Module, int>();
            var nearest = new Dictionary<Construction, Module>();
            var queue = new Queue<Construction>();
            foreach (var room in rooms)
            {
                needed[room] = TeamSize;
                nearest[room] = room;
                queue.Enqueue(room);
            }
            foreach (var order in Orders.Values) needed[(Module)order.getSelectable()]--;

            while (queue.Count > 0 && ready.Count > 0 && Orders.Count < MaxResponders)
            {
                var here = queue.Dequeue();
                var room = nearest[here];
                if (needed[room] <= 0) continue;
                for (int i = ready.Count - 1; i >= 0; i--)
                {
                    var guard = ready[i];
                    if (guard.getCurrentConstruction() != here) continue;
                    ready.RemoveAt(i);
                    Vector3 position;
                    if (!room.getIdlePosition(out position)) position = room.getRandomWalkablePosition();
                    var order = new Target(room, position);
                    guard.startWalking(order);
                    if (guard.getTarget() != order) continue;
                    Orders.Add(guard, order);
                    if (--needed[room] == 0 || Orders.Count == MaxResponders) break;
                }
                if (needed[room] == 0) continue;
                foreach (var link in here.getLinks())
                    if (!nearest.ContainsKey(link) && Passable(link) && !link.hasFlag(ModuleType.FlagAirlock))
                    {
                        nearest[link] = room;
                        queue.Enqueue(link);
                    }
            }
        }
    }
}
