# Controls (one keymap, consistent everywhere)

Principle: the same key means the same thing in every mode; context decides the effect; the HUD always shows the keys that currently matter (see "Key hint UI"). Rebindable later via the Input System action asset; never hard-code `Keyboard.current.xKey` in gameplay code: use named actions.

## Modes
- **On foot** (third-person camera, visible character): WASD move, Mouse look (or Q/E-free orbit), Shift sprint, Space jump.
- **In vehicle** (driver: first-person cockpit camera by default, C toggles to chase cam): W/S throttle & reverse, A/D steer, Space handbrake, mouse look inside the cabin, Shift = boost? (not used), H = horn.
- **Riders** on the trailer/seat: same as on foot plus holding on.

## Global keys (same in all modes)
| Key | Action |
|---|---|
| T (hold) | Winch (needs the Front Winch mount): near a tree or post ahead of the bus, reels the bus in. Any rider within ~16 m. |
| E | Interact / context action: enter or exit the vehicle (near a door), pick up, hand over. Always the "primary interact" key. |
| G | Flop: go limp on purpose (slapstick ragdoll; also triggered by car hits, long falls, a trailer that jerks under you). Get up by itself after ~2 s; 1.5 s cooldown |
| C | Cycle camera (cockpit -> chase -> far chase when driving; shoulder/third when on foot) |
| Backspace (tap) | Driver: right the car where it stands (upright, same heading, lifted 0.6 m, spin stopped; no cooldown, no crate penalty). Does nothing on foot. |
| Backspace (hold 1 s) | Unstick: driver = put car + trailer back on the track at the last checkpoint; on foot = teleport into the car. Always available to everyone. |
| F8 / Shift+F8 | Warp to next / previous checkpoint (dev): whole rig (car + trailer + crate) and nearby players, no crate penalty. Only in the Editor, development builds or a host started with `-dev`. |
| I | Open the shared vehicle stash from anywhere (everyone uses the same one; E pickups go straight into it); click takes a stack out and drops it in front of you, right-click one, shift-click half |
| Tab (hold) | Show the full controls overlay |
| Esc | Pause menu (resume, restart, controls, graphics, quit). The Graphics screen (also on the title menu): Up/Down select, Left/Right or Enter change, Esc back; saved at once (`-gfxpreset low|medium|high|ultra`, `-gfxmenu [s]` for stills) |
| Enter | Restart after the run ends |
| F10 | Mute / unmute |
| M | Open or close the large map (the minimap is always on, top right) |
| F1-F6 (debug) | network presets; H host / J join / K server only on the debug scene |
| F9 (debug) | autopilot, development builds only (B is carry mode) |

## Key hint UI
- A **context bar** at the bottom centre shows only the relevant keys as keycap icons with a label, e.g. `[E] Sit · Driver seat`, `[B] Carry planks`, `[C] Camera`, `[Tab] Controls`. Keys come from the active Input System bindings (display names), never typed strings.
- **World prompts:** when near an interactable (car door, package pile), a small floating `[E] ...` keycap prompt appears over it, with a short fade; it disappears when the action is not available.
- Mode changes show a one-line toast ("Driving: W A S D, Space handbrake").

## Build mode = aim and put down (on foot)
`B` toggles build mode (on foot, anywhere: materials come from the vehicle's shared stash, no distance to the car needed). A translucent ghost sits where the crosshair meets the world, out to **30 m**, resting on that surface (it lies along a slope or ramp, a plank over a log stays level) and snapped to the ends/sides of pieces already put down. Green = it can go there, red = it cannot, and one line above the hotbar says why ("Too far: walk closer" past the **20 m** reach). A dial under the ghost shows the turn: a tick every 15 degrees and an arrow for where the piece faces. Click puts it down **anchored**: it never moves again (only a plank over one barrel / two floating logs becomes a seesaw / raft on purpose).

| Input | Action while building |
|---|---|
| Mouse (crosshair) | Where it goes: near or far, on the ground, a plank, a ramp, a wall |
| Left mouse button | Put it down (one item from the car's stock; ramps cost 4 planks) |
| Right mouse button | Remove the piece under the crosshair: it glows orange and the hint bar says `RMB Remove <piece>`; full refund |
| Wheel, or `Q` / `E` (hold repeats) | Turn in 15 degree steps (the dial ticks) |
| Hold middle mouse **or** `Alt`, move the mouse | Turn freely: left/right = turn, up/down = tilt; with `Ctrl` too, left/right = roll. The camera holds still |
| `Shift` + wheel | Make planks, logs, ramps and tarps shorter / longer (half to 1.5x) |
| `Ctrl` + wheel | Lift it off the surface (0 - 3 m); holding `Ctrl` also puts it exactly where the crosshair is (no snapping) |
| `1`-`8`, `[` `]` | Pick the piece: Plank, Long Plank, Log, Ramp, Barrel, Tyre, Spring, Tarp |
| `U` or `Ctrl+Z` | Take back the last piece you put down (full refund) |
| `B` or `Esc` | Stop building |

The bottom hint bar shows only the keys that matter right now (Put down / Closer, Turn, Turn freely, Length for scalable pieces, Lift, Remove while aiming at a piece, Undo, Done). Old bindings still work but are not shown: `Z` / `X` turn, `R` / `F` (hold) tilt, `Shift+Z/X` roll, `Alt` no longer means "no snap" (it is the free-turn key; `Ctrl` is no-snap).

Combos nobody has to be told about: a **Plank over one Barrel** hinges into a seesaw; a **Plank over two Logs/Barrels** is lashed into a raft deck (logs and barrels float); a **Spring** throws whatever lands on it up its own axis; **Tyres** bounce and stack; a **Ramp** stays where it is put; a **Tarp** is nearly frictionless. Rules: materials come from the vehicle's shared stash wherever the builder stands; the host refuses a put-down more than 20 m from the builder, inside something, or without the item in the stash. Planks and logs still break by bending (weight on them times the unsupported length).
