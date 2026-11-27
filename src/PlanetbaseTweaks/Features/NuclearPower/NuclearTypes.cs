using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // Persistent save IDs: do not rename these types.
    internal sealed class TechNuclearFission : Tech, Localizable
    {
        internal TechNuclearFission(Tech original)
        {
            mValue = 500;
            mMerchantCategory = original.getMerchantCategory();
            mIcon = NuclearArt.Symbol(Color.cyan);
            mName = "Nuclear Fission";
            mDescription = "Unlocks Uranium Mines (Driller bots only), Fuel Rod Processors "
                + "in the Processing Plant, and Nuclear Power Plants.";
        }
        void Localizable.initStrings() { }
    }

    internal sealed class Uranium : ResourceType, Localizable
    {
        internal Uranium(ResourceType original)
        {
            mModel = (GameObject)AccessTools.Field(typeof(ResourceType), "mModel").GetValue(original);
            mSize = original.getSize();
            mStatsColor = new Color32(138, 170, 91, 255);
            mIcon = NuclearArt.Icon(original.getIcon(), mStatsColor);
            mName = mNamePlural = "Uranium";
            mSubtitle = "Shielded uranium concentrate; refine into fuel rods";
            mValue = 25;
            mFlags = FlagCanBeBusy;
            mMerchantCategory = original.getMerchantCategory();
        }
        void Localizable.initStrings() { }
    }

    internal sealed class NuclearFuelRod : ResourceType, Localizable
    {
        internal NuclearFuelRod(ResourceType original)
        {
            mModel = (GameObject)AccessTools.Field(typeof(ResourceType), "mModel").GetValue(original);
            mSize = original.getSize();
            mStatsColor = original.getStatsColor();
            mIcon = NuclearArt.Icon(original.getIcon(), mStatsColor);
            mName = "Nuclear Fuel Rod";
            mNamePlural = "Nuclear Fuel Rods";
            mSubtitle = "Shielded fuel assembly; three full-power reactor days";
            mValue = 65;
            mFlags = FlagManufactured | FlagCanBeBusy;
            mMerchantCategory = original.getMerchantCategory();
        }
        void Localizable.initStrings() { }
    }

    internal sealed class FuelRodProcessor : ComponentType, Localizable
    {
        internal FuelRodProcessor(ComponentType original)
        {
            mConstructionCosts = Mining.Cost(6, 4, 4);
            mFlags = FlagRequiresOperator | FlagCanBeDisabled | FlagStoreProduction;
            mPowerGeneration = -4000;
            mResourceProductionPeriod = 360;
            mEmbeddedResourceCount = 2;
            mOperatorSpecialization = SpecializationList.find<Engineer>();
            mRequiredTech = TechList.find<TechNuclearFission>();
            mPrefabName = "PrefabMetalProcessor";
            mRadius = original.getRadius();
            mHeight = original.getHeight();
            mIcon = NuclearArt.Icon(original.getIcon(), GuiStyles.UiColorMain);
            mName = "Fuel Rod Processor";
            mTooltip = "1 uranium + 1 metal -> 1 nuclear fuel rod. Engineer; 360 seconds of work; 4 kW.";
            mUsageAnimations = original.getUsageAnimations();
            addResourceConsumption<Uranium>();
            addResourceConsumption<Metal>();
            addResourceProduction<NuclearFuelRod>(ResourceSubtype.None);
        }
        void Localizable.initStrings() { }
    }

    // An integral, automatically built part of the plant. Native transformer AI
    // delivers real crates to its saved container, including across restarts.
    internal sealed class ReactorFuelHatch : ComponentType, Localizable
    {
        internal ReactorFuelHatch()
        {
            mConstructionCosts = new ResourceAmounts();
            mRadius = .45f;
            mHeight = .65f;
            mEmbeddedResourceCount = 1;
            addResourceConsumption<NuclearFuelRod>();
            mIcon = NuclearArt.Symbol(GuiStyles.UiColorMain);
            mName = "Reactor Fuel Hatch";
            mTooltip = "Automatic shielded refuelling: one reserve rod. Included with the power plant.";
        }
        void Localizable.initStrings() { }
    }

    internal sealed class ModuleTypeUraniumMine : ModuleType, Localizable
    {
        internal ModuleTypeUraniumMine(ModuleType original)
        {
            mMinSize = mMaxSize = mDefaultSize = 1;
            mExterior = true;
            mFlags = FlagMine | FlagDome | FlagNoFoundations | FlagPriorityControls;
            mMaxUsers = 3;
            mPowerGeneration = -4000; // size factor 1.5 => 6 kW
            mExteriorNavRadius = original.getExteriorNavRadius();
            mHeight = original.getHeight();
            mRequiredStructure.set<ModuleTypeRoboticsFacility>();
            mCost = Mining.Cost(16, 6, 6);
            mIcon = NuclearArt.Icon(original.getIcon(), GuiStyles.UiColorMain);
            mName = "Uranium Mine";
            mTooltip = "Requires Nuclear Fission. Only Driller bots may mine here. "
                + "Produces uranium, never ordinary ore; 600 work seconds per unit; 6 kW.";
        }
        void Localizable.initStrings() { }
    }

    internal sealed class ModuleTypeNuclearPowerPlant : ModuleType, Localizable
    {
        internal ModuleTypeNuclearPowerPlant()
        {
            mMinSize = mMaxSize = mDefaultSize = 1;
            mExterior = true;
            mPowerGeneration = 66667; // corrected to exactly 100 kW by registration patch
            mWaterGeneration = -6667;
            mCondicionDecayTime = 2400;
            mRepairResource = ResourceTypeList.find<Spares>();
            mExteriorNavRadius = 3;
            mHeight = 1;
            mRequiredStructure.set<ModuleTypeFactory>();
            mCost = Mining.Cost(40, 20, 16);
            mIcon = NuclearArt.Symbol(GuiStyles.UiColorMain);
            mName = "Nuclear Power Plant";
            mTooltip = "Requires Nuclear Fission. 100 kW; 10 water cooling; "
                + "one fuel rod per three full-power colony days. Needs spares. "
                + "Automatically shuts down without cooling or fuel.";
        }
        void Localizable.initStrings() { }
    }
}
