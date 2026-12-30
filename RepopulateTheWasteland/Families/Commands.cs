using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Pairs two characters as a couple (the interface's Pair row).
/// </summary>
public sealed record PairCommand(CharacterId A, CharacterId B) : SimCommand;

/// <summary>
/// Ends the couple a character is in.
/// </summary>
public sealed record UnpairCommand(CharacterId Who) : SimCommand;

/// <summary>
/// Switches "Trying for a child" for the couple a character is in.
/// </summary>
public sealed record TryingCommand(CharacterId Who, bool On) : SimCommand;

/// <summary>
/// Sets the editor's override of a character's roles (null: the race's).
/// </summary>
public sealed record RolesCommand(CharacterId Who, bool? Sire, bool? Birth) : SimCommand;

/// <summary>
/// Turns a couple animation off or on for the couple a character is in, or (<paramref name="Swap"/>) swaps its parts for them or back.
/// </summary>
public sealed record CoupleAnimationCommand(CharacterId Who, string Animation, bool Swap) : SimCommand;

/// <summary>
/// What a character does at a crib (docs/repopulate-the-wasteland.md "Babies").
/// </summary>
public enum CribAction
{
    /// <summary>
    /// Ages the crib's baby up: the child stands up beside the crib in the character's squad.
    /// </summary>
    AgeUp,
}

/// <summary>
/// A crib row's request: <paramref name="Who"/> walks to the crib <paramref name="Site"/> (a building site's id) and does
/// <paramref name="Action"/> there; <paramref name="Baby"/> names the crib's baby (0: whichever it holds).
/// </summary>
public sealed record CribCommand(CharacterId Who, string Site, CribAction Action, ulong Baby = 0) : SimCommand;

/// <summary>
/// What a debug row (F10) asks the family system to do (docs/repopulate-the-wasteland.md "Debug rows").
/// </summary>
public enum DebugAction
{
    /// <summary>
    /// Starts a pregnancy for the character's couple now, skipping the bed, the nightly chance, trying and the wait after a birth.
    /// </summary>
    Conceive,

    /// <summary>
    /// Moves the couple's pregnancy on by <see cref="DebugCommand.Days"/>.
    /// </summary>
    Advance,

    /// <summary>
    /// Makes the couple's pregnancy due: the birth comes at the next check.
    /// </summary>
    Birth,

    /// <summary>
    /// Moves a growing child on by <see cref="DebugCommand.Days"/>.
    /// </summary>
    Grow,

    /// <summary>
    /// Ends the wait after a birth for the character and their partner.
    /// </summary>
    EndWait,

    /// <summary>
    /// Gives the character's couple a new night now: today's chance is theirs again, so they roll at the next check in bed (the debug clock
    /// only sets the hour within a day, so it never brings one).
    /// </summary>
    NewNight,
    /// <summary>
    /// Makes the character's babies ready for a crib now.
    /// </summary>
    BabyReady,

    /// <summary>
    /// Shows a full-term belly on the character, pregnant or not, to check the engine draws it (a pregnancy sets its own size again at the next
    /// check; on anyone else it stays until the game is loaded).
    /// </summary>
    Belly,

    /// <summary>
    /// EXPERIMENT: gives the character the look variant named in <see cref="DebugCommand.Text"/> (<see cref="ChildLookExperiment"/>).
    /// </summary>
    Experiment,

    /// <summary>
    /// EXPERIMENT: puts back the look the character had before its first variant.
    /// </summary>
    ExperimentOff,

    /// <summary>
    /// EXPERIMENT: writes the character's look sliders to the log.
    /// </summary>
    ExperimentDump,
}

/// <summary>
/// A debug row's request for one character (the carrier, their partner, or a child).
/// </summary>
public sealed record DebugCommand(CharacterId Who, DebugAction Action, double Days = 0, string Text = "") : SimCommand;

