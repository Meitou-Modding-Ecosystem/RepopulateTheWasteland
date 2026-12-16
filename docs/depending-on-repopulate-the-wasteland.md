# Depending on Repopulate The Wasteland

## A data mod's race

In your data phase, set on your RACE record (keys and defaults: docs/repopulate-the-wasteland.md "Races"):

```csharp
race.Bools["rtw offspring"] = true;
race.Bools["rtw female sires"] = true; // optional: women of this race can also sire
```

No dependency is needed: without this mod the keys do nothing. Repopulate The Wasteland makes the race's child record in its late data pass.

## A code mod's race

Depend on `repopulate.the.wasteland` in `meitou.json`, then in `Initialize`:

```csharp
var families = context.Dependency<IRepopulateApi>("repopulate.the.wasteland");
families.RegisterRace(new RaceOffspring("my-race-id", Male: OffspringRole.Sire, Female: OffspringRole.Birth, ChildRecord: "my-child-character"));
```

A race registered in code has no child record of the mod's own: pass `ChildRecord`, a CHARACTER of that race. A later registration of the same
race replaces an earlier one, the data's included.

## Couple animations

A couple lying together in a double bed (below) plays a pair of clips that fit together: one for the partner who sires, one for the partner
who births. Make the siring side the leading pose, the same way in every pair: in a spooning pair the one who sires is the big spoon and the
one who births the little spoon. Register a pair from a code mod's `Initialize`:

```csharp
var families = context.Dependency<IRepopulateApi>("repopulate.the.wasteland");
families.AddCoupleAnimation(new CoupleAnimation("my.mod.cuddle", "Cuddle", SireClip: "my_cuddle_behind", BirthClip: "my_cuddle_held"));
```

- Each clip is the name of an ANIMATION record (what `CharacterCold.ModClip` looks up), whose `anim name` is in the characters' animation
  files. A clip that only a disabled COMBAT_TECHNIQUE names (as Kenshi Animations names its clips) gets such a record from this mod's late
  data phase, named after the clip (`Records/HeldClipRecords.cs`); otherwise add one in your data phase (category 0, layer `all`, `loop`).
- `Source`: your mod's name, shown in the player's list of couple animations (default: your assembly's `AssemblyTitle`, else
  its file name spaced out, `RTWExtensions` as "RTW Extensions"; `Families/ModSource.cs`).
  The player may turn a pair off or swap its parts; a swapped pair's clips are traded after your placement picks them.
- `Id`: unique across mods, so prefix it with your mod id. Registering the same id again replaces it in place. `Name` is what the board shows.
- Who plays which, looped while both lie in the same bed (`CharacterCold.ModClip`, renewed every second, so it stops soon after they get
  up): a pregnant partner plays `BirthClip`; otherwise the one who can birth plays `BirthClip` and the one who can sire `SireClip`, by race
  and the editor's override (docs/repopulate-the-wasteland.md "Races"). When both could do either, or a race is not registered, the couple's
  first partner plays `SireClip`, so the couple keeps its places.
- Clip names are animation names the game knows: the game's own, RTW's (`rtw_big_spoon`, `rtw_little_spoon`, `rtw_labor`), Kenshi
  Animations' (`kr_...`), or yours. A clip of your own plays only on
  races whose `animation files` reach your file: mark your ANIMATION_FILE and RTW links it to every race (below). Clips play in place at each
  partner's spot in the bed, so author them for that spot.
- Both or neither: when a clip is missing (in the loaded game's data) or a placement declines (below), both partners sleep as usual and the
  board marks the choice "(unavailable)" with the reason in its tooltip.
- Timing (engine): a clip set while the character lies in a bed plays at the bed's flat rate, 0.1 seconds of clip per game second, from
  where the character's own layer starts it; RTW sets both partners' clips on the same tick, the first check (once a second) with both in
  the bed, and renews them each check. Clips play at each partner's use node; the engine has no shared clock or pose offset for mod clips.
- Players pick per couple on the board's Couples tab ("In bed": Sleep, then each animation in registration order). New couples start on
  Spooning, which RTW ships.

### Placement per bed and pair

Give a pair a `Place` callback to choose its clips each time the couple lies together, for instance a pre-baked variant per side, per bed
or per race:

```csharp
families.AddCoupleAnimation(new CoupleAnimation("my.mod.spoon", "Spoon", "my_big", "my_little")
{
    Place = p => p.Frame is null ? null
        : p.Sire.InFrame!.Value.X > 0 ? new CouplePlay("my_big_right", "my_little_left") : new CouplePlay("my_big_left", "my_little_right"),
});
```

`CouplePlacement` holds the bed's BUILDING id, its mattress frame (null when none is registered), the two partners by role (`Sire`,
`Birth`: character, lasting id, race, world position and yaw, and their spot and facing in the frame) and `HasClip`. Return the two clips,
or null to have both sleep as usual. A placement that throws counts as declining. It runs on the simulation thread once a second per
couple in bed: keep it cheap and deterministic.

Since RTW 0.19, each partner exposes `Appearance` (the base body before display layers, null if unavailable) and `LeavingBed`.
`p.Swapped` reports the effective swap before placement. Roles stay in their original order. Return null for unsupported swaps.
RTW exchanges the clips and roots once after placement. Use the base appearance for rig checks so body shape mods can coexist.

A `CouplePlay` may also anchor both clips to the mattress: `SireRoot` and `BirthRoot` are `FramePose(position, facing)` in the bed's frame
(X across, Y up, Z toward the pillows, world units from the mattress centre), and `Rate` the clips' speed in seconds of clip a second (default
the bed's 0.1). Both clips share one clock: their time starts the tick the couple began this play, so they stay in step whoever lay down
first. The clock, `Rate` and the drawn roots need a Meitou whose `ModClip` has `Start`, `Rate` and `Drawn` (MeitouClientSandbox, not yet
upstream); RTW finds them by reflection (`Families/ModClips.cs`), and on another Meitou each clip plays on its own clock, drawn where its
partner lies. A drawn root moves only the drawing: the character stays where the bed put them.

```csharp
Place = p => p.Frame is null ? null : new CouplePlay("my_big", "my_little")
{
    SireRoot = new FramePose(new Vector3(-1.5f, 0, 0), Vector3.UnitZ),
    BirthRoot = new FramePose(new Vector3(1.5f, 0, 0), Vector3.UnitZ),
    Rate = 1,
},
```

### Bed frames

A bed's mattress frame tells placements where each partner lies on it: `families.AddBedFrame(new BedFrame(building, centre, pillows, up))`,
a later one replacing an earlier. Coordinates are the BUILDING's own, in ground units (0.1 m), before its `scale` (RTW applies the scale as
the engine scales the building's parts and use nodes); `centre` is the middle of the mattress's top, `pillows` points toward the pillows,
`up` is the mattress's up. The frame's axes are right-handed: X across (`up × pillows`), Y up, Z toward the pillows. A partner's spot is
where they actually lie (the engine's position at their use node) in that frame, and their facing is the direction their yaw turns +Z to.
The Double Bed's frame is centred between its two use nodes at their height (its mattress top is not measured), pillows toward -X.

## Animation files

Mark your ANIMATION_FILE with the bool `rtw couple clips` in your data phase and RTW links it to every race on the game's human skeletons,
whichever mod adds the race and wherever either mod loads (`Records/CoupleClipLinks.cs`, in RTW's late data phase):

- Put every clip for the game's male skeleton (`male_skeleton.skeleton`) in the file's `male animation`, and every clip for the female skeleton
  in its `female animation`, both roles in each. Give the files names no other mod uses: the game finds an animation file by its bare name,
  and the last-loaded mod's file of that name hides the others.
- Each race gets a copy of your file (`rtw clips <your id> <m|f|x><m|f|x>`) that gives each body the file of the skeleton its mesh links to,
  whatever the character's sex: a woman on the male skeleton plays your male skeleton's clips. A race already linking your file with men on
  the male skeleton and women on the female one keeps it as it is. Don't link the file to races yourself.
- A body on another skeleton (a creature's, the Hive Queen's, a mod's own) gets none, so a couple with one sleeps as usual
  (the board says which clip is missing).
- Races added in another mod's late data phase may be missed; add races in the data phase.

## Beds

Only a bed that counts as a double bed lets a couple try for a child and play their couple animation. The mod's own Double Bed counts. To make
another bed count, from a data mod's data phase:

```csharp
bed.Bools["rtw double bed"] = true;   // your BUILDING record
```

or from a code mod's `Initialize`:

```csharp
families.AddDoubleBed("12-my-mod.mod");   // the BUILDING's string id
```

The bed must hold two: the game's bed functionality, `max operators` 2 and a use node per sleeper (the Double Bed copies the game Bed's
functionality and puts two nodes 4.2 units either side of its centre: `Records/BedRecords.cs`). Both partners must lie in that one bed at
the same time. No dependency is needed for the data key: without this mod it does nothing.
