using HarmonyLib;
using Planetbase;
using System;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(GuiMenuSystem), "setActionMenu")]
    internal static class SportsMenu
    {
        private static void Postfix(GuiMenu ___mMenuAction, ref GuiMenu ___mCurrentMenu)
        {
            if (!FeatureSettings.Sports) return;
            var selected = Selection.getSelected();
            var person = selected as Human;
            var item = selected as ConstructionComponent;
            if (___mMenuAction == null) return;
            string label;
            if (Fitness.Resident(person)) label = "Fitness and titles";
            else if (item != null && item.isBuilt() && item.getComponentType() is SportsTerminal) label = "Colony games";
            else return;
            ___mMenuAction.addItem(new GuiMenuItem(item == null ? ComponentTypeList.find<Treadmill>().getIcon() : item.getIcon(),
                label, delegate { if (Selection.getSelected() == selected) Open(selected); }));
            ___mCurrentMenu = ___mMenuAction;
        }
        internal static void Open(Selectable selected)
        {
            var game = GameManager.getInstance().getGameState() as GameStateGame;
            if (game == null || CameraManager.getInstance().isCinematic() || Input.GetKey(KeyCode.Space)) return;
            var gui = (GameGui)AccessTools.Field(typeof(GameStateGame), "mGameGui").GetValue(game);
            if (!gui.isWindowVisible()) gui.setWindow(new SportsWindow(gui,selected));
        }
    }

    internal sealed class SportsWindow : GuiWindow
    {
        private readonly GameGui gui;
        private readonly Selectable selected;
        private bool dirty;
        private readonly float refreshAt = Time.realtimeSinceStartup + 1;
        internal SportsWindow(GameGui gui, Selectable selected)
            : base(new GuiLabelItem(selected.getName(),selected.getIcon()))
        {
            this.gui = gui;
            this.selected = selected;
            var item = selected as ConstructionComponent;
            mHelpId = item != null && item.getComponentType() is SportsTerminal ? TweaksHelp.Games : TweaksHelp.Fitness;
            if (item == null) Personal(Fitness.For((Character)selected));
            else if (!item.isOperational()) Label("Not operational");
            else Events(item);
            Button("Close",onCancel,true);
        }
        public override Exclusivity getExclusivity() { return Exclusivity.Exclusive; }
        public override float getWidth() { return Mathf.Min(Screen.width * .92f, Screen.height * .88f); }
        public override void update()
        {
            if (gui.getWindow() != this) return;
            if (selected.isDestroyed()) { onCancel(); return; }
            if (dirty || (Time.realtimeSinceStartup >= refreshAt && TimeManager.getInstance().getTimeScale() > 0))
                gui.setWindow(new SportsWindow(gui,selected));
        }
        private void Button(string text, Action click, bool enabled)
        {
            var button = new GuiButtonItem(text,delegate {
                if (gui.getWindow() == this && !dirty && enabled && !selected.isDestroyed()) click();
            });
            button.setEnabled(enabled);
            mRootItem.addChild(button);
        }
        private GuiLabelItem Value(string text, float width)
        {
            var label = new GuiLabelItem(text);
            var style = GuiStyles.getInstance().getLabelStyle(label.getFontSize(),FontStyle.Bold,TextAnchor.MiddleLeft);
            if (style.CalcSize(new GUIContent(text)).x > width)
            {
                string shortText = text;
                while (shortText.Length > 1 && style.CalcSize(new GUIContent(shortText + "...")).x > width)
                    shortText = shortText.Substring(0, shortText.Length - 1);
                label.setText(shortText + "...");
                label.setTooltip(text);
            }
            return label;
        }
        private void Label(string text) { mRootItem.addChild(Value(text, getWidth() * .89f)); }
        private void Row(params string[] cells)
        {
            var row = new GuiRowItem(cells.Length);
            float width = (getWidth() - 3 * GuiStyles.getIconMargin()) / cells.Length - GuiStyles.getIconMargin();
            foreach (string cell in cells) row.addChild(Value(cell, width));
            mRootItem.addChild(row);
        }
        private void Personal(Fitness f)
        {
            Row(f.Rank, (int)f.Points + " / 100", f.Minutes.ToString("0.0") + " min trained");
            Row("Walking and work +" + 5*f.Tier + "%", "Sleep loss \u2212" + (f.Tier == 3 ? 15 : 0) + "%");
            Row("Cardio " + (int)f.Cardio, "Strength " + (int)f.Strength, "Endurance " + (int)f.Endurance);
            Label("Championships won");
            for (int i = 0; i < f.Wins.Length; i++) Row(ColonyGames.Names[i], f.Wins[i].ToString());
        }
        private void Events(ConstructionComponent host)
        {
            var games = ColonyGames.Current;
            Button("Auto-schedule: " + (games.Automatic ? "On" : "Off"), delegate {
                games.Automatic = !games.Automatic;
                dirty = true;
            },true);
            if (games.Event != Meet.None)
            {
                Row(ColonyGames.Names[(int)games.Event], games.Live ? "In progress" : "Paused");
                Row(games.Entrants + " entrants", games.Remaining.ToString("0.00") + " days left");
            }
            else if (games.Cooldown > 0) Label("Next meet available in " + games.Cooldown.ToString("0.00") + " days");
            else
            {
                Row("Competition", "Required equipment");
                for (int i = 0; i < 4; i++)
                {
                    var meet = (Meet)i;
                    var row = new GuiRowItem(2);
                    var icon = meet == Meet.Running ? ComponentTypeList.find<Treadmill>().getIcon()
                        : meet == Meet.Weightlifting ? ComponentTypeList.find<WeightBench>().getIcon()
                        : meet == Meet.Climbing ? ComponentTypeList.find<ClimbingWall>().getIcon() : host.getIcon();
                    var button = new GuiLabelItem(ColonyGames.Names[i],icon);
                    button.setMultiClickId("sports-" + meet);
                    button.addCallback(delegate {
                        if (gui.getWindow() != this || dirty || host.isDestroyed()) return;
                        games.Start(host,meet);
                        dirty = true;
                    },null);
                    button.setEnabled(ColonyGames.Eligible(host,meet));
                    row.addChild(button);
                    row.addChild(new GuiLabelItem(ColonyGames.Requirements[i]));
                    mRootItem.addChild(row);
                }
            }
            if (games.LastResult != "") foreach (string line in games.LastResult.Split('\n')) Label(line);
        }
    }
}
