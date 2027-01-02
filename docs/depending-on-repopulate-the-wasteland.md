# Depending on Repopulate The Wasteland

## A data mod's race

A playable race (in the character editor) has children by default, with men siring and women carrying, unless it is a robot, a child race
or an animal's race (docs/repopulate-the-wasteland.md "Races"). To change that, set keys on your RACE record in your data phase:

```csharp
race.Bools["rtw female sires"] = true; // women of this race can also sire
race.Bools["rtw offspring"] = false;   // or: this race never has children
race.Bools["rtw offspring"] = true;    // or: register a race the default leaves out, such as a robot race (it waits for the setting)
```

No dependency is needed: without this mod the keys do nothing. Repopulate The Wasteland makes the race's child record in its late data pass.
A child race never has children, whatever its keys say. A player's own choices on the board's Races tab override your keys.

## A code mod's race

Depend on `repopulate.the.wasteland` in `meitou.json`, then in `Initialize`:

```csharp
var families = context.Dependency<IRepopulateApi>("repopulate.the.wasteland");
families.RegisterRace(new RaceOffspring("my-race-id", Male: OffspringRole.Sire, Female: OffspringRole.Birth, ChildRecord: "my-child-character"));
```

A race registered in code that neither its keys nor the default registered has no child record of the mod's own: pass `ChildRecord`, a
CHARACTER of that race. A later registration of the same race replaces an earlier one, the data's included. A child race is refused.

## Children from other mods

A mod with children of its own tells RTW which characters are children and how old they are, through `RepopulateTheWasteland.RepopulateApi`
(`RepopulateApi.cs`, `Families/ChildRegistry.cs`). Reach it by reflection, so your mod needs no reference to RTW and works with or without it,
in either load order. Call it on the simulation's thread from a serial step (your system's `Inputs`), once the child exists in the world.

| Member | What it does |
| --- | --- |
| `int Version` | 2. Raised when a member is added; no member is removed or changed. |
| `bool RegisterChild(World, CharacterId child, double ageDays, bool holdAge, string source)` | Makes the character a growing child `ageDays` game days after it stood up. `source` is your mod id. Call it again to change the age. |
| `string? RegisterFamily(World, string source, string json)` | Registers a whole family tree at once (below). Null when registered, else the reason. |
| `bool SetChildParents(World, CharacterId child, CharacterId birthParent, CharacterId otherParent)` | Names the parents of a child you registered (`CharacterId.None` for one unknown). |
| `bool GrowUp(World, CharacterId child)` | Ends the childhood at RTW's next check (once a game second). |
| `bool IsChild(World, CharacterId child)` | Whether RTW counts the character as a growing child, born in RTW or registered. |
| `double? ChildAgeDays(World, CharacterId child)` | Its age in game days since it stood up, null when it is not a growing child. |
| `bool IsPregnant(World, CharacterId who)` | Whether RTW has the character pregnant now (version 2): a mod with pregnancies of its own asks it before starting one. |
| `int GrowthDays()` | The days a child takes to grow up (the player's setting, 30 by default). |

Each call answers false or null when RTW is not loaded in that world, or for a dead or missing character, a negative or non-finite age or an
empty source.

- Age: game days since the child stood up as a character (RTW's newborns are items for their first days, docs/repopulate-the-wasteland.md
  "Babies"). 0 is a toddler on its first steps; `GrowthDays()` or more is grown at the next check. A mod that counts age its own way maps its
  scale onto RTW's: `ageDays = share * GrowthDays()`, where `share` is the part of childhood behind the child.
- `holdAge: false` lets RTW grow the child from that age. `holdAge: true` keeps it at that age until you call again, so your mod drives
  growing up; call `GrowUp` (or register an age of `GrowthDays()` or more) when it is grown.
- Overrides: registering a child born in RTW, or one another mod registered, only changes its age and hold. It keeps its parents, its source
  and the look RTW gives it, and `SetChildParents` refuses it.
- While it grows, RTW treats it as its own child (docs/repopulate-the-wasteland.md "Growing up"): the Toddler effect and work speed, first
  steps, frail body parts, no pairing, the family window, and the learning bonus near a named parent. Named parents count as close kin for
  pairing, and children with a shared parent as siblings. RTW never changes the look of a child it did not make, and a registered child's
  parent gets no postpartum.
- Only grown characters take part in pairing, couple animations and their sounds, conception and birth, whatever an extension or setting
  asks: registering a character as a child ends every couple it was in, and a character expecting a child (either parent of a pregnancy) can't
  be registered as one (`RegisterChild` answers false, `RegisterFamily` names it). A growing child in bed only sleeps.
- The API never pairs characters or starts a pregnancy, and will never get a call that does: only RTW's own rules (a couple in a shared
  double bed, both grown) start one, through the one door that refuses a child (`FamilyBook.Conceive`).
- A child mod that doesn't register its children is still kept out where RTW can tell (docs/repopulate-the-wasteland.md, "Children of other
  mods count too"), for one by a child race's name. Registering stays the sure way, and the only one that gives a child its age.
- The registration saves with the game (docs/repopulate-the-wasteland.md "Saving"). A load needs no new call.

```csharp
// Once, when your mod starts:
static readonly Type? Rtw = AppDomain.CurrentDomain.GetAssemblies()
    .Select(a => a.GetType("RepopulateTheWasteland.RepopulateApi")).FirstOrDefault(t => t is not null);
static readonly MethodInfo? Register = Rtw?.GetMethod("RegisterChild");
static readonly MethodInfo? Parents = Rtw?.GetMethod("SetChildParents");

// In your system's Inputs, when a child of yours exists in the world:
Register?.Invoke(null, [world, child, ageDays, true, "my.mod"]);
Parents?.Invoke(null, [world, child, mother, father]);
```

Look the type up once the game has loaded every mod (in `Initialize` or later), not in your data phase.

### Family trees

`RegisterFamily` takes a whole tree as JSON, so a mod with families of its own (several siblings, grandparents, parents who died or were never
met) registers them in one call (`Families/FamilyTree.cs`):

```json
{"people":[
  {"id":"L:1234", "birthParent":"K:mother-of-1234", "otherParent":"L:5678", "childhood":0.4},
  {"id":"L:1240", "birthParent":"K:mother-of-1234", "childhood":0.1, "hold":true},
  {"id":"K:mother-of-1234", "name":"Aiko", "birthParent":"L:900"},
  {"id":"L:5678", "name":"Hiro"}
]}
```

| Field | Meaning |
| --- | --- |
| `id` | The person's key: `L:` and the character's lasting id (`LastingId.Value`), whether the character is alive, dead or out of the world; or any other text of your mod's own for someone who was never a character. |
| `name` | Shown in the family window when the character can't be found in the world (a dead or never met parent); else "unknown". A later call can change it. |
| `birthParent` | The key of the parent who gave birth (a mother). Left out: unknown, and an earlier registration's stays. |
| `otherParent` | The key of the other parent (a father, or a parent whose role you don't know). Left out: as above. |
| `childhood` | For a living character: a growing child with this share of childhood behind it, 0 to 1. Converts any age scale (an age of 9 in a mod where 18 is grown is `0.5`). |
| `ageDays` | Instead of `childhood`: the age in RTW's game days, as `RegisterChild`. |
| `hold` | With an age: `RegisterChild`'s `holdAge`. |

- Siblings whose parent nobody knows: give them the same key for that parent (`K:mother-of-1234` above); they count as siblings, as close kin
  for pairing, and the family window shows them. That key may have parents of its own, so a tree can reach grandparents past a gap.
- A parent key no `people` entry has is still a person (unnamed). People need no particular order.
- Keys are your mod's own: two mods using the same text name two different people. `L:` keys name the same character for everyone.
- Nothing changes when anything is wrong: a key listed twice, a person as their own parent or ancestor, the same parent twice, an age on
  someone who is no living character, a negative age, both `childhood` and `ageDays`, or JSON that does not read. The answer names it.
- As with `RegisterChild`, a person born in RTW keeps its parents, and only its age changes when one is given.
- Names, keys and links save with the game. Call again whenever your tree changes; repeating a call does no harm.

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
  races whose `animation files` reach your file: mark your ANIMATION_FILE and RTW links it to every race (below).
- Each clip plays at its partner's use node, the root where the clip puts it. The Double Bed's nodes lie on the floor beside the mattress, as
  the game Bed's do (the game's sleeping clip itself moves the body onto the mattress), so a clip authored to lie at its own origin ends up
  on the floor. Move it onto the mattress in the clip, or with roots: "Lining clips up with the Double Bed" below.
- Both or neither: when a clip is missing (in the loaded game's data) or a placement declines (below), both partners sleep as usual and the
  board marks the choice "(unavailable)" with the reason in its tooltip.
- RTW checks the two bodies and starts both clips together on a shared clock. Placement can override the sleep rate and use-node roots.
- Players pick per couple on the board's Couples tab ("In bed": Sleep, then each animation in registration order). New couples start on
  Spooning, which RTW ships.

Set `CoupleAnimation.AllowSwap = false` for fixed roles. Both Swap buttons are disabled and earlier swap preferences
are ignored. Existing registrations allow swapping by default. For swappable pairs, supply both roles for every supported skeleton.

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
first. The clock, `Rate` and the drawn roots need a Meitou whose `ModClip` has `Start`, `Rate` and `Drawn` (Meitou after
0.35.0); RTW finds them by reflection (`Families/ModClips.cs`), and on another Meitou each clip plays on its own clock, drawn where its
partner lies. A drawn root moves only the drawing: the character stays where the bed put them.

```csharp
// On the Double Bed: roots on its mattress (frame centre on the floor 12.15 beside the mattress middle, top 6 up), heads on the pillows.
Place = p => p.Frame is null ? null : new CouplePlay("my_big", "my_little")
{
    SireRoot = new FramePose(new Vector3(13.9f, 5.3f, 1.5f), -Vector3.UnitZ),
    BirthRoot = new FramePose(new Vector3(10.4f, 5.3f, 1.5f), -Vector3.UnitZ),
    Rate = 1,
},
```

### Sounds

A pair may play sounds while it plays: one clip repeated, or several in order or at random. Give the animation `Sounds`:

```csharp
families.AddCoupleAnimation(new CoupleAnimation("my.mod.cuddle", "Cuddle", "my_cuddle_behind", "my_cuddle_held")
{
    // One clip, every 4 game seconds:
    Sounds = new AnimationSounds("sounds/breath.wav", 4) { Mod = context },
});

// Several, at random, at the partner playing the birth clip:
Sounds = new AnimationSounds([new("sounds/sigh1.wav", 3), new("sounds/sigh2.wav", 5), new("sounds/hum.wav", 6.5f)])
{
    Order = SoundOrder.Random, At = SoundSpot.BirthClip, Volume = 0.8f, Mod = context,
},
```

- A clip is a bank event by name (the game's, or your bank's loaded through `RE_Kenshi.json` `SoundBanks`) or a 16-bit PCM `.wav` of at
  most 20 s, a path under the folder of `Mod`: set `Mod` to your `ModContext`, or RTW looks for the file under its own folder. The engine
  plays it as `ModContext.PostSound` does (MeitouClient docs/modding.md "Sounds"): heard within 1000 units of the camera, through the SFX
  volume.
- `Seconds` is game seconds from a clip's start to the next one's: its length, plus any pause you want after it. A clip still playing when the
  next is due fades out over a quarter second, so at a faster game speed clips are cut rather than piled up.
- `Order`: `InOrder` (default) plays each in turn and starts over; `Random` picks one each time, never the one just played while there are
  others. The picks are seeded by the world and the couple, so they are the same each time a save is played.
- `At`: `Couple` (default) halfway between the partners, `SireClip` or `BirthClip` at the partner playing that clip. When the player swaps
  the pair's parts, the sounds follow their clip.
- `Volume` (0 to 4, default 1) scales a `.wav`; a bank event keeps its own level.
- They start with the first clip the second the couple starts the pair, go on while both lie together, and fade out within a second of either
  getting up. Sounds are display only: not saved (after a load they start over from the first clip) and never read by the simulation.
- A placement may give its own for a bed and pair: `CouplePlay.Sounds` replaces the animation's (null keeps them), for example other sounds
  per race.
- Sounds with no clips, an empty name, `Seconds` not above zero or a volume outside 0 to 4 are dropped when you register, with an error in
  RTW's log; the pair still plays without them.

### Bed frames

A bed's mattress frame tells placements where each partner lies on it: `families.AddBedFrame(new BedFrame(building, centre, pillows, up))`,
a later one replacing an earlier. Coordinates are the BUILDING's own, in ground units (0.1 m), before its `scale` (RTW applies the scale as
the engine scales the building's parts and use nodes); `centre` is the middle of the mattress's top, `pillows` points toward the pillows,
`up` is the mattress's up. The frame's axes are right-handed: X across (`up × pillows`), Y up, Z toward the pillows. A partner's spot is
where they actually lie (the engine's position at their use node) in that frame, and their facing is the direction their yaw turns +Z to.
The Double Bed's frame is centred between its two use nodes at their height, pillows toward -X: on the floor beside the mattress, not on it
(below). Its centre stays there, as placements already registered rely on it.

Set CoupleAnimation.Surface and BedFrame.Surface to the same name for a furniture-specific pair. Both default to
"mattress", including beds without a frame. Use Surface = null on a pair that fits every surface. RTW filters the nightly
choice before rolling, then checks placement. A bed with no enabled match uses ordinary sleep.

Players can override the match per animation and BUILDING on the board's furniture panel (docs/repopulate-the-wasteland.md "Furniture for each
animation"). A pair they put on furniture it is not made for gets its placement called with `Frame.Surface` set to the pair's own surface, so
it can still try its own lining up there; returning null (or throwing) then plays SireClip and BirthClip at the partners' use nodes. A pair
they keep off a bed is never asked there.

A frame can describe its usable surface. Surface defaults to "mattress". WidthMetres and LengthMetres are optional,
in metres before scaling. Multiply by CouplePlacement.BuildingScale to check clearance. SurfaceCentre is the optional top centre in building
coordinates (ground units, before scale) and defaults to Centre. The Double Bed reserves a conservative 1.68 by 2 metre rectangle at
(0, 6, 0), keeping Centre at the original nodes. These fields describe placement on shared beds. They do not register a building for use.

### Lining clips up with the Double Bed

Measured on the Double Bed (`Records/BedRecords.cs`, its model `Structures/double-bed.glb`), in ground units (0.1 m), at scale 1:

| | Frame (X across, Y up, Z pillows) | A lying body's own frame at a node |
| --- | --- | --- |
| Frame centre (between the nodes) | (0, 0, 0), on the floor | |
| Use nodes | X ±4.2 | |
| Mattress middle | X +12.15 | 7.95 behind the near node's body, 16.35 behind the far one's |
| Mattress top | Y about 6 (5.6 to 6.2) | |
| A body's front (+X of its model), head (-Z) | front toward frame -X, head toward the pillows | |

The game's lying clips (and RTW's) put the pelvis at the model's origin, about 2.9 up, head toward -Z and front toward +X. Two ways to get
such a clip onto the mattress:

- **Bake the move into the clip**, which works on every Meitou: add the offset to the root bone's keys (`tools/copy-clips.py` does it:
  `old=new@dx,dy,dz` in the model's frame). The offset depends on which node the partner lies at, so make a variant per role and node and
  pick it in `Place` by the partners' `InFrame.X` (the node at +X is the one nearer the mattress middle). RTW's Spooning does this
  (`Families/OwnClips.cs`, `tools/make-couple-clips.sh`): each spoon lifted 5.3, moved 1.5 toward the pillows and across to 1.75 behind
  (big spoon) or in front of (little spoon) the mattress middle, that is
  big spoon -9.7 from the near node or -18.1 from the far one, little spoon -6.7 or -15.1, along the body's +X; the little spoon is also
  turned 10 degrees counterclockwise seen from above and rolled 15 degrees onto her side (`^10,-15`).
- **Set roots** (`SireRoot`, `BirthRoot`) in the mattress frame, as in the example above: needs a Meitou that draws mod clip roots; on another
  Meitou each clip stays at its node.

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

## Close remarks

A character whose partner is courting someone else may remark on it (docs/repopulate-the-wasteland.md, "Partners courting someone else"). Add
your own lines from `Initialize`; RTW picks one remark (its own included) each time:

```csharp
families.AddCloseRemark(new CloseRemark("12-my-mod.jealous", [
    new RemarkLine(ByNoticer: true, "I saw you with {1} again.", Hive: "This one saw you with {1} again."),
    new RemarkLine(ByNoticer: false, "{1} and I only talk, {3}."),
]));
```

- `{1}` is the third character, `{2}` the partner, `{3}` the one who noticed. Lines play in order, said by the noticer or the partner.
- `Away` holds the lines the noticer says alone when no moment together came for 3 game days (the same names; only its `ByNoticer` lines
  are said; empty: none, and RTW's own away line is picked instead).
- A remark with the id of one already added replaces it; one with no id, no lines or a blank line is refused (logged). Texts are shown as
  written unless you set `Translate` (e.g. your `ModContext.Tr`).
- A remark only plays when RTW's daily chance lets it; it never pairs, encourages or changes a bond.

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
functionality and puts two nodes 4.2 units either side of the game Bed's node, on the floor beside its mattress: `Records/BedRecords.cs`). Both partners must lie in that one bed at
the same time. No dependency is needed for the data key: without this mod it does nothing.

A bed with the data key is registered as shared furniture by this mod (`ModContext.SetFurnitureUse`, Meitou after 0.35.0), so each partner
lies at a use node of their own. A bed added with `AddDoubleBed` is not: register it yourself in the same `Initialize`, or the two may share
one node:

```csharp
context.SetFurnitureUse(new FurnitureUse("12-my-mod.mod", []));   // Meitou.Simulation.Production
```
