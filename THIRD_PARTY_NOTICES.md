# Third-party notices

The [MIT license](LICENSE) covers this project's own code and assets. It does **not** relicense anything
listed here: third-party material keeps its original license.

## Included in this repository

| Material | Where (under `Assets/_Project/`) | License |
|---|---|---|
| Inter font, (c) 2016 The Inter Project Authors | `Art/UI/Resources/UI/Fonts/` | [SIL OFL 1.1](Assets/_Project/Art/UI/Resources/UI/Fonts/Inter-LICENSE.txt) |
| [Poly Haven](https://polyhaven.com) models and textures, including edited, renamed and derived copies (leaf atlases, painted and packed maps) | `Art/Props/`, `Art/Vegetation/`, `Art/Terrain/Textures/`, `Art/Track/`, `Art/Camps/Textures/`, `Art/Water/`, `Art/Bridges/`, `Art/Own/GroundCover/`, `Art/Own/Trees/` | CC0-1.0 |
| Terrain shaders forked from Unity's Universal Render Pipeline Terrain/Lit, (c) Unity Technologies | `Art/Terrain/Shaders/PBR/` | [Unity Companion License](https://unity.com/legal/licenses/unity-companion-license) |
| Poly Haven HDRI `syferfontein_18d_clear_puresky` | `Art/Sky/Sky_Desert_HDRI.hdr` | CC0-1.0 |

Some of those folders also hold textures made by this project. Per-asset sources are recorded in
[Docs/reference/THIRDPARTY.md](Docs/reference/THIRDPARTY.md) and `Assets/_RawDownloads/ledger.json`;
those records do not cover every file.

## Downloaded at setup, not included

These are fetched by `Tools/setup.py`, by Unity's package manager or by hand, under their own terms.

| Dependency | License |
|---|---|
| [FishNet](https://github.com/FirstGearGames/FishNet) | FishNet's own license (not a standard open-source license; bars use in competing networking products) |
| [Facepunch.Steamworks](https://github.com/Facepunch/Facepunch.Steamworks) | MIT |
| [FishyFacepunch](https://github.com/FirstGearGames/FishyFacepunch) | MIT |
| Steamworks redistributable (`steam_api`), from Valve | Steamworks SDK terms |
| Unity Engine and Unity packages | Unity's terms and package licenses |
| [Kenney](https://kenney.nl) car and watercraft kits | CC0-1.0 |
| [Quaternius](https://quaternius.com) Universal Base Characters | CC0-1.0 |

## Credits

The speed-curve torque in `VehicleMath.DriveForce` follows an idea from
[ArcadeCarPhysics](https://github.com/SergeyMakeev/ArcadeCarPhysics), (c) Sergey Makeev, MIT. No code was copied.
