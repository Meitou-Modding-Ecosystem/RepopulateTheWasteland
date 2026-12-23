using GutenStructure.Localisation;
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

    /// <summary>
    /// How two personalities take to each other (the agreed matrix): Honorable and Brave, Smart and Fearful, Traitorous and Dumb get on well;
    /// Honorable and Traitorous, Smart and Dumb, Brave and Fearful clash.
    /// </summary>
    public static string TemperFeel(Temper a, Temper b)
    {
        if (a == b) return ModText.Mark("Two of a kind");

        var pair = a < b ? (a, b) : (b, a);
        return pair switch
        {
            (Temper.Honorable, Temper.Brave) or (Temper.Smart, Temper.Fearful) or (Temper.Traitorous, Temper.Dumb) => ModText.Mark("They get on well"),
            (Temper.Honorable, Temper.Traitorous) or (Temper.Smart, Temper.Dumb) or (Temper.Brave, Temper.Fearful) => ModText.Mark("They clash"),
            _ => ModText.Mark("Nothing special either way"),
        };
    }

    /// <summary>
    /// What <paramref name="name"/>, of race <paramref name="own"/>, thinks of the other's race <paramref name="other"/>: "likes", "distrusts" or null
    /// for nothing special (and for any race outside the five).
    /// </summary>
    public static string? KinFeel(Kin own, Kin other)
    {
        if (own == Kin.Other || other == Kin.Other) return null;

        var (likes, distrusts) = Matrix[(int)own];
        return likes == other ? "likes" : distrusts == other ? "distrusts" : null;
    }

    /// <summary>
    /// What <paramref name="name"/>, of race <paramref name="own"/>, thinks of the other's race, as the board shows it ("Ana likes Scorchlanders");
    /// null for nothing special.
    /// </summary>
    public static string? KinLine(string name, Kin own, Kin other) => KinFeel(own, other) switch
    {
        "likes" => ModText.Format(Likes(other), name),
        "distrusts" => ModText.Format(Distrusts(other), name),
        _ => null,
    };

    static string Likes(Kin kin) => kin switch
    {
        Kin.Greenlander => ModText.Mark("{1} likes Greenlanders"),
        Kin.Scorchlander => ModText.Mark("{1} likes Scorchlanders"),
        Kin.Shek => ModText.Mark("{1} likes Shek"),
        Kin.Hive => ModText.Mark("{1} likes Hive"),
        _ => ModText.Mark("{1} likes Skeletons"),
    };

    static string Distrusts(Kin kin) => kin switch
    {
        Kin.Greenlander => ModText.Mark("{1} distrusts Greenlanders"),
        Kin.Scorchlander => ModText.Mark("{1} distrusts Scorchlanders"),
        Kin.Shek => ModText.Mark("{1} distrusts Shek"),
        Kin.Hive => ModText.Mark("{1} distrusts Hive"),
        _ => ModText.Mark("{1} distrusts Skeletons"),
    };

    /// <summary>
    /// A race's name as the board shows it, for a race whose record has no name.
    /// </summary>
    public static string KinName(Kin kin) => ModText.Get(kin switch
    {
        Kin.Greenlander => ModText.Mark("Greenlander"),
        Kin.Scorchlander => ModText.Mark("Scorchlander"),
        Kin.Shek => ModText.Mark("Shek"),
        Kin.Hive => ModText.Mark("Hive"),
        Kin.Skeleton => ModText.Mark("Skeleton"),
        _ => ModText.Mark("Other"),
    });

    /// <summary>
    /// A personality as the board shows it.
    /// </summary>
    public static string TemperName(Temper temper) => ModText.Get(temper switch
    {
        Temper.Honorable => ModText.Mark("Honorable"),
        Temper.Traitorous => ModText.Mark("Traitorous"),
        Temper.Smart => ModText.Mark("Smart"),
        Temper.Dumb => ModText.Mark("Dumb"),
        Temper.Brave => ModText.Mark("Brave"),
        _ => ModText.Mark("Fearful"),
    });
}
