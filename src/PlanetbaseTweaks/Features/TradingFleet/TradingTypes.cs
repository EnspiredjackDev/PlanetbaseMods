using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // Class names are persistent save IDs. Fleet behavior owns the ship patent
    // checks; these types only register the content and native production chain.
    internal sealed class TechOrbitalShipbuilding : Tech, Localizable
    {
        internal TechOrbitalShipbuilding(Tech original)
        {
            mValue = 1600;
            mMerchantCategory = original.getMerchantCategory();
            mIcon = TradingArt.NativeIcon("Modules/icon_starport", Color.cyan, false);
            mName = "Orbital Shipbuilding";
            mDescription = "Unlocks the Rocket Parts Workshop in the Factory and "
                + "ship construction at a Trading Port.";
        }

        void Localizable.initStrings() { }
    }

    internal sealed class TechSolidPropellant : Tech, Localizable
    {
        internal TechSolidPropellant(Tech original)
        {
            mValue = 1200;
            mMerchantCategory = original.getMerchantCategory();
            mIcon = TradingArt.NativeIcon("Components/icon_bioplastic_processor", Color.cyan, false);
            mName = "Solid Propellant";
            mDescription = "Unlocks the Solid Fuel Press in the Factory.";
        }

        void Localizable.initStrings() { }
    }

    internal sealed class RocketParts : ResourceType, Localizable
    {
        internal RocketParts(ResourceType original)
        {
            mModel = (GameObject)AccessTools.Field(typeof(ResourceType), "mModel").GetValue(original);
            mSize = original.getSize();
            mStatsColor = original.getStatsColor();
            mIcon = TradingArt.Icon(original.getIcon(), mStatsColor, false);
            mName = "Rocket Parts";
            mNamePlural = "Rocket Parts";
            mSubtitle = "Assemblies for trading fleet ships";
            mValue = 80;
            mFlags = FlagManufactured | FlagCanBeBusy;
            mMerchantCategory = original.getMerchantCategory();
        }

        void Localizable.initStrings() { }
    }

    internal sealed class SolidRocketFuel : ResourceType, Localizable
    {
        internal SolidRocketFuel(ResourceType original)
        {
            mModel = (GameObject)AccessTools.Field(typeof(ResourceType), "mModel").GetValue(original);
            mSize = original.getSize();
            mStatsColor = original.getStatsColor();
            mIcon = TradingArt.Icon(original.getIcon(), mStatsColor, false);
            mName = "Solid Rocket Fuel";
            mNamePlural = "Solid Rocket Fuel";
            mSubtitle = "Propellant for trading fleet voyages";
            mValue = 35;
            mFlags = FlagManufactured | FlagCanBeBusy;
            mMerchantCategory = original.getMerchantCategory();
        }

        void Localizable.initStrings() { }
    }

    internal sealed class RocketPartsWorkshop : ComponentType, Localizable
    {
        internal RocketPartsWorkshop(ComponentType original)
        {
            mConstructionCosts = TradingRegistration.Cost(6, 4, 3);
            mFlags = FlagRequiresOperator | FlagCanBeDisabled | FlagStoreProduction | FlagSparks;
            mPowerGeneration = -3000;
            mResourceProductionPeriod = 360f;
            mEmbeddedResourceCount = 4;
            mOperatorSpecialization = SpecializationList.find<Engineer>();
            mRequiredTech = TechList.find<TechOrbitalShipbuilding>();
            mPrefabName = "PrefabSparesWorkshop";
            mRadius = original.getRadius();
            mHeight = original.getHeight();
            mIcon = TradingArt.Icon(original.getIcon(), GuiStyles.UiColorMain, false);
            mName = "Rocket Parts Workshop";
            mTooltip = "An Engineer can make Rocket Parts here.";
            // Native consumption removes one physical crate for every list entry.
            // Registration supplies the scoped quantity checks missing in vanilla.
            addResourceConsumption<Metal>();
            addResourceConsumption<Metal>();
            addResourceConsumption<Semiconductors>();
            addResourceConsumption<Bioplastic>();
            addResourceProduction<RocketParts>(ResourceSubtype.None);
            mUsageAnimations = original.getUsageAnimations();
        }

        void Localizable.initStrings() { }
    }

    internal sealed class SolidFuelPress : ComponentType, Localizable
    {
        internal SolidFuelPress(ComponentType original)
        {
            mConstructionCosts = TradingRegistration.Cost(4, 4, 2);
            mFlags = FlagRequiresOperator | FlagCanBeDisabled | FlagStoreProduction
                | FlagKeepAnchorPointAwayFromCorridor;
            mPowerGeneration = -2000;
            mResourceProductionPeriod = 240f;
            mEmbeddedResourceCount = 3;
            mOperatorSpecialization = SpecializationList.find<Engineer>();
            mRequiredTech = TechList.find<TechSolidPropellant>();
            mPrefabName = "PrefabBioplasticProcessor";
            mRadius = original.getRadius();
            mHeight = original.getHeight();
            mIcon = TradingArt.Icon(original.getIcon(), GuiStyles.UiColorMain, false);
            mName = "Solid Fuel Press";
            mTooltip = "An Engineer can make Solid Rocket Fuel here.";
            addResourceConsumption<Bioplastic>();
            addResourceConsumption<MedicinalPlants>();
            addResourceConsumption<Metal>();
            addResourceProduction<SolidRocketFuel>(ResourceSubtype.None);
            mUsageAnimations = original.getUsageAnimations();
        }

        void Localizable.initStrings() { }
    }

    internal sealed class ModuleTypeTradingPort : ModuleType, Localizable
    {
        internal const int SizeIndex = 4;
        internal const int PowerDraw = 8000;

        internal ModuleTypeTradingPort(ModuleType original)
        {
            mMinSize = mMaxSize = mDefaultSize = SizeIndex;
            mExterior = true;
            // Starport is FlagStarport | FlagBlinkingLights. Retain its lights
            // but neither arrival flag, so vanilla ships cannot choose this port.
            mFlags = FlagBlinkingLights;
            mHeight = original.getHeight();
            mExteriorNavRadius = original.getExteriorNavRadius();
            mRelatedPanel = Panel.Invalid;
            mRequiredStructure.set<ModuleTypeStarport>();
            mCost = TradingRegistration.Cost(30, 20, 12);
            // Size 4 has factor (10 + 1) / 2 = 5.5. Integer base power cannot
            // express exactly 8000 / 5.5, so TradingPortPower corrects rounding.
            mPowerGeneration = -Mathf.RoundToInt(PowerDraw / ((BaseCosts[SizeIndex] + 1) * .5f));
            mIcon = TradingArt.Icon(original.getIcon(), GuiStyles.UiColorMain, true);
            mName = "Trading Port";
            mTooltip = "Builds and services the colony's trading ships.";
        }

        void Localizable.initStrings() { }
    }
}
