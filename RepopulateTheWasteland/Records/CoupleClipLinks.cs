using System.Collections.Concurrent;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Ogre;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// Links couple animation files to every race in the late data pass, after every mod's data phase, so load order does not matter
/// (docs/depending-on-repopulate-the-wasteland.md "Animation files"). A file takes part with the bool <see cref="Key"/> on its ANIMATION_FILE:
/// its <c>male animation</c> holds the clips for the game's male skeleton, its <c>female animation</c> those for the female skeleton. A race gets
/// a copy of the file that gives each of its bodies the file of the skeleton that body uses, whatever the character's sex: a woman on the male
/// skeleton plays the male skeleton's clips. A body on any other skeleton gets none, so it never plays a clip made for other bones.
/// </summary>
public static class CoupleClipLinks
{
    /// <summary>
    /// Bool on an ANIMATION_FILE: RTW links it to every race on the game's human skeletons.
    /// </summary>
    public const string Key = "rtw couple clips";

    /// <summary>
    /// The start of the id of each linked copy: the source file's id and the skeletons of a race's male and female bodies follow.
    /// </summary>
    public const string Prefix = "rtw clips ";

    /// <summary>
    /// The game's two human skeletons.
    /// </summary>
    public enum Skeleton
    {
        /// <summary>
        /// <c>male_skeleton.skeleton</c>.
        /// </summary>
        Male,

        /// <summary>
        /// <c>female_skeleton.skeleton</c>.
        /// </summary>
        Female,
    }

    /// <summary>
    /// The game skeleton a mesh's skeleton link names; null for any other (a creature's, the Hive Queen's) or none.
    /// </summary>
    public static Skeleton? SkeletonOf(string? skeletonName) =>
        Path.GetFileName((skeletonName ?? "").Replace('\\', '/')).ToLowerInvariant() switch
        {
            "male_skeleton.skeleton" or "male_skeleton" => Skeleton.Male,
            "female_skeleton.skeleton" or "female_skeleton" => Skeleton.Female,
            _ => null,
        };

    /// <summary>
    /// The skeleton link of a race's mesh, found the way the game finds a character mesh (its bare name through the install's resource index, so
    /// the last-loaded mod's copy wins: <see cref="AssetLocator.FindMesh"/>) and read once per path; null when there is no install, no such file,
    /// or it can't be read. The install is the one Meitou finds, else the folder above <paramref name="modFolder"/> (a mod in the install's
    /// <c>mods</c>) or the Steam library's Kenshi (a Workshop mod).
    /// </summary>
    public static Func<string, string?> MeshSkeletons(string modFolder)
    {
        if (InstallOf(modFolder) is not { } install) return _ => null;

        var assets = new AssetLocator(install);
        var read = new ConcurrentDictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        return path => read.GetOrAdd(path, p => Find(assets, p) is { } file ? ReadSkeletonName(file) : null);
    }

    /// <summary>
    /// The Kenshi install the game runs from, found by Meitou's own rules, else from where the mod sits; null when none is found.
    /// </summary>
    internal static GameInstall? InstallOf(string modFolder)
    {
        if (GameInstall.Locate() is { } located) return located;

        var mod = new DirectoryInfo(modFolder);
        string?[] candidates =
        [
            mod.Parent?.Parent?.FullName,
            mod.Parent?.Parent?.Parent?.Parent is { } steamapps ? Path.Combine(steamapps.FullName, "common", "Kenshi") : null,
        ];
        return candidates.FirstOrDefault(c => c is not null && GameInstall.IsValid(c)) is { } root ? GameInstall.Open(root) : null;
    }

    /// <summary>
    /// The file the game opens for a race's mesh path; null when none.
    /// </summary>
    static string? Find(AssetLocator assets, string fcsPath)
    {
        try
        {
            return assets.FindMesh(fcsPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// The copies to add and the race edits linking them: for each race with a body on a game skeleton, one copy of each marked file for its
    /// bodies' skeletons, unless it links that copy (or the file itself, where the file already suits it) already.
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build(GameDatabase game, Func<string, string?> meshSkeleton)
    {
        var sources = game.OfType(FcsRecordType.AnimationFile)
            .Where(r => r.GetBool(Key) && !r.StringId.StartsWith(Prefix, StringComparison.Ordinal))
            .OrderBy(r => r.StringId, StringComparer.Ordinal)
            .ToList();
        if (sources.Count == 0) return [];

        var copies = new SortedDictionary<string, FcsRecord>(StringComparer.Ordinal);
        var edits = new List<FcsRecord>();
        foreach (var race in game.OfType(FcsRecordType.Race).OrderBy(r => r.StringId, StringComparer.Ordinal))
        {
            if (Link(race, sources, meshSkeleton, copies) is { } edit) edits.Add(edit);
        }

        return [.. copies.Values, .. edits];
    }

    /// <summary>
    /// The edit linking <paramref name="race"/> to its copy of each source; null when it needs none.
    /// </summary>
    static FcsRecord? Link(GameRecord race, List<GameRecord> sources, Func<string, string?> meshSkeleton, SortedDictionary<string, FcsRecord> copies)
    {
        string maleMesh = race.GetPath("male mesh");
        string femaleMesh = race.GetPath("female mesh") is { Length: > 0 } own ? own : maleMesh;
        var male = maleMesh.Length > 0 ? SkeletonOf(meshSkeleton(maleMesh)) : null;
        var female = femaleMesh.Length > 0 ? SkeletonOf(meshSkeleton(femaleMesh)) : null;
        if (male is null && female is null) return null;

        var linked = race.GetReferences("animation files").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
        var add = new List<FcsReference>();
        foreach (var source in sources)
        {
            bool suits = male == Skeleton.Male && female == Skeleton.Female;
            string id = CopyId(source.StringId, male, female);
            if ((suits && linked.Contains(source.StringId)) || linked.Contains(id)) continue;

            if (!copies.ContainsKey(id)) copies[id] = Copy(source, id, male, female);
            add.Add(new FcsReference(id, 0, 0, 0));
        }

        if (add.Count == 0) return null;

        var edit = new FcsRecord { StringId = race.StringId, Flags = 0x11, Name = race.Name, RecordType = FcsRecordType.Race };
        edit.References["animation files"] = add;
        return edit;
    }

    /// <summary>
    /// The id of <paramref name="source"/>'s copy for a race whose bodies use <paramref name="male"/> and <paramref name="female"/>.
    /// </summary>
    public static string CopyId(string source, Skeleton? male, Skeleton? female) => $"{Prefix}{source} {Letter(male)}{Letter(female)}";

    /// <summary>
    /// m, f, or x for a body on neither skeleton.
    /// </summary>
    static char Letter(Skeleton? skeleton) => skeleton switch
    {
        Skeleton.Male => 'm',
        Skeleton.Female => 'f',
        _ => 'x',
    };

    /// <summary>
    /// A copy of <paramref name="source"/> giving each body the file of its skeleton (none for a body on neither).
    /// </summary>
    static FcsRecord Copy(GameRecord source, string id, Skeleton? male, Skeleton? female)
    {
        var copy = new FcsRecord { StringId = id, Flags = 0x10, Name = source.Name, RecordType = FcsRecordType.AnimationFile };
        if (FileFor(source, male) is { Length: > 0 } forMen) copy.Filenames["male animation"] = forMen;
        if (FileFor(source, female) is { Length: > 0 } forWomen) copy.Filenames["female animation"] = forWomen;
        return copy;
    }

    /// <summary>
    /// <paramref name="source"/>'s file for a body on <paramref name="skeleton"/>; empty for neither.
    /// </summary>
    static string FileFor(GameRecord source, Skeleton? skeleton) => skeleton switch
    {
        Skeleton.Male => source.GetPath("male animation"),
        Skeleton.Female => source.GetPath("female animation"),
        _ => "",
    };

    /// <summary>
    /// The skeleton link of the mesh at <paramref name="path"/>; null when it can't be read.
    /// </summary>
    static string? ReadSkeletonName(string path)
    {
        try
        {
            return OgreMeshReader.ReadFile(path).SkeletonName;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or EndOfStreamException
            or OgreFormatException or ArgumentException)
        {
            return null;
        }
    }
}
