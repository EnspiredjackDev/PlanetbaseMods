using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseTweaks
{
    // These names are persistent type IDs. Register before menus and save loading.
    internal sealed class TechReinforcedRobotics : Tech, Localizable
    {
        internal TechReinforcedRobotics(Tech original)
        {
            mValue = 800;
            mMerchantCategory = original.getMerchantCategory();
            mIcon = CreateIcon(Color.cyan);
            mName = "Reinforced Robotics";
            mDescription = "Unlocks the Reinforcement Foundry and Reinforced Bot Workshop.";
        }

        internal static Texture2D CreateIcon(Color32 colour)
        {
            var constructor = ResourceUtil.loadIconColor("Techs/icon_constructor_bot", colour);
            var icon = ItemIcons.Reinforced(constructor, colour);
            Object.Destroy(constructor);
            return icon;
        }

        void Localizable.initStrings() { }
    }

    internal sealed class ReinforcedSemiconductors : ResourceType, Localizable
    {
        internal ReinforcedSemiconductors(ResourceType original)
        {
            mModel = (GameObject)AccessTools.Field(typeof(ResourceType), "mModel").GetValue(original);
            mSize = original.getSize();
            mIcon = ItemIcons.Reinforced(original.getIcon(), new Color32(96, 172, 178, 255));
            mName = "Reinforced Semiconductor";
            mNamePlural = "Reinforced Semiconductors";
            mSubtitle = "Hardened circuitry for reinforced robots";
            mValue = 60;
            mFlags = FlagLight | FlagManufactured | FlagCanBeBusy;
            mMerchantCategory = original.getMerchantCategory();
            mStatsColor = original.getStatsColor();
        }

        void Localizable.initStrings() { }
    }

    internal sealed class ReinforcementFoundry : ComponentType, Localizable
    {
        internal ReinforcementFoundry(ComponentType original)
        {
            mConstructionCosts = Mining.Cost(2, 1, 1);
            mFlags = FlagRequiresOperator | FlagCanBeDisabled | FlagStoreProduction;
            mPowerGeneration = -1000;
            mResourceProductionPeriod = 180f;
            mEmbeddedResourceCount = 2;
            mOperatorSpecialization = SpecializationList.find<Engineer>();
            mRequiredTech = TechList.find<TechReinforcedRobotics>();
            mPrefabName = "PrefabSemiconductorFoundry";
            mIcon = ItemIcons.Reinforced(original.getIcon(), GuiStyles.UiColorMain);
            mName = "Reinforcement Foundry";
            mTooltip = "An Engineer can make Reinforced Semiconductors here.";
            addResourceConsumption<Semiconductors>();
            addResourceConsumption<Metal>();
            addResourceProduction<ReinforcedSemiconductors>(ResourceSubtype.None);
            mUsageAnimations = original.getUsageAnimations();
        }

        void Localizable.initStrings() { }
    }

    internal sealed class ReinforcedBotWorkshop : ComponentType, Localizable
    {
        internal ReinforcedBotWorkshop(ComponentType original)
        {
            mConstructionCosts = Mining.Cost(4, 2, 2);
            mFlags = FlagRequiresOperator | FlagCanBeDisabled | FlagAlternativeProduction;
            mPowerGeneration = -4000;
            mResourceProductionPeriod = 630f;
            mEmbeddedResourceCount = 4;
            mOperatorSpecialization = SpecializationList.find<Engineer>();
            mRequiredTech = TechList.find<TechReinforcedRobotics>();
            mPrefabName = "PrefabBotWorkshop";
            mIcon = ItemIcons.Reinforced(original.getIcon(), GuiStyles.UiColorMain);
            mName = "Reinforced Bot Workshop";
            mTooltip = "An Engineer can build reinforced bots here.";
            addResourceConsumption<Metal>();
            addResourceConsumption<Bioplastic>();
            addResourceConsumption<Semiconductors>();
            addResourceConsumption<ReinforcedSemiconductors>();
            addBotProduction<Carrier>();
            addBotProduction<Constructor>();
            addBotProduction<Driller>();
            mUsageAnimations = original.getUsageAnimations();
        }

        void Localizable.initStrings() { }
    }
}
