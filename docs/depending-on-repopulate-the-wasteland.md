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

```csharp
families.AddCoupleAnimation(new CoupleAnimation("my.mod.spoon", "Spoon", ClipA: "my-spoon-front", ClipB: "my-spoon-back"));
```

The couple's lower-id partner plays `ClipA`, the other `ClipB`, while both lie in the same Double Bed. Clip names are animation names the game
knows: the game's own or ones your mod adds (Kenshi Animations' library included). Players pick per couple; ids must be unique across mods, so
prefix them with your mod id.
