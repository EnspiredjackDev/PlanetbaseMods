using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // Order is demand, Cargo is delivered inventory. Native resources retain
    // ownership until carrier arrival. This class never advances fleet phases.
    internal static class TradingCargo
    {
        private static readonly FieldInfo Resources = AccessTools.Field(typeof(Resource), "mResources");
        private static readonly FieldInfo TraderId = AccessTools.Field(typeof(Resource), "mTraderId");
        private static readonly FieldInfo Condition = AccessTools.Field(typeof(Resource), "mConditionIndicator");
        private static readonly FieldInfo NativeDurability = AccessTools.Field(typeof(Resource), "mDurability");
        private static readonly FieldInfo Ships = AccessTools.Field(typeof(Ship), "mShipDictionary");
        private static readonly FieldInfo Needed = AccessTools.Field(typeof(MerchantShip), "mNeededProducts");
        private static readonly FieldInfo Contained = AccessTools.Field(typeof(MerchantShip), "mContainedProducts");
        private static readonly FieldInfo Provided = AccessTools.Field(typeof(MerchantShip), "mProvidedProducts");
        private static readonly FieldInfo TargetModule = AccessTools.Field(typeof(LandingShip), "mTargetModule");

        internal static int Available(ResourceType type)
        {
            return type == null || type.isInmaterial()
                ? 0 : Resource.calculateTradeableCounts().getAmount(type);
        }

        internal static bool IsLoading(FleetShipState state)
        {
            return state != null && (state.Phase == FleetPhase.LoadingParts
                || state.Phase == FleetPhase.LoadingCargo);
        }

        private static MerchantShip Native(FleetShipState state)
        {
            return state == null || state.NativeShipId < 0
                ? null : Ship.find(state.NativeShipId) as MerchantShip;
        }

        internal static bool CanLoad(FleetShipState state)
        {
            var ship = Native(state);
            var port = state == null ? null : TradingFleet.Port(state.PortId);
            return IsLoading(state) && ship != null && !ship.isDestroyed()
                && ship.isLanded() && TradingFleet.Operational(port)
                && ReferenceEquals(TargetModule.GetValue(ship), port);
        }

        // Used only when native search selected unavailable owned cargo. Retain
        // vanilla scoring and targeter rules so paused fleet work cannot hide NPC
        // crates. Do not change the result of an ordinary successful NPC search.
        internal static Resource FindPickup(Character character)
        {
            Resource best = null;
            float bestScore = Single.MaxValue;
            foreach (var resource in (List<Resource>)Resources.GetValue(null))
            {
                if (resource.isDestroyed() || !resource.isTraded()
                    || resource.getState() == Resource.State.Loaded
                    || (resource.anyTargeters() && !resource.isTargeter(character)))
                    continue;
                var fleet = TradingFleet.FindNative(resource.getTraderId());
                if (fleet != null && !CanLoad(fleet))
                    continue;
                float score = (character.getPosition() - resource.getPosition()).sqrMagnitude;
                if (character.getLocation() == resource.getLocation())
                    score -= 50f;
                if (score < bestScore)
                {
                    best = resource;
                    bestScore = score;
                }
            }
            return best;
        }

        internal static bool HasLoadableReservation(MerchantShip ship)
        {
            var fleet = TradingFleet.FindNative(ship.getId());
            if (fleet == null || !CanLoad(fleet))
                return false;
            foreach (var resource in (List<Resource>)Resources.GetValue(null))
                if (!resource.isDestroyed() && resource.getTraderId() == ship.getId()
                    && resource.getState() != Resource.State.Loaded && !resource.anyTargeters())
                    return true;
            return false;
        }

        internal static MerchantShip FindOtherDemand(MerchantShip excluded)
        {
            MerchantShip owned = null;
            foreach (var entry in ((Dictionary<GameObject, Ship>)Ships.GetValue(null)).Values)
            {
                var ship = entry as MerchantShip;
                if (ship == null || ReferenceEquals(ship, excluded) || ship.isDestroyed())
                    continue;
                var needed = ship.getNeededProducts();
                if (needed == null || needed.getCount() == 0)
                    continue;
                // Match the native demand predicate for NPCs; prioritize them
                // over another owned ship when rescuing a blocked result.
                if (TradingFleet.FindNative(ship.getId()) == null)
                    return ship;
                if (owned == null && HasLoadableReservation(ship))
                    owned = ship;
            }
            return owned;
        }

        // Returns null for an invalid order; never silently treats unknown types
        // or malformed quantities as a completed order. Orders match by type;
        // actual subtype, value and remaining condition come from each crate.
        internal static ResourceAmounts Pending(FleetShipState state)
        {
            if (state == null || state.Order == null || state.Cargo == null)
                return null;
            var demand = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var line in state.Order)
            {
                if (line == null || String.IsNullOrEmpty(line.Type) || line.Count < 0)
                    return null;
                var type = ResourceTypeList.find(line.Type);
                if (type == null || FeatureSettings.Disabled(type) || type.isInmaterial())
                    return null;
                long count;
                demand.TryGetValue(line.Type, out count);
                count += line.Count;
                if (count > Int32.MaxValue)
                    return null;
                demand[line.Type] = count;
            }
            foreach (var line in state.Cargo)
            {
                if (line == null || String.IsNullOrEmpty(line.Type) || line.Count < 0)
                    return null;
                long count;
                if (demand.TryGetValue(line.Type, out count))
                    demand[line.Type] = Math.Max(0L, count - line.Count);
            }
            var result = new ResourceAmounts();
            foreach (var pair in demand)
                if (pair.Value > 0)
                    result.add(ResourceTypeList.find(pair.Key), (int)pair.Value);
            return result;
        }

        internal static bool IsComplete(FleetShipState state)
        {
            var pending = Pending(state);
            if (pending == null)
                return false;
            foreach (var amount in pending)
                if (amount.getAmount() > 0)
                    return false;
            return true;
        }

        // Main sets Order and the loading phase first. Repeated calls are safe:
        // receipts are never cleared and existing reservations are counted.
        internal static bool Begin(FleetShipState state)
        {
            return Reconcile(state);
        }

        // Call after native ship loading and periodically during a loading phase.
        // False means unavailable/invalid, not that existing Cargo was refunded.
        internal static bool Reconcile(FleetShipState state)
        {
            var ship = Native(state);
            var pending = Pending(state);
            if (ship == null || pending == null || !CanLoad(state))
            {
                Cancel(state);
                return false;
            }

            var remainingReservations = new Dictionary<ResourceType, int>();
            foreach (var amount in pending)
                remainingReservations[amount.getResourceType()] = amount.getAmount();
            var resources = new List<Resource>((List<Resource>)Resources.GetValue(null));
            // Preserve crates already on carriers before reserving loose stock.
            resources.Sort(delegate(Resource a, Resource b) {
                return (b.getState() == Resource.State.Loaded ? 1 : 0)
                    .CompareTo(a.getState() == Resource.State.Loaded ? 1 : 0);
            });
            foreach (var resource in resources)
            {
                if (resource.isDestroyed() || resource.getTraderId() != ship.getId())
                    continue;
                int left;
                var type = resource.getResourceType();
                if (remainingReservations.TryGetValue(type, out left) && left > 0)
                    remainingReservations[type] = left - 1;
                else
                    TraderId.SetValue(resource, -1);
            }

            // Native quantities expose the pending panel and keep the original
            // trade AI active. They are derived demand, never delivered stock.
            Needed.SetValue(ship, new ProductAmounts(pending));
            Contained.SetValue(ship, new ProductAmounts());
            Provided.SetValue(ship, new ProductAmounts());
            ship.startTrading();
            foreach (var pair in remainingReservations)
                for (int i = 0; i < pair.Value; i++)
                    if (!Resource.markForTrading(pair.Key, ship))
                        break;
            return true;
        }

        // Cancel reservations before changing/removing NativeShipId. Carried
        // crates stay real and vanilla storage/drop AI can recover them.
        // Delivered Cargo remains main-owned until ReturnCargo or consumption.
        internal static void Cancel(FleetShipState state)
        {
            if (state == null || state.NativeShipId < 0)
                return;
            Resource.unmarkForTrading(state.NativeShipId);
            var ship = Native(state);
            if (ship == null)
                return;
            Needed.SetValue(ship, null);
            Contained.SetValue(ship, null);
            Provided.SetValue(ship, null);
            ship.cancelTrading();
        }

        internal static void Receive(MerchantShip ship, Resource resource)
        {
            var state = TradingFleet.FindNative(ship.getId());
            if (resource == null || resource.isDestroyed())
                return;
            // AiRuleTrade unloads first. Never destroy an attached crate or take
            // another merchant's resource if a stale arrival callback fires.
            if (resource.getTraderId() != ship.getId()
                || resource.getState() == Resource.State.Loaded)
                return;
            var type = resource.getResourceType();
            var pending = Pending(state);
            if (!CanLoad(state) || pending == null || pending.getAmount(type) <= 0)
            {
                TraderId.SetValue(resource, -1);
                return;
            }
            float wear = ((Indicator)Condition.GetValue(resource)).getValue();
            int nativeDurability = (int)(Resource.Durability)NativeDurability.GetValue(resource);
            if (Single.IsNaN(wear) || Single.IsInfinity(wear) || wear < 0f || wear > 1f
                || nativeDurability < 0 || nativeDurability > 1)
            {
                TraderId.SetValue(resource, -1);
                return;
            }
            string name = type.GetType().Name;
            int subtype = (int)resource.getSubtype();
            int value = type.getValue();
            var line = state.Cargo.Find(c => c.Type == name && c.Subtype == subtype
                && c.UnitValue == value && c.Durability == wear
                && c.NativeDurability == nativeDurability);
            bool added = line == null;
            if (added)
            {
                line = new TradeCargo { Type = name, Subtype = subtype, Count = 0,
                    UnitValue = value, Durability = wear, NativeDurability = nativeDurability };
                // Allocate before destroying the source. No yield/save occurs
                // between destruction and receipt commit on the game thread.
                state.Cargo.Add(line);
            }
            if (line.Count == Int32.MaxValue)
                return;
            try
            {
                resource.destroy();
            }
            finally
            {
                // A repeated arrival cannot commit again: destroyed resources
                // are rejected above. Also cover a throwing destroy postfix.
                if (resource.isDestroyed())
                {
                    line.Count++;
                    var needed = Needed.GetValue(ship) as ProductAmounts;
                    if (needed != null)
                        needed.remove(new ProductResource(type), 1);
                }
                else if (added)
                    state.Cargo.Remove(line);
            }
        }

        // One successful physical spawn removes one DTO unit. Main supplies a
        // safe exterior drop point and invokes this during unload/refund only.
        // Unknown types or invalid condition retain the receipt for recovery.
        internal static int ReturnCargo(FleetShipState state, Vector3 position, int maxUnits = 1)
        {
            if (state == null || state.Cargo == null || maxUnits <= 0)
                return 0;
            int returned = 0;
            while (returned < maxUnits && state.Cargo.Count > 0)
            {
                var line = state.Cargo[0];
                if (line == null || line.Count < 0)
                    break;
                if (line.Count == 0)
                {
                    state.Cargo.RemoveAt(0);
                    continue;
                }
                var type = String.IsNullOrEmpty(line.Type) ? null : ResourceTypeList.find(line.Type);
                if (type == null || type.isInmaterial() || Single.IsNaN(line.Durability)
                    || Single.IsInfinity(line.Durability) || line.Durability < 0f || line.Durability > 1f
                    || line.NativeDurability < 0 || line.NativeDurability > 1)
                    break;
                Resource resource = null;
                try
                {
                    var subtype = (ResourceSubtype)line.Subtype;
                    // None is the market's new-goods marker. Native defaults
                    // are deterministic (vegetables 7, meals 11, vitromeat 15).
                    resource = subtype == ResourceSubtype.None
                        ? Resource.create(type, position, Location.Exterior)
                        : Resource.create(type, subtype, position, Location.Exterior);
                    resource.setDurability((Resource.Durability)line.NativeDurability);
                    ((Indicator)Condition.GetValue(resource)).setValue(line.Durability);
                    resource.drop(Resource.State.Idle);
                }
                catch
                {
                    if (resource != null && !resource.isDestroyed())
                        resource.destroy();
                    throw;
                }
                line.Count--;
                returned++;
                if (line.Count == 0)
                    state.Cargo.RemoveAt(0);
            }
            return returned;
        }
    }

    [HarmonyPatch(typeof(MerchantShip), "tradeResource")]
    internal static class TradingCargoDelivery
    {
        private static bool Prefix(MerchantShip __instance, Resource resource)
        {
            if (TradingFleet.FindNative(__instance.getId()) == null)
                return true;
            TradingCargo.Receive(__instance, resource);
            return false;
        }
    }

    [HarmonyPatch(typeof(MerchantShip), "deliverProducts")]
    internal static class TradingCargoNoNativeReward
    {
        private static bool Prefix(MerchantShip __instance)
        {
            return TradingFleet.FindNative(__instance.getId()) == null;
        }
    }

    [HarmonyPatch(typeof(MerchantShip), "canTrade")]
    internal static class TradingCargoNoMerchantWindow
    {
        private static void Postfix(MerchantShip __instance, ref bool __result)
        {
            if (TradingFleet.FindNative(__instance.getId()) != null)
                __result = false;
        }
    }

    [HarmonyPatch(typeof(MerchantShip), "isTrading")]
    internal static class TradingCargoLoadingGate
    {
        private static void Postfix(MerchantShip __instance, ref bool __result)
        {
            var state = TradingFleet.FindNative(__instance.getId());
            if (state != null)
                __result = TradingCargo.CanLoad(state);
        }
    }

    [HarmonyPatch(typeof(AiRuleGoTradeLoadedResources), "update")]
    internal static class TradingCargoCarrierGate
    {
        private static bool Prefix(Character character, ref bool __result)
        {
            var resource = character.getLoadedResource();
            var state = resource == null || resource.getTraderId() < 0
                ? null : TradingFleet.FindNative(resource.getTraderId());
            if (state == null || TradingCargo.CanLoad(state))
                return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Resource), "findTraded", new[] { typeof(Character) })]
    internal static class TradingCargoPickupGate
    {
        private static void Postfix(Character character, ref Resource __result)
        {
            if (__result == null || __result.getTraderId() < 0)
                return;
            var state = TradingFleet.FindNative(__result.getTraderId());
            if (state != null && !TradingCargo.CanLoad(state))
                __result = TradingCargo.FindPickup(character);
        }
    }

    [HarmonyPatch(typeof(MerchantShip), "findInNeedOfResources")]
    internal static class TradingCargoDemandGate
    {
        private static void Postfix(ref MerchantShip __result)
        {
            if (__result != null && TradingFleet.FindNative(__result.getId()) != null
                && !TradingCargo.HasLoadableReservation(__result))
                __result = TradingCargo.FindOtherDemand(__result);
        }
    }
}
