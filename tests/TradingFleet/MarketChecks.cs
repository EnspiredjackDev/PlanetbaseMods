// Standalone executable; compile TradingMarket.cs and TradingFleetState.cs
// together with this file (System.Xml reference, no game DLLs).
// Reusable isolated runner: python3 tests/TradingFleet/run_checks.py
// Example with a configured Proton prefix (use a scratch prefix for isolation):
//   proton runinprefix /path/to/mcs.exe -langversion:4 -checked+ -warnaserror+
//     -r:System.Xml -out:Z:\tmp\MarketChecks.exe
//     <TradingMarket.cs> <TradingFleetState.cs> <MarketChecks.cs>
//   proton runinprefix Z:\tmp\MarketChecks.exe
// Separate-process persistence check:
//   proton runinprefix Z:\tmp\MarketChecks.exe --write Z:\tmp\market.bin
//   proton runinprefix Z:\tmp\MarketChecks.exe --verify Z:\tmp\market.bin
// Exit code 1 means failure; no test starts Planetbase or installs a plugin.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Xml;

namespace PlanetbaseTweaks
{
    internal static class MarketChecks
    {
        private static int assertions;
        private static readonly List<string> failures = new List<string>();

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 2 && args[0] == "--write")
                {
                    using (FileStream stream = File.Create(args[1]))
                        WriteSnapshots(stream);
                }
                else if (args.Length == 2 && args[0] == "--verify")
                {
                    using (FileStream stream = File.OpenRead(args[1]))
                        VerifySnapshots(stream);
                }
                else if (args.Length == 0)
                {
                    Run("probabilities", Probabilities);
                    Run("conservation and budgets", ConservationAndBudgets);
                    Run("determinism and ownership", DeterminismAndOwnership);
                    Run("durability", Durability);
                    Run("native durability", NativeDurability);
                    Run("validation", Validation);
                    Run("prices and limits", PriceRoundingAndLimits);
                    Run("distribution", Distribution);
                    Run("barter and retained cargo", BarterAndRetention);
                    Run("fleet roundtrip", FleetRoundtrip);
                    Run("fleet read validation", FleetReadValidation);
                    Run("fleet native durability codec", FleetNativeDurability);
                    Run("fleet write validation", FleetWriteValidation);
                    Run("fleet write duplicate IDs", FleetWriteDuplicateIds);
                    Run("fleet write duplicate native IDs", FleetWriteDuplicateNativeIds);
                    Run("fleet failed write preserves save", FleetWriteFailurePreservesSave);
                    using (MemoryStream stream = new MemoryStream())
                    {
                        WriteSnapshots(stream);
                        stream.Position = 0;
                        VerifySnapshots(stream);
                    }
                    if (failures.Count > 0)
                    {
                        Console.Error.WriteLine("Completed {0} assertions; {1} failing groups.", assertions, failures.Count);
                        throw new Exception(String.Join(Environment.NewLine, failures.ToArray()));
                    }
                }
                else
                    throw new ArgumentException("Use no arguments, --write PATH, or --verify PATH.");
                Console.WriteLine("PASS TradingMarket: " + assertions + " assertions.");
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine("FAIL TradingMarket: " + error);
                return 1;
            }
        }

        private static void Run(string name, Action test)
        {
            try { test(); }
            catch (Exception error)
            {
                failures.Add(name + ": " + error.Message);
                Console.Error.WriteLine("FAIL {0}: {1}", name, error.Message);
            }
        }

        private static TradeCargo Cargo(string type, int subtype, int count, int value)
        {
            return new TradeCargo { Type = type, Subtype = subtype, Count = count, UnitValue = value };
        }

        private static List<TradeCargo> Fixture()
        {
            return new List<TradeCargo> {
                Cargo("Metal", 0, 12, 20), Cargo("Meal", 7, 8, 5),
                Cargo("Meal", -1, 4, 5), Cargo("Semiconductors", 0, 6, 40)
            };
        }

        private static TradeQuote Sell(List<TradeCargo> items, int fuel, int commission, int seed)
        {
            return TradingMarket.Resolve(items, fuel, commission, seed, null, 0, 0);
        }

        private static void Check(bool condition, string message)
        {
            assertions++;
            if (!condition)
                throw new Exception(message);
        }

        private static int Count(List<TradeCargo> cargo)
        {
            int count = 0;
            foreach (TradeCargo item in cargo)
                count += item.Count;
            return count;
        }

        private static int MatchingCount(List<TradeCargo> cargo, TradeCargo target)
        {
            int count = 0;
            foreach (TradeCargo item in cargo)
            {
                if (item.Type == target.Type && item.Subtype == target.Subtype
                    && item.UnitValue == target.UnitValue && item.Durability == target.Durability
                    && item.NativeDurability == target.NativeDurability)
                    count += item.Count;
            }
            return count;
        }

        private static void Probabilities()
        {
            Check(TradingMarket.Capacity == 30 && TradingMarket.MinFuel == 1
                && TradingMarket.MaxFuel == 6, "Contract constants");
            Check(Math.Abs(TradingMarket.SaleChance(1, 0) - 0.55) < 1e-12, "55% daily");
            Check(Math.Abs(TradingMarket.SaleChance(1, 50) - 0.20) < 1e-12, "20% daily");
            Check(Math.Abs(TradingMarket.SaleChance(6, 50) - 0.737856) < 1e-12, "Six-day chance");
            for (int fuel = 1; fuel <= 6; fuel++)
            {
                for (int commission = 0; commission <= 50; commission++)
                {
                    double chance = TradingMarket.SaleChance(fuel, commission);
                    Check(chance > 0 && chance < 1, "Probability bounds");
                    if (commission > 0)
                        Check(chance < TradingMarket.SaleChance(fuel, commission - 1), "Smooth commission curve");
                    if (fuel > 1)
                        Check(chance > TradingMarket.SaleChance(fuel - 1, commission), "More days");
                }
            }
            Check(TradingMarket.SaleChance(Int32.MinValue, Int32.MinValue)
                == TradingMarket.SaleChance(1, 0), "Low clamps");
            Check(TradingMarket.SaleChance(Int32.MaxValue, Int32.MaxValue)
                == TradingMarket.SaleChance(6, 50), "High clamps");

            List<TradeCargo> items = Fixture();
            for (int seed = -40; seed <= 40; seed++)
            {
                for (int fuel = 1; fuel <= 6; fuel++)
                {
                    TradeQuote previous = null;
                    for (int commission = 0; commission <= 50; commission += 5)
                    {
                        TradeQuote quote = Sell(items, fuel, commission, seed);
                        if (previous != null)
                        {
                            Check(quote.Sold <= previous.Sold, "Commission never increases seeded sales");
                            foreach (TradeCargo item in items)
                                Check(MatchingCount(quote.Cargo, item) >= MatchingCount(previous.Cargo, item),
                                    "Commission monotone for each cargo");
                        }
                        if (fuel > 1)
                        {
                            TradeQuote shorter = Sell(items, fuel - 1, commission, seed);
                            foreach (TradeCargo item in items)
                                Check(MatchingCount(quote.Cargo, item) <= MatchingCount(shorter.Cargo, item),
                                    "Duration monotone for each cargo");
                        }
                        previous = quote;
                    }
                }
            }
        }

        private static void ConservationAndBudgets()
        {
            List<TradeCargo> items = Fixture();
            int[] budgets = { 0, 50, 100 };
            for (int seed = -30; seed <= 30; seed++)
            {
                for (int fuel = 1; fuel <= 6; fuel++)
                {
                    for (int commission = 0; commission <= 50; commission += 5)
                    {
                        TradeQuote sales = Sell(items, fuel, commission, seed);
                        Check(sales.Sold + Count(sales.Cargo) == 30, "Goods conservation");
                        long expectedHundredths = 0;
                        foreach (TradeCargo item in items)
                        {
                            int remaining = MatchingCount(sales.Cargo, item);
                            Check(remaining >= 0 && remaining <= item.Count, "Subtype preserved");
                            expectedHundredths += (long)(item.Count - remaining) * item.UnitValue * (100 + commission);
                        }
                        Check(sales.Gross == expectedHundredths / 100 && sales.Coins == sales.Gross,
                            "Native values and exact commission");
                        foreach (int percent in budgets)
                        {
                            // Base 7 costs ceil(8.05) = 9, including at tiny budgets.
                            TradeQuote quote = TradingMarket.Resolve(items, fuel, commission, seed, "Bioplastic", 7, percent);
                            int bought = MatchingCount(quote.Cargo, Cargo("Bioplastic", 0, 0, 7));
                            int budget = sales.Gross * percent / 100;
                            int expected = Math.Min(30 - Count(sales.Cargo), budget / 9);
                            Check(bought == expected, "Purchase budget and capacity");
                            Check(quote.Sold == sales.Sold && quote.Gross == sales.Gross, "Buying does not reroll");
                            Check(quote.Coins + bought * 9 == quote.Gross, "Coin conservation");
                            Check(quote.Coins >= 0 && Count(quote.Cargo) <= 30, "Output bounds");
                            foreach (TradeCargo item in items)
                                Check(MatchingCount(quote.Cargo, item) == MatchingCount(sales.Cargo, item),
                                    "Purchases preserve unsold cargo");
                            foreach (TradeCargo item in quote.Cargo)
                                Check(item.Count > 0 && item.UnitValue > 0, "Positive output");
                        }
                    }
                }
            }

            TradeQuote cheap = TradingMarket.Resolve(items, 6, 0, 12, "Cheap", 1, 100);
            Check(Count(cheap.Cargo) == 30 && cheap.Coins > 0, "Capacity leaves unspent coins");
            List<TradeCargo> metal = new List<TradeCargo> { Cargo("Metal", 0, 30, 20) };
            TradeQuote noBuy = Sell(metal, 3, 25, 22);
            TradeQuote sameType = TradingMarket.Resolve(metal, 3, 25, 22, "Metal", 20, 100);
            int newMetal = (noBuy.Gross / 23);
            newMetal = Math.Min(noBuy.Sold, newMetal);
            Check(Count(sameType.Cargo) == 30 - noBuy.Sold + newMetal, "Buying same resource");
            Check(sameType.Cargo.Count <= 1, "Matching return stacks merge");
            Check(sameType.Coins == noBuy.Gross - newMetal * 23, "Same resource retains base value");
        }

        private static void DeterminismAndOwnership()
        {
            List<TradeCargo> items = Fixture();
            string before = CargoText(items);
            TradeQuote original = Sell(items, 3, 25, -123);
            // Frozen vectors independently calculated from the specified byte
            // encoding protect already-saved voyages against future RNG drift.
            Check(QuoteText(original) ==
                "20|393|393|4:Meal/7/1/5/1/0;5:Metal/0/7/20/1/0;14:Semiconductors/0/2/40/1/0;",
                "Frozen quote for negative seed");
            Check(QuoteText(Sell(items, 3, 25, Int32.MinValue)) ==
                "22|506|506|4:Meal/-1/1/5/1/0;4:Meal/7/2/5/1/0;5:Metal/0/4/20/1/0;14:Semiconductors/0/1/40/1/0;",
                "Frozen quote for minimum seed");
            Check(QuoteText(Sell(items, 3, 25, Int32.MaxValue)) ==
                "22|543|543|4:Meal/-1/2/5/1/0;4:Meal/7/3/5/1/0;5:Metal/0/2/20/1/0;14:Semiconductors/0/1/40/1/0;",
                "Frozen quote for maximum seed");
            Check(QuoteText(original) == QuoteText(Sell(items, 3, 25, -123)), "Repeated quote");
            List<TradeCargo> shuffled = new List<TradeCargo> {
                Cargo("Semiconductors", 0, 6, 40), Cargo("Meal", -1, 4, 5),
                Cargo("Metal", 0, 3, 20), Cargo("Meal", 7, 8, 5), Cargo("Metal", 0, 9, 20)
            };
            Check(QuoteText(original) == QuoteText(Sell(shuffled, 3, 25, -123)), "Reorder/split/merge");
            foreach (TradeCargo item in items)
            {
                TradeQuote alone = Sell(new List<TradeCargo> { item }, 3, 25, -123);
                Check(MatchingCount(original.Cargo, item) == MatchingCount(alone.Cargo, item),
                    "Unrelated cargo cannot shift rolls");
            }
            Check(CargoText(items) == before, "Inputs unchanged");
            Check(original.Cargo.Count > 0, "Fixture has unsold cargo");
            original.Cargo[0].Count = 999;
            original.Cargo[0].Type = "Changed";
            original.Cargo.Clear();
            Check(CargoText(items) == before, "No returned object aliases input");
            Check(QuoteText(Sell(items, 3, 25, -123)) == QuoteText(Sell(shuffled, 3, 25, -123)),
                "No shared result state");

            CultureInfo culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                List<TradeCargo> unicode = new List<TradeCargo> {
                    Cargo("\u0130ron", Int32.MinValue, 15, 3),
                    Cargo("\u91d1\U0001F680", Int32.MaxValue, 15, 17)
                };
                string expected = QuoteText(Sell(unicode, 3, 25, Int32.MinValue));
                Thread.CurrentThread.CurrentCulture = new CultureInfo("tr-TR");
                Check(expected == QuoteText(Sell(unicode, 3, 25, Int32.MinValue)), "Culture independent");
            }
            finally { Thread.CurrentThread.CurrentCulture = culture; }
        }

        private static void Reject(List<TradeCargo> items)
        {
            string before = items == null ? null : CargoText(items);
            bool rejected = false;
            try { Sell(items, 6, 50, 0); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, "Invalid manifest rejected");
            Check(items == null || before == CargoText(items), "Rejection leaves input intact");
        }

        private static void Durability()
        {
            Check(new TradeCargo().Durability == 1f, "Default durability");
            TradeCargo worn = Cargo("Spares", 7, 10, 20);
            worn.Durability = 0.37f;
            TradeCargo broken = Cargo("Spares", 7, 10, 20);
            broken.Durability = 0f;
            TradeCargo fresh = Cargo("Spares", 7, 10, 20);
            List<TradeCargo> items = new List<TradeCargo> { worn, broken, fresh };
            string before = CargoText(items);
            for (int seed = -30; seed <= 30; seed++)
            {
                TradeQuote sales = Sell(items, 1, 50, seed);
                TradeQuote bought = TradingMarket.Resolve(items, 1, 50, seed, "Spares", 20, 100);
                foreach (TradeCargo item in items)
                {
                    TradeQuote alone = Sell(new List<TradeCargo> { item }, 1, 50, seed);
                    Check(MatchingCount(sales.Cargo, item) == Count(alone.Cargo), "Wear preserved per stack");
                    if (item.Durability < 1f)
                        Check(MatchingCount(bought.Cargo, item) == MatchingCount(sales.Cargo, item),
                            "Buying same type does not repair unsold cargo");
                }
                int purchased = Math.Min(30 - Count(sales.Cargo), sales.Gross / 23);
                Check(MatchingCount(bought.Cargo, Cargo("Spares", 0, 0, 20)) == purchased,
                    "Purchases default to full durability");
                Check(MatchingCount(bought.Cargo, fresh) == MatchingCount(sales.Cargo, fresh),
                    "Purchases use subtype zero without changing unsold subtype");
                foreach (TradeCargo item in sales.Cargo)
                    item.Durability = 1f;
                Check(CargoText(items) == before, "Wear is copied without aliasing");
            }
            TradeCargo split = Cargo("Spares", 7, 6, 20);
            split.Durability = 0.37f;
            TradeCargo rest = Cargo("Spares", 7, 4, 20);
            rest.Durability = 0.37f;
            List<TradeCargo> reordered = new List<TradeCargo> { fresh, rest, broken, split };
            Check(QuoteText(Sell(items, 3, 25, 17)) == QuoteText(Sell(reordered, 3, 25, 17)),
                "Worn stack split/reorder is stable");
            float[] invalid = { Single.NaN, Single.PositiveInfinity, Single.NegativeInfinity, -0.01f, 1.01f };
            foreach (float value in invalid)
            {
                TradeCargo bad = Cargo("Spares", 0, 1, 20);
                bad.Durability = value;
                Reject(new List<TradeCargo> { bad });
            }
        }

        private static void Validation()
        {
            Reject(null);
            Reject(new List<TradeCargo> { null });
            string[] badTypes = { null, "", " ", "\t", " Metal", "Metal ", "Me\0tal", new string('x', 257) };
            foreach (string type in badTypes)
                Reject(new List<TradeCargo> { Cargo(type, 0, 1, 10) });
            Reject(new List<TradeCargo> { Cargo("Metal", 0, -1, 10) });
            Reject(new List<TradeCargo> { Cargo("Metal", 0, Int32.MinValue, 10) });
            Reject(new List<TradeCargo> { Cargo("Metal", 0, Int32.MaxValue, 10) });
            Reject(new List<TradeCargo> { Cargo("Metal", 0, 1, 0) });
            Reject(new List<TradeCargo> { Cargo("Metal", 0, 1, -10) });
            Reject(new List<TradeCargo> { Cargo("Metal", 0, 30, 10), Cargo("Food", 0, 1, 1) });
            Reject(new List<TradeCargo> { Cargo("Metal", 0, 1, Int32.MaxValue) });
            Reject(new List<TradeCargo> { Cargo("Metal", 0, 30, Int32.MaxValue) });
            List<TradeCargo> rows = new List<TradeCargo>();
            for (int i = 0; i < 31; i++)
                rows.Add(Cargo("Metal", 0, 0, 1));
            Reject(rows);

            TradeQuote empty = TradingMarket.Resolve(new List<TradeCargo>(), 6, 50, 12, "Metal", 1, 100);
            Check(empty.Gross == 0 && empty.Coins == 0 && empty.Sold == 0 && empty.Cargo.Count == 0,
                "No cargo means no yield or purchases");
            empty = Sell(new List<TradeCargo> { Cargo("Metal", 0, 0, 1) }, 6, 50, 12);
            Check(empty.Gross == 0 && empty.Sold == 0 && empty.Cargo.Count == 0, "Zero quantity ignored");
            Sell(new List<TradeCargo> { Cargo(new string('x', 256), Int32.MinValue, 1, 1) }, 1, 0, 0);

            List<TradeCargo> items = Fixture();
            string noBuy = QuoteText(Sell(items, 3, 25, 7));
            foreach (string type in badTypes)
                Check(noBuy == QuoteText(TradingMarket.Resolve(items, 3, 25, 7, type, 10, 100)),
                    "Invalid target returns coins");
            int[] badValues = { 0, -1, Int32.MinValue, Int32.MaxValue };
            foreach (int value in badValues)
                Check(noBuy == QuoteText(TradingMarket.Resolve(items, 3, 25, 7, "Metal", value, 100)),
                    "Invalid/unaffordable price returns coins");
            int[] percentages = { Int32.MinValue, -1, 0, 1, 49, 50, 51, 99, 100, 101, Int32.MaxValue };
            foreach (int percent in percentages)
            {
                int selected = percent < 50 ? 0 : percent < 100 ? 50 : 100;
                Check(QuoteText(TradingMarket.Resolve(items, 3, 25, 7, "Metal", 1, percent))
                    == QuoteText(TradingMarket.Resolve(items, 3, 25, 7, "Metal", 1, selected)),
                    "Budget clamps down to selected steps");
            }
            Check(QuoteText(Sell(items, Int32.MinValue, Int32.MinValue, 7))
                == QuoteText(Sell(items, 1, 0, 7)), "Resolve low clamps match UI");
            Check(QuoteText(Sell(items, Int32.MaxValue, Int32.MaxValue, 7))
                == QuoteText(Sell(items, 6, 50, 7)), "Resolve high clamps match UI");
        }

        private static void NativeDurability()
        {
            Check(new TradeCargo().NativeDurability == 0, "Native durability defaults to Normal");
            TradeCargo normal = Cargo("Spares", 0, 15, 20);
            TradeCargo high = Cargo("Spares", 0, 15, 20);
            normal.Durability = high.Durability = 0.375f;
            high.NativeDurability = 1;
            List<TradeCargo> items = new List<TradeCargo> { normal, high };
            string before = CargoText(items);
            bool independentRolls = false;
            for (int seed = -30; seed <= 30; seed++)
            {
                TradeQuote sale = Sell(items, 1, 50, seed);
                foreach (TradeCargo item in items)
                {
                    TradeQuote alone = Sell(new List<TradeCargo> { item }, 1, 50, seed);
                    Check(MatchingCount(sale.Cargo, item) == Count(alone.Cargo),
                        "Native durability classes remain separate and unchanged");
                }
                if (MatchingCount(sale.Cargo, normal) != MatchingCount(sale.Cargo, high))
                    independentRolls = true;
                Check(sale.Sold + Count(sale.Cargo) == 30, "Native durability quantity conservation");
                TradeQuote bought = TradingMarket.Resolve(items, 1, 50, seed, "Spares", 20, 100);
                Check(MatchingCount(bought.Cargo, high) == MatchingCount(sale.Cargo, high),
                    "Purchases preserve High cargo");
                int purchased = Math.Min(30 - Count(sale.Cargo), sale.Gross / 23);
                Check(MatchingCount(bought.Cargo, Cargo("Spares", 0, 0, 20)) == purchased,
                    "Purchased cargo is fresh Normal");
                foreach (TradeCargo item in sale.Cargo)
                    item.NativeDurability = 0;
                Check(CargoText(items) == before, "Returned native durability cannot mutate input");
            }
            Check(independentRolls, "Native durability participates in seeded identity");
            TradeCargo split = Cargo("Spares", 0, 6, 20);
            TradeCargo rest = Cargo("Spares", 0, 9, 20);
            split.Durability = rest.Durability = high.Durability;
            split.NativeDurability = rest.NativeDurability = 1;
            Check(QuoteText(Sell(items, 3, 25, -17)) == QuoteText(Sell(
                new List<TradeCargo> { rest, normal, split }, 3, 25, -17)),
                "High stack splitting and reordering cannot reroll");
            foreach (int value in new int[] { Int32.MinValue, -1, 2, Int32.MaxValue })
            {
                TradeCargo invalid = Cargo("Spares", 0, 1, 20);
                invalid.NativeDurability = value;
                Reject(new List<TradeCargo> { invalid });
            }
        }

        private static void PriceRoundingAndLimits()
        {
            // Find a shared successful sale instead of coupling assertions to a
            // particular random outcome. Every commission must pay its price.
            List<TradeCargo> one = new List<TradeCargo> { Cargo("Metal", 0, 1, 100) };
            int seed;
            for (seed = 0; seed < 1000 && Sell(one, 1, 50, seed).Sold == 0; seed++) { }
            Check(seed < 1000, "Found sale at maximum commission");
            for (int commission = 0; commission <= 50; commission += 5)
            {
                TradeQuote quote = Sell(one, 1, commission, seed);
                Check(quote.Sold == 1 && quote.Gross == 100 + commission, "Higher realized unit price");
            }
            List<TradeCargo> pennies = new List<TradeCargo> { Cargo("Cheap", 0, 30, 1) };
            TradeQuote small = Sell(pennies, 6, 50, 18);
            Check(small.Sold > 1 && small.Gross == small.Sold * 3 / 2, "Aggregate fractional sale rounding");
            for (seed = 0; seed < 1000 && Sell(one, 1, 0, seed).Sold != 0; seed++) { }
            TradeQuote none = TradingMarket.Resolve(one, 1, 0, seed, "Cheap", 1, 100);
            Check(none.Sold == 0 && none.Coins == 0 && Count(none.Cargo) == 1, "No sales means no purchases");

            List<TradeCargo> threeCoins = new List<TradeCargo> { Cargo("ThreeCoins", 0, 1, 3) };
            for (seed = 0; seed < 1000 && Sell(threeCoins, 6, 0, seed).Sold == 0; seed++) { }
            Check(seed < 1000, "Tiny budget fixture sold");
            TradeQuote half = TradingMarket.Resolve(threeCoins, 6, 0, seed, "Cheap", 1, 50);
            TradeQuote full = TradingMarket.Resolve(threeCoins, 6, 0, seed, "Cheap", 1, 100);
            Check(half.Gross == 3 && half.Coins == 3 && half.Cargo.Count == 0,
                "Half an odd gross rounds down; base-one purchase costs two");
            Check(full.Coins == 1 && Count(full.Cargo) == 1, "Full budget preserves fractional purchase remainder");

            List<TradeCargo> large = new List<TradeCargo> { Cargo("Rare", 0, 1, Int32.MaxValue) };
            for (seed = 0; seed < 1000 && Sell(large, 6, 0, seed).Sold == 0; seed++) { }
            TradeQuote limit = Sell(large, 6, 0, seed);
            Check(limit.Gross == Int32.MaxValue && limit.Coins == Int32.MaxValue, "Exact Int32 gross limit");
            limit = TradingMarket.Resolve(large, 6, 0, seed, "Cheap", 1, 100);
            Check(Count(limit.Cargo) == 30 && limit.Coins == Int32.MaxValue - 60, "Wide purchase arithmetic");
            limit = TradingMarket.Resolve(large, 6, 0, seed, "Rare", Int32.MaxValue, 100);
            Check(limit.Cargo.Count == 0 && limit.Coins == Int32.MaxValue, "Markup cannot overflow to cheap price");
        }

        private static void Distribution()
        {
            List<TradeCargo> items = new List<TradeCargo> { Cargo("Metal", 0, 30, 20) };
            int[] durations = { 1, 6 };
            int[] commissions = { 0, 25, 50 };
            foreach (int fuel in durations)
            {
                foreach (int commission in commissions)
                {
                    int sold = 0;
                    for (int seed = 0; seed < 2000; seed++)
                        sold += Sell(items, fuel, commission, seed).Sold;
                    double observed = sold / 60000.0;
                    double expected = TradingMarket.SaleChance(fuel, commission);
                    Check(Math.Abs(observed - expected) < 0.01, "Seed population matches UI probability");
                    Console.WriteLine("fuel={0}, commission={1}: expected={2:F4}, observed={3:F4}",
                        fuel, commission, expected, observed);
                }
            }
        }

        private static void BarterAndRetention()
        {
            var held = Cargo("Uranium", 0, 29, 50);
            var mixed = new List<TradeCargo> { held, Cargo("Metal", 0, 1, 20) };
            var restricted = TradingMarket.Barter(mixed, 6, 0, 12,
                new List<TradeCargo> { Cargo("Spares", 0, 1, 1) }, new List<string>(), name => name != "Uranium");
            Check(MatchingCount(restricted.Cargo, held) == 29 && restricted.Gross <= 20
                && Count(restricted.Cargo) <= 30, "Disabled cargo stays aboard without earning coins or freeing space");
            var offers = new List<TradeCargo> {
                Cargo("Starch", 0, 1, 5), Cargo("Vegetables", 7, 1, 5), Cargo("Parts", 0, 1, 5)
            };
            var any = new List<string>();
            var preferred = new List<string> { "Vegetables", "Parts" };
            var exports = new List<TradeCargo> { Cargo("Metal", 0, 30, 20) };
            int ordinary = 0, favoured = 0, others = 0, cash = 0;
            for (int seed = 0; seed < 1000; seed++)
            {
                var baseline = TradingMarket.Barter(exports, 2, 20, seed, offers, any);
                var quote = TradingMarket.Barter(exports, 2, 20, seed, offers, preferred);
                offers.Reverse();
                Check(QuoteText(quote) == QuoteText(TradingMarket.Barter(exports, 2, 20, seed, offers, preferred)),
                    "Offer order and replay cannot reroll barter");
                Check(quote.Sold == baseline.Sold && quote.Gross == baseline.Gross,
                    "Preferences do not affect sales");
                int imports = Count(quote.Cargo) - (30 - quote.Sold);
                Check(imports >= 0 && Count(quote.Cargo) <= 30 && quote.Coins >= 0
                    && quote.Gross == quote.Coins + 6 * imports, "Barter conserves hold and proceeds");
                if (imports == 0 && quote.Coins > 0) cash++;
                foreach (var line in baseline.Cargo)
                    if (preferred.Contains(line.Type)) ordinary += line.Count;
                foreach (var line in quote.Cargo)
                {
                    if (preferred.Contains(line.Type)) favoured += line.Count;
                    if (line.Type == "Starch") others += line.Count;
                    if (line.Type == "Vegetables") Check(line.Subtype == 7, "Food subtype retained");
                }
            }
            Check(favoured > ordinary && others > 0 && cash > 0, "Weighted goods, alternatives and coins all occur");
            var ship = new FleetShipState { Id = 1, Phase = FleetPhase.LoadingCargo,
                Preferences = preferred, Retained = exports, Order = new List<TradeCargo> { Cargo("Fuel", 0, 2, 10) } };
            ship.Retained[0].Durability = .37f;
            ship.Retained[0].NativeDurability = 1;
            var saved = FleetDocument(new[] { ship });
            var loaded = TradingFleetSave.Read(saved.DocumentElement)[0];
            Check(loaded.Preferences.Count == 2 && loaded.Preferences.Contains("Parts")
                && loaded.Cargo.Count == 0 && CargoText(loaded.Retained) == CargoText(exports),
                "Reload keeps prior cargo separate from new deliveries");
            ship.Preferences = any;
            Check(TradingFleetSave.Read(FleetDocument(new[] { ship }).DocumentElement)[0].Preferences.Count == 0,
                "No preferences still uses barter");
            ship.Preferences = null;
            Check(TradingFleetSave.Read(FleetDocument(new[] { ship }).DocumentElement)[0].Preferences == null,
                "Legacy voyage retains original settlement");
        }

        private static List<FleetShipState> FleetFixture()
        {
            List<FleetShipState> ships = new List<FleetShipState>();
            foreach (FleetPhase phase in Enum.GetValues(typeof(FleetPhase)))
            {
                int index = ships.Count;
                FleetShipState ship = new FleetShipState {
                    Id = 101 + index, NativeShipId = index % 3 == 0 ? -1 : 201 + index,
                    Style = index % 6, PortId = index % 2 == 0 ? -1 : 301 + index,
                    Phase = phase, Progress = 0.12345679f + index / 16f,
                    Remaining = 1234.5678f + index, Fuel = index % 6 + 1,
                    Commission = index * 5, BuyType = "Bioplastic", BuyPercent = index % 3 * 50,
                    Seed = index == 0 ? Int32.MinValue : index == 1 ? Int32.MaxValue : -103 * index,
                    Voyages = 3 + index, Coins = 77 + index, Report = "Voyage <&> \"\u91d1\" #" + index,
                    ReservationDelay = 0.25f + index,
                    Cargo = Fixture(),
                    Order = new List<TradeCargo> { Cargo("Meal", -1, 3, 5), Cargo("Spares", 2, 1, 20) }
                };
                ship.Cargo[0].Durability = 0.37f;
                ship.Cargo[0].NativeDurability = 1;
                ship.Cargo[1].Durability = 0f;
                ship.Order[1].Durability = 0.625f;
                ship.Order[1].NativeDurability = 1;
                ships.Add(ship);
            }
            return ships;
        }

        private static XmlDocument FleetDocument(IList<FleetShipState> ships)
        {
            XmlDocument document = new XmlDocument();
            document.LoadXml("<colony><vanilla value=\"keep\" /></colony>");
            TradingFleetSave.Write(document.DocumentElement, ships);
            return document;
        }

        private static TradeQuote ResolveShip(FleetShipState ship)
        {
            return TradingMarket.Resolve(ship.Cargo, ship.Fuel, ship.Commission, ship.Seed,
                ship.BuyType, 7, ship.BuyPercent);
        }

        private static string StateText(FleetShipState ship)
        {
            return String.Format(CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|{3}|{4}|{5:R}|{6:R}|{7}|{8}|{9}|{10}|{11}|{12}|{13}|{14}|{15}|{16}",
                ship.Id, ship.NativeShipId, ship.Style, ship.PortId, (int)ship.Phase,
                ship.Progress, ship.Remaining, ship.Fuel, ship.Commission, ship.BuyType,
                ship.BuyPercent, ship.Seed, ship.Voyages, ship.Coins, ship.Report,
                CargoText(ship.Cargo), CargoText(ship.Order));
        }

        private static void CheckState(FleetShipState expected, FleetShipState actual)
        {
            Check(actual.Id == expected.Id && actual.NativeShipId == expected.NativeShipId
                && actual.PortId == expected.PortId, "Fleet identities and port");
            Check(actual.Style == expected.Style && actual.Phase == expected.Phase, "Fleet style and phase");
            Check(actual.Progress == expected.Progress && actual.Remaining == expected.Remaining,
                "Exact single-precision progress and remaining time");
            Check(actual.Fuel == expected.Fuel && actual.Commission == expected.Commission,
                "Fuel and commission");
            Check(actual.BuyType == expected.BuyType && actual.BuyPercent == expected.BuyPercent,
                "Purchase settings");
            Check(actual.Seed == expected.Seed && actual.Voyages == expected.Voyages, "Seed and voyage counter");
            Check(actual.Coins == expected.Coins && actual.Report == expected.Report, "Coins and report escaping");
            Check(CargoText(actual.Cargo) == CargoText(expected.Cargo), "Cargo subtype, value, quantity, wear and native durability");
            Check(CargoText(actual.Order) == CargoText(expected.Order), "Order subtype, value, quantity, wear and native durability");
            Check(QuoteText(ResolveShip(actual)) == QuoteText(ResolveShip(expected)), "Fleet reload cannot reroll quote");
            Check(actual.ReservationDelay == 0f, "Transient reservation delay resets for immediate reconciliation");
        }

        private static void FleetRoundtrip()
        {
            List<FleetShipState> original = FleetFixture();
            XmlDocument document = FleetDocument(original);
            string xml = document.OuterXml;
            foreach (FleetShipState ship in original)
                ship.ReservationDelay += 16.5f;
            Check(FleetDocument(original).OuterXml == xml, "Reservation delay is excluded from save XML");
            Check(original.Count == Enum.GetValues(typeof(FleetPhase)).Length, "Every fleet phase covered");
            CultureInfo culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
                Check(FleetDocument(original).OuterXml == xml, "Culture independent XML writing");
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                XmlDocument parsed = new XmlDocument();
                parsed.LoadXml(xml); // Real text serialization, not the original DOM.
                List<FleetShipState> restored = TradingFleetSave.Read(parsed.DocumentElement);
                Check(restored.Count == original.Count, "All phases survive roundtrip");
                for (int index = 0; index < original.Count; index++)
                {
                    CheckState(original[index], restored[index]);
                    Check(!Object.ReferenceEquals(original[index].Cargo, restored[index].Cargo)
                        && !Object.ReferenceEquals(original[index].Cargo[0], restored[index].Cargo[0]),
                        "Roundtrip creates independent cargo");
                    Check(!Object.ReferenceEquals(original[index].Order[0], restored[index].Order[0]),
                        "Roundtrip creates independent orders");
                }
                // Repeated serialization must neither reset wear nor compound it.
                TradingFleetSave.Write(parsed.DocumentElement, restored);
                List<FleetShipState> second = TradingFleetSave.Read(parsed.DocumentElement);
                for (int index = 0; index < restored.Count; index++)
                    CheckState(restored[index], second[index]);
                restored[0].Cargo[0].Durability = 1f;
                Check(original[0].Cargo[0].Durability == 0.37f && second[0].Cargo[0].Durability == 0.37f,
                    "Restored wear cannot mutate prior state");
            }
            finally { Thread.CurrentThread.CurrentCulture = culture; }

            TradingFleetSave.Write(document.DocumentElement, original);
            Check(document.DocumentElement.SelectNodes(TradingFleetSave.Key).Count == 1,
                "Writing twice replaces rather than duplicates fleet");
            Check(document.DocumentElement["vanilla"].GetAttribute("value") == "keep",
                "Codec preserves unrelated save data");
            document.LoadXml("<colony><vanilla value=\"keep\" /></colony>");
            Check(TradingFleetSave.Read(document.DocumentElement).Count == 0, "Old saves without fleet flag");
            Check(TradingFleetSave.Read(null).Count == 0, "Missing save node");
            Check(TradingFleetSave.Read(FleetDocument(new List<FleetShipState>()).DocumentElement).Count == 0,
                "Empty fleet roundtrip");
        }

        private static void ExpectFormat(Action action, string message)
        {
            bool rejected = false;
            try { action(); }
            catch (FormatException) { rejected = true; }
            Check(rejected, message);
        }

        private static void FleetReadValidation()
        {
            XmlDocument document = FleetDocument(FleetFixture());
            XmlElement root = document.DocumentElement[TradingFleetSave.Key];
            root.AppendChild(root.FirstChild.CloneNode(true));
            ExpectFormat(delegate { TradingFleetSave.Read(document.DocumentElement); }, "Duplicate fleet ID rejected on read");
            document = FleetDocument(FleetFixture());
            root = document.DocumentElement[TradingFleetSave.Key];
            ((XmlElement)root.ChildNodes[2]).SetAttribute("native-id", ((XmlElement)root.ChildNodes[1]).GetAttribute("native-id"));
            ExpectFormat(delegate { TradingFleetSave.Read(document.DocumentElement); }, "Duplicate native ID rejected on read");
            string[] fields = { "progress", "remaining", "cargo", "order" };
            string[] nonfinite = { "NaN", "Infinity", "-Infinity" };
            foreach (string field in fields)
            {
                foreach (string value in nonfinite)
                {
                    document = FleetDocument(FleetFixture());
                    XmlElement vessel = document.DocumentElement[TradingFleetSave.Key]["vessel"];
                    if (field == "cargo" || field == "order")
                        vessel[field]["item"].SetAttribute("durability", value);
                    else
                        vessel.SetAttribute(field, value);
                    ExpectFormat(delegate { TradingFleetSave.Read(document.DocumentElement); }, "Nonfinite " + field + " rejected on read");
                }
            }
            string[] invalidFields = { "id", "native-id", "port", "style", "phase", "progress", "remaining",
                "fuel", "commission", "buy-percent", "voyages", "coins" };
            string[] invalidValues = { "-1", "-2", "-2", "6", "999", "1.01", "-1", "7", "51", "101", "-1", "-1" };
            for (int index = 0; index < invalidFields.Length; index++)
            {
                document = FleetDocument(FleetFixture());
                document.DocumentElement[TradingFleetSave.Key]["vessel"].SetAttribute(invalidFields[index], invalidValues[index]);
                ExpectFormat(delegate { TradingFleetSave.Read(document.DocumentElement); }, "Invalid " + invalidFields[index] + " rejected");
            }
            document = FleetDocument(FleetFixture());
            document.DocumentElement[TradingFleetSave.Key].SetAttribute("version", "999");
            ExpectFormat(delegate { TradingFleetSave.Read(document.DocumentElement); }, "Unknown version rejected");
            foreach (string field in new string[] { "cargo", "order" })
            {
                document = FleetDocument(FleetFixture());
                XmlElement vessel = document.DocumentElement[TradingFleetSave.Key]["vessel"];
                vessel.RemoveChild(vessel[field]);
                ExpectFormat(delegate { TradingFleetSave.Read(document.DocumentElement); }, "Missing " + field + " rejected");
            }
        }

        private static void FleetWriteValidation()
        {
            float[] nonfinite = { Single.NaN, Single.PositiveInfinity, Single.NegativeInfinity };
            foreach (float value in nonfinite)
            {
                for (int field = 0; field < 4; field++)
                {
                    List<FleetShipState> ships = FleetFixture();
                    if (field == 0) ships[0].Progress = value;
                    if (field == 1) ships[0].Remaining = value;
                    if (field == 2) ships[0].Cargo[0].Durability = value;
                    if (field == 3) ships[0].Order[0].Durability = value;
                    ExpectFormat(delegate { FleetDocument(ships); }, "Nonfinite state rejected on write");
                }
            }
        }

        private static void FleetNativeDurability()
        {
            List<FleetShipState> expected = FleetFixture();
            XmlDocument document = FleetDocument(expected);
            // Older fleet metadata lacks this optional native enum. Missing
            // fields must default to Normal without resetting fractional wear.
            foreach (XmlElement item in document.DocumentElement[TradingFleetSave.Key].SelectNodes(
                "vessel/cargo/item | vessel/order/item"))
                item.RemoveAttribute("native-durability");
            foreach (FleetShipState ship in expected)
            {
                foreach (TradeCargo item in ship.Cargo) item.NativeDurability = 0;
                foreach (TradeCargo item in ship.Order) item.NativeDurability = 0;
            }
            List<FleetShipState> restored = TradingFleetSave.Read(document.DocumentElement);
            Check(restored.Count == expected.Count, "Missing native durability preserves every phase");
            for (int index = 0; index < expected.Count; index++)
                CheckState(expected[index], restored[index]);

            foreach (string manifest in new string[] { "cargo", "order" })
            {
                foreach (string value in new string[] { "-1", "2", "2147483647", "NaN", "" })
                {
                    document = FleetDocument(FleetFixture());
                    document.DocumentElement[TradingFleetSave.Key]["vessel"][manifest]["item"]
                        .SetAttribute("native-durability", value);
                    ExpectFormat(delegate { TradingFleetSave.Read(document.DocumentElement); },
                        "Invalid native durability in " + manifest + " rejected on read");
                }
                foreach (int value in new int[] { -1, 2, Int32.MinValue, Int32.MaxValue })
                {
                    List<FleetShipState> ships = FleetFixture();
                    document = FleetDocument(ships);
                    string before = document.OuterXml;
                    TradeCargo item = manifest == "cargo" ? ships[0].Cargo[0] : ships[0].Order[0];
                    item.NativeDurability = value;
                    ExpectFormat(delegate { TradingFleetSave.Write(document.DocumentElement, ships); },
                        "Invalid native durability rejected on write");
                    Check(document.OuterXml == before, "Rejected native durability preserves saved fleet");
                }
            }
        }

        private static void FleetWriteDuplicateIds()
        {
            List<FleetShipState> ships = FleetFixture();
            ships[1].Id = ships[0].Id;
            ExpectFormat(delegate { FleetDocument(ships); }, "Duplicate fleet ID must be rejected before writing");
        }

        private static void FleetWriteDuplicateNativeIds()
        {
            List<FleetShipState> ships = FleetFixture();
            ships[2].NativeShipId = ships[1].NativeShipId;
            ExpectFormat(delegate { FleetDocument(ships); }, "Duplicate native ID must be rejected before writing");
        }

        private static void FleetWriteFailurePreservesSave()
        {
            List<FleetShipState> ships = FleetFixture();
            XmlDocument document = FleetDocument(ships);
            string before = document.OuterXml;
            ships[1].Progress = Single.NaN; // Fail after one valid vessel.
            ExpectFormat(delegate { TradingFleetSave.Write(document.DocumentElement, ships); }, "Invalid replacement rejected");
            Check(document.OuterXml == before, "Rejected write must preserve existing fleet XML");
        }

        private static string CargoText(List<TradeCargo> items)
        {
            StringBuilder text = new StringBuilder();
            foreach (TradeCargo item in items)
            {
                if (item == null) { text.Append("<null>;"); continue; }
                text.Append(item.Type == null ? "<null>" : item.Type.Length.ToString(CultureInfo.InvariantCulture));
                text.Append(':').Append(item.Type).Append('/').Append(item.Subtype)
                    .Append('/').Append(item.Count).Append('/').Append(item.UnitValue)
                    .Append('/').Append(item.Durability.ToString("R", CultureInfo.InvariantCulture))
                    .Append('/').Append(item.NativeDurability).Append(';');
            }
            return text.ToString();
        }

        private static string QuoteText(TradeQuote quote)
        {
            return quote.Sold + "|" + quote.Gross + "|" + quote.Coins + "|" + CargoText(quote.Cargo);
        }

        private static void WriteSnapshots(Stream stream)
        {
            BinaryWriter writer = new BinaryWriter(stream);
            writer.Write("TradingMarketChecks-v2");
            int[] seeds = { Int32.MinValue, -123456, -1, 0, 1, 123456, Int32.MaxValue };
            writer.Write(seeds.Length);
            foreach (int seed in seeds)
            {
                List<TradeCargo> items = Fixture();
                items[0].Durability = 0.37f;
                items[0].NativeDurability = 1;
                items[1].Durability = 0f;
                items.Add(Cargo("\u91d1\U0001F680", Int32.MinValue, 0, 17));
                writer.Write(seed);
                writer.Write(3);
                writer.Write(25);
                writer.Write("Bioplastic");
                writer.Write(7);
                writer.Write(50);
                writer.Write(items.Count);
                foreach (TradeCargo item in items)
                {
                    writer.Write(item.Type);
                    writer.Write(item.Subtype);
                    writer.Write(item.Count);
                    writer.Write(item.UnitValue);
                    writer.Write(item.Durability);
                    writer.Write(item.NativeDurability);
                }
                writer.Write(QuoteText(TradingMarket.Resolve(items, 3, 25, seed, "Bioplastic", 7, 50)));
            }
            List<FleetShipState> ships = FleetFixture();
            writer.Write(FleetDocument(ships).OuterXml);
            writer.Write(ships.Count);
            foreach (FleetShipState ship in ships)
            {
                writer.Write(StateText(ship));
                writer.Write(QuoteText(ResolveShip(ship)));
            }
            writer.Flush();
        }

        private static void VerifySnapshots(Stream stream)
        {
            BinaryReader reader = new BinaryReader(stream);
            Check(reader.ReadString() == "TradingMarketChecks-v2", "Snapshot version");
            int count = reader.ReadInt32();
            Check(count == 7, "Snapshot count");
            for (int i = 0; i < count; i++)
            {
                int seed = reader.ReadInt32();
                int fuel = reader.ReadInt32();
                int commission = reader.ReadInt32();
                string buyType = reader.ReadString();
                int buyValue = reader.ReadInt32();
                int buyPercent = reader.ReadInt32();
                int rows = reader.ReadInt32();
                List<TradeCargo> items = new List<TradeCargo>();
                for (int row = 0; row < rows; row++)
                {
                    TradeCargo item = Cargo(reader.ReadString(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
                    item.Durability = reader.ReadSingle();
                    item.NativeDurability = reader.ReadInt32();
                    items.Add(item);
                }
                string expected = reader.ReadString();
                Check(expected == QuoteText(TradingMarket.Resolve(items, fuel, commission, seed, buyType, buyValue, buyPercent)),
                    "Serialized departure reproduces quote after reload");
            }
            XmlDocument document = new XmlDocument();
            document.LoadXml(reader.ReadString());
            List<FleetShipState> ships = TradingFleetSave.Read(document.DocumentElement);
            Check(ships.Count == reader.ReadInt32(), "Fleet snapshot ship count");
            foreach (FleetShipState ship in ships)
            {
                Check(StateText(ship) == reader.ReadString(), "Fleet state roundtrip across processes");
                Check(QuoteText(ResolveShip(ship)) == reader.ReadString(), "No reroll across processes using actual codec");
                Check(ship.ReservationDelay == 0f, "Fresh-process reload resets transient reservation delay");
            }
            Check(stream.Position == stream.Length, "Entire snapshot consumed");
        }
    }
}
