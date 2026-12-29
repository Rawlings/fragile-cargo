# Inventory API (workstream INV)

Namespace `FragileCargo.Core.Items` (folder `Core/Inventory/`; the namespace is not `...Core.Inventory` because that would shadow the `Inventory` class inside every `FragileCargo.Core.*` namespace).

## Items
- `ItemId` (enum, ushort): **stable ids, append only, never renumber.** `Plank=1 LongPlank=2 Log=3 Rope=4 ScrapMetal=5 NailsAndBolts=6 Tyre=7 Barrel=8 Tarp=9 Sandbag=10 GasCan=11 Wheel=12 Cable=13 Pipe=14 Bamboo=15 VineRope=16 Canvas=17 Crate=18 ToolKit=19 WinchHook=20 WoodenWedge=21 Spring=22 PlanksBundle=23 BridgeKit=24 Package=25 Hammer=26 Jerrycan=27 Pulley=28 Chain=29 Battery=30 FirstAid=31 Banana=32 Lantern=33`.
- `ItemCatalog.Get(ItemId)` / `Get("plank")` -> `ItemDef` (Key, Name, Category Material/Tool/Package/Consumable, StackSize, Weight kg, Colour, Shape, Use text). `ItemCatalog.Items` lists all (33). Stack sizes: bulk materials 40-200 (Plank 40, Rope 60, Scrap 100, Nails 200), big things 5-10 (Log 10, Barrel 6, Tyre 8).
- `ItemStack(id, count)`; `IsEmpty`.

## Inventory (pure, engine-free)
`new Inventory(slots)`; `TryAdd(id,n)` (all-or-nothing, stacks partial slots first), `Add(id,n)` (returns leftover), `TryRemove(id,n)` (all-or-nothing, spans stacks), `Count(id)`, `Space(id)`, `CanFit`, `Get(slot)`, `Take(slot,count=0)`, `MoveTo(slot, other, count)`, `SetSlot`, `Clear`, `UsedSlots`, `TotalWeight`, events `SlotChanged(int)` / `Changed`.
BUILD: consume with `TryRemove` **on the host** (see below), check with `Count`.

## Who owns what (server authoritative)
There are **no personal pockets or hands slots** (owner decision 2026-12-13): every item lives in the vehicle's one shared stash.
- **Host truth:** `Networking/VehicleInventory` (on the car, shared with the trailer): `VehicleInventory.Instance`.
  - `Inventory Stash` (60 slots + roof box), server only.
  - `bool ServerAddToVehicle(ItemId id, int count)` / `ServerRemoveFromVehicle(id, count)` / `int ServerCountInVehicle(id)`: use these from BUILD (consume; no distance limit) and LOOT (every E pickup goes here; `LootSink.Stash`).
  - `ServerDropHandler` (`Func<ItemId,int,Vector3,Vector3,bool>`): LOOT sets it to spawn a physical world item at (position, velocity); returns false if it cannot.
- **Clients** read the mirror `Core.Items.InventoryHub.Vehicle` and make requests with `InventoryHub.Request(InventoryOp.Drop, stashSlot, count)` (the only op: take a stack out of the stash and drop it in front of the player); events `InventoryHub.PanelRequested / Message`.
- Packages are not items in a slot: they are physical `NetworkedPackage`s carried by `NetworkedPlayer` and loaded on the trailer deck.

## Keys (Docs/design/CONTROLS.md)
`I` opens/closes the stash panel **from anywhere**; `E` picks up (loot goes straight into the stash, wherever you are); Esc closes. Panel: click a slot = take the stack out and drop it in front of you, right-click = one, shift-click = half; category filter tabs. There is no Q drop and no F quick-stash.

## Starter stash
20 Plank, 10 Log, 20 Rope, 20 Scrap Metal, 40 Nails & Bolts, 10 Vine Rope, 4 Barrel, 1 Tool Kit... (`InventoryHub.StarterStash`).
