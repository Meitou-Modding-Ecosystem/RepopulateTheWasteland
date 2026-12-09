# Repopulate The Wasteland

Pregnancy, children and families. Design and decisions: the design doc linked in the repo's project notes; this file holds what is built.

## Double bed

- Build menu `INTERIOR`, known from the start, inside or outside. Costs and heals as the game's Bed (it copies the Bed's functionality,
  `construction`, `build materials` and `output rate`).
- Holds two (`max operators` 2), each on their own half: two use nodes copied from the game Bed's -Z node, raised `LieRaise` and moved
  `SideOffset` either way across the bed (`Records/BedRecords.cs`).
- Look: `Structures/double-bed.glb` (block 0, `900000-RepopulateTheWasteland.mod`), converted from the Meshy OBJ with flat normals and a JPEG
  texture. The model's head end is its -Z; `double-bed.json` turns it 90° so the head lies at -X, as the game's Bed lies.
- With no deployed look (a build without the structure import) or no game Bed, the data phase adds nothing and logs why.
- On Meitou without the shared-bed fix (MeitouClientSandbox, upstream pending), each sleeper takes the node nearest itself, so two can end
  up on one half.
