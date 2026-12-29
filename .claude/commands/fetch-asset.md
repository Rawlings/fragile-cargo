---
description: Fetch CC0/MIT assets (textures, HDRIs, models, audio) into Assets/_RawDownloads with provenance
allowed-tools: Bash(python3 Tools/fetch_cc0_assets.py:*), Read
---
Goal: $ARGUMENTS

Use `python3 Tools/fetch_cc0_assets.py` (see its `--help`):
1. `search polyhaven --type textures|hdris|models --query …` to find candidates (Poly Haven has no audio).
   For audio: `search freesound --query …` (needs `FREESOUND_API_KEY`; CC0 only) or `get url …` for a pack
   from Kenney/OpenGameArt with explicit `--license --author --source-page`.
2. Always `get … --dry-run` first and tell the user the file count and total MB.
3. Download only after the user agrees. Prefer 1k/2k resolution for greybox work.
4. Report where files landed, the license/author from `import.json`, and the Unity import hints.
Never commit anything in `Assets/_RawDownloads/` except `ledger.json`. To use an asset, copy it into
`Assets/_Project/Art|Audio/…`, record the destination in its `import.json` (`promoted_to`), and let the user review
before committing. Refuse any asset whose license isn't CC0/MIT/Apache-2.0/Unlicense/0BSD.
