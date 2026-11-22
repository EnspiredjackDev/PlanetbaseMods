using HarmonyLib;
using Planetbase;
using System;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // Planetbase stores these class names as type IDs in saves.
    internal sealed class ModuleTypeDatacenter : ModuleType, Localizable
    {
        internal ModuleTypeDatacenter(ComponentType serverRack)
        {
            mMinSize = mMaxSize = mDefaultSize = 1;
            // Reuse the Factory's cross layout: four rack bays around a central aisle.
            mLayoutType = LayoutType.Cross;
            mFlags = FlagDome | FlagLightAtNight | FlagWalkable | FlagSnapComponents;
            mPowerGeneration = -2000;
            mRequiredStructure.set<ModuleTypeFactory>();
            mComponentTypes = new[] { serverRack };
            mCost = Mining.Cost(12, 10, 4);
            mIcon = DatacenterArt.CreateIcon(true);
            mName = "Datacenter";
            mTooltip = "Houses server racks for crypto mining.";
        }

        // Keep the mod's strings when the game refreshes its language tables.
        void Localizable.initStrings() { }
    }

    internal sealed class ServerRack : ComponentType, Localizable
    {
        internal ServerRack()
        {
            mFlags = FlagCanBeDisabled;
            mRadius = 1.05f;
            mHeight = 1.85f;
            mPowerGeneration = -2000;
            mConstructionCosts = Mining.Cost(4, 2, 5);
            mIcon = DatacenterArt.CreateIcon(false);
            mName = "Server Rack";
            mTooltip = "Mines 18-22 trade coins per full powered day. All racks pay together at day end.";
        }

        void Localizable.initStrings() { }
    }
}
