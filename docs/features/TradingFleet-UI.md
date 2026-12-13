# Trading fleet management UI

Implementation notes, November 21, 2026. The steps below are **pending manual
verification**, not a record of gameplay or visual testing.

## Player flow

- Select a Trading Port and choose **Manage fleet** in its native action menu.
  The list includes every ship, including ships trading away from the colony
  or waiting in orbit. An owned ship's action menu opens its own details.
- Open **Shipbuilding**, choose a port, review the patent requirement, port
  status, and required/available materials, then choose **Build ship**.
  Ship details show delivery counts and assembly progress. A material-loading
  order can be cancelled before assembly starts.
- For a docked ship, choose multiple export resources across the cargo pages,
  up to 30 units total. Stock counts exclude reserved resources. Fuel uses its
  separate 1–6 selector; each unit funds one trading day.
- Set commission from 0% to 50% in steps of 5. The description explains the
  lower sale chance at higher commission; the estimated per-unit chance
  updates with commission and fuel.
- Toggle any number of **Preferred returns**. Preferences weight the random
  goods received; the ship may still bring back other goods or only coins.
- **Dispatch** submits the order for loading. **Cancel loading** returns the
  newly delivered goods. **Manifest** shows aboard cargo and the loading order;
  while docked, unload any stack or all stacks. Retained goods are resold.
  **Previous voyage result** shows the last report.
- Drafts remain separate for each ship while the window is open. Returning
  to the fleet, paging, changing settings, or live status refresh preserves
  those drafts. Closing with Escape, the title-bar cross, or **Close**
  abandons unsubmitted drafts; it does not cancel an accepted loading order.

## Native integration

`TradingFleetUi.Open(Module)` and `Open(FleetShipState)` create an exclusive
`GuiWindow` through `GameGui.setWindow`. Native code handles cancellation,
world-selection exclusion, shortcut suppression, hidden UI, and cinematics.
The menu patch adds to `mMenuAction` and selects that menu even when vanilla
would leave it empty; it does not depend on `MerchantShip.canTrade()`.

The complete item tree is built before native `init`/`getHeight`. Quantities
and preferences update in place. Structural changes rebuild the window before
rendering or on native update, never during row enumeration. Stock counts
share one snapshot per refresh and are checked again on dispatch. Drafts, current pagination, and
scroll positions survive those rebuilds. Ordinary status/stock refresh
updates labels in place. Label text is measured using the native font and
bounded to its column; shortened text remains available in the tooltip.
Stock/port/ship validity is checked again when an action is submitted.

## Manual verification checklist

Use a disposable colony and the protection procedure in
[the testing runbook](../TESTING.md). Do not interrupt an active player session.

1. At both **1920×1080** and **1280×720**, inspect every page with full
   pagination, long resource names, large stock counts, an error message,
   and a long voyage report. Check every control and the bottom edge remain
   visible, labels do not overlap selectors, and tooltips reveal shortened text.
2. From two different ports, verify the same complete fleet is accessible.
   Select an owned ship with `canTrade == false`: its **Manage fleet** action
   should appear and open the correct ship, without the NPC trading window.
3. Edit two different ships, select cargo on later pages, change fuel,
   commission and preferences, then navigate back. Wait through live
   stock/progress updates and resize the window; verify drafts and current
   pages remain intact. Scroll a long report and check refresh preserves it.
4. Try the 30-unit limit, unavailable stock, all selector endpoints, and a
   stock decrease after selection. Check dispatch errors preserve the draft.
   Exercise locked, occupied, disabled, and unpowered shipbuilding ports.
5. Observe loading counts and powered assembly progress. Cancel material
   loading and voyage loading separately. Observe an away ship, orbit wait,
   return, selective unloading, and the previous-result page. Redispatch
   with just fuel, save mid-load, reload and cancel: retained goods stay aboard.
6. Close from every page with Escape, the title-bar cross, and **Close**.
   Verify no game menu opens from the same Escape release and no underlying
   world object is clicked. Reopen and check unsubmitted edits were discarded.
7. While open, try normal gameplay shortcuts and hold Space. Verify the
   modal suppresses world actions, hides with the native UI, and is absent
   during cinematics. Hold navigation icons and rapidly click selectors to
   check that old controls cannot change another page or duplicate an order.

Record actual observations and screenshots separately; compilation and source
layout arithmetic do not establish rendered appearance or interaction quality.
