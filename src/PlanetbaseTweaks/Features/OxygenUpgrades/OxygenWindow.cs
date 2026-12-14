using HarmonyLib;
using Planetbase;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(GuiMenuSystem), "setActionMenu")]
    internal static class OxygenMenu
    {
        private static void Postfix(GuiMenu ___mMenuAction, ref GuiMenu ___mCurrentMenu)
        {
            if (!FeatureSettings.Oxygen) return;
            var module = Selection.getSelected() as Module;
            if (___mMenuAction == null || !OxygenUpgrades.IsGenerator(module) || !module.isBuilt()) return;
            ___mMenuAction.addItem(new GuiMenuItem(ResourceList.StaticIcons.OxygenGeneration,
                "Upgrade oxygen generator", delegate {
                    var game = GameManager.getInstance().getGameState() as GameStateGame;
                    if (game == null || Selection.getSelected() != module || module.isDestroyed()
                        || CameraManager.getInstance().isCinematic() || Input.GetKey(KeyCode.Space)) return;
                    var gui = (GameGui)AccessTools.Field(typeof(GameStateGame), "mGameGui").GetValue(game);
                    if (!gui.isWindowVisible()) gui.setWindow(new OxygenWindow(gui, module));
                }));
            ___mCurrentMenu = ___mMenuAction;
        }
    }

    internal sealed class OxygenWindow : GuiWindow
    {
        private readonly GameGui gui;
        private readonly Module module;
        private readonly int level;
        private readonly ResourceContainer order;
        private readonly bool unlocked;
        private readonly ResourceAmount[] cost;
        private readonly GuiLabelItem[] progress, stock;
        private readonly GuiLabelItem phase, work;

        internal OxygenWindow(GameGui gui, Module module)
            : base(new GuiLabelItem(module.getName(), module.getIcon()))
        {
            this.gui = gui;
            this.module = module;
            mHelpId = TweaksHelp.Oxygen;
            level = OxygenUpgrades.Level(module);
            order = OxygenUpgrades.Order(module);
            unlocked = OxygenUpgrades.Unlocked();
            bool maximum = level == OxygenUpgrades.MaxLevel;
            int target = maximum ? level : level + 1;
            int capacity = OxygenUpgrades.Capacity(module, target);
            string use = (capacity / 20f).ToString("0.##");
            phase = new GuiLabelItem((maximum ? "Maximum level " : "Upgrade to level ") + target);
            mRootItem.addChild(phase);
            var icons = ResourceList.StaticIcons;
            Row(new GuiLabelItem(capacity + " people", icons.OxygenGeneration, "Oxygen capacity"),
                new GuiLabelItem(use + " kW", icons.PowerConsumption, "Power consumption"),
                new GuiLabelItem(use, icons.WaterConsumption, "Water consumption"));
            if (!maximum)
            {
                cost = OxygenMaterials.Cost(module, target);
                progress = new GuiLabelItem[cost.Length];
                stock = new GuiLabelItem[cost.Length];
                Row(new GuiLabelItem("Material"), new GuiLabelItem(order == null ? "Required" : "Delivered"),
                    new GuiLabelItem("Available"));
                for (int i = 0; i < cost.Length; i++)
                {
                    var type = cost[i].getResourceType();
                    progress[i] = new GuiLabelItem("");
                    stock[i] = new GuiLabelItem("");
                    Row(new GuiLabelItem(type.getNamePlural(), type.getIcon()), progress[i], stock[i]);
                }
                work = new GuiLabelItem(OxygenUpgrades.Duration(target) + " s installation", icons.Build,
                    "Time at normal construction speed");
                mRootItem.addChild(work);
                Refresh();
                if (order != null)
                {
                    mRootItem.addChild(new GuiButtonItem("Cancel upgrade", delegate {
                        if (!Current() || OxygenUpgrades.Order(module) != order) return;
                        OxygenUpgrades.Cancel(module);
                        onCancel();
                    }));
                }
                else if (!unlocked) Label("Reach 100 colonists to unlock upgrades.");
                else
                {
                    mRootItem.addChild(new GuiButtonItem("Upgrade to level " + target, delegate {
                        if (Current() && OxygenUpgrades.Queue(module, target)) onCancel();
                    }));
                }
            }
            mRootItem.addChild(new GuiButtonItem("Close", delegate { if (gui.getWindow() == this) onCancel(); }));
        }

        private void Refresh()
        {
            for (int i = 0; i < cost.Length; i++)
            {
                var type = cost[i].getResourceType();
                string required = cost[i].getAmount().ToString();
                progress[i].setText(order == null ? required : order.getCountOf(type) + " / " + required);
                stock[i].setText(OxygenMaterials.AvailableCount(type).ToString());
            }
            if (order == null) return;
            if (!OxygenUpgrades.Ready(module))
            {
                phase.setText("Delivering for level " + (level + 1));
                return;
            }
            int percent = (int)(100 * OxygenUpgrades.Work(module) / OxygenUpgrades.Duration(level + 1));
            phase.setText("Installing level " + (level + 1) + "     " + percent + "%");
            var builder = module.getFirstInteraction() as InteractionBuild;
            work.setText(!OxygenUpgrades.Accessible(module) ? "Waiting for access"
                : builder == null ? "Waiting for an engineer or Constructor bot"
                : "Builder   " + builder.getCharacter().getName());
        }

        private bool Current()
        {
            return gui.getWindow() == this && !module.isDestroyed() && Selection.getSelected() == module;
        }
        private void Label(string text) { mRootItem.addChild(new GuiLabelItem(text)); }
        private void Row(params GuiLabelItem[] cells)
        {
            var row = new GuiRowItem(cells.Length);
            foreach (var cell in cells) row.addChild(cell);
            mRootItem.addChild(row);
        }

        public override Exclusivity getExclusivity() { return Exclusivity.Exclusive; }
        public override float getWidth() { return Mathf.Min(Screen.width * .92f, Screen.height * .88f); }
        public override void update()
        {
            if (gui.getWindow() != this) return;
            if (!Current()) { onCancel(); return; }
            if (level != OxygenUpgrades.Level(module) || order != OxygenUpgrades.Order(module)
                || unlocked != OxygenUpgrades.Unlocked()) gui.setWindow(new OxygenWindow(gui, module));
            else if (cost != null) Refresh();
        }
    }
}
