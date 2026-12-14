using System;
using System.Collections.Generic;

namespace PlanetbaseTweaks
{
    internal class TradeCargo
    {
        internal string Type;
        internal int Subtype;
        internal int Count;
        internal int UnitValue;
        internal float Durability = 1f;
        internal int NativeDurability = 0; // Native enum: Normal = 0, High = 1.
    }

    internal sealed class TradeQuote
    {
        internal List<TradeCargo> Cargo;
        internal int Coins;
        internal int Sold;
        internal int Gross;
    }

    // Pure quote calculation: callers persist the departure manifest, seed and
    // settings, and apply the returned quote exactly once on arrival.
    internal static class TradingMarket
    {
        internal const int Capacity = 30;
        internal const int MinFuel = 1;
        internal const int MaxFuel = 6;
        private const int MaxTypeLength = 256;

        internal static TradeQuote Barter(List<TradeCargo> manifest, int fuel, int commission,
            int seed, List<TradeCargo> offers, List<string> preferences, Predicate<string> canSell = null)
        {
            // Keep the original sale rolls independent of the return preferences.
            var quote = Resolve(manifest, fuel, commission, seed, null, 0, 0, canSell);
            int space = Capacity;
            foreach (var line in quote.Cargo) space -= line.Count;
            var pool = new List<TradeCargo>();
            foreach (var item in offers)
            {
                if (!ValidType(item.Type) || item.UnitValue <= 0)
                    throw new ArgumentException("Invalid barter offer.", "offers");
                int weight = preferences.Contains(item.Type) ? 5 : 1;
                for (int i = 0; i < weight; i++) pool.Add(item);
            }
            pool.Sort(CompareCargo);
            // A colony can pay the remaining balance in coins at any draw.
            // Use fixed hashes rather than the game RNG or runtime-specific Random.
            for (int draw = 0; draw < space && quote.Coins > 0; draw++)
            {
                pool.RemoveAll(item => Price(item.UnitValue) > quote.Coins);
                if (pool.Count == 0) break;
                double roll = Mix(HashInt(HashInt(2166136261u, seed), draw));
                if (roll >= .75) break;
                var offer = pool[(int)(roll / .75 * pool.Count)];
                AddCargo(quote.Cargo, offer.Type, offer.Subtype, 1, offer.UnitValue, 1f, 0);
                quote.Coins -= (int)Price(offer.UnitValue);
            }
            quote.Cargo.Sort(CompareCargo);
            return quote;
        }

        internal static long Price(int value) { return ((long)value * 115 + 99) / 100; }

        // One fuel unit is one colony day. Daily probability is 55% at zero
        // commission and 20% at 50%. Accept intermediate percentages too; the
        // UI owns its five-point steps. Return the whole trip's per-unit chance.
        internal static double SaleChance(int fuel, int commission)
        {
            fuel = Clamp(fuel, MinFuel, MaxFuel);
            commission = Clamp(commission, 0, 50);
            double dailyFailure = (4500 + 70 * commission) / 10000.0;
            double survival = 1.0;
            for (int day = 0; day < fuel; day++)
                survival *= dailyFailure;
            return 1.0 - survival;
        }

        // Validation is atomic: reject null/malformed/over-capacity manifests
        // and manifests whose potential gross cannot fit an Int32, regardless
        // of seed. At most 30 rows, 30 units and 256 UTF-16 chars per type.
        // Zero-count rows are ignored; subtype is opaque (including negatives).
        // Durability must be finite and in 0..1. NativeDurability is 0 (Normal)
        // or 1 (High); distinct wear or native durability classes never merge.
        //
        // Fuel/commission are clamped. Budget is clamped to 0..100 then rounded
        // DOWN to 0/50/100, so an invalid setting cannot increase authorization.
        // Missing/invalid purchase targets simply return all proceeds as coins.
        // The caller must verify buyType is a purchasable game resource: this
        // pure layer can only validate its identifier and positive base value.
        //
        // Sales accumulate exact hundredths and round DOWN once per quote.
        // Purchases cost ceil(base * 1.15) per unit, use floor(gross * budget),
        // and have subtype 0, durability 1, native durability 0 (Normal).
        // Returned UnitValue remains BASE value.
        // Cargo contains new objects, merged/sorted by ordinal type, subtype,
        // base value, wear and native durability. Gross is before purchases; Coins is the
        // remainder. Wear does not change the caller-supplied native unit value.
        internal static TradeQuote Resolve(List<TradeCargo> manifest, int fuel,
            int commission, int seed, string buyType, int buyUnitValue, int buyPercent, Predicate<string> canSell = null)
        {
            fuel = Clamp(fuel, MinFuel, MaxFuel);
            commission = Clamp(commission, 0, 50);
            buyPercent = Clamp(buyPercent, 0, 100) / 50 * 50;
            List<TradeCargo> cargo = ValidateAndCopy(manifest, commission);
            TradeQuote quote = new TradeQuote();
            quote.Cargo = new List<TradeCargo>();
            double chance = SaleChance(fuel, commission);
            long grossHundredths = 0;
            int unsold = 0;

            foreach (TradeCargo item in cargo)
            {
                int sold = 0;
                int eligible = canSell == null || canSell(item.Type) ? item.Count : 0;
                for (int unit = 0; unit < eligible; unit++)
                {
                    if (Roll(seed, item, unit) < chance)
                        sold++;
                }
                quote.Sold += sold;
                grossHundredths += (long)sold * item.UnitValue * (100 + commission);
                int remaining = item.Count - sold;
                unsold += remaining;
                if (remaining > 0)
                    AddCargo(quote.Cargo, item.Type, item.Subtype, remaining, item.UnitValue,
                        item.Durability, item.NativeDurability);
            }

            quote.Gross = checked((int)(grossHundredths / 100));
            quote.Coins = quote.Gross;
            if (buyPercent > 0 && ValidType(buyType) && buyUnitValue > 0)
            {
                // Int64 also handles an unaffordable Int32.MaxValue target.
                long price = Price(buyUnitValue);
                long budget = (long)quote.Gross * buyPercent / 100;
                int count = (int)Math.Min((long)(Capacity - unsold), budget / price);
                if (count > 0)
                {
                    AddCargo(quote.Cargo, buyType, 0, count, buyUnitValue, 1f, 0);
                    quote.Coins -= checked((int)(count * price));
                }
            }
            quote.Cargo.Sort(CompareCargo);
            return quote;
        }

        private static List<TradeCargo> ValidateAndCopy(List<TradeCargo> manifest, int commission)
        {
            if (manifest == null)
                throw new ArgumentNullException("manifest");
            if (manifest.Count > Capacity)
                throw new ArgumentException("A manifest may contain at most 30 rows.", "manifest");

            List<TradeCargo> copy = new List<TradeCargo>();
            int total = 0;
            long potentialGross = 0;
            foreach (TradeCargo item in manifest)
            {
                if (item == null || !ValidType(item.Type) || item.Count < 0 || item.UnitValue <= 0
                    || Single.IsNaN(item.Durability) || item.Durability < 0f || item.Durability > 1f
                    || item.NativeDurability < 0 || item.NativeDurability > 1)
                    throw new ArgumentException("Cargo requires a type, nonnegative count, positive base value, finite durability in 0..1 and native durability 0 or 1.", "manifest");
                // Subtraction checks before addition, even for Int32.MaxValue.
                if (item.Count > Capacity - total)
                    throw new ArgumentException("Cargo exceeds the 30-unit capacity.", "manifest");
                total += item.Count;
                potentialGross += (long)item.Count * item.UnitValue * (100 + commission);
                if (potentialGross / 100 > Int32.MaxValue)
                    throw new ArgumentException("Potential proceeds exceed the coin limit.", "manifest");
                if (item.Count > 0)
                    AddCargo(copy, item.Type, item.Subtype, item.Count, item.UnitValue,
                        item.Durability, item.NativeDurability);
            }
            copy.Sort(CompareCargo);
            return copy;
        }

        private static void AddCargo(List<TradeCargo> cargo, string type, int subtype, int count,
            int value, float durability, int nativeDurability)
        {
            foreach (TradeCargo item in cargo)
            {
                if (String.Equals(item.Type, type, StringComparison.Ordinal)
                    && item.Subtype == subtype && item.UnitValue == value && item.Durability == durability
                    && item.NativeDurability == nativeDurability)
                {
                    item.Count += count;
                    return;
                }
            }
            cargo.Add(new TradeCargo {
                Type = type, Subtype = subtype, Count = count, UnitValue = value,
                Durability = durability, NativeDurability = nativeDurability
            });
        }

        private static int CompareCargo(TradeCargo left, TradeCargo right)
        {
            int comparison = String.CompareOrdinal(left.Type, right.Type);
            if (comparison == 0)
                comparison = left.Subtype.CompareTo(right.Subtype);
            if (comparison == 0)
                comparison = left.UnitValue.CompareTo(right.UnitValue);
            if (comparison == 0)
                comparison = left.Durability.CompareTo(right.Durability);
            if (comparison == 0)
                comparison = left.NativeDurability.CompareTo(right.NativeDurability);
            return comparison;
        }

        private static bool ValidType(string type)
        {
            if (String.IsNullOrWhiteSpace(type) || type.Length > MaxTypeLength)
                return false;
            if (Char.IsWhiteSpace(type[0]) || Char.IsWhiteSpace(type[type.Length - 1]))
                return false;
            foreach (char character in type)
            {
                if (Char.IsControl(character))
                    return false;
            }
            return true;
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        // Fixed FNV-1a byte encoding plus avalanche; no runtime hash, clock,
        // shared RNG state, culture, or manifest position participates.
        // Identical stacks merge before numbering units, so reorder/split/merge
        // on save cannot reroll them. Unrelated cargo cannot shift their rolls.
        // Commission, fuel and buy settings deliberately do not enter the seed:
        // raising commission can only remove sales; adding days can only add.
        private static double Roll(int seed, TradeCargo item, int unit)
        {
            uint hash = HashInt(2166136261u, seed);
            hash = HashInt(hash, item.Type.Length);
            foreach (char character in item.Type)
            {
                hash = HashByte(hash, (uint)character & 255u);
                hash = HashByte(hash, (uint)character >> 8);
            }
            hash = HashInt(hash, item.Subtype);
            hash = HashInt(hash, item.UnitValue);
            // Fixed IEEE single bits; normalize signed zero for identical wear.
            float wear = item.Durability == 0f ? 0f : item.Durability;
            hash = HashInt(hash, BitConverter.ToInt32(BitConverter.GetBytes(wear), 0));
            // Preserve the original Normal-cargo seed encoding for saved trips;
            // High is a distinct identity with its own independent unit rolls.
            if (item.NativeDurability != 0)
                hash = HashInt(hash, item.NativeDurability);
            return Mix(HashInt(hash, unit));
        }

        private static double Mix(uint hash)
        {
            hash ^= hash >> 16;
            hash = Multiply32(hash, 0x85EBCA6Bu);
            hash ^= hash >> 13;
            hash = Multiply32(hash, 0xC2B2AE35u);
            hash ^= hash >> 16;
            return hash / 4294967296.0;
        }

        private static uint HashInt(uint hash, int value)
        {
            uint bits = (uint)((long)value & 0xFFFFFFFFL);
            for (int shift = 0; shift < 32; shift += 8)
                hash = HashByte(hash, (bits >> shift) & 255u);
            return hash;
        }

        private static uint HashByte(uint hash, uint value)
        {
            return Multiply32(hash ^ value, 16777619u);
        }

        private static uint Multiply32(uint value, uint multiplier)
        {
            // Explicit modulo with a wide product; safe even under /checked+.
            return (uint)(((ulong)value * multiplier) & 0xFFFFFFFFUL);
        }
    }
}
