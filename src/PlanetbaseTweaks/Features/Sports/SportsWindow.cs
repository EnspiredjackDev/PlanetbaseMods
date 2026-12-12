using HarmonyLib;
using Planetbase;
using System;
using System.Linq;
using UnityEngine;

namespace PlanetbaseTweaks
{
    [HarmonyPatch(typeof(GuiMenuSystem), "setActionMenu")]
    internal static class SportsMenu
    {
        private static void Postfix(GuiMenu ___mMenuAction, ref GuiMenu ___mCurrentMenu)
        {
            var selected = Selection.getSelected();
            var person = selected as Human;
            var item = selected as ConstructionComponent;
            if (___mMenuAction == null) return;
            string label;
            if (Fitness.Resident(person)) label = "Fitness and titles";
            else if (item != null && item.isBuilt() && item.getComponentType() is SportsTerminal) label = "Colony games";
            else if (item != null && item.isBuilt() && item.getComponentType() is FitnessScanner) label = "Colony fitness";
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
            if (!gui.isWindowVisible()) gui.setWindow(new SportsWindow(gui,selected,0));
        }
    }

    internal sealed class SportsWindow : GuiWindow
    {
        private readonly GameGui gui;
        private readonly Selectable selected;
        private int page;
        private bool dirty;
        private readonly float refreshAt = Time.realtimeSinceStartup + 1;
        internal SportsWindow(GameGui gui, Selectable selected, int page)
            : base(new GuiLabelItem(selected.getName(),selected.getIcon()))
        {
            this.gui = gui;
            this.selected = selected;
            this.page = page;
            var item = selected as ConstructionComponent;
            if (item == null) Personal(Fitness.For((Character)selected));
            else if (!item.isOperational()) Label("Requires power and an enabled Multi-Dome and station.");
            else if (item.getComponentType() is FitnessScanner) Scan();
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
                gui.setWindow(new SportsWindow(gui,selected,page));
        }
        private void Button(string text, Action click, bool enabled)
        {
            var button = new GuiButtonItem(text,delegate {
                if (gui.getWindow() == this && !dirty && enabled && !selected.isDestroyed()) click();
            });
            button.setEnabled(enabled);
            mRootItem.addChild(button);
        }
        private void Label(string text)
        {
            var label = new GuiLabelItem(text,null,text);
            var style = GuiStyles.getInstance().getLabelStyle(label.getFontSize(),FontStyle.Bold,TextAnchor.MiddleLeft);
            string shortText = text;
            while (shortText.Length > 1 && style.CalcSize(new GUIContent(shortText)).x > getWidth() * .89f)
                shortText = shortText.Substring(0,shortText.Length-1);
            if (shortText != text) label.setText(shortText + "...");
            mRootItem.addChild(label);
        }
        private void Personal(Fitness f)
        {
            Label(f.Rank + "    " + (int)f.Points + " / 100     /     " + f.Minutes.ToString("0.0") + " min trained");
            Label("Walking and work  +" + 5*f.Tier + "%     Sleep loss  -" + (f.Tier == 3 ? 15 : 0) + "%");
            Label("Cardio  " + (int)f.Cardio + "      Strength  " + (int)f.Strength + "      Endurance  " + (int)f.Endurance);
            Label("Active  20        Fit  50        Athletic  75");
            Label("Championships won");
            for (int i = 0; i < f.Wins.Length; i++) Label(ColonyGames.Names[i] + "    " + f.Wins[i]);
        }
        private void Scan()
        {
            const int size = 6;
            var people = SportsWorld.Residents.OrderByDescending(c => Fitness.For(c).Points).ToList();
            int last = Math.Max(0,(people.Count-1)/size);
            page = Math.Min(page,last);
            Label(people.Count + " colonists     " + people.Count(c => Fitness.Level(c) >= 2) + " fit or athletic     "
                + (people.Count == 0 ? 0 : (int)people.Average(c => Fitness.For(c).Points)) + " average fitness");
            foreach (var c in people.Skip(page*size).Take(size))
            {
                var f = Fitness.For(c);
                Label(c.getName() + "    " + (int)f.Points + "    " + f.Minutes.ToString("0.0") + " min    " + f.Titles + " wins");
            }
            if (last == 0) return;
            Button("Previous",delegate { page--; dirty = true; },page > 0);
            Button("Next",delegate { page++; dirty = true; },page < last);
        }
        private void Events(ConstructionComponent host)
        {
            var games = ColonyGames.Current;
            if (games.Event != Meet.None)
            {
                Label(ColonyGames.Names[(int)games.Event] + (games.Live ? "  in progress" : "  paused"));
                Label(games.Entrants + " entrants     " + games.Remaining.ToString("0.00") + " days left");
                Label("Train for 15 seconds on event equipment to enter.");
                Label("Bar and canteen screens are showing the games.");
            }
            else if (games.Cooldown > 0) Label("Next meet available in " + games.Cooldown.ToString("0.00") + " days");
            else
            {
                Label("One day of competition in this dome. Two entrants needed.");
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
