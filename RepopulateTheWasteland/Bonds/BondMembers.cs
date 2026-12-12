using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// A character who can bond, as one check sees it: where it is, what it is doing, and who it is to the talk.
/// </summary>
public readonly record struct BondMember(
    CharacterId Id,
    LastingId Lasting,
    string Name,
    Vector3 At,
    bool Conscious,
    bool Asleep,
    bool Fighting,
    bool InTown,
    bool Training,
    bool Bathing,
    CharacterId Treating,
    Temper Temper,
    Kin Kin,
    string Race = "",
    bool Resting = false,
    bool Dining = false);

/// <summary>
/// Gathers the characters who can bond each check (docs/repopulate-the-wasteland.md "Bonds"): the player's living people, not animals and not
/// growing children.
/// </summary>
public static class BondMembers
{
    /// <summary>
    /// The Bathhouse mod's soak goal (its <c>Ids.BathGoalType</c>, 4401): a character running it is in a tub. Read by number so this mod does not
    /// depend on Bathhouse.
    /// </summary>
    public const TaskType BathGoal = (TaskType)4401;

    /// <summary>
    /// The goals of a meal another mod serves (Tin-Fist's House of Pancakes), read by number so this mod depends on none: a character running one
    /// is eating there. 5305: a player character seated at a restaurant table eating (its guests' goal 5303 is NPCs only and not counted).
    /// </summary>
    public static readonly TaskType[] MealGoals = [(TaskType)5305];

    /// <summary>
    /// Every character who can bond now, in slot order.
    /// </summary>
    public static List<BondMember> Gather(World world, PopulationData data, FamilyBook families)
    {
        var members = new List<BondMember>();
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { IsPlayer: true, Medical.Dead: false } cold || SquadRegistry.IsAnimal(cold)) continue;

            var id = table.IdOf(s);
            var lasting = world.LastingIds.GetOrGive(id);
            if (families.IsChild(lasting)) continue;

            members.Add(Member(world, data, id, lasting, cold, table.Next[s]));
        }

        return members;
    }

    /// <summary>
    /// One character as the check sees it.
    /// </summary>
    static BondMember Member(World world, PopulationData data, CharacterId id, LastingId lasting, CharacterCold cold, in CharacterHot hot)
    {
        bool conscious = cold.Medical?.Incapacitated != true;
        bool asleep = cold.InSomething == HeldState.Bed || (CharacterTask)hot.Task == CharacterTask.Sleep;
        var row = cold.Running?.Row;
        var treating = (CharacterTask)hot.Task == CharacterTask.Treat ? cold.TreatTarget : CharacterId.None;
        string? faction = data.Relations.Contains(cold.Faction) ? data.Factions[cold.Faction].Id : null;
        int tag = Meitou.Simulation.Dialogue.Personality.Of(world, data.Db, id, cold, faction);
        string? raceId = cold.Race?.StringId ?? cold.Appearance?.Race.StringId;
        var race = raceId is null ? null : data.Db.Find(raceId);

        return new BondMember(id, lasting, cold.Name, hot.Position, conscious, asleep, cold.InCombat, data.TownAt(hot.Position) >= 0,
            row == TaskType.UseTrainingDummy, row == BathGoal, treating, BondCast.TemperOf(tag, lasting.Value), BondCast.KinOf(race), race?.Name ?? "",
            asleep || (CharacterTask)hot.Task == CharacterTask.Rest, row is { } r && MealGoals.Contains(r));
    }
}
