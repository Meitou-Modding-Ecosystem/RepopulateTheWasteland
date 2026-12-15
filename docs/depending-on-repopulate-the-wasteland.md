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

- `Id`: unique across mods, so prefix it with your mod id. Registering the same id again replaces it in place. `Name` is what the board shows.
- Who plays which, looped while both lie in the same bed (`CharacterCold.ModClip`, renewed every second, so it stops soon after they get
  up): a pregnant partner plays `BirthClip`; otherwise the one who can birth plays `BirthClip` and the one who can sire `SireClip`, by race
  and the editor's override (docs/repopulate-the-wasteland.md "Races"). When both could do either, or a race is not registered, the couple's
  first partner plays `SireClip`, so the couple keeps its places.
- Clip names are animation names the game knows: the game's own, Kenshi Animations' (`kr_...`), or yours. A clip of your own plays only on
  races whose `animation files` list your ANIMATION_FILE: link it to every race on the human skeletons in your data phase. Clips play in
  place at each partner's spot in the bed, so author them for that spot.
- Players pick per couple on the board's Couples tab ("In bed": Sleep, then each animation in registration order). New couples start on
  Spooning when Kenshi Animations has its clips, else on Sleep.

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
