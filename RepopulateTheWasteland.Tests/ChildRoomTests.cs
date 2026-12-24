using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Movement;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The room for a child goes by the engine's own caps for a player squad, the rule a born child is spawned under.
/// </summary>
public sealed class ChildRoomTests
{
    /// <summary>
    /// A parent in a squad kept out of the faction count (a code mod's uncounted squad) has room while the counted heads fill the faction.
    /// </summary>
    [Fact]
    public void UncountedSquadIgnoresTheFactionCap()
    {
        using var world = NewWorld();
        var counted = Squad(world, uncounted: false);
        var spare = Squad(world, uncounted: true);
        Member(world, counted);
        Member(world, counted);
        var parent = Member(world, spare);
        world.RunTick();

        Assert.True(ChildRoom.Has(world, maxSquadSize: 10, maxFactionSize: 2, parent));
    }

    /// <summary>
    /// A counted squad has no room once the faction is at its cap, and no squad has room once it is full.
    /// </summary>
    [Fact]
    public void FullSquadOrFactionHasNoRoom()
    {
        using var world = NewWorld();
        var counted = Squad(world, uncounted: false);
        var spare = Squad(world, uncounted: true);
        var parent = Member(world, counted);
        Member(world, counted);
        var other = Member(world, spare);
        Member(world, spare);
        world.RunTick();

        Assert.False(ChildRoom.Has(world, maxSquadSize: 10, maxFactionSize: 2, parent));
        Assert.True(ChildRoom.Has(world, maxSquadSize: 10, maxFactionSize: 3, parent));
        Assert.False(ChildRoom.Has(world, maxSquadSize: 2, maxFactionSize: 10, other));
    }

    static World NewWorld()
    {
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        return new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true))]);
    }

    static Squad Squad(World world, bool uncounted)
    {
        var squad = new Squad { Id = world.Squads.NextId(), TemplateId = "t", Faction = world.Players.Factions[0].Index, Uncounted = uncounted };
        world.Squads.Add(squad);
        return squad;
    }

    static CharacterId Member(World world, Squad squad)
    {
        var cold = new CharacterCold
        {
            Name = "Member",
            IsPlayer = true,
            Faction = squad.Faction,
            Medical = new MedicalState([]),
            Stats = new CharacterStats(),
        };
        var id = world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, world.Tick);
        cold.SquadId = squad.Id;
        squad.Members.Add(id);
        return id;
    }
}
