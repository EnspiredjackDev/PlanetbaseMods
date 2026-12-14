using HarmonyLib;
using Planetbase;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Module = Planetbase.Module;

namespace PlanetbaseTweaks
{
    // Native windows own rendering, Escape, shortcut suppression and world-input
    // exclusion. There is deliberately no OnGUI overlay or global shortcut.
    internal static class TradingFleetUi
    {
        private static readonly FieldInfo GameGuiField =
            AccessTools.Field(typeof(GameStateGame), "mGameGui");

        internal static void Open(Module port)
        {
            if (port == null || TradingFleet.Port(port.getId()) != port) return;
            Open(port.getId(), -1);
        }

        internal static void Open(FleetShipState ship)
        {
            if (ship == null || TradingFleet.Find(ship.Id) != ship) return;
            Open(ship.PortId, ship.Id);
        }

        private static void Open(int portId, int shipId)
        {
            if (!FeatureSettings.Fleet) return;
            var game = GameManager.getInstance().getGameState() as GameStateGame;
            if (game == null || CameraManager.getInstance().isCinematic()
                || Input.GetKey(KeyCode.Space)) return;
            var gui = (GameGui)GameGuiField.GetValue(game);
            if (gui == null || gui.isWindowVisible()) return;
            var session = new Session(gui, portId);
            session.ShipId = shipId;
            session.Page = shipId < 0 ? Page.Fleet : Page.Ship;
            gui.setWindow(new FleetWindow(session));
        }

        private enum Page { Fleet, Ship, Cargo, Preferences, Build, Result, Manifest }

        // GameGui.update only visits windows on simulation frame index zero.
        // Apply navigation at the next render boundary, before row enumeration.
        [HarmonyPatch(typeof(GameGui), "render")]
        private static class FleetNavigation
        {
            private static void Prefix(GameGui __instance)
            {
                var window = __instance.getWindow() as FleetWindow;
                if (window != null) window.update();
            }
        }

        // A draft belongs to this window session, never to the saved ship record.
        // Closing the window abandons unsubmitted changes.
        private sealed class Draft
        {
            internal readonly Dictionary<string, int> Exports = new Dictionary<string, int>();
            internal readonly RefInt Fuel;
            internal readonly RefInt Commission;
            internal readonly List<string> Preferences;

            internal Draft(FleetShipState ship)
            {
                Fuel = new RefInt(Math.Max(1, Math.Min(6, ship.Fuel)));
                Commission = new RefInt(Math.Max(0, Math.Min(50, ship.Commission)) / 5 * 5);
                Preferences = ship.Preferences == null ? new List<string>()
                    : ship.Preferences.Where(p => TradingFleet.TradeGood(Resource(p))).ToList();
            }

            internal int Count { get { return Exports.Values.Sum(); } }
        }

        private sealed class Session
        {
            internal readonly GameGui Gui;
            internal readonly Dictionary<int, Draft> Drafts = new Dictionary<int, Draft>();
            internal readonly Dictionary<string, Vector2> ScrollPositions = new Dictionary<string, Vector2>();
            internal readonly List<ResourceType> Goods = ResourceTypeList.get()
                .Where(TradingFleet.TradeGood).OrderBy(t => t.getNamePlural()).ToList();
            internal int PortId;
            internal int ShipId = -1;
            internal int Offset;
            internal int FleetOffset;
            internal Page Page;
            internal string Message = "";
            internal bool Dirty;

            internal Session(GameGui gui, int portId) { Gui = gui; PortId = portId; }

            internal Draft GetDraft(FleetShipState ship)
            {
                Draft draft;
                if (!Drafts.TryGetValue(ship.Id, out draft))
                {
                    draft = new Draft(ship);
                    Drafts.Add(ship.Id, draft);
                }
                return draft;
            }
        }

        // Native labels size themselves to their text, even inside a GuiRowItem.
        // Bound the text, not the native renderer, and keep the full text on hover.
        private sealed class FleetLabel : GuiLabelItem
        {
            private string fullText;
            private string fullTooltip;
            private float width = Single.PositiveInfinity;

            internal FleetLabel(string text, Texture2D icon = null, string tooltip = null)
                : base(text, icon, tooltip)
            {
                fullText = text ?? "";
                fullTooltip = tooltip;
            }

            public new void setText(string text)
            {
                if (fullText == text) return;
                fullText = text ?? "";
                Fit();
            }

            public new void setTooltip(string tooltip)
            {
                if (fullTooltip == tooltip) return;
                fullTooltip = tooltip;
                Fit();
            }

            internal void SetWidth(float value)
            {
                width = value;
                Fit();
            }

            private void Fit()
            {
                if (Single.IsPositiveInfinity(width)) return;
                var style = GuiStyles.getInstance().getLabelStyle(getFontSize(), FontStyle.Bold,
                    TextAnchor.MiddleLeft);
                // Callback labels render an icon plus a text button whose width
                // includes another icon-height. Plain labels only need one icon.
                float iconSpace = hasCallback() ? getHeight() * 2.2f
                    : getIcon() == null ? 0 : getHeight() + GuiStyles.getIconMargin();
                float available = Math.Max(0, width - iconSpace);
                string text = fullText;
                if (style.CalcSize(new GUIContent(text)).x > available)
                {
                    int low = 0, high = text.Length;
                    while (low < high)
                    {
                        int middle = (low + high + 1) / 2;
                        if (style.CalcSize(new GUIContent(text.Substring(0, middle) + "...")).x <= available)
                            low = middle;
                        else high = middle - 1;
                    }
                    text = text.Substring(0, low) + "...";
                }
                base.setText(text);
                base.setTooltip(text == fullText ? fullTooltip
                    : fullText + (String.IsNullOrEmpty(fullTooltip) ? "" : "\n" + fullTooltip));
            }
        }

        private sealed class FleetWindow : GuiWindow
        {
            private const int PageSize = 6;
            private readonly Session session;
            private float refreshAt;
            private readonly int screenWidth;
            private readonly int screenHeight;
            private readonly string viewKey;
            private readonly List<GuiScrollTextItem> scrollItems = new List<GuiScrollTextItem>();
            private readonly List<Action> refresh = new List<Action>();

            internal FleetWindow(Session value)
                : base(new GuiLabelItem("Trading fleet", ResourceList.StaticIcons.Trade))
            {
                session = value;
                session.Dirty = false;
                refreshAt = Time.realtimeSinceStartup + 0.5f;
                screenWidth = Screen.width;
                screenHeight = Screen.height;
                viewKey = session.Page + "/" + session.ShipId;
                mHelpId = session.Page == Page.Fleet || session.Page == Page.Build
                    ? TweaksHelp.Fleet : TweaksHelp.Voyages;
                Populate();
                if (!String.IsNullOrEmpty(session.Message))
                    Text(session.Message, 2);
                if (session.Page != Page.Fleet)
                    Add(ActionLabel("All ships", ResourceList.StaticIcons.Back,
                        delegate { Navigate(Page.Fleet, session.FleetOffset); }));
                Add(Button("Close", delegate { onCancel(); }, true));
                // Complete the tree before GameGui calls init or getHeight.
                // Native top-level children start at X + two icon margins.
                foreach (var item in mRootItem.getChildren())
                    FitLabels(item, getWidth() - 3 * GuiStyles.getIconMargin());
            }

            public override Exclusivity getExclusivity() { return Exclusivity.Exclusive; }

            public override float getWidth()
            {
                return Mathf.Min(Screen.width * 0.92f, Screen.height * 0.88f);
            }

            public override void update()
            {
                if (!Current()) return;
                // Never replace a tree while the native renderer enumerates a row.
                // Replacing the window also invalidates GuiWindow's cached height.
                if (session.Dirty || screenWidth != Screen.width || screenHeight != Screen.height)
                {
                    SaveScroll();
                    session.Gui.setWindow(new FleetWindow(session));
                    return;
                }
                if (Time.realtimeSinceStartup < refreshAt) return;
                refreshAt = Time.realtimeSinceStartup + 0.5f;
                foreach (var action in refresh) action();
            }

            public override void destroy()
            {
                SaveScroll();
            }

            private void SaveScroll()
            {
                for (int i = 0; i < scrollItems.Count; i++)
                    session.ScrollPositions[viewKey + "/" + i] = scrollItems[i].getScrollPosition();
            }

            private static void FitLabels(GuiWindowItem item, float width)
            {
                var row = item as GuiRowItem;
                if (row != null)
                {
                    float cellWidth = width / Math.Max(row.getColumns(), row.getChildren().Count);
                    foreach (var child in row.getChildren()) FitLabels(child, cellWidth);
                    return;
                }
                var label = item as FleetLabel;
                if (label != null) label.SetWidth(width - GuiStyles.getIconMargin());
            }

            private bool Current() { return ReferenceEquals(session.Gui.getWindow(), this); }

            private bool CanAct()
            {
                return Current() && !session.Dirty && !CameraManager.getInstance().isCinematic()
                    && !Input.GetKey(KeyCode.Space);
            }

            private void Navigate(Page page, int offset)
            {
                session.Page = page;
                session.Offset = offset;
                session.Message = "";
                session.Dirty = true;
            }

            private void SelectShip(int id)
            {
                session.ShipId = id;
                Navigate(Page.Ship, 0);
            }

            private void Populate()
            {
                if (session.Page == Page.Fleet) { Fleet(); return; }
                if (session.Page == Page.Build) { Build(); return; }
                var ship = TradingFleet.Find(session.ShipId);
                if (ship == null)
                {
                    Label("This ship is no longer in the fleet.");
                    return;
                }
                mRootItem.setText(TradingFleet.Name(ship));
                var status = Label(ShortStatus(ship), ResourceList.StaticIcons.Trade,
                    TradingFleet.Status(ship));
                var phase = ship.Phase;
                refresh.Add(delegate {
                    var current = TradingFleet.Find(session.ShipId);
                    if (current == null || current.Phase != phase) { session.Dirty = true; return; }
                    status.setText(ShortStatus(current));
                    status.setTooltip(TradingFleet.Status(current));
                });
                if (session.Page == Page.Result)
                {
                    Text(String.IsNullOrEmpty(ship.Report) ? "No completed voyage yet." : ship.Report, 7);
                    BackToShip();
                }
                else if (session.Page == Page.Manifest) Manifest(ship);
                else if (session.Page == Page.Cargo || session.Page == Page.Preferences)
                {
                    if (ship.Phase != FleetPhase.Docked)
                    {
                        Label("Voyage settings can only be changed while docked.");
                        BackToShip();
                    }
                    else if (session.Page == Page.Cargo) Cargo(ship);
                    else Preferences(ship);
                }
                else Ship(ship);
            }

            private void Fleet()
            {
                var ships = TradingFleet.Ships.OrderBy(s => s.Id).ToList();
                var totals = Label(FleetTotals(ships.Count, TradingFleet.Ports().Count()));
                refresh.Add(delegate {
                    totals.setText(FleetTotals(TradingFleet.Ships.Count, TradingFleet.Ports().Count()));
                });
                int start = PageStart(ships.Count);
                session.FleetOffset = start;
                if (ships.Count == 0) Label("Build your first ship at an operational Trading Port.");
                foreach (var ship in ships.Skip(start).Take(PageSize))
                {
                    int id = ship.Id;
                    var item = ActionLabel(TradingFleet.Name(ship) + " - " + ShortStatus(ship),
                        ResourceList.StaticIcons.Trade, delegate { SelectShip(id); });
                    Add(item);
                    refresh.Add(delegate {
                        var current = TradingFleet.Find(id);
                        if (current == null) { session.Dirty = true; return; }
                        item.setText(TradingFleet.Name(current) + " - " + ShortStatus(current));
                    });
                }
                int count = ships.Count;
                refresh.Add(delegate { if (TradingFleet.Ships.Count != count) session.Dirty = true; });
                Pager(ships.Count);
                Add(ActionLabel("Shipbuilding", ResourceList.StaticIcons.Build,
                    delegate { Navigate(Page.Build, 0); }));
            }

            private static string FleetTotals(int ships, int ports)
            {
                return ships + (ships == 1 ? " ship" : " ships") + " / "
                    + ports + (ports == 1 ? " Trading Port" : " Trading Ports");
            }

            private void Ship(FleetShipState ship)
            {
                var port = TradingFleet.Port(ship.PortId);
                int portId = ship.PortId;
                bool operational = TradingFleet.Operational(port);
                int cargoCount = ship.AboardCount;
                Label(port == null ? "Away from a Trading Port" : "Trading Port #" + ship.PortId
                    + (operational ? " - operational" : " - not operational"));
                Add(ActionLabel((ship.Phase == FleetPhase.Docked && cargoCount > 0
                    ? "Manifest / unload: " : "Manifest: ") + cargoCount + " units aboard",
                    ResourceList.StaticIcons.Trade, delegate { Navigate(Page.Manifest, 0); }));
                if (ship.Phase == FleetPhase.Docked)
                {
                    var draft = session.GetDraft(ship);
                    Add(ActionLabel("Choose exports: " + (cargoCount + draft.Count) + " / 30",
                        ResourceList.StaticIcons.Trade, delegate { Navigate(Page.Cargo, 0); }));
                    var chance = new FleetLabel("");
                    Action updateChance = delegate {
                        chance.setText("Sale chance per unit "
                            + (TradingMarket.SaleChance(draft.Fuel.get(), draft.Commission.get()) * 100).ToString("0") + "%");
                    };
                    Amount("Fuel / trading days", ResourceTypeList.find<SolidRocketFuel>().getIcon(),
                        draft.Fuel, 1, 6, 1, false,
                        "One fuel unit per colony day of trading.", updateChance);
                    Amount("Selling commission", ResourceList.StaticIcons.Trade,
                        draft.Commission, 0, 50, 5, true,
                        "Higher commission increases the price and lowers the sale chance.", updateChance);
                    updateChance();
                    Add(chance);
                    Add(ActionLabel("Preferred returns: " + (draft.Preferences.Count == 0
                        ? "Any" : draft.Preferences.Count + " selected"), ResourceList.StaticIcons.Trade,
                        delegate { Navigate(Page.Preferences, 0); }));
                    if (cargoCount > 0) Label("Dispatch resells all goods left aboard.");
                    Add(Button("Dispatch", delegate { Dispatch(ship.Id, draft); },
                        operational && cargoCount + draft.Count > 0));
                }
                else if (ship.Phase == FleetPhase.LoadingCargo || ship.Phase == FleetPhase.LoadingParts)
                {
                    bool assembly = ship.Phase == FleetPhase.LoadingParts;
                    Add(Button(assembly ? "Cancel assembly order" : "Cancel loading", delegate {
                        var current = TradingFleet.Find(ship.Id);
                        string error = current == null ? "This ship is no longer in the fleet."
                            : TradingFleet.Cancel(current);
                        if (error == null && TradingFleet.Find(ship.Id) == null)
                            Navigate(Page.Fleet, session.FleetOffset);
                        Result(error, "Loading cancelled.");
                    }, true));
                }
                Add(ActionLabel("Previous voyage result", ResourceList.StaticIcons.Stats,
                    delegate { Navigate(Page.Result, 0); }));
                refresh.Add(delegate {
                    var currentPort = TradingFleet.Port(ship.PortId);
                    if (ship.PortId != portId || TradingFleet.Operational(currentPort) != operational
                        || ship.AboardCount != cargoCount)
                        session.Dirty = true;
                });
            }

            private void Cargo(FleetShipState ship)
            {
                var draft = session.GetDraft(ship);
                var total = Label(ExportTotal(ship, draft));
                var resources = session.Goods;
                var stock = Planetbase.Resource.calculateTradeableCounts();
                refresh.Add(delegate { stock = Planetbase.Resource.calculateTradeableCounts(); });
                int start = PageStart(resources.Count);
                foreach (var type in resources.Skip(start).Take(PageSize))
                {
                    string key = type.GetType().Name;
                    int chosen;
                    draft.Exports.TryGetValue(key, out chosen);
                    int available = stock.getAmount(type);
                    var value = new RefInt(chosen);
                    var row = new GuiRowItem(2);
                    var label = new FleetLabel(type.getNamePlural() + " (" + available + ")", type.getIcon(),
                        available + " available for export");
                    row.addChild(label);
                    GuiAmountSelector selector = null;
                    selector = new GuiAmountSelector(0, 30, 1, value, delegate {
                        int old;
                        draft.Exports.TryGetValue(key, out old);
                        if (!CanAct()) { value.set(old); return; }
                        var current = TradingFleet.Find(ship.Id);
                        if (current == null || current.Phase != FleetPhase.Docked)
                        {
                            Result("The ship is no longer docked.", "");
                            return;
                        }
                        int maximum = Math.Min(available,
                            TradingMarket.Capacity - current.AboardCount - draft.Count + old);
                        int wanted = value.get();
                        // Reducing a stale selection must still be possible.
                        int amount = Math.Max(0, Math.Min(wanted, Math.Max(old, maximum)));
                        if (amount == 0) draft.Exports.Remove(key);
                        else draft.Exports[key] = amount;
                        value.set(amount);
                        selector.setTooltip("Selected " + amount + " / " + available + " available");
                        total.setText(ExportTotal(current, draft) + (amount < wanted
                            ? (old >= available ? " - no more stock" : " - hold full") : ""));
                    });
                    selector.setTooltip("Selected " + chosen + " / " + available + " available");
                    row.addChild(selector);
                    Add(row);
                    refresh.Add(delegate {
                        int count = stock.getAmount(type);
                        if (available == count) return;
                        available = count;
                        label.setText(type.getNamePlural() + " (" + available + ")");
                        label.setTooltip(available + " available for export");
                        selector.setTooltip("Selected " + value.get() + " / " + available + " available");
                    });
                }
                Pager(resources.Count);
                BackToShip();
            }

            private static string ExportTotal(FleetShipState ship, Draft draft)
            {
                return "Hold: " + (ship.AboardCount + draft.Count) + " / 30 (" + ship.AboardCount + " aboard)";
            }

            private void Preferences(FleetShipState ship)
            {
                var draft = session.GetDraft(ship);
                Label("Choose which goods your trader should seek out.");
                var resources = session.Goods;
                foreach (var type in resources.Skip(PageStart(resources.Count)).Take(PageSize))
                {
                    string key = type.GetType().Name;
                    string name = type.getNamePlural();
                    FleetLabel label = null;
                    Func<string> text = () => (draft.Preferences.Contains(key) ? "[+] " : "[ ] ") + name;
                    label = ActionLabel(text(), type.getIcon(), delegate {
                        if (!draft.Preferences.Remove(key)) draft.Preferences.Add(key);
                        label.setText(text());
                    });
                    Add(label);
                }
                Pager(resources.Count);
                Add(ActionLabel("Clear preferences", ResourceList.StaticIcons.Back, delegate {
                    draft.Preferences.Clear();
                    Navigate(Page.Ship, 0);
                }));
                BackToShip();
            }

            private void Build()
            {
                mRootItem.setText("Shipbuilding");
                var ports = TradingFleet.Ports().OrderBy(p => p.getId()).ToList();
                if (ports.Count == 0) { Label("No Trading Ports remain."); return; }
                int index = ports.FindIndex(p => p.getId() == session.PortId);
                if (index < 0) index = 0;
                var port = ports[index];
                session.PortId = port.getId();
                Label("Trading Port #" + session.PortId + " (" + (index + 1) + " / " + ports.Count + ")");
                if (ports.Count > 1)
                {
                    var row = new GuiRowItem(2);
                    int previous = ports[(index + ports.Count - 1) % ports.Count].getId();
                    int next = ports[(index + 1) % ports.Count].getId();
                    row.addChild(ActionLabel("Previous port", ResourceList.StaticIcons.Back,
                        delegate { session.PortId = previous; session.Dirty = true; }));
                    row.addChild(ActionLabel("Next port", TradingArt.Next(),
                        delegate { session.PortId = next; session.Dirty = true; }));
                    Add(row);
                }
                var occupant = TradingFleet.AtPort(session.PortId);
                int targeters = port.getTargeterCount();
                bool operational = TradingFleet.Operational(port);
                bool unlocked = TradingFleet.HasShipbuilding();
                Label(!unlocked ? "Requires the Orbital Shipbuilding patent."
                    : !operational ? "This port is not operational."
                    : occupant != null || targeters > 0 ? "This port is occupied."
                    : "This port is available for assembly.");
                if (occupant != null)
                    Add(ActionLabel(TradingFleet.Name(occupant) + " - " + ShortStatus(occupant),
                        ResourceList.StaticIcons.Trade, delegate { SelectShip(occupant.Id); }));
                Label("Assembly materials (required / available):");
                var stock = Planetbase.Resource.calculateTradeableCounts();
                refresh.Add(delegate { stock = Planetbase.Resource.calculateTradeableCounts(); });
                foreach (var cost in TradingFleet.BuildRecipe())
                {
                    var type = Resource(cost.Type);
                    if (type == null) continue;
                    var amount = Label(type.getNamePlural() + ": " + cost.Count + " / " + stock.getAmount(type),
                        type.getIcon());
                    refresh.Add(delegate {
                        amount.setText(type.getNamePlural() + ": " + cost.Count + " / " + stock.getAmount(type));
                    });
                }
                Label(TradingFleet.AssemblyDays.ToString("0.#") + " colony days to assemble",
                    ResourceList.StaticIcons.Build, "Assembly starts after delivery");
                int portId = session.PortId;
                Add(Button("Build ship", delegate {
                    var currentPort = TradingFleet.Port(portId);
                    string error = currentPort == null ? "This Trading Port no longer exists."
                        : TradingFleet.Build(currentPort);
                    if (error == null)
                    {
                        var built = TradingFleet.AtPort(portId);
                        if (built != null) SelectShip(built.Id);
                    }
                    Result(error, "Ship assembly ordered.");
                }, unlocked && operational && occupant == null && targeters == 0));
                refresh.Add(delegate {
                    var current = TradingFleet.Port(portId);
                    if (current == null || operational != TradingFleet.Operational(current)
                        || targeters != current.getTargeterCount()
                        || occupant != TradingFleet.AtPort(portId) || unlocked != TradingFleet.HasShipbuilding())
                        session.Dirty = true;
                });
            }

            private void Manifest(FleetShipState ship)
            {
                var cargo = ship.Retained.Concat(ship.Cargo).ToList();
                int count = ship.AboardCount;
                bool unload = ship.Phase == FleetPhase.Docked && count > 0;
                Label("Aboard: " + count + " units" + (unload ? " - select a stack to unload" : ""));
                if (cargo.Count == 0) Label("The hold is empty.");
                foreach (var line in cargo.Skip(PageStart(cargo.Count)).Take(PageSize))
                {
                    var type = Resource(line.Type);
                    string text = (type == null ? line.Type : type.getNamePlural()) + ": " + line.Count;
                    var icon = type == null ? null : type.getIcon();
                    if (!unload) Label(text, icon);
                    else
                    {
                        var selected = line;
                        var action = ActionLabel("Unload " + text, icon,
                            delegate { Result(TradingFleet.Unload(ship, selected), ""); });
                        action.setTooltip(((ResourceSubtype)line.Subtype == ResourceSubtype.None
                            ? "" : (ResourceSubtype)line.Subtype + " - ")
                            + line.Durability.ToString("P0") + " condition, "
                            + (Resource.Durability)line.NativeDurability + " durability");
                        Add(action);
                    }
                }
                Pager(cargo.Count);
                if (unload) Add(Button("Unload all", delegate { Result(TradingFleet.Unload(ship, null), ""); }, true));
                if (ship.Order.Count > 0)
                    Text("Loading order: " + String.Join(", ", ship.Order.Select(c => {
                        var type = Resource(c.Type);
                        return c.Count + " " + (type == null ? c.Type : type.getNamePlural());
                    }).ToArray()), 3);
                refresh.Add(delegate {
                    if (ship.AboardCount != count) session.Dirty = true;
                });
                BackToShip();
            }

            private void Dispatch(int id, Draft draft)
            {
                var ship = TradingFleet.Find(id);
                if (ship == null) { Result("This ship is no longer in the fleet.", ""); return; }
                if (ship.Phase != FleetPhase.Docked) { Result("The ship is no longer docked.", ""); return; }
                var exports = new List<TradeCargo>();
                foreach (var pair in draft.Exports)
                {
                    var type = Resource(pair.Key);
                    if (type == null)
                    {
                        Result("Available cargo has changed. Review the export manifest.", "");
                        return;
                    }
                    if (pair.Value > 0) exports.Add(TradingFleet.Line(type, pair.Value));
                }
                string error = TradingFleet.Dispatch(ship, exports, draft.Fuel.get(),
                    draft.Commission.get(), draft.Preferences);
                if (error == null) session.Drafts.Remove(id);
                Result(error, "Cargo and fuel ordered. The ship will depart when loading is complete.");
            }

            private void Result(string error, string success)
            {
                session.Message = error ?? success;
                session.Dirty = true;
            }

            private void BackToShip()
            {
                Add(ActionLabel("Ship details", ResourceList.StaticIcons.Back,
                    delegate { Navigate(Page.Ship, 0); }));
            }

            private int PageStart(int count)
            {
                int last = count == 0 ? 0 : (count - 1) / PageSize * PageSize;
                session.Offset = Math.Max(0, Math.Min(session.Offset, last));
                return session.Offset;
            }

            private void Pager(int count)
            {
                if (count <= PageSize) return;
                int start = session.Offset;
                var row = new GuiRowItem(3);
                var previous = ActionLabel("Previous", ResourceList.StaticIcons.Back,
                    delegate { Navigate(session.Page, start - PageSize); });
                previous.setEnabled(start > 0);
                row.addChild(previous);
                row.addChild(new FleetLabel((start / PageSize + 1) + " / " + ((count - 1) / PageSize + 1)));
                var next = ActionLabel("Next", TradingArt.Next(),
                    delegate { Navigate(session.Page, start + PageSize); });
                next.setEnabled(start + PageSize < count);
                row.addChild(next);
                Add(row);
            }

            private void Amount(string text, Texture2D icon, RefInt value, int min, int max,
                int step, bool percent, string tooltip, Action changed)
            {
                var row = new GuiRowItem(2);
                row.addChild(new FleetLabel(text, icon, tooltip));
                int accepted = value.get();
                var selector = new GuiAmountSelector(min, max, step, value,
                    delegate {
                        // GuiAmountSelector changes RefInt before calling us.
                        // An old tree may finish rendering after navigation/close.
                        if (!CanAct()) { value.set(accepted); return; }
                        accepted = value.get();
                        changed();
                    },
                    percent ? GuiAmountSelector.FlagShowPercentages : 0);
                selector.setTooltip(tooltip);
                row.addChild(selector);
                Add(row);
            }

            private FleetLabel ActionLabel(string text, Texture2D icon, Action action)
            {
                var label = new FleetLabel(text, icon);
                label.addCallback(delegate { if (CanAct()) action(); }, null);
                // Native labels support held clicks; distinct identities prevent
                // a held navigation icon from activating a different row.
                label.setMultiClickId("fleet-" + Guid.NewGuid().ToString("N"));
                return label;
            }

            private GuiButtonItem Button(string text, Action action, bool enabled)
            {
                var button = new GuiButtonItem(text, delegate { if (CanAct()) action(); });
                button.setEnabled(enabled);
                return button;
            }

            private FleetLabel Label(string text, Texture2D icon = null, string tooltip = null)
            {
                var label = new FleetLabel(text, icon, tooltip);
                Add(label);
                return label;
            }

            private void Text(string text, int lines)
            {
                var item = new GuiScrollTextItem(text);
                item.setHeight(GuiStyles.getIconSizeSmall() * lines);
                Vector2 position;
                if (session.ScrollPositions.TryGetValue(viewKey + "/" + scrollItems.Count, out position))
                    item.setScrollPosition(position);
                scrollItems.Add(item);
                Add(item);
            }

            private void Add(GuiWindowItem item) { mRootItem.addChild(item); }
        }

        private static string ShortStatus(FleetShipState ship)
        {
            if (ship.Phase == FleetPhase.Waiting) return "Waiting in orbit";
            string status = TradingFleet.Status(ship);
            if (ship.Phase == FleetPhase.LoadingParts || ship.Phase == FleetPhase.LoadingCargo)
                status += " (" + ship.Cargo.Sum(c => c.Count) + "/" + ship.Order.Sum(c => c.Count) + ")";
            return status;
        }

        private static ResourceType Resource(string name)
        {
            return String.IsNullOrEmpty(name) ? null
                : ResourceTypeList.get().Find(t => t.GetType().Name == name);
        }

    }

    [HarmonyPatch(typeof(GuiMenuSystem), "setActionMenu")]
    internal static class TradingFleetMenuPatch
    {
        private static void Postfix(GuiMenu ___mMenuAction, ref GuiMenu ___mCurrentMenu)
        {
            if (!FeatureSettings.Fleet) return;
            var selected = Selection.getSelected();
            var port = selected as Module;
            var nativeShip = selected as Ship;
            var ship = nativeShip == null ? null : TradingFleet.FindNative(nativeShip.getId());
            if ((port == null || !(port.getModuleType() is ModuleTypeTradingPort)) && ship == null) return;
            // Vanilla leaves mCurrentMenu null when a ship has no other actions.
            // Add to its action menu directly so owned ships still get this entry.
            var menu = ___mMenuAction;
            if (menu == null) return;
            // This overload registers no keyboard shortcut.
            menu.addItem(new GuiMenuItem(ResourceList.StaticIcons.Trade, "Manage fleet", delegate {
                if (Selection.getSelected() != selected) return;
                if (ship != null) TradingFleetUi.Open(ship);
                else TradingFleetUi.Open(port);
            }));
            ___mCurrentMenu = menu;
        }
    }
}
