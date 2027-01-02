# Level data

Buildings and towns the mod places in the world (the Spring orphanage, for example) are level data, made with Meitou's level editor. The
FCS is not used: it can't place buildings, and it can't see the records this mod adds in its data phase.

## Make or change it

1. Deploy the mod (`dotnet run --project Play`, or `Update-KenshiMod`) and start Meitou with it active.
2. F10 > Tools > Level editor. In the bar's mod box, pick `RepopulateTheWasteland`.
3. Turn on **Town** (under RESET POPULATION) so what is placed belongs to the town around it. BUILDINGS lists the game's buildings and this
   mod's (Double Bed, cribs). Place them, CONFIRM, then FIX STUFF and SAVE MOD.
4. Copy what SAVE MOD wrote from `<Kenshi>\mods\RepopulateTheWasteland\` into the repo's `RepopulateTheWasteland\` (same paths) and open a PR:
   - `leveldata\zone.<x>.<y>.zone`: placed and cleared buildings;
   - `leveldata\leveldata.level`: towns placed with TOWN PLACEMENT, and roads;
   - `newland\`: map features, fog volumes and road overlays.

A new town or its residents are records: add them in `Records/` (data phase), then place the town with TOWN PLACEMENT. Never change the id
of a record the level data names: the zone files find buildings by record id.

## Shipping

- The release zip and the Play deploy carry `leveldata/` and `newland/` as they are. The release fails if any file of them is missing from the
  package.
- `LevelDataTests` fails on a file in `leveldata/` the game would skip by its name or can't read.
- Play deploy keeps a deployed level file that is newer than the repo's (an editor save not copied back yet) and says so in the build output.
