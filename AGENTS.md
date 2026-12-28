# Agent instructions

A [MeitouClient](https://github.com/Meitou-Modding-Ecosystem/MeitouClient) code mod repo: a private repo under TheIvoryDisaster, made from
MeitouModTemplate but outside the Meitou-Modding-Ecosystem org, so the org's gates, bots and shared workflows don't apply. GPL-3.0-or-later.
`CLAUDE.md` is canonical; keep `AGENTS.md` identical. Procedures (local build broken, new Meitou release): skill
`.claude/skills/meitou-engine-release`, skipping its CI, bot and gate steps.

## Branches and PRs

- Work on your own branch, open a PR into `beta` and merge it yourself; nothing gates a merge and no CI runs. Build and test locally
  (`dotnet build`, `dotnet test`) before merging. Never push to `beta` or `release` directly.
- A release is a PR from `beta` into `release`, opened only when the owner asks; `main` is unused.
- One piece of work per PR, with a description that says what changed and why. Add tests with every change.

## Engine

- `engine/` is the MeitouClient submodule. Never commit inside it or edit engine code here.
- Engine changes (hooks, fixes) go to MeitouClient as a PR into `fork`, and nowhere else. They reach this repo only when upstream
  (VlcekM/MeitouClient) releases them and the pin moves.
- What `engine` is pinned to:
  - with frameworks in `meitou.lock.json`: the locked frameworks' engine commit (framework-update moves both together);
  - without: an upstream Meitou tag (VlcekM/MeitouClient, nightly or full release), never a fork commit. No workflow moves it here:
    move it by hand when the mod needs a newer engine or a release must support the newest Meitou.
- The floors and the `Directory.Build.rsp` stamp do **not** follow the pin (Versioning below).
- `git pull` does not move submodules. After every pull, and whenever a build can't find engine types, run
  `powershell -ExecutionPolicy Bypass -File tools\Update-Local.ps1 -Clean -Build` (docs/local-development.md, "Keep clones current").
- `Meitou.user.props` (git-ignored, never committed) may set `MeitouEngineDir` and `MeitouFrameworkSources` to build against sibling
  clones. Only for changing a framework and a mod together; otherwise it makes the build ignore this repo's pins.

## Versioning

Policy: [GutenStructure docs/versioning.md](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/versioning.md). The parts that
bite:

- A mod's version lives only in its `meitou.json`; the assembly reads it. Bump it in any PR that changes what players get, and add a line
  for players at the top of `<Mod>/changes.json` (the What's new window, GutenStructure docs/whats-new.md).
- Meitou refuses a DLL that references a newer engine assembly than the running game. Releases stamp the engine `X.Y.Z.0`; the submodule
  builds `1.0.0.0`. So `Directory.Build.rsp` (`-p:AssemblyVersion=<floor>.0`) stamps the references as the oldest supported release.
- `gameVersion` = `">=<floor> <cap>"`. Floor = the oldest Meitou release with every engine member the mod calls (RefCheck; a nightly counts
  as the release it leads to), never raised for an engine move alone: raise it only in a PR that starts calling a newer member (to the oldest
  release that has it). The rsp stamps the floor and keeps `-p:ApiCompatValidateAssemblies=false`. Cap only below a release with a **known**
  break (RefCheck or a test found it); never cap ahead of time.
- Framework dependency ranges: `">=<first version with what you use> <<next minor>"`, e.g. `">=0.6.2 <0.7.0"`.
- `apiVersion` in `meitou.json`: the oldest code-mod API with everything the mod uses (an older game refuses a higher one). 2 adds
  `version`, `dependencies` and `gameVersion`; 3 (Meitou 0.22.2) adds chooser goals and `World.GiveOrder`. MeitouClient `docs/modding.md`.

## CI and automation

- `ci.yml`: builds, tests and Play deploy against the pin ("Development readiness"); release PRs add upstream compatibility and package
  validation ("Release readiness"). `meitou-compat.yml`: daily RefCheck against new Meitou releases. Both skip their jobs on pushes, PRs and
  the schedule until the repo is in Meitou-Modding-Ecosystem (public, so Actions minutes are free); a manual run always builds.
- `release.yml`: on each push to `release` it builds the mod, tags `repopulate-the-wasteland-v<version>` from `meitou.json` and publishes
  `RepopulateTheWasteland-<version>.zip` (skips an existing tag). Bump the version to release. The owner's Workshop watcher reads the
  release with a saved read-only token (`WorkshopWatcher.ps1 set-token`) while the repo is private.
- `.github/CODEOWNERS` on `release` is the org's marker for one approval on `main` and `release`.

## Docs

- Keep docs short: facts and instructions, one place per fact, no progress notes. Update the doc a change affects in the same PR.
- Setup guides: no `cd` unless the directory changes; bold each directory change; with more than two directories, list them first as
  PowerShell variables and use the variables in every command; precise wording.
- Task types and dialogue codes: claim only inside the mod's block of 100 (ask the owner for one; GutenStructure docs/numbers.md) and
  list each one in the README's `## Numbers` table (`NumbersTests` checks it).
- Working across repos (engine, framework, mod in one change): [docs/agents-across-repos.md](docs/agents-across-repos.md).

## This repo

- Repopulate The Wasteland (`RepopulateTheWasteland/`, mod id `repopulate.the.wasteland`, slug `repopulate-the-wasteland`): pregnancy,
  children and families. No frameworks.
- Clean room, built from scratch: it uses nothing from other pregnancy mods (Happy Families, Workshop 3800064617, and its Meitou port
  3845650757 included) and depends on none of them. Never read, copy or port their code, text, numbers, data or save formats. Timings,
  chances and inheritance rules are the owner's numbers: ask, don't invent them.
