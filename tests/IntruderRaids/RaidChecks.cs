using PlanetbaseTweaks;
using System;
using System.Xml;

internal static class RaidChecks
{
    private static void Check(bool success, string name)
    {
        if (!success) throw new Exception(name);
    }

    private static RaidHistory Reload(RaidHistory h)
    {
        var doc = new XmlDocument();
        doc.LoadXml("<colony/>");
        h.Write(doc.DocumentElement);
        return RaidHistory.Read(doc.DocumentElement);
    }

    public static void Main()
    {
        var h = RaidHistory.Read(null);
        for (int i = 0; i < 2; i++)
        {
            Check(h.Limit(500, 1000, 100, 0) == 0, "grace period");
            Check(h.Land(12, 9, 500, true) == 9, "native size");
            h = Reload(h);
            h.Finish();
            h.Finish();
            Check(h.Defences == i + 1, "one defence per raid");
        }
        Check(h.Limit(500, 1000, 100, 0) == 12, "first escalation");
        h.Defences = 9;
        Check(h.Limit(99, 1000, 100, 0) == 0 && h.Limit(500, 449, 100, 0) == 0, "both thresholds");
        Check(h.Limit(100, 450, 100, 0) == 12 && h.Limit(175, 600, 100, 0) == 15
            && h.Limit(250, 750, 100, 0) == 18 && h.Limit(300, 850, 70, 0) == 20
            && h.Limit(400, 950, 75, 0) == 25, "tiers");
        Check(h.Limit(300, 849, 90, 0) == 18 && h.Limit(500, 1000, 45, 0) == 15, "lower ceilings");
        h.SafeUntil = 250.5;
        h = Reload(h);
        Check(h.Limit(500, 1000, 100, 250) == 0 && h.Limit(500, 1000, 100, 251) == 25, "disaster recovery");
        for (int cap = 0; cap <= 25; cap++)
        for (int roll = 0; roll < 100; roll++)
        {
            int min = RaidHistory.Roll(cap, roll, (a, b) => a);
            int max = RaidHistory.Roll(cap, roll, (a, b) => b - 1);
            Check(min <= max && max <= cap && min >= 0, "bounded roll");
            Check((max == 0) == (roll < 55 || cap < 11), "vanilla share");
            if (cap == 20)
                Check(min == (roll < 55 ? 0 : roll < 85 ? 11 : roll < 97 ? 15 : 19), "probabilities");
        }

        for (int total = 19; total <= 25; total++)
        foreach (bool escortFirst in new[] {true, false})
        {
            h = new RaidHistory { Primary = 1, Escort = 2, Total = total, Defences = 8, WatchUntil = 90.5 };
            int first = h.Land(escortFirst ? 2 : 1, 8, 400, true);
            h = Reload(h);
            Check(h.WatchUntil == 90.5, "warning deadline survives without restarting");
            h.Finish();
            Check(h.Active && h.Inbound && h.Defences == 8 && h.WatchUntil == 90.5, "one ship still inbound");
            int second = h.Land(escortFirst ? 1 : 2, 8, 400, true);
            Check(first + second == total && Math.Abs(first - second) <= 1, "shared headcount");
            h.Finish();
            Check(h.WatchUntil == 0, "no guard orders carried into next raid");
            Check(h.Recovery == 1 && h.Limit(500, 999, 90, 1000) == 0, "major cooldown");
        }

        h.Land(3, 10, 300, true);
        h.Losses = 6;
        h = Reload(h);
        h.Finish();
        Check(h.Recovery == 2 && h.Defences == 7, "heavy losses");
        h.Land(4, 9, 300, true);
        h.Finish();
        Check(h.Recovery == 1, "first recovery attack");
        h.Land(5, 9, 300, true);
        h.Finish();
        Check(h.Recovery == 0, "second recovery attack");
        h = new RaidHistory { Primary = 1, Escort = 2, Total = 21, WatchUntil = 100 };
        Check(h.Land(1, 8, 0, false) == 8 && h.Land(2, 9, 0, false) == 0 && !h.Active, "disabled in flight");
        Check(h.WatchUntil == 0, "cancelled approach clears the watch");
        h = new RaidHistory { Primary = 1, Escort = 2, Total = 20 };
        Check(h.Land(2, 9, 400, true) == 10 && Reload(h).Land(1, 8, 0, false) == 0,
            "no extra flight after disabling between landings");
        h = new RaidHistory { Primary = 1, Escort = 2, Total = 20 };
        Check(h.Land(2, 9, 400, false) == 0 && h.Land(1, 8, 400, true) == 8,
            "storm cancels enhancement even if escort arrives first");
        h = new RaidHistory { Primary = 1, Total = 20 };
        Check(h.Land(1, 8, 400, true) == 20, "single free pad");
        var doc = new XmlDocument();
        doc.LoadXml("<colony><tweaks-intruder-raids defences='-1' safe-until='NaN' total='999' /></colony>");
        h = RaidHistory.Read(doc.DocumentElement);
        Check(h.Defences == 0 && h.Total == 0 && h.SafeUntil == 0, "invalid metadata");
        doc.LoadXml("<colony><tweaks-intruder-raids primary='1' total='20' /></colony>");
        Check(RaidHistory.Read(doc.DocumentElement).WatchUntil == 0, "unwarned save cannot mobilize guards");
        doc.DocumentElement[RaidHistory.Key].SetAttribute("watch-until", "Infinity");
        Check(RaidHistory.Read(doc.DocumentElement).WatchUntil == 0, "bad deadline cannot pin guards");
        Console.WriteLine("Raid checks passed");
    }
}
