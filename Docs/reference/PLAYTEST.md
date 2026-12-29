# Playtest card (read this first)

## Get the build (one command, then double-click)
```bash
python3 Tools/make_playtest.py            # brings Builds/GameAmazon/FragileCargoNet.app up to date (no-op if nothing changed)
python3 Tools/make_playtest.py --check    # also launches it from the shell: no flag -> title screen, -host -> server (~25 s)
python3 Tools/make_playtest.py --zip      # + Builds/GameAmazon/FragileCargoNet-mac.zip (RELEASE build: app + README.txt with controls and host/join steps) to send to a friend
python3 Tools/make_playtest.py --windows  # UNVERIFIED: Windows64 build via Editor method FragileCargo.EditorTools.WindowsBuild.Run (needs Unity's Windows module; not installed here)
python3 Tools/make_playtest.py --desert --check   # the DESERT player (Builds/GameDesert/FragileCargoDesert.app), same v<sha> <date> stamp; the check fails if the title would show vdev (--desert-scene reruns RunDesert first)
```
Double-click **FragileCargoNet.app** (Apple Silicon Mac). On another Mac (unsigned): right-click -> Open once, or `xattr -cr FragileCargoNet.app`. Windows and Steam are **UNVERIFIED** (no Windows machine or Steam client here); the Steam transport is opt-in (`-steam`).

## Play with a friend (same network, no Steam)
1. Host: open the app -> **Host game**. The lobby shows the address to share (your LAN IP, UDP port 7770; friends outside your network need that port forwarded). **Start** when ready; people can also join after you started.
2. Friend: open the app -> **Join game** -> type the host's address (`192.168.1.20`, or `host:port`) -> Enter. A wrong address says "Could not connect" after ~10 s; **Esc** goes back.
3. One player drives, the others ride as support, each in a different outfit. If the host quits, the friend is returned to the Join screen with a message.
4. When the run ends the results card offers **Play again** (either player) or **Quit**.
5. Scripted use: `-host`, `-join -address IP`, `-port N` (also moves the title's Host port).

## Keys
**WASD** move/drive, **Space** jump/handbrake, **E** enter/exit the minibus (hold near a piece = pick up), **C** cycles cameras, mouse wheel zooms, **H** horn, **G** flop, **I** inventory (near the car), **B** carry/build mode, **M** big map, **Backspace** tap = right the car, hold = unstick, **Tab** = all controls, **Esc** = pause, **Enter** = restart after the run, **F10** mute, **F8** warp to next checkpoint (dev builds). Full list: `Docs/design/CONTROLS.md`.

## The ask
Drive base camp toward the Village (~860 m). Log Hop, the broken gorge (7 m gap), Log Jam and Barrel Slalom are on the route. **F8** warps to the next checkpoint. At the gorge: **B** carry mode, **1-6** or **[ ]** pick item, wheel = distance, **Z/X** turn, **R/F** tilt, **Shift+Z/X** roll, **LMB** place, hold **E** pick up. Cross however you like (planks, ramp, speed).
Write one line: does the car feel good (GTA-like?), is placing a plank fun or fiddly, did the crate feel in danger, where did you get stuck?

## Version + Steam menu
The title screen footer shows `v<git short hash> <date>` (`Core/Build/BuildInfo`, stamped by `make_playtest.py` just before the build). Launch with `-steam` (UNVERIFIED, needs the Steam client, AppID 480; `steam_appid.txt` is never committed) and the menu reads **Host via Steam / Join via Steam**; hosting also creates a friends-only `SteamLobbyService` lobby. Join address = the host's SteamID64. Default off.

## The ask: play the whole run (about 10-12 minutes)
Route (arc metres from Base Camp, ~3.6 km): Base Camp -> Log Hop (100) -> Fallen logs (300) -> Mud pit (480) -> Log jump (640) -> broken **Gorge** (887, 7 m gap: build to cross) -> Bowling alley barrels (1020) -> **Village** (1368, packages 1-3) -> Slick bend, tow pull-out, Creek, Switchback, Sidehill, Whoops -> **Sawmill** (2250, packages 4-7) -> Mud bog, Log jam (2730), Cliff edge, Flooded ford (3090) -> **River Camp** (3237, packages 8-10) -> Harbour (3600). All 10 packages must be on the trailer.
**The ending:** drive the bus and trailer onto the raft at the harbour dock, ride it ~160 m east down the river, and dock at the landing pier. Once the raft is docked, a crate that sits still anywhere on the deck, pier or pad completes the delivery (no marked square to find). The results card shows payout, cargo condition, damage, packages and time; **Play again** (Enter, either player) resets everything: crate and trailer repaired at Base Camp, packages and loot back in their piles, the gorge bridge and every plank/ramp you built gone, loose barrels and logs back in place, raft back at the harbour, checkpoint progress cleared, people on foot beside the bus.
**F8** warps to the next checkpoint (dev builds) if you only want to test one stretch. At the gorge: **B** carry mode, **1-6** or **[ ]** pick item, wheel = distance, **Z/X** turn, **R/F** tilt, **Shift+Z/X** roll, **LMB** place, hold **E** pick up.
Write one line: does the car feel good (GTA-like?), is building fun or fiddly, did the crate feel in danger, where did you get stuck, how long did the run take?
