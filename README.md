# Repopulate The Wasteland

A [MeitouClient](https://github.com/Meitou-Modding-Ecosystem/MeitouClient) code mod for Kenshi: pregnancy, children and families.
GPL-3.0-or-later.

- What the mod adds: [docs/repopulate-the-wasteland.md](docs/repopulate-the-wasteland.md).
- Registering a race from another mod: [docs/depending-on-repopulate-the-wasteland.md](docs/depending-on-repopulate-the-wasteland.md).
- Build and run locally with Visual Studio, VS Code or the terminal: [docs/play.md](docs/play.md).
- Setting up the repos on your machine: [docs/local-development.md](docs/local-development.md).
- Agent rules for the engine pin, versions and releases: [CLAUDE.md](CLAUDE.md) (same as `AGENTS.md`).
- Checking a built mod against a Meitou release: [docs/refcheck.md](docs/refcheck.md).
- Publishing to the Steam Workshop the first time, then on every release: [docs/steam-workshop.md](docs/steam-workshop.md).

## Numbers

Task types (`AddGoalType`, `AddJobType`) and dialogue codes (`AddDialogueCondition`, `AddDialogueEffect`) are shared by every loaded mod, and the
game refuses a mod that claims one already taken. Each mod claims numbers only inside its own block of 100
([mod number blocks](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/numbers.md)) and lists them here; `NumbersTests` checks
the list against the block. Replace this paragraph with the mod's block line, e.g. `Block 4400-4499`, and a table:

| Number | Pool | Use |
| --- | --- | --- |

## Layout

- `engine/`: MeitouClient as a git submodule, pinned to the engine commit the mod builds against. `git pull` does not move it: after
  every pull run `powershell -ExecutionPolicy Bypass -File tools\Update-Local.ps1 -Clean -Build`
  ([keep clones current](docs/local-development.md#keep-clones-current)).
- `<Mod>/`: the mod's project and `meitou.json`. `<Mod>.Tests/`: its tests (synthetic worlds, no game install needed).
  `<Mod>.Data/` (optional): a generator that writes `<Mod>.mod` from the installed game. `<Mod>/Structures/` (optional): `.glb` models
  imported as buildable structures on deploy ([docs/structures.md](docs/structures.md)).
- `meitou.lock.json`: the framework releases the mod builds against (none yet;
  [framework lock](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/framework-lock.md)).
- `Play/`: one-click build, deploy and run.
- `tools/`: `Update-Local.ps1`, the local pull and engine-pin check ([keep clones current](docs/local-development.md#keep-clones-current));
  `Switch-Engine.ps1` and `Use-ForkEngine.ps1`, local engine switching ([play every mod on the fork](docs/local-development.md#play-every-mod-on-the-fork));
  `refcheck.sh` and `RefCheck/`, the engine-reference check ([docs/refcheck.md](docs/refcheck.md)); `StructureImport/`, the model import ([docs/structures.md](docs/structures.md)); `model-info.py` and `prepare-model.py`,
  model checks and texture shrinking ([docs/model-prep.md](docs/model-prep.md)).
- `Directory.Build.props` imports the engine's, so mods build with the game's settings (warnings are errors).
- `Directory.Build.rsp` stamps the engine references as the oldest Meitou release the mods support, equal to each `gameVersion` floor: the
  game refuses a mod referencing a newer engine stamp, and the submodule builds `1.0.0.0`
  ([versioning](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/versioning.md)).

## Branches

Work goes in PRs into `beta`, merged without gates or CI; build and test locally first. A release is a PR from `beta` into `release`: each
push to `release` tags it `repopulate-the-wasteland-v<version>` from `meitou.json` and publishes the mod's zip
(`.github/workflows/release.yml`) unless that tag exists. `main` is unused.
