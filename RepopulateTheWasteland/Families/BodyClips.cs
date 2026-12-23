using GutenStructure.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Whether a character's body can play a clip before RTW gives it one: the engine drops a held clip the body's skeleton and animation files lack
/// (<c>AnimationSystem.DropUnplayable</c>), and in a bed that leaves the body upright, as the mod's clip replaced the bed's own. The game data
/// having the clip's record is not enough: an older animation file of the same name can hide the one with the clip.
/// </summary>
public static class BodyClips
{
    /// <summary>
    /// Whether <paramref name="who"/>'s body can play <paramref name="clip"/>, as the engine's animation system checks it (true where the engine
    /// can't tell: no rigs, no appearance).
    /// </summary>
    public static bool Plays(World world, CharacterId who, string clip) =>
        world.SystemOf<AnimationSystem>()?.Rigs is not { } rigs
        || world.Characters.Cold(who.Slot)?.Appearance is not { } look
        || rigs.Plays(look, clip);

    /// <summary>
    /// Why a pair of clips can't play: the first partner whose body lacks its clip, by name; null when both can.
    /// </summary>
    public static string? Missing(IEnumerable<(string Name, string Clip, bool Plays)> partners) =>
        partners.FirstOrDefault(p => !p.Plays) is { Name: not null } missing ? ModText.Format("{1}'s body has no {2} clip", missing.Name, missing.Clip) : null;
}
