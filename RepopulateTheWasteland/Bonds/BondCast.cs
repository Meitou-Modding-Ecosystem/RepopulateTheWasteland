using Meitou.Data;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// Who a character is to the bond talk (docs/repopulate-the-wasteland.md "Bond talk"): its personality and its race, and the race matrix.
/// </summary>
public static class BondCast
{
    /// <summary>
    /// The talk's personality for Kenshi personality tag <paramref name="tag"/> (DC_PERSONALITY_TAG). A tag outside the six defaults (Warm,
    /// Cold, Normal, Maniacal, or none) takes one of the six by the character's lasting id, the same in every game.
    /// </summary>
    public static Temper TemperOf(int tag, ulong lasting) => tag switch
    {
        1 => Temper.Honorable,
        2 => Temper.Traitorous,
        5 => Temper.Smart,
        6 => Temper.Dumb,
        9 => Temper.Brave,
        10 => Temper.Fearful,
        _ => (Temper)(int)(lasting % 6),
    };

    /// <summary>
    /// The talk's race for a RACE record: robots are Skeletons, the races the mod restricts that are not robots are Hive, the base game's
    /// Greenlander, Scorchlander and Shek by name; any other race is <see cref="Kin.Other"/>.
    /// </summary>
    public static Kin KinOf(GameRecord? race)
    {
        if (race is null) return Kin.Other;
        if (race.GetBool(OffspringKeys.Robot)) return Kin.Skeleton;
        if (race.GetBool(OffspringKeys.Restricted)) return Kin.Hive;

        return race.Name switch
        {
            "Greenlander" => Kin.Greenlander,
            "Scorchlander" => Kin.Scorchlander,
            "Shek" => Kin.Shek,
            _ => Kin.Other,
        };
    }

    /// <summary>
    /// The race each race gets along with and the one it distrusts (the agreed matrix).
    /// </summary>
    static readonly (Kin Likes, Kin Distrusts)[] Matrix =
    [
        (Kin.Scorchlander, Kin.Skeleton), // Greenlander
        (Kin.Shek, Kin.Hive), // Scorchlander
        (Kin.Scorchlander, Kin.Greenlander), // Shek
        (Kin.Skeleton, Kin.Shek), // Hive
        (Kin.Hive, Kin.Greenlander), // Skeleton
    ];

    /// <summary>
    /// Whether either race of the pair likes or distrusts the other (a ♥ or ✗ in the matrix), which plays their race exchanges more often.
    /// </summary>
    public static bool Marked(Kin a, Kin b)
    {
        if (a == Kin.Other || b == Kin.Other) return false;

        var (likesA, distrustsA) = Matrix[(int)a];
        var (likesB, distrustsB) = Matrix[(int)b];
        return likesA == b || distrustsA == b || likesB == a || distrustsB == a;
    }
}
