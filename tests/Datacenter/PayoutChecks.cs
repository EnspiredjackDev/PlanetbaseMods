using System;
using System.Globalization;
using System.Threading;
using System.Xml;

namespace PlanetbaseTweaks
{
    internal static class PayoutChecks
    {
        private static int assertions;

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 2 && args[0] == "--write")
                {
                    var pending = new MiningPayout();
                    pending.AdvanceToDay(12);
                    pending.Add(18);
                    pending.Add(22);
                    var document = Colony();
                    pending.Write(document.DocumentElement);
                    document.Save(args[1]);
                }
                else if (args.Length == 2 && args[0] == "--verify")
                {
                    var document = new XmlDocument();
                    document.Load(args[1]);
                    var restored = MiningPayout.Read(document.DocumentElement);
                    Equal(40, restored.PendingCoins, "cross-process pending coins");
                    Equal(0, restored.AdvanceToDay(12), "reload does not pay immediately");
                    Equal(40, restored.AdvanceToDay(13), "reload pays once at next day");
                    Equal(0, restored.AdvanceToDay(13), "reload cannot duplicate payout");
                }
                else
                {
                    DailyBatch();
                    Persistence();
                    Compatibility();
                }
                Console.WriteLine("PASS mining payouts: " + assertions + " assertions");
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine("FAIL mining payouts: " + error);
                return 1;
            }
        }

        private static void DailyBatch()
        {
            var payout = new MiningPayout();
            Equal(0, payout.AdvanceToDay(100), "starting an existing colony pays nothing");
            // Different racks finish at different times throughout the day.
            payout.Add(18);
            Equal(0, payout.AdvanceToDay(100), "first rack waits for day end");
            payout.Add(22);
            Equal(0, payout.AdvanceToDay(100), "second rack waits for day end");
            payout.Add(20);
            Equal(60, payout.PendingCoins, "all racks share one accumulated balance");
            Equal(60, payout.AdvanceToDay(101), "one combined payout");
            Equal(0, payout.PendingCoins, "paid earnings are removed");
            for (int i = 0; i < 100; i++)
                Equal(0, payout.AdvanceToDay(101), "repeated or paused updates do not repay");
            Equal(0, payout.AdvanceToDay(102), "empty day has no payout");
            payout.Add(44); // More than one cycle in a production update.
            Equal(44, payout.AdvanceToDay(105), "skipping days settles pending coins once");
            Equal(0, payout.AdvanceToDay(105), "skipped days do not duplicate payment");
            Equal(0, payout.AdvanceToDay(104), "backwards clock cannot reopen a paid day");
            payout.Add(0);
            payout.Add(-1);
            Equal(0, payout.PendingCoins, "nonpositive amounts cannot change earnings");
        }

        private static void Persistence()
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
            var payout = new MiningPayout();
            payout.AdvanceToDay(7);
            payout.Add(73);
            var document = Colony();
            var unrelated = document.CreateElement("tweaks-trading-fleet");
            document.DocumentElement.AppendChild(unrelated);
            payout.Write(document.DocumentElement);
            payout.Write(document.DocumentElement);
            Equal(1, document.SelectNodes("//" + MiningPayout.SaveKey).Count,
                "save replaces previous metadata");
            Equal(1, document.SelectNodes("//tweaks-trading-fleet").Count,
                "save preserves unrelated metadata");

            // Parse a new XML document rather than retaining the original node.
            var copy = new XmlDocument();
            copy.LoadXml(document.OuterXml);
            var restored = MiningPayout.Read(copy.DocumentElement);
            Equal(7, restored.Day, "saved day is restored");
            Equal(73, restored.PendingCoins, "unpaid earnings survive reload");
            Equal(0, restored.AdvanceToDay(7), "same-day reload stays unpaid");
            Equal(73, restored.AdvanceToDay(8), "next boundary pays restored total");

            restored.Write(copy.DocumentElement);
            restored = MiningPayout.Read(copy.DocumentElement);
            Equal(0, restored.AdvanceToDay(8), "reload after payment does not pay again");
            Equal(0, restored.AdvanceToDay(9), "following empty day stays empty");
            restored.Add(19);
            restored.Write(copy.DocumentElement);
            restored = MiningPayout.Read(copy.DocumentElement);
            Equal(19, restored.AdvanceToDay(10), "next mining cycle pays normally");

            var empty = new MiningPayout();
            empty.Write(copy.DocumentElement);
            Equal(-1, MiningPayout.Read(copy.DocumentElement).Day,
                "save before first update round trips");
        }

        private static void Compatibility()
        {
            var document = Colony();
            var fresh = MiningPayout.Read(document.DocumentElement);
            Equal(0, fresh.PendingCoins, "old saves receive no invented earnings");
            Equal(0, fresh.AdvanceToDay(321), "old save initializes at its current day");
            fresh.Add(21);
            Equal(21, fresh.AdvanceToDay(322), "old saves begin batching new earnings");
            Equal(0, MiningPayout.Read(null).PendingCoins, "missing colony resets pending state");

            foreach (string attributes in new[] {
                "", "day='7'", "day='7' coins='-10'", "day='-2' coins='20'",
                "day='x' coins='20'", "day='7' coins='2147483648'"
            })
            {
                document.LoadXml("<colony><" + MiningPayout.SaveKey + " " + attributes + "/></colony>");
                var invalid = MiningPayout.Read(document.DocumentElement);
                Equal(0, invalid.PendingCoins, "invalid metadata cannot grant coins");
                Equal(-1, invalid.Day, "invalid metadata resets the day");
            }
        }

        private static XmlDocument Colony()
        {
            var document = new XmlDocument();
            document.LoadXml("<colony/>");
            return document;
        }

        private static void Equal(int expected, int actual, string label)
        {
            assertions++;
            if (expected != actual)
                throw new Exception(label + ": expected " + expected + ", got " + actual);
        }
    }
}
