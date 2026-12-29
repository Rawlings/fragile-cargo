<div align="center">

# FRAGILE CARGO

### One junk bus. One trailer. One crate that must survive.

A co-op physics slapstick game for 1 to 4 players. Somebody drives. Everybody else builds the road.

[![Unity](https://img.shields.io/badge/Unity-6000.3_LTS-000000?style=for-the-badge&logo=unity&logoColor=white)](https://unity.com)
[![Networking](https://img.shields.io/badge/FishNet-4.7.5-1f6feb?style=for-the-badge)](https://github.com/FirstGearGames/FishNet)
[![Platform](https://img.shields.io/badge/macOS-Apple_Silicon-555555?style=for-the-badge&logo=apple&logoColor=white)](#quick-start)
[![Status](https://img.shields.io/badge/status-prototype-f59e0b?style=for-the-badge)](#status)
[![License](https://img.shields.io/badge/license-MIT-22c55e?style=for-the-badge)](LICENSE)

<img src="Docs/media/basecamp.jpg" alt="Base camp: the bus, its trailer and the fragile crate" width="100%">

**[Quick start](#quick-start)** &nbsp;|&nbsp; **[How it plays](#how-it-plays)** &nbsp;|&nbsp; **[Under the hood](#under-the-hood)** &nbsp;|&nbsp; **[License](#license)**

</div>

---

## Two worlds, one delivery

<table>
<tr>
<td width="50%"><img src="Docs/media/gorge.jpg" alt="Rope bridge across a jungle gorge"></td>
<td width="50%"><img src="Docs/media/canyon.jpg" alt="Red rock canyon in the desert"></td>
</tr>
<tr>
<td align="center"><b>Cross the gorge</b><br>Old bridges, a long drop, a heavy trailer.</td>
<td align="center"><b>Thread the canyon</b><br>Sheer walls and loose sand.</td>
</tr>
<tr>
<td width="50%"><img src="Docs/media/village.jpg" alt="Stilt houses in a jungle village"></td>
<td width="50%"><img src="Docs/media/oasis.jpg" alt="Desert road leading to an oasis and a ruined city"></td>
</tr>
<tr>
<td align="center"><b>Through the village</b><br>The first checkpoint on the Amazon route.</td>
<td align="center"><b>Past the oasis</b><br>Ruins on the horizon, cargo still intact.</td>
</tr>
</table>

<img src="Docs/media/harbour.jpg" alt="River harbour with a raft ready to carry the cargo across" width="100%">

<p align="center"><i>The Amazon route ends at the river. Load up and float it across.</i></p>

## How it plays

| | |
|---|---|
| **Drive** | A junk bus hauling a real physics trailer. Momentum is not your friend. |
| **Build** | Planks, logs, ramps, barrels, tyres, springs and tarps. Aim, place, hope. |
| **Haul** | Winch up slopes, shove from behind, rig tow lines and ziplines. |
| **Protect** | The crate has an integrity bar. Every bump is on the record. |
| **Flop** | Ragdolls on demand, and quite often not on demand. |

## Quick start

You need macOS on Apple Silicon, [Unity 6000.3.22f1](https://unity.com/releases/editor/archive), Git LFS and Python 3.

```bash
git clone https://github.com/Rawlings/fragile-cargo.git
```

```bash
cd fragile-cargo && python3 Tools/setup.py
```

```bash
python3 Tools/make_playtest.py
```

The first run imports packages and builds the Amazon level, so it takes several minutes. Then launch it:

```bash
open Builds/GameAmazon/FragileCargoNet.app
```

The desert level is a separate build:

```bash
python3 Tools/make_playtest.py --desert --desert-scene
```

The realistic rider models are [Quaternius Universal Base Characters](https://quaternius.itch.io/universal-base-characters),
a free manual download. Before building, copy the body FBX files (from the pack's
`Base Characters/Unity/`) to `Assets/_Project/Art/Characters/Quaternius/`, the textures to its `Textures/` subfolder
and the hair FBX files to `Hair/`.

**Playing with friends:** one player chooses *Host game*, the others join by the address shown (UDP port 7770).

## Under the hood

- **Host-authoritative netcode** with client prediction for the bus, trailer and crate.
- **Simulation modules that know nothing about the network**, enforced by assembly boundaries and tests.
- **Levels built from code**, so scenes are regenerated instead of hand-merged.
- **Own 3D models** scripted in headless Blender, plus CC0 photo textures and props.

| Read | For |
|---|---|
| [Architecture](Docs/ARCHITECTURE.md) | Modules and where things live |
| [Controls](Docs/design/CONTROLS.md) | The full keymap |
| [Challenges](Docs/design/CHALLENGES.md) | Route design |
| [Decisions](Docs/DECISIONS.md) | Why it is built this way |
| [Roadmap](Docs/ROADMAP.md) | What is next |

The project was built largely by AI coding agents. Their working rules are in [CLAUDE.md](CLAUDE.md) and [AGENTS.md](AGENTS.md).

## Status

A playable prototype. Windows builds and Steam lobbies exist in code but have **not been verified**.

## License

Everything made for this project is [MIT](LICENSE). Use it, change it, ship it.
Third-party material keeps its own license: see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
