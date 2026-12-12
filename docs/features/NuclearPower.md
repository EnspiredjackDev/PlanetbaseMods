# Nuclear power

Since 1.12.4, the plant has a panelled vessel with two finned heat exchangers
and a radiation symbol set into the lid. Existing plants get the new model
without rebuilding.

## Implementation plan — November 22, 2026

- Register a 500-coin Nuclear Fission patent, Uranium, Nuclear Fuel Rods,
  Uranium Mine, Fuel Rod Processor, and Nuclear Power Plant.
- Reuse native mountain placement/mining navigation, restrict uranium work
  to Driller bots, and produce only uranium at one quarter normal mining speed.
- Put the engineer-operated rod processor in the Processing Plant. Consume
  exactly one uranium and one metal per rod, with 360 seconds of work.
- Use native hauling into an integrated reactor fuel hatch, native grid
  cooling demand, and native condition/spares maintenance. Save active fuel
  separately from the physically delivered reserve.
- Match native art with private materials, restrained green mine markings,
  radiation symbols, and a modified industrial reactor shell.
- Validate unlocks, placement, mining, production, delivery, grid failure,
  repair, saves across processes, old saves, and rendered appearance.

## Initial balance

| Item | Metal | Bioplastic | Semiconductors | Power |
| --- | ---: | ---: | ---: | ---: |
| Uranium Mine | 16 | 6 | 6 | 6 kW draw |
| Fuel Rod Processor | 6 | 4 | 4 | 4 kW draw |
| Nuclear Power Plant | 40 | 20 | 16 | 100 kW output |

The mine requires a Robotics Facility; the reactor requires a Factory.
Both require the patent. The processor requires the patent and an engineer.
One rod supports three full colony days at full power. Cooling demand is
10 water units while fueled/enabled; cooling loss stops generation and burn.
Disabled, depleted, or critically damaged reactors do not consume cooling.
Normal native low-condition derating halves output and fuel use. The reactor
uses the solar panel's 2,400-second base condition-decay period (3,000 seconds
after the medium-size factor), native initial maintenance grace period and
normal spare repairs.

At full power, continuous running costs one uranium and one metal every
three colony days, plus maintenance and the power spent extracting water.
The complete chain costs 62 metal, 30 bioplastic and 26 semiconductors before
support buildings, bots, water extraction and initial fuel. The high capital
cost, continuous cooling demand and spares distinguish it from cheap
weather-dependent generation. Three medium native extractors provide cooling
headroom as their output varies; existing colony demand needs extra capacity.

These are game-scale abstractions: ore processing includes enrichment and
fabrication, metal represents cladding, and water demand represents cooling
make-up rather than all water circulating through a real reactor. Shielded
crates permit ordinary hauling and processing; only mine work is bot-only.
Spent-fuel handling and accident simulation are outside this addition.

## Validation

Implemented in 1.6.0. Proton builds and protected gameplay, fresh-process
reload, actual connected-grid failure/recovery, autonomous hauling/repair,
mountain placement, old-save loading and rendered comparisons passed.
See [the dated plan](../PLAN.md) for evidence and limits. Construction/work
fixtures are controlled; long-term colony balance and manual mouse workflows
still need player experience. Saves using any nuclear content or its patent
require the mod even after recycling its buildings.
