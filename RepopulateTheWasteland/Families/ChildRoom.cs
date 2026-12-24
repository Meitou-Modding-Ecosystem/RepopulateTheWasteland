using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Player;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Whether a parent's squad has room for a child.
/// </summary>
public static class ChildRoom
{
    /// <summary>
    /// Whether the squad of <paramref name="parent"/> and its faction have room for a child: the engine's rule for spawning into a player squad
    /// (<see cref="SquadManagement.SquadSizeCap(World, int)"/>, and for a counted squad <see cref="SquadManagement.HeadCap(World, PlayerFaction, int)"/>
    /// of the squad's own faction), so a pregnancy waits exactly when the birth would be refused.
    /// </summary>
    public static bool Has(World world, int maxSquadSize, int maxFactionSize, CharacterId parent)
    {
        if (world.Characters.Cold(parent.Slot) is not { SquadId: var squadId } || world.Squads.Find(squadId) is not { } squad) return false;

        if (squad.Members.Count >= SquadManagement.SquadSizeCap(world, maxSquadSize)) return false;
        if (squad.Uncounted) return true;

        var faction = world.Players.Of(squad.Faction) ?? world.Players.Factions[0];
        return SquadManagement.CappedHeads(world, faction) < SquadManagement.HeadCap(world, faction, maxFactionSize);
    }
}
