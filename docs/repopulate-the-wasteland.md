# Repopulate The Wasteland

Pregnancy, children and families. Design and decisions: the design doc linked in the repo's project notes; this file holds what is built.

## Double bed

- Build menu `INTERIOR`, known from the start, inside or outside. Costs and heals as the game's Bed (it copies the Bed's functionality,
  `construction`, `build materials` and `output rate`).
- Holds two (`max operators` 2), each on their own half: two use nodes copied from the game Bed's -Z node at the same height (`LieRaise` 0), moved
  `SideOffset` either way across the bed (`Records/BedRecords.cs`).
- Look: `Structures/double-bed.glb` (block 0, `900000-RepopulateTheWasteland.mod`), converted from the Meshy OBJ with flat normals and a JPEG
  texture. The model's head end is its -Z; `double-bed.json` turns it 90° so the head lies at -X, as the game's Bed lies.
- With no deployed look (a build without the structure import) or no game Bed, the data phase adds nothing and logs why.
- On Meitou without the shared-bed fix (MeitouClientSandbox, upstream pending), each sleeper takes the node nearest itself, so two can end
  up on one half.

## Couples

- Right-click a player character with another selected: **Pair as a couple**, **Try for a child** / **Stop trying for a child**, **Unpair**.
  Pairing someone already paired ends their old couple. A growing child, a parent and child, or siblings (sharing a parent) can't pair;
  cousins can.
- The character panel shows the partner, a Trying line (press to toggle) and a Family line that opens the family window (also a key
  action, "Families: window", no default key).

## Couple animations

- Other mods add pairs of clips (`IRepopulateApi.AddCoupleAnimation`); the mod ships none. A partnered character's panel shows "Together in
  bed" once any is added: press to cycle Sleep (the game's own), then each animation.
- While both lie in the same Double Bed, the couple's lower-id partner plays the first clip and the other the second (`ModClip`, renewed
  every check, so it ends soon after they get up).

## Races

- A race can have children once registered. The data way, for any mod's RACE record in its data phase (`Families/Offspring.cs`):

  | Bool / string key | Default | Meaning |
  | --- | --- | --- |
  | `rtw offspring` | false | the race is registered |
  | `rtw male sires` / `rtw male births` | true / false | men can sire / carry |
  | `rtw female sires` / `rtw female births` | false / true | women can sire / carry |
  | `rtw restricted` | false | children only with the Skeletons and Hive setting on |
  | `rtw child` | `rtw.child.<race>` | CHARACTER record a child of this race spawns from |

- Skeletons and Hive have children only with the setting **Skeletons and Hive can have children** (off by default).
  A robot RACE (the game's `is robot`: the Skeleton and races copied from it, such as Kenshi Races' beepbot, Kat-Lon, chibot and cat lady)
  or one with `rtw restricted` counts. This mod sets `rtw restricted` on the base game's Hive races (the `42901-rebirth.mod` group and
  `RaceRecords.OtherHiveRaces`, so a recruited South Hiver counts too).
- The base game's playable races are registered by this mod. Each registered race without `rtw child` gets a CHARACTER `rtw.child.<race id>`
  in the late data pass: that race, half girls.
- Code mods: `IRepopulateApi.RegisterRace` (docs/depending-on-repopulate-the-wasteland.md).
- A per-character override sits on top of the race's flags: the character editor shows **Can sire** and **Can birth** right of its name panel
  for a living player character, each cycling the race's default, yes and no. The boxes follow the editor's character on Meitou with the
  editor screen-control fix (MeitouClientSandbox, upstream pending) and on the newborn the birth pop-up opened it on; on an older Meitou they
  follow the selected character otherwise.

## Conception

- Once a game day per couple, while both lie in the same Double Bed and are trying: the rules, room for a child, then the chance
  (setting, 10%). The carrier is whoever can birth while the other sires; if both ways work, a coin picks.
- Refused (logged once per couple and reason): not trying or conception off, a race not registered, nobody can birth for a siring partner,
  a growing child, close kin, the carrier already pregnant, either in the wait after a birth (setting, 6 days), or no room in the squad.

## Pregnancy

- 18 days (setting). Status effect "Pregnant" for the first third; from a third, athletics and strength ×0.8; from two thirds ×0.6
  (setting "Pregnancy penalties" turns the drops off). The character's status line shows the days left.

- **Belly** (setting "Show the belly", on): hidden for the first sixth, then grows in 8 steps to full size at the end, taken off at the birth.
  One look bulge in front of `Bip01 Spine` (`Families/Belly.cs`: centre 0.3 up and 1.0 forward, reach 3.0, full push 1.3 model units; first
  values, to be tuned in game), pushing the body and worn clothes and armour together, so nothing clips. Needs the engine's look bulges
  (`CharacterCold.LookBulges`, MeitouClientSandbox, not yet upstream), found by reflection; without them no belly shows.

## Birth

- The child spawns beside the carrier in the carrier's squad, of the carrier's race, from the race's child record. It waits, with one
  notice, while the squad or faction is full.
- Skills: 20% of each parent's stored level (a parent gone counts 0). Looks: each slider and colour at a random point between the
  parents' (the one parent's where only one has it), applied as the editor would, so the race's limits hold.
- A pop-up names the child: **Name the child** opens the character editor on it.
- Both parents wait 6 days (setting) before another conception. Optional knock-out after the birth (setting "Rest after giving birth",
  0 h by default) and newborn body-part health (setting, 100% by default, rising to full while growing).

## Growing up

- 30 days (setting). The child starts at its race's least height and grows to its blended adult height in twentieths.
- Until grown: +50% experience in every skill while a living parent stands within 400 m; it can't pair.

## Settings

Conception, Skeletons and Hive can have children, pregnancy length, growing up, chance per night, wait after a birth, pregnancy penalties, newborn health, rest after giving
birth (`Families/FamilySettings.cs`).

## Saving

Couples, pregnancies, children, waits and overrides save with the game in the mod's own save data (`FamilyBook`, version 1). The status
effects save with the character and are put right on load.
