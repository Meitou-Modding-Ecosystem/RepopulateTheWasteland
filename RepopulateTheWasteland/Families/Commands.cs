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
/// Chooses the couple animation for the couple a character is in (null: any).
/// </summary>
public sealed record AnimationCommand(CharacterId Who, string? Animation) : SimCommand;
